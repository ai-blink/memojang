using System.Runtime.InteropServices;

namespace Memojang.App.WindowsInterop;

public static class ModalState
{
    // Message boxes, file dialogs, and WPF dialogs all disable their owner window while they are open.
    public static bool IsBlocked(IntPtr windowHandle) => windowHandle != IntPtr.Zero && !IsWindowEnabled(windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hWnd);
}
