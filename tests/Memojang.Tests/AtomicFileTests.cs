namespace Memojang.Tests;

using Memojang.App.Shell;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("memojang-atomic-").FullName;

    private string FilePath => Path.Combine(_directory, "note.txt");

    [Fact]
    public void Save_NeverTouchesTheOldFileContent()
    {
        File.WriteAllText(FilePath, "original text");

        // A handle opened before the save sees the old file. Truncate-and-rewrite would empty it under the reader.
        using FileStream before = new(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        TextFileCodec.Write(FilePath, "new", TextFileEncoding.Utf8);

        Assert.Equal("original text", new StreamReader(before).ReadToEnd());
        Assert.Equal("new", File.ReadAllText(FilePath));
        Assert.Equal([FilePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public void Save_NewFile_LeavesNoTemporaryFile()
    {
        TextFileCodec.Write(FilePath, "new", TextFileEncoding.Utf8);

        Assert.Equal("new", File.ReadAllText(FilePath));
        Assert.Equal([FilePath], Directory.GetFiles(_directory));
    }

    [Theory]
    [InlineData("a much longer text than before")]
    [InlineData("s")]
    public void Save_WhenAnotherProgramBlocksTheSwap_StillWritesEverything(string text)
    {
        File.WriteAllText(FilePath, "original");
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            TextFileCodec.Write(FilePath, text, TextFileEncoding.Utf8);
        }

        Assert.Equal(text, File.ReadAllText(FilePath));
        Assert.Equal([FilePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public void Save_LockedFile_FailsAndKeepsOriginal()
    {
        File.WriteAllText(FilePath, "original");
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<IOException>(() => TextFileCodec.Write(FilePath, "new", TextFileEncoding.Utf8));
        }

        Assert.Equal("original", File.ReadAllText(FilePath));
        Assert.Equal([FilePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public void Save_ReadOnlyFile_FailsAndKeepsOriginal()
    {
        File.WriteAllText(FilePath, "original");
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => TextFileCodec.Write(FilePath, "new", TextFileEncoding.Utf8));
            Assert.Equal("original", File.ReadAllText(FilePath));
        }
        finally
        {
            File.SetAttributes(FilePath, FileAttributes.Normal);
        }
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
