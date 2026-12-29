using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Memojang.App.Shell;

// The last two values are missing in files from older versions and then read as "unknown stamp" and "false".
public sealed record SessionTab(
    string? FilePath,
    string UntitledName,
    string Mode,
    string? UnsavedText,
    string EncodingKey,
    string LineEnding,
    int CaretIndex,
    FileStamp? FileStamp = null,
    bool HasUndecodedBytes = false);

public sealed class SessionSnapshot
{
    public List<SessionTab> Tabs { get; init; } = [];

    public int ActiveIndex { get; init; }
}

// Hot exit and crash recovery: open tabs and unsaved text live here, never in the user's files. Clean file-backed
// tabs store only the path and are re-read from disk on restore.
public sealed class SessionStore
{
    private const string SecondaryPrefix = "session-extra-";

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string _sessionPath;
    private bool _existingFileMustBeKept;

    public SessionStore(string? sessionPath = null, bool isPrimary = true)
    {
        _sessionPath = sessionPath ?? Path.Combine(DefaultDirectory, "session.json");
        IsPrimary = isPrimary;
    }

    private static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Memojang");

    // False for a window that could not hand its files to the running one, for example administrator next to normal.
    public bool IsPrimary { get; }

    // Where an unreadable session was put aside, or the session path itself when it could not even be moved.
    public string? KeptUnreadablePath { get; private set; }

    // Two windows must not write one file: the later save would drop the other window's unsaved text.
    public static SessionStore CreateSecondary(string? directory = null) => new(
        Path.Combine(directory ?? DefaultDirectory, $"{SecondaryPrefix}{Environment.ProcessId}.json"),
        isPrimary: false);

    // Sessions left behind by secondary windows that did not close normally.
    public IReadOnlyList<SessionStore> FindAbandonedSecondaries(Func<int, bool>? isRunning = null)
    {
        isRunning ??= IsProcessRunning;
        try
        {
            return Directory.EnumerateFiles(Path.GetDirectoryName(_sessionPath)!, $"{SecondaryPrefix}*.json")
                .Where(path => int.TryParse(Path.GetFileNameWithoutExtension(path)[SecondaryPrefix.Length..], out int id) && !isRunning(id))
                .Select(path => new SessionStore(path, isPrimary: false))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log($"Session scan failure path={_sessionPath} {ex.Message}");
            return [];
        }
    }

    public SessionSnapshot? Load()
    {
        if (!File.Exists(_sessionPath))
        {
            return null;
        }

        try
        {
            SessionSnapshot? snapshot = JsonSerializer.Deserialize<SessionSnapshot>(File.ReadAllText(_sessionPath, Encoding.UTF8), SerializerOptions);
            if (snapshot?.Tabs is not null && snapshot.Tabs.All(tab => tab is { UntitledName: not null }))
            {
                return snapshot;
            }

            AppDiagnostics.Log($"Session load failure path={_sessionPath} incomplete content");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppDiagnostics.Log($"Session load failure path={_sessionPath} {ex}");
        }

        // It may hold the only copy of unsaved text, so later saves must not write over it.
        _existingFileMustBeKept = true;
        KeptUnreadablePath = _sessionPath;
        TryPutAside();
        return null;
    }

    public bool Save(SessionSnapshot snapshot)
    {
        if (_existingFileMustBeKept && !TryPutAside())
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_sessionPath)!);
            AtomicFile.Write(_sessionPath, new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(snapshot, SerializerOptions)));
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppDiagnostics.Log($"Session save failure path={_sessionPath} {ex}");
            return false;
        }
    }

    public void Clear()
    {
        if (_existingFileMustBeKept)
        {
            return;
        }

        try
        {
            File.Delete(_sessionPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log($"Session clear failure path={_sessionPath} {ex}");
        }
    }

    private bool TryPutAside()
    {
        if (!File.Exists(_sessionPath))
        {
            _existingFileMustBeKept = false;
            return true;
        }

        string keptPath = Path.Combine(
            Path.GetDirectoryName(_sessionPath)!,
            $"{Path.GetFileNameWithoutExtension(_sessionPath)}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json");
        try
        {
            File.Move(_sessionPath, keptPath);
            _existingFileMustBeKept = false;
            KeptUnreadablePath = keptPath;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log($"Session could not be put aside path={_sessionPath} {ex.Message}");
            return false;
        }
    }

    private static bool IsProcessRunning(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            using Process current = Process.GetCurrentProcess();
            return process.ProcessName == current.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }
}
