using System.IO;

namespace Memojang.App.Shell;

// Writes the whole new content next to the target first and swaps it in, so a full disk or a crash mid-save
// leaves the user's original file complete.
public static class AtomicFile
{
    public static void Write(string path, byte[] bytes)
    {
        string target = Path.GetFullPath(path);
        bool exists = File.Exists(target);
        if (exists)
        {
            // Swap the real file, not a symbolic link pointing at it.
            target = File.ResolveLinkTarget(target, returnFinalTarget: true)?.FullName ?? target;

            // Read-only, locked, and access-denied files must fail here, before anything is written.
            using FileStream probe = new(target, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        }

        string tempPath = Path.Combine(Path.GetDirectoryName(target)!, $"~memojang-{Guid.NewGuid():N}.tmp");
        try
        {
            WriteThrough(tempPath, FileMode.CreateNew, bytes);
        }
        catch (UnauthorizedAccessException) when (exists)
        {
            // The folder does not allow new files although the document itself is writable.
            WriteThrough(target, FileMode.Open, bytes);
            return;
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }

        try
        {
            if (exists)
            {
                File.Replace(tempPath, target, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, target);
            }
        }
        catch (Exception ex) when (exists && ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // Some network drives and programs holding the file open refuse the swap. Overwrite in place and delete the
            // complete copy only after that worked, so one whole version always survives.
            AppDiagnostics.Log($"AtomicFile swap refused, writing in place path={target} {ex.Message}");
            WriteThrough(target, FileMode.OpenOrCreate, bytes);
            TryDelete(tempPath);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    private static void WriteThrough(string path, FileMode mode, byte[] bytes)
    {
        using var stream = new FileStream(path, mode, FileAccess.Write, FileShare.Read);
        if (stream.Length < bytes.Length)
        {
            // Claim the space first: a full disk then fails before existing content is touched.
            long originalLength = stream.Length;
            try
            {
                stream.SetLength(bytes.Length);
            }
            catch (IOException)
            {
                stream.SetLength(originalLength);
                throw;
            }
        }

        stream.Write(bytes);
        stream.SetLength(bytes.Length);
        stream.Flush(flushToDisk: true);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppDiagnostics.Log($"AtomicFile temp cleanup failure path={path} {ex.Message}");
        }
    }
}
