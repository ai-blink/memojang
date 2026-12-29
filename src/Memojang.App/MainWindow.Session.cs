using System.IO;
using System.Windows;
using Memojang.App.Shell;

namespace Memojang.App;

public partial class MainWindow
{
    private readonly SessionStore _sessionStore;
    private bool _sessionRestoreEnabled = true;

    private bool TryRestoreSession()
    {
        if (!_sessionStore.IsPrimary)
        {
            return false;
        }

        // With restore turned off a normal close clears the file, so finding one means the last run ended abnormally:
        // bring back only the text that was never saved.
        SessionSnapshot? snapshot = _sessionStore.Load();
        ReportUnreadableSession(_sessionStore);
        AddRestoredTabs(snapshot, unsavedOnly: !_sessionRestoreEnabled);

        IReadOnlyList<SessionStore> abandoned = _sessionStore.FindAbandonedSecondaries();
        foreach (SessionStore store in abandoned)
        {
            AddRestoredTabs(store.Load(), unsavedOnly: true);
            ReportUnreadableSession(store);
        }

        if (_documentTabs.Count > 0)
        {
            _untitledDocumentCount = _documentTabs.Count + 1;
            ActivateDocumentTab(_documentTabs[Math.Clamp(snapshot?.ActiveIndex ?? 0, 0, _documentTabs.Count - 1)]);
            AppDiagnostics.Log($"Session restored tabs={_documentTabs.Count}");
        }

        // Their text must be in our own file before the originals go away.
        if (abandoned.Count > 0 && TrySaveSession())
        {
            foreach (SessionStore store in abandoned)
            {
                store.Clear();
            }
        }

        return _documentTabs.Count > 0;
    }

    private void AddRestoredTabs(SessionSnapshot? snapshot, bool unsavedOnly)
    {
        foreach (SessionTab saved in snapshot?.Tabs ?? [])
        {
            if ((!unsavedOnly || saved.UnsavedText is not null) && CreateRestoredTab(saved) is DocumentTabState tab)
            {
                _documentTabs.Add(tab);
            }
        }
    }

    private static DocumentTabState? CreateRestoredTab(SessionTab saved)
    {
        string text;
        TextFileEncoding encoding = TextFileEncoding.FromKey(saved.EncodingKey);
        bool isDirty = saved.UnsavedText is not null;
        bool hasUndecodedBytes = saved.HasUndecodedBytes;

        // Unsaved text was based on the file as it was then, so keep that stamp: a file changed since must be noticed.
        FileStamp? fileStamp = isDirty ? saved.FileStamp : FileStamp.Read(saved.FilePath);

        if (saved.UnsavedText is not null)
        {
            text = saved.UnsavedText;
        }
        else if (saved.FilePath is not null && File.Exists(saved.FilePath))
        {
            try
            {
                DecodedText decoded = TextFileCodec.Read(saved.FilePath);
                (text, encoding, hasUndecodedBytes) = (decoded.Text, decoded.Encoding, decoded.HasUndecodedBytes);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppDiagnostics.Log($"Session tab skipped path={saved.FilePath} {ex}");
                return null;
            }
        }
        else
        {
            return null;
        }

        return new DocumentTabState
        {
            UntitledName = saved.UntitledName,
            FilePath = saved.FilePath,
            Text = text,
            HasUnsavedChanges = isDirty,
            FileEncoding = encoding,
            LineEndingName = isDirty ? saved.LineEnding : LineEnding.Detect(text),
            Mode = Enum.TryParse(saved.Mode, out DocumentMode mode) ? mode : DocumentMode.PlainText,
            CaretIndex = Math.Clamp(saved.CaretIndex, 0, text.Length),
            HasUndecodedBytes = hasUndecodedBytes,
            FileStamp = fileStamp
        };
    }

    private bool TrySaveSession()
    {
        PersistActiveDocumentState();
        return _sessionStore.Save(CreateSessionSnapshot());
    }

    private SessionSnapshot CreateSessionSnapshot()
    {
        List<SessionTab> tabs = _documentTabs
            .Where(tab => tab.FilePath is not null || tab.Text.Length > 0)
            .Select(tab => new SessionTab(
                tab.FilePath,
                tab.UntitledName,
                tab.Mode.ToString(),
                tab.HasUnsavedChanges ? tab.Text : null,
                tab.FileEncoding.Key,
                tab.LineEndingName,
                tab.CaretIndex,
                tab.FileStamp,
                tab.HasUndecodedBytes))
            .ToList();

        int activeIndex = _activeDocumentTab is null ? 0 : Math.Max(0, tabs.FindIndex(tab =>
            tab.UntitledName == _activeDocumentTab.UntitledName && tab.FilePath == _activeDocumentTab.FilePath));

        return new SessionSnapshot { Tabs = tabs, ActiveIndex = activeIndex };
    }

    // Opening never overwrites another document: switch to the file's tab if it is already open, reuse a blank
    // untitled tab, otherwise open a new tab. Returns false when the existing tab was activated instead.
    private bool PrepareTabForOpen(string filePath)
    {
        DocumentTabState? existing = _documentTabs.FirstOrDefault(tab =>
            tab.FilePath is not null && Path.GetFullPath(tab.FilePath).Equals(Path.GetFullPath(filePath), StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            ActivateDocumentTab(existing);
            return false;
        }

        if (_activeDocumentTab is { FilePath: not null } || EditorTextBox.Text.Length > 0)
        {
            CreateNewDocumentTab(DocumentMode.PlainText);
        }

        return true;
    }
}
