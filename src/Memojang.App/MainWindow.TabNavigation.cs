using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Memojang.App;

// The tab strip has no visible scroll bar, so tabs past its edge need a way in that a single click can reach.
public partial class MainWindow
{
    private void PreviousTabButton_Click(object sender, RoutedEventArgs e) => SwitchDocumentTab(-1);

    private void NextTabButton_Click(object sender, RoutedEventArgs e) => SwitchDocumentTab(1);

    private void TabListButton_Click(object sender, RoutedEventArgs e)
    {
        ContextMenu menu = CreateTabListMenu();
        menu.PlacementTarget = TabListButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    internal ContextMenu CreateTabListMenu()
    {
        var menu = new ContextMenu();
        foreach (DocumentTabState tab in _documentTabs)
        {
            string title = GetDocumentTabTitle(tab);

            // The folder tells apart files with the same name. A TextBlock keeps "_" in names from becoming an access key.
            string label = Path.GetDirectoryName(tab.FilePath) is { Length: > 0 } folder ? $"{title}  ({folder})" : title;
            var item = new MenuItem
            {
                Header = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 560 },
                MinHeight = MinTargetSize,
                IsCheckable = true,
                IsChecked = ReferenceEquals(tab, _activeDocumentTab)
            };
            AutomationProperties.SetName(item, label);
            item.Click += (_, _) => SelectDocumentTab(tab);
            menu.Items.Add(item);
        }

        return menu;
    }

    private void UpdateTabNavigation()
    {
        TabNavigationPanel.Visibility = _documentTabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        // After layout, because the tab elements were just rebuilt and have no position yet.
        Dispatcher.BeginInvoke(ScrollActiveTabIntoView, DispatcherPriority.Loaded);
    }

    private void TabStripScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e) => ScrollActiveTabIntoView();

    private void ScrollActiveTabIntoView()
    {
        int index = _activeDocumentTab is null ? -1 : _documentTabs.IndexOf(_activeDocumentTab);
        if (index >= 0 && index < TabStripPanel.Children.Count)
        {
            ((FrameworkElement)TabStripPanel.Children[index]).BringIntoView();
        }
    }
}
