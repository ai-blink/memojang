namespace Memojang.Tests;

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Memojang.App;

public class MainWindowFindBarTests
{
    [Theory]
    [InlineData(1024)]
    [InlineData(640)] // the smallest width the window allows
    public void FindBar_ShowsEveryControlCompletely(int width) => WindowTestHost.Run(directory =>
    {
        CultureInfo original = CultureInfo.CurrentUICulture;
        var cut = new List<string>();
        try
        {
            foreach (string culture in "en ko ja zh es fr pt ru id hi bn ar".Split())
            {
                CultureInfo.CurrentUICulture = new CultureInfo(culture);
                MainWindow window = WindowTestHost.CreateWindow(directory);
                window.FindPanel.Visibility = Visibility.Visible;
                window.FindStatusText.Text = Memojang.App.Localization.UiText.Get("FindNoMatches");
                var content = (FrameworkElement)window.Content;
                content.Measure(new Size(width, 720));
                content.Arrange(new Rect(0, 0, width, 720));
                content.UpdateLayout();

                foreach (FrameworkElement element in Descendants(window.FindPanel).Where(item => item is Button or TextBox || item == window.FindStatusText))
                {
                    Rect bounds = element.TransformToAncestor(window.FindPanel).TransformBounds(new Rect(element.RenderSize));
                    if (LayoutInformation.GetLayoutClip(element) is not null || bounds.Width < 1 || bounds.Left < -0.5 || bounds.Right > window.FindPanel.ActualWidth + 0.5 || bounds.Bottom > window.FindPanel.ActualHeight + 0.5)
                    {
                        cut.Add($"{culture} {element.Name}");
                    }
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }

        Assert.True(cut.Count == 0, string.Join(", ", cut));
        return Task.CompletedTask;
    });

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (DependencyObject inner in child is Button or TextBox ? [] : Descendants(child))
            {
                yield return inner;
            }
        }
    }
}
