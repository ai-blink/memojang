using System.ComponentModel;
using System.Runtime.InteropServices;
using Memojang.App.Shell;

namespace Memojang.App.WindowsInterop;

// Menus, tooltips, drop-down lists, and dialogs are separate top-level windows, and display affinity is per window.
// While enabled, a hook limited to the UI thread sees each of them right before it is shown, so none is visible first.
internal sealed class PopupCaptureExclusion(Action warn) : IDisposable
{
    private const int WhCallWndProc = 4;
    private const int GwlStyle = -16;
    private const int WsChild = 0x40000000;
    private const uint WmShowWindow = 0x0018;
    private const uint WmWindowPosChanging = 0x0046;
    private const uint WmWindowPosChanged = 0x0047;
    private const uint SwpShowWindow = 0x0040;

    // Kept in a field: Windows holds only a raw pointer to it.
    private HookProc? _hookProc;
    private IntPtr _hook;

    public void SetEnabled(bool enabled)
    {
        if (enabled && _hook == IntPtr.Zero)
        {
            _hookProc = OnMessage;
            _hook = SetWindowsHookEx(WhCallWndProc, _hookProc, IntPtr.Zero, GetCurrentThreadId());
            if (_hook == IntPtr.Zero)
            {
                AppDiagnostics.Log($"Popup capture hook failed {new Win32Exception().Message}");
                warn();
            }
        }
        else if (!enabled)
        {
            Dispose();
        }

        // Windows that are already open, such as the menu this was switched from.
        EnumThreadWindows(GetCurrentThreadId(), (window, _) =>
        {
            if (!enabled || IsWindowVisible(window))
            {
                Apply(window, enabled, isLastChance: true);
            }

            return true;
        }, IntPtr.Zero);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
            _hookProc = null;
        }
    }

    // Different callers show a window through different messages; any of them can be the first.
    internal static bool IsBeingShown(uint message, IntPtr wParam, uint windowPosFlags) => message switch
    {
        WmShowWindow => wParam != IntPtr.Zero,
        WmWindowPosChanging or WmWindowPosChanged => (windowPosFlags & SwpShowWindow) != 0,
        _ => false
    };

    // Windows accepts affinity only on top-level windows.
    internal static bool IsTopLevel(int style) => (style & WsChild) == 0;

    private IntPtr OnMessage(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0)
            {
                CallWndProcInfo info = Marshal.PtrToStructure<CallWndProcInfo>(lParam);
                uint flags = info.Message is WmWindowPosChanging or WmWindowPosChanged && info.LParam != IntPtr.Zero
                    ? Marshal.PtrToStructure<WindowPos>(info.LParam).Flags
                    : 0;
                if (IsBeingShown(info.Message, info.WParam, flags) && IsTopLevel(GetWindowLong(info.Window, GwlStyle)))
                {
                    Apply(info.Window, enabled: true, isLastChance: info.Message == WmWindowPosChanged);
                }
            }
        }
        catch (Exception ex)
        {
            // An exception must not cross back into Windows.
            AppDiagnostics.Log($"Popup capture hook error {ex}");
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private void Apply(IntPtr window, bool enabled, bool isLastChance)
    {
        if (GetWindowDisplayAffinity(window, out uint affinity) && (affinity != CaptureExclusion.WdaNone) == enabled)
        {
            return;
        }

        CaptureExclusionResult result = CaptureExclusion.Apply(window, enabled);
        if (isLastChance && result.NeedsWarning)
        {
            AppDiagnostics.Log($"Popup capture exclusion failed status={result.StatusKey} error={result.ErrorCode?.ToString() ?? "none"}");
            warn();
        }
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr window, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct CallWndProcInfo
    {
        public IntPtr LParam;
        public IntPtr WParam;
        public uint Message;
        public IntPtr Window;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public IntPtr Window;
        public IntPtr InsertAfter;
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public uint Flags;
    }

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hookType, HookProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
