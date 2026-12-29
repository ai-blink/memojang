namespace Memojang.Tests;

using Memojang.App;
using Memojang.App.Shell;
using static MainWindowDocumentTests;

public class MainWindowSessionTests
{
    [Fact]
    public void Typing_IsBackedUpWithinSecondsWithoutClosing() => WindowTestHost.Run(async directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.EditorTextBox.SelectedText = "never saved";

        await WaitUntilAsync(() => LoadUnsaved(directory).Contains("never saved"));
    });

    [Fact]
    public void WindowsShutdown_SavesUnsavedTextEvenWithRestoreOff() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.ChangeSessionRestore(false);
        window.EditorTextBox.SelectedText = "typed just before shutdown";

        window.SaveSessionBeforeWindowsEnds();

        Assert.Contains("typed just before shutdown", LoadUnsaved(directory));
        return Task.CompletedTask;
    });

    [Fact]
    public void AfterCrash_WithRestoreOff_OnlyUnsavedTextComesBack() => WindowTestHost.Run(directory =>
    {
        string clean = Path.Combine(directory, "clean.txt");
        File.WriteAllText(clean, "clean");
        new AppSettingsStore(Path.Combine(directory, "settings.json")).Save(new AppSettings { SessionRestore = false });
        MainWindow crashed = WindowTestHost.CreateWindow(directory);
        crashed.OpenDocument(clean);
        Click(crashed.NewTabMenuItem);
        crashed.EditorTextBox.SelectedText = "unsaved";
        crashed.SaveSessionAfterCrash();

        MainWindow restarted = WindowTestHost.CreateWindow(directory);

        Assert.Single(restarted.TabStripPanel.Children);
        Assert.Equal("unsaved", restarted.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public void DamagedSession_IsKeptAndReported() => WindowTestHost.Run(directory =>
    {
        File.WriteAllText(Path.Combine(directory, "session.json"), "{ \"Tabs\": [ damaged but precious");

        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.SaveSessionBeforeWindowsEnds();

        string kept = Assert.Single(Directory.GetFiles(directory, "session.unreadable-*.json"));
        Assert.Contains("damaged but precious", File.ReadAllText(kept));
        Assert.Single(window.NoticePanel.Children);
        return Task.CompletedTask;
    });

    [Fact]
    public void AbandonedSecondarySession_IsAdoptedByNextPrimary() => WindowTestHost.Run(directory =>
    {
        string extra = Path.Combine(directory, $"session-extra-{int.MaxValue}.json");
        new SessionStore(extra, isPrimary: false).Save(new SessionSnapshot
        {
            Tabs = [new SessionTab(null, "Untitled.txt", "PlainText", "from the admin window", "utf-8", "CRLF", 0)]
        });

        MainWindow window = WindowTestHost.CreateWindow(directory);

        Assert.Equal("from the admin window", window.EditorTextBox.Text);
        Assert.False(File.Exists(extra));
        Assert.Contains("from the admin window", LoadUnsaved(directory));
        return Task.CompletedTask;
    });

    internal static List<string?> LoadUnsaved(string directory) =>
        new SessionStore(Path.Combine(directory, "session.json")).Load()?.Tabs.Select(tab => tab.UnsavedText).ToList() ?? [];

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(100);
        }

        Assert.True(condition());
    }
}
