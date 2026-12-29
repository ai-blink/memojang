namespace Memojang.Tests;

using System.Windows.Controls;
using Memojang.App;
using Memojang.App.Shell;
using static MainWindowDocumentTests;

public class MainWindowExternalChangeTests
{
    [Fact]
    public void SaveAll_LeavesUnchangedDocumentsAlone() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string clean = Path.Combine(directory, "clean.txt");
        string edited = Path.Combine(directory, "edited.txt");
        File.WriteAllText(clean, "old");
        File.WriteAllText(edited, "old");
        window.OpenDocument(clean);
        window.OpenDocument(edited);
        window.EditorTextBox.SelectedText = "new ";
        File.WriteAllText(clean, "written by another program");

        Click(window.SaveAllMenuItem);

        Assert.Equal("written by another program", File.ReadAllText(clean));
        Assert.Equal("new old", File.ReadAllText(edited));
        return Task.CompletedTask;
    });

    [Fact]
    public void Save_WhenAnotherProgramChangedTheFile_WritesOnlyAfterConfirmation() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "shared.txt");
        File.WriteAllText(path, "old");
        window.OpenDocument(path);
        window.EditorTextBox.SelectedText = "mine ";
        File.WriteAllText(path, "written by another program");
        int asked = 0;
        window.AskOverwriteChanged = _ => { asked++; return OverwriteChoice.Cancel; };

        Click(window.SaveMenuItem);
        Assert.Equal("written by another program", File.ReadAllText(path));

        window.AskOverwriteChanged = _ => { asked++; return OverwriteChoice.Overwrite; };
        Click(window.SaveMenuItem);
        Assert.Equal("mine old", File.ReadAllText(path));

        window.EditorTextBox.SelectedText = "again ";
        Click(window.SaveMenuItem);
        Assert.Equal(2, asked);
        return Task.CompletedTask;
    });

    [Fact]
    public void SwitchingToATab_ShowsTheNewerFileContent() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "shared.txt");
        File.WriteAllText(path, "old");
        window.OpenDocument(path);
        Click(window.NewTabMenuItem);
        File.WriteAllText(path, "written by another program");

        ClickTab(window, 0);

        Assert.Equal("written by another program", window.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public void FailedReload_IsReportedAndTriedAgain() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "shared.txt");
        File.WriteAllText(path, "old");
        window.OpenDocument(path);
        Click(window.NewTabMenuItem);
        File.WriteAllText(path, "written by another program");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            ClickTab(window, 0);
        }

        Assert.Equal("old", window.EditorTextBox.Text);
        Assert.Single(window.NoticePanel.Children);

        ClickTab(window, 1);
        ClickTab(window, 0);
        Assert.Equal("written by another program", window.EditorTextBox.Text);
        Assert.Empty(window.NoticePanel.Children);
        return Task.CompletedTask;
    });

    [Fact]
    public void RestoredDraft_StillKnowsTheFileChangedWhileClosed() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "shared.txt");
        File.WriteAllText(path, "old");
        window.OpenDocument(path);
        window.EditorTextBox.SelectedText = "draft ";
        window.SaveSessionBeforeWindowsEnds();
        File.WriteAllText(path, "written by another program");

        MainWindow restarted = WindowTestHost.CreateWindow(directory);
        bool asked = false;
        restarted.AskOverwriteChanged = _ => { asked = true; return OverwriteChoice.Cancel; };
        Click(restarted.SaveMenuItem);

        Assert.True(asked);
        Assert.Equal("written by another program", File.ReadAllText(path));
        return Task.CompletedTask;
    });
}
