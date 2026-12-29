using System.ComponentModel;
using System.Windows.Threading;
using Memojang.App.Localization;
using Memojang.App.Shell;

namespace Memojang.App;

// Keeps the session file at most a few seconds behind the editor, so a crash, a forced exit, or a power cut costs
// seconds of typing instead of everything since the last normal close.
public partial class MainWindow
{
    private static readonly TimeSpan BackupDelay = TimeSpan.FromSeconds(2);

    private DispatcherTimer? _backupTimer;
    private Task _backupTask = Task.CompletedTask;
    private bool _isBackupStopped;
    private bool _isSessionEnding;

    private void ScheduleSessionBackup()
    {
        if (_isBackupStopped)
        {
            return;
        }

        if (_backupTimer is null)
        {
            _backupTimer = new DispatcherTimer { Interval = BackupDelay };
            _backupTimer.Tick += (_, _) => BackUpSession();
        }

        // Not restarted on every change: continuous typing must not postpone the backup forever.
        if (!_backupTimer.IsEnabled)
        {
            _backupTimer.Start();
        }
    }

    private void BackUpSession()
    {
        if (!_backupTask.IsCompleted)
        {
            return;
        }

        _backupTimer?.Stop();
        SessionSnapshot snapshot = CreateSessionSnapshot();
        _backupTask = Task.Run(() => _sessionStore.Save(snapshot));
    }

    // Waits for a backup in progress so an older snapshot can never land on top of the final one.
    private void StopSessionBackup()
    {
        _isBackupStopped = true;
        _backupTimer?.Stop();
        _backupTask.Wait(TimeSpan.FromSeconds(5));
    }

    private void ResumeSessionBackup()
    {
        _isBackupStopped = false;
        ScheduleSessionBackup();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        // With session restore, unsaved work goes to the session file instead of save prompts; if that write
        // fails we fall back to prompting so nothing is lost silently.
        // A secondary window always prompts: nobody restores its session after a normal close.
        bool isHotExit = _sessionRestoreEnabled && _sessionStore.IsPrimary;
        StopSessionBackup();
        if ((isHotExit && TrySaveSession()) || _isSessionEnding)
        {
            SavePersistentSettings();
            return;
        }

        e.Cancel = !ConfirmCloseAllTabs();
        if (e.Cancel)
        {
            ResumeSessionBackup();
        }
        else
        {
            if (!isHotExit)
            {
                _sessionStore.Clear();
            }

            SavePersistentSettings();
        }
    }

    // Windows is signing out or shutting down: WPF does not promise a Closing event, and a prompt could be killed.
    internal void SaveSessionBeforeWindowsEnds()
    {
        _isSessionEnding = true;
        StopSessionBackup();
        AppDiagnostics.Log($"Session ending, saved={_sessionStore.Save(CreateSessionSnapshot())}");
    }

    // Uses only the per-tab state, which every edit updates; the shared editor fields may be half-switched in a crash.
    internal void SaveSessionAfterCrash()
    {
        StopSessionBackup();
        AppDiagnostics.Log($"Crash, session saved={_sessionStore.Save(CreateSessionSnapshot())}");
    }

    private void ReportUnreadableSession(SessionStore store)
    {
        if (store.KeptUnreadablePath is string path)
        {
            ShowNotice($"session:{path}", UiText.Format("NoticeSessionDamaged", path));
        }
    }
}
