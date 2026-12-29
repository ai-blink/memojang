namespace Memojang.Tests;

using Memojang.App.Shell;

public sealed class SessionStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "Memojang.Tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndLoad_RoundTripsTabsAndUnsavedText()
    {
        var store = new SessionStore(Path.Combine(_directory, "session.json"));
        var snapshot = new SessionSnapshot
        {
            Tabs =
            [
                new SessionTab(@"C:\notes\a.md", "Untitled.md", "Markdown", null, "utf-8-bom", "LF", 3),
                new SessionTab(null, "Untitled 2.txt", "PlainText", "초안\r\n내용", "utf-8", "CRLF", 2, new FileStamp(new DateTime(2026, 12, 29, 1, 2, 3, 456, DateTimeKind.Utc), 7), true)
            ],
            ActiveIndex = 1
        };

        Assert.True(store.Save(snapshot));
        SessionSnapshot? loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(snapshot.Tabs, loaded!.Tabs);
        Assert.Equal(1, loaded.ActiveIndex);
        Assert.False(File.Exists(Path.Combine(_directory, "session.json.tmp")));
    }

    [Fact]
    public void Load_MissingOrCorruptSession_ReturnsNull()
    {
        string path = Path.Combine(_directory, "session.json");
        var store = new SessionStore(path);
        Assert.Null(store.Load());

        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "{ not json");
        Assert.Null(store.Load());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{\"Tabs\":null}")]
    [InlineData("")]
    public void Save_AfterUnreadableSession_KeepsTheOldFile(string content)
    {
        string path = Path.Combine(_directory, "session.json");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, content);
        var store = new SessionStore(path);

        Assert.Null(store.Load());
        Assert.True(store.Save(new SessionSnapshot()));

        Assert.Equal(content, File.ReadAllText(store.KeptUnreadablePath!));
        Assert.NotEqual(path, store.KeptUnreadablePath);
        Assert.NotNull(store.Load());
    }

    [Fact]
    public void Save_WhileUnreadableSessionIsLocked_RefusesInsteadOfOverwriting()
    {
        string path = Path.Combine(_directory, "session.json");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, "precious");
        var store = new SessionStore(path);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Null(store.Load());
            Assert.False(store.Save(new SessionSnapshot()));
        }

        store.Clear();
        Assert.Equal("precious", File.ReadAllText(path));
    }

    [Fact]
    public void Load_ReadsSessionsFromOlderVersions()
    {
        string path = Path.Combine(_directory, "session.json");
        Directory.CreateDirectory(_directory);
        File.WriteAllText(path, """
            {"Tabs":[{"FilePath":"C:\\a.txt","UntitledName":"Untitled.txt","Mode":"PlainText","UnsavedText":"x","EncodingKey":"utf-8","LineEnding":"LF","CaretIndex":1}],"ActiveIndex":0}
            """);

        SessionTab tab = Assert.Single(new SessionStore(path).Load()!.Tabs);

        Assert.Equal("x", tab.UnsavedText);
        Assert.Null(tab.FileStamp);
    }

    [Fact]
    public void SecondarySession_UsesItsOwnFileAndIsLeftAloneWhileRunning()
    {
        SessionStore secondary = SessionStore.CreateSecondary(_directory);
        Assert.False(secondary.IsPrimary);
        Assert.True(secondary.Save(new SessionSnapshot()));
        var primary = new SessionStore(Path.Combine(_directory, "session.json"));

        Assert.False(File.Exists(Path.Combine(_directory, "session.json")));
        Assert.Empty(primary.FindAbandonedSecondaries());
        Assert.Single(primary.FindAbandonedSecondaries(isRunning: _ => false));
    }

    [Fact]
    public void Clear_RemovesSession()
    {
        var store = new SessionStore(Path.Combine(_directory, "session.json"));
        store.Save(new SessionSnapshot());

        store.Clear();

        Assert.Null(store.Load());
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-8-bom")]
    [InlineData("utf-16le")]
    [InlineData("utf-16be")]
    [InlineData("ansi-949")]
    public void EncodingKey_RoundTrips(string key)
    {
        Assert.Equal(key, TextFileEncoding.FromKey(key).Key);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
