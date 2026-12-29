namespace Memojang.Tests;

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Memojang.App;
using static MainWindowDocumentTests;

public class MainWindowTabNavigationTests
{
    [Fact]
    public void EveryTab_IsReachableWithOneClickFromTheList() => WindowTestHost.Run(directory =>
    {
        MainWindow window = CreateWindowWithTabs(directory, 8);

        List<MenuItem> items = window.CreateTabListMenu().Items.Cast<MenuItem>().ToList();
        Assert.Equal(8, items.Count);
        Assert.All(items, item => Assert.True(item.MinHeight >= 44));
        Assert.EndsWith("8.txt", ((TextBlock)items[7].Header).Text);

        Click(items[2]);
        Assert.Equal("tab 2", window.EditorTextBox.Text);
        Assert.True(window.CreateTabListMenu().Items.Cast<MenuItem>().ElementAt(2).IsChecked);
        return Task.CompletedTask;
    });

    [Fact]
    public void Buttons_MoveBetweenTabsAndAreLargeAndNamed() => WindowTestHost.Run(directory =>
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        Assert.Equal(Visibility.Collapsed, window.TabNavigationPanel.Visibility);

        window = CreateWindowWithTabs(directory, 3);
        Relayout(window);
        Assert.Equal(Visibility.Visible, window.TabNavigationPanel.Visibility);
        foreach (Button button in window.TabNavigationPanel.Children)
        {
            Assert.True(button.ActualWidth >= 44 && button.ActualHeight >= 44, $"{button.Name} {button.ActualWidth}x{button.ActualHeight}");
            Assert.NotEmpty(AutomationProperties.GetName(button));
        }

        window.PreviousTabButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal("tab 1", window.EditorTextBox.Text);
        window.NextTabButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal("tab 2", window.EditorTextBox.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public void ActiveTab_IsScrolledIntoView() => WindowTestHost.Run(async directory =>
    {
        MainWindow window = CreateWindowWithTabs(directory, 8);
        await SettleAsync(window);
        Assert.True(IsInView(window, 7));

        ClickTab(window, 0);
        await SettleAsync(window);
        Assert.True(IsInView(window, 0));
        Assert.False(IsInView(window, 7));
    });

    private static MainWindow CreateWindowWithTabs(string directory, int count)
    {
        MainWindow window = WindowTestHost.CreateWindow(directory);
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                Click(window.NewTabMenuItem);
            }

            window.EditorTextBox.SelectedText = $"tab {i}";
        }

        return window;
    }

    private static async Task SettleAsync(MainWindow window)
    {
        Relayout(window);
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        Relayout(window);
    }

    private static void Relayout(MainWindow window) => ((UIElement)window.Content).UpdateLayout();

    private static bool IsInView(MainWindow window, int index)
    {
        var tab = (FrameworkElement)window.TabStripPanel.Children[index];
        double left = tab.TranslatePoint(new Point(0, 0), window.TabStripScrollViewer).X;
        return left >= -1 && left + tab.ActualWidth <= window.TabStripScrollViewer.ViewportWidth + 1;
    }
}
