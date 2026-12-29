using System.IO;
using System.Windows;
using Microsoft.Win32;
using Memojang.App.Localization;
using Memojang.App.Shell;

namespace Memojang.App;

public partial class MainWindow
{
    private const string UndecodedNoticeKey = "undecoded";

    private readonly SemaphoreSlim _openQueue = new(1, 1);

    // Replaceable so tests can pretend a dialog is open.
    internal Func<bool> IsDialogOpen { get; set; }

    internal bool OpenDocument(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        if (!PrepareTabForOpen(filePath))
        {
            return true;
        }

        try
        {
            AppDiagnostics.Log($"OpenDocument sync start path={filePath}");
            FileStamp? stamp = FileStamp.Read(filePath);
            DecodedText decoded = TextFileCodec.Read(filePath);
            _currentFilePath = filePath;
            _fileStamp = stamp;
            _hasUndecodedBytes = decoded.HasUndecodedBytes;
            SetEditorText(decoded.Text, hasUnsavedChanges: false, decoded.Encoding);
            WarnAboutUndecodedBytes();
            AddRecentFile(filePath);
            AppDiagnostics.Log($"OpenDocument sync success path={filePath} length={decoded.Text.Length} encoding={decoded.Encoding.DisplayName}");
            return true;
        }
        catch (IOException ex)
        {
            AppDiagnostics.Log($"OpenDocument sync IO failure path={filePath} {ex}");
            MessageBox.Show(this, UiText.Format("MessageOpenFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            AppDiagnostics.Log($"OpenDocument sync access failure path={filePath} {ex}");
            MessageBox.Show(this, UiText.Format("MessageOpenFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    internal async Task<bool> OpenDocumentAsync(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        try
        {
            AppDiagnostics.Log($"OpenDocument async start path={filePath}");
            await WaitForDialogsAsync();
            if (FindOpenTab(filePath) is DocumentTabState existing)
            {
                SelectDocumentTab(existing);
                return true;
            }

            FileStamp? stamp = FileStamp.Read(filePath);
            DecodedText decoded = await TextFileCodec.ReadAsync(filePath);
            await WaitForDialogsAsync();
            if (_isBackupStopped)
            {
                return false;
            }

            // The user may have typed or switched tabs meanwhile, so the target tab is chosen only now, and nothing
            // may be awaited between choosing it and filling it.
            if (!PrepareTabForOpen(filePath))
            {
                return true;
            }

            _currentFilePath = filePath;
            _fileStamp = stamp;
            _hasUndecodedBytes = decoded.HasUndecodedBytes;
            SetEditorText(decoded.Text, hasUnsavedChanges: false, decoded.Encoding);
            WarnAboutUndecodedBytes();
            AddRecentFile(filePath);
            Activate();
            AppDiagnostics.Log($"OpenDocument async success path={filePath} length={decoded.Text.Length} encoding={decoded.Encoding.DisplayName}");
            return true;
        }
        catch (IOException ex)
        {
            AppDiagnostics.Log($"OpenDocument async IO failure path={filePath} {ex}");
            await WaitForDialogsAsync();
            MessageBox.Show(this, UiText.Format("MessageOpenFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            AppDiagnostics.Log($"OpenDocument async access failure path={filePath} {ex}");
            await WaitForDialogsAsync();
            MessageBox.Show(this, UiText.Format("MessageOpenFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        catch (Exception ex)
        {
            AppDiagnostics.Log($"OpenDocument async unexpected failure path={filePath} {ex}");
            await WaitForDialogsAsync();
            MessageBox.Show(this, UiText.Format("MessageOpenFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    internal async Task OpenDocumentsAsync(IReadOnlyList<string> filePaths)
    {
        await _openQueue.WaitAsync();
        try
        {
            foreach (string filePath in filePaths)
            {
                await OpenDocumentAsync(filePath);
            }
        }
        finally
        {
            _openQueue.Release();
        }
    }

    // A dialog keeps handling messages, so a file handed over meanwhile could switch tabs under a save in progress.
    private async Task WaitForDialogsAsync()
    {
        while (IsDialogOpen())
        {
            await Task.Delay(100);
        }
    }

    // Paths handed over by a second launch; an empty list means the user just started Memojang again.
    internal async Task OpenForwardedDocumentsAsync(IReadOnlyList<string> filePaths)
    {
        BringToFront();
        if (filePaths.Count == 0)
        {
            await WaitForDialogsAsync();
            CreateNewDocumentTab(DocumentMode.PlainText);
            return;
        }

        await OpenDocumentsAsync(filePaths);
    }

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        // Toggling Topmost raises the window even when Windows only flashed the taskbar for Activate().
        Topmost = true;
        Topmost = false;
        EditorTextBox.Focus();
    }

    private void OpenMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = UiText.Get("DialogTextDocumentFilter"),
            Title = UiText.Get("DialogOpenTitle"),
            Multiselect = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            foreach (string fileName in dialog.FileNames)
            {
                OpenDocument(fileName);
            }
        }
    }

    private void SaveMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SaveDocument(saveAs: false);
    }

    private void SaveAsMenuItem_Click(object sender, RoutedEventArgs e)
    {
        SaveDocument(saveAs: true);
    }

    private bool SaveDocument(bool saveAs, DocumentMode? forcedMode = null)
    {
        // Closing a dialog re-activates the window; a reload in the middle of a save would swap the text being saved.
        bool wasChecking = _isCheckingExternalChange;
        _isCheckingExternalChange = true;
        try
        {
            return SaveDocumentCore(saveAs, forcedMode);
        }
        finally
        {
            _isCheckingExternalChange = wasChecking;
        }
    }

    private bool SaveDocumentCore(bool saveAs, DocumentMode? forcedMode)
    {
        string? targetPath = _currentFilePath;
        DocumentMode saveMode = forcedMode ?? _documentMode;

        if (_hasUndecodedBytes)
        {
            WarnAboutUndecodedBytes();
        }

        if (saveAs || _hasUndecodedBytes || string.IsNullOrWhiteSpace(targetPath))
        {
            var dialog = new SaveFileDialog
            {
                AddExtension = true,
                DefaultExt = DocumentModeDetector.GetDefaultExtension(saveMode),
                Filter = UiText.Get("DialogTextDocumentFilter"),
                FilterIndex = DocumentModeDetector.GetSaveDialogFilterIndex(saveMode),
                FileName = CreateDefaultSaveFileName(targetPath, saveMode, asCopy: _hasUndecodedBytes),
                Title = UiText.Get("DialogSaveTitle")
            };

            if (dialog.ShowDialog(this) != true)
            {
                return false;
            }

            targetPath = dialog.FileName;
            if (_hasUndecodedBytes && IsSamePath(targetPath, _currentFilePath))
            {
                return false;
            }
        }

        TextFileEncoding saveEncoding = _fileEncoding;
        if (!TextFileCodec.CanEncodeLosslessly(EditorTextBox.Text, saveEncoding))
        {
            // Never drop characters silently: an ANSI file that gained non-representable text is saved as UTF-8 only with consent.
            var answer = MessageBox.Show(
                this,
                UiText.Format("PromptEncodingLossy", saveEncoding.DisplayName),
                "memoJANG",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Warning);
            if (answer != MessageBoxResult.OK)
            {
                return false;
            }

            saveEncoding = TextFileEncoding.Utf8;
        }

        if (IsSamePath(targetPath, _currentFilePath)
            && FileStamp.NeedsOverwriteConfirmation(_fileStamp, FileStamp.Read(targetPath)))
        {
            switch (AskOverwriteChanged(targetPath))
            {
                case OverwriteChoice.SaveAs:
                    return SaveDocumentCore(saveAs: true, forcedMode);
                case OverwriteChoice.Cancel:
                    return false;
            }
        }

        try
        {
            TextFileCodec.Write(targetPath, EditorTextBox.Text, saveEncoding);
        }
        catch (IOException ex)
        {
            AppDiagnostics.Log($"SaveDocument IO failure path={targetPath} {ex}");
            MessageBox.Show(this, UiText.Format("MessageSaveFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            AppDiagnostics.Log($"SaveDocument access failure path={targetPath} {ex}");
            MessageBox.Show(this, UiText.Format("MessageSaveFileFailed", ex.Message), "memoJANG", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }

        _currentFilePath = targetPath;
        _hasUnsavedChanges = false;
        _fileEncoding = saveEncoding;
        if (_hasUndecodedBytes)
        {
            _hasUndecodedBytes = false;
            HideNotice(UndecodedNoticeKey);
        }

        _fileStamp = FileStamp.Read(targetPath);
        _lineEndingName = LineEnding.Detect(EditorTextBox.Text);
        UpdateDocumentModeFromPath();
        PersistActiveDocumentState();
        AddRecentFile(targetPath);
        UpdateTitle();
        UpdateStatusFromEditor();
        return true;
    }

    // The unreadable bytes exist only in the original file, so it is never overwritten with this text.
    private void WarnAboutUndecodedBytes()
    {
        if (_hasUndecodedBytes)
        {
            ShowNotice(UndecodedNoticeKey, UiText.Format("NoticeUndecodedBytes", Path.GetFileName(_currentFilePath) ?? string.Empty));
        }
    }

    private static bool IsSamePath(string left, string? right) =>
        right is not null && Path.GetFullPath(left).Equals(Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

    internal static string CreateDefaultSaveFileName(string? targetPath, DocumentMode saveMode, bool asCopy = false)
    {
        if (!string.IsNullOrWhiteSpace(targetPath))
        {
            string fileName = Path.GetFileName(targetPath);
            if (asCopy)
            {
                fileName = $"{Path.GetFileNameWithoutExtension(fileName)}-copy{Path.GetExtension(fileName)}";
            }

            return saveMode == DocumentMode.Markdown
                ? Path.ChangeExtension(fileName, ".md")
                : fileName;
        }

        return saveMode == DocumentMode.Markdown
            ? Path.ChangeExtension(UiText.Get("UntitledFileName"), ".md")
            : UiText.Get("UntitledFileName");
    }
}
