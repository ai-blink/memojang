using System.IO;
using System.Windows;
using System.Windows.Controls;
using Memojang.App.Localization;
using Memojang.App.Shell;

namespace Memojang.App;

internal enum OverwriteChoice
{
    Cancel,
    Overwrite,
    SaveAs
}

public partial class MainWindow
{
    // Replaceable so tests can answer without a window.
    internal Func<string, OverwriteChoice> AskOverwriteChanged { get; set; }

    private OverwriteChoice ShowOverwriteChangedDialog(string filePath)
    {
        var choice = OverwriteChoice.Cancel;
        var dialog = new Window
        {
            Title = Path.GetFileName(filePath),
            Owner = this,
            FlowDirection = FlowDirection,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        dialog.SetResourceReference(BackgroundProperty, "AppWindowBrush");

        var message = new TextBlock
        {
            Text = UiText.Format("PromptOverwriteChanged", Path.GetFileName(filePath)),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 460,
            Margin = new Thickness(0, 0, 0, 16)
        };
        message.SetResourceReference(TextBlock.ForegroundProperty, "AppTextBrush");

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button saveAsButton = AddButton("ButtonSaveAs", OverwriteChoice.SaveAs);
        AddButton("ButtonOverwrite", OverwriteChoice.Overwrite);
        AddButton("ButtonCancel", OverwriteChoice.Cancel).IsCancel = true;

        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(message);
        panel.Children.Add(buttons);
        dialog.Content = panel;

        // Enter lands on the choice that loses nothing.
        dialog.Loaded += (_, _) => saveAsButton.Focus();
        dialog.ShowDialog();
        return choice;

        Button AddButton(string resourceKey, OverwriteChoice value)
        {
            var button = new Button
            {
                Content = UiText.Get(resourceKey),
                MinWidth = 100,
                MinHeight = MinTargetSize,
                Margin = new Thickness(8, 0, 0, 0)
            };
            button.Click += (_, _) =>
            {
                choice = value;
                dialog.DialogResult = true;
            };
            buttons.Children.Add(button);
            return button;
        }
    }
}
