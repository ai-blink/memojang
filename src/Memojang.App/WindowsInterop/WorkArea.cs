using System.Runtime.InteropServices;
using System.Windows;

namespace Memojang.App.WindowsInterop;

public static class WorkArea
{
    private const int MonitorDefaultToNearest = 2;

    // Shrinks only what does not fit, then moves only as far as needed. Any unit works as long as both use the same.
    public static Rect Fit(Rect window, Rect workArea)
    {
        double width = Math.Min(window.Width, workArea.Width);
        double height = Math.Min(window.Height, workArea.Height);
        return new Rect(
            Math.Clamp(window.X, workArea.X, workArea.X + workArea.Width - width),
            Math.Clamp(window.Y, workArea.Y, workArea.Y + workArea.Height - height),
            width,
            height);
    }

    // Both in device pixels, for the monitor the window is on or nearest to. False when Windows cannot tell.
    public static bool TryGet(IntPtr windowHandle, out Rect window, out Rect workArea)
    {
        window = workArea = Rect.Empty;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetWindowRect(windowHandle, out NativeRect rect)
            || !GetMonitorInfo(MonitorFromWindow(windowHandle, MonitorDefaultToNearest), ref info))
        {
            return false;
        }

        window = rect.ToRect();
        workArea = info.Work.ToRect();
        return workArea is { Width: > 0, Height: > 0 };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly Rect ToRect() => new(new Point(Left, Top), new Point(Right, Bottom));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, int flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
