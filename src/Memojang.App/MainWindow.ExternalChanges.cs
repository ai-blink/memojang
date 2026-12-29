using System.IO;
using System.Windows;
using Memojang.App.Localization;
using Memojang.App.Shell;

namespace Memojang.App;

public partial class MainWindow
{
    private FileStamp? _fileStamp;
    private bool _isCheckingExternalChange;

    private void MainWindow_Activated(object? sender, EventArgs e)
    {
        CheckActiveDocumentForExternalChange();
    }

    private void CheckActiveDocumentForExternalChange()
    {
        // A message box deactivates and re-activates the window; the guard stops a second prompt.
        if (_isCheckingExternalChange || string.IsNullOrWhiteSpace(_currentFilePath))
        {
            return;
        }

        FileStamp? current = FileStamp.Read(_currentFilePath);
        ExternalChangeAction action = FileStamp.Decide(_fileStamp, current, _hasUnsavedChanges);
        if (action == ExternalChangeAction.None)
        {
            return;
        }

        _isCheckingExternalChange = true;
        try
        {
            switch (action)
            {
                case ExternalChangeAction.ReloadSilently:
                    ReloadActiveDocumentFromDisk();
                    break;
                case ExternalChangeAction.AskReload:
                    MessageBoxResult answer = MessageBox.Show(
                        this,
                        UiText.Format("PromptFileChangedReload", Path.GetFileName(_currentFilePath)),
                        "Memojang",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (answer == MessageBoxResult.Yes)
                    {
                        ReloadActiveDocumentFromDisk();
                    }
                    else
                    {
                        // Declined: do not ask again about this same change.
                        _fileStamp = current;
                        PersistActiveDocumentState();
                    }

                    break;
                case ExternalChangeAction.ReportMissing:
                    // Keep the text and mark it unsaved so closing still offers to save it somewhere.
                    _fileStamp = null;
                    _hasUnsavedChanges = true;
                    PersistActiveDocumentState();
                    UpdateTitle();
                    UpdateStatusFromEditor();
                    MessageBox.Show(
                        this,
                        UiText.Format("MessageFileMissing", Path.GetFileName(_currentFilePath)),
                        "Memojang",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    break;
            }
        }
        finally
        {
            _isCheckingExternalChange = false;
        }
    }

    private void ReloadActiveDocumentFromDisk()
    {
        string path = _currentFilePath!;
        try
        {
            int caretIndex = EditorTextBox.CaretIndex;
            FileStamp? stamp = FileStamp.Read(path);
            DecodedText decoded = TextFileCodec.Read(path);
            _fileStamp = stamp;
            _hasUndecodedBytes = decoded.HasUndecodedBytes;
            SetEditorText(decoded.Text, hasUnsavedChanges: false, decoded.Encoding, keepUndo: true);
            EditorTextBox.CaretIndex = Math.Min(caretIndex, EditorTextBox.Text.Length);
            HideNotice($"reload:{path}");
            WarnAboutUndecodedBytes();
            AppDiagnostics.Log($"External change reloaded path={path} encoding={decoded.Encoding.DisplayName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The old stamp stays, so the next activation tries again and a save still asks before overwriting.
            AppDiagnostics.Log($"External change reload failure path={path} {ex}");
            ShowNotice($"reload:{path}", UiText.Format("NoticeReloadFailed", Path.GetFileName(path)));
        }
    }
}
