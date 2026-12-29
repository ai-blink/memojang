namespace Memojang.Tests;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Memojang.App;

public class MainWindowDocumentTests
{
    [Fact]
    public void Undo_AfterSwitchingTabs_NeverBringsInAnotherTabsText() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        window.EditorTextBox.SelectedText = "tab A secret";
        Click(window.NewTabMenuItem);
        window.EditorTextBox.SelectedText = "tab B text";
        ClickTab(window, 0);
        ClickTab(window, 1);

        UndoEverything(window.EditorTextBox);

        Assert.Equal("tab B text", window.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public void Undo_AfterOpeningFile_DoesNotEmptyOrReplaceIt() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "a.txt");
        File.WriteAllText(path, "file text");
        Assert.True(window.OpenDocument(path));

        UndoEverything(window.EditorTextBox);

        Assert.Equal("file text", window.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public void Undo_StillRevertsEditsMadeInTheCurrentTab() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        string path = Path.Combine(directory, "a.txt");
        File.WriteAllText(path, "file text");
        window.OpenDocument(path);
        window.EditorTextBox.Select(0, 0);
        window.EditorTextBox.SelectedText = "typed ";

        UndoEverything(window.EditorTextBox);

        Assert.Equal("file text", window.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    internal static void Click(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    internal static void ClickTab(MainWindow window, int index)
    {
        var layout = (Grid)((Border)window.TabStripPanel.Children[index]).Child;
        layout.Children[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static void UndoEverything(TextBox editor)
    {
        while (editor.CanUndo && editor.Undo())
        {
        }
    }
}
