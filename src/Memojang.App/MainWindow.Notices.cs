using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Memojang.App.Localization;

namespace Memojang.App;

public partial class MainWindow
{
    private const double MinTargetSize = 44;

    // Warnings that must be seen even when the status bar is hidden. One line per key; it stays until dismissed.
    internal void ShowNotice(string key, string text)
    {
        HideNotice(key);

        var message = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 6, 12, 6)
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, "AppTextBrush");
        AutomationProperties.SetLiveSetting(message, AutomationLiveSetting.Assertive);

        var closeButton = new Button
        {
            Content = UiText.Get("CloseButton"),
            MinWidth = 88,
            MinHeight = MinTargetSize,
            Margin = new Thickness(0, 2, 8, 2)
        };
        closeButton.Click += (_, _) => HideNotice(key);
        DockPanel.SetDock(closeButton, Dock.Right);

        var layout = new DockPanel();
        layout.Children.Add(closeButton);
        layout.Children.Add(message);

        var row = new Border { Tag = key, BorderThickness = new Thickness(4, 0, 0, 1), Child = layout };
        row.SetResourceReference(Border.BackgroundProperty, "AppMenuHoverBrush");
        row.SetResourceReference(Border.BorderBrushProperty, "AppAccentBrush");
        NoticePanel.Children.Add(row);
    }

    internal void HideNotice(string key)
    {
        foreach (FrameworkElement row in NoticePanel.Children.OfType<FrameworkElement>().Where(row => Equals(row.Tag, key)).ToArray())
        {
            NoticePanel.Children.Remove(row);
        }
    }
}
