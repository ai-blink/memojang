using System.Windows;
using System.Windows.Interop;
using Memojang.App.Localization;
using Memojang.App.Shell;
using Memojang.App.WindowsInterop;

namespace Memojang.App;

public partial class MainWindow
{
    private const string CaptureNoticeKey = "capture";

    private void CaptureExclusionMenuItem_Click(object sender, RoutedEventArgs e)
    {
        _captureExclusionRequested = CaptureExclusionMenuItem.IsChecked;
        ToolbarPrivacyButton.IsChecked = CaptureExclusionMenuItem.IsChecked;
        SavePersistentSettings();
        ApplyCaptureExclusion();
    }

    private void ToolbarPrivacyButton_Click(object sender, RoutedEventArgs e)
    {
        CaptureExclusionMenuItem.IsChecked = ToolbarPrivacyButton.IsChecked == true;
        CaptureExclusionMenuItem_Click(sender, e);
    }

    private void ApplyCaptureExclusion()
    {
        var helper = new WindowInteropHelper(this);
        CaptureExclusionResult result = CaptureExclusion.Apply(helper.Handle, _captureExclusionRequested);
        AppDiagnostics.Log($"CaptureExclusion requested={_captureExclusionRequested} status={result.StatusKey} error={result.ErrorCode?.ToString() ?? "none"}");

        PrivacyStatusText.Text = result.StatusText;
        PrivacyStatusText.ToolTip = result.DetailText;
        ShowCaptureExclusionResult(result);
    }

    internal void ShowCaptureExclusionResult(CaptureExclusionResult result)
    {
        if (result.NeedsWarning)
        {
            ShowNotice(CaptureNoticeKey, UiText.Get("NoticeCaptureNotApplied"));
        }
        else
        {
            HideNotice(CaptureNoticeKey);
        }
    }
}
