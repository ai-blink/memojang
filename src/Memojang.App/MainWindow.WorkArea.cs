using System.Windows;
using System.Windows.Interop;
using Memojang.App.Shell;
using Memojang.App.WindowsInterop;

namespace Memojang.App;

public partial class MainWindow
{
    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        FitToWorkArea();
        ApplyCaptureExclusion();
    }

    // Windows picks the first position without looking at our size, so on a small screen the right and bottom edges,
    // including the close button, could start outside it. Runs before the window is first shown.
    private void FitToWorkArea()
    {
        if (PresentationSource.FromVisual(this)?.CompositionTarget is not { } target
            || !WorkArea.TryGet(new WindowInteropHelper(this).Handle, out Rect window, out Rect workArea))
        {
            return;
        }

        Rect fitted = WorkArea.Fit(window, workArea);
        if (fitted == window)
        {
            return;
        }

        // Windows reports pixels; WPF wants units that depend on the display scale.
        fitted.Transform(target.TransformFromDevice);
        MinWidth = Math.Min(MinWidth, fitted.Width);
        MinHeight = Math.Min(MinHeight, fitted.Height);
        (Left, Top, Width, Height) = (fitted.X, fitted.Y, fitted.Width, fitted.Height);
        AppDiagnostics.Log($"Window fitted to work area from={window} workArea={workArea} to={fitted}");
    }
}
