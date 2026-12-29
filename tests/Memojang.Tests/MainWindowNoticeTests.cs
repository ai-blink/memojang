namespace Memojang.Tests;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Memojang.App;
using Memojang.App.WindowsInterop;

public class MainWindowNoticeTests
{
    [Fact]
    public void CaptureExclusionFailure_IsShownWithStatusBarHidden() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.ChangeStatusBarVisible(false);

        window.ShowCaptureExclusionResult(CaptureExclusion.Classify(true, CaptureExclusion.WdaNone, setError: 8));

        Border notice = Assert.IsType<Border>(Assert.Single(window.NoticePanel.Children));
        Button close = Assert.Single(((DockPanel)notice.Child).Children.OfType<Button>());
        Assert.True(close.MinHeight >= 44 && close.MinWidth >= 44);

        close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Empty(window.NoticePanel.Children);
        return Task.CompletedTask;
    });

    [Fact]
    public void CaptureExclusionNotice_GoesAwayOnceApplied() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.ShowCaptureExclusionResult(CaptureExclusion.Classify(true, null, setError: 5));

        window.ShowCaptureExclusionResult(CaptureExclusion.Classify(true, CaptureExclusion.WdaExcludeFromCapture, null));

        Assert.Empty(window.NoticePanel.Children);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, CaptureExclusion.WdaNone, true)]
    [InlineData(true, CaptureExclusion.WdaMonitor, false)]
    [InlineData(true, CaptureExclusion.WdaExcludeFromCapture, false)]
    [InlineData(false, CaptureExclusion.WdaNone, false)]
    public void NeedsWarning_OnlyWhenRequestedButNotInEffect(bool requested, uint? affinity, bool expected)
    {
        Assert.Equal(expected, CaptureExclusion.Classify(requested, affinity, setError: null).NeedsWarning);
    }
}
