namespace Memojang.Tests;

using System.Windows;
using System.Windows.Threading;
using Memojang.App;
using Memojang.App.Shell;

// Runs MainWindow logic on one STA thread without ever showing a window: no Show, no dialogs, no input, no clipboard.
// Settings and session files live in a temp folder so the developer's own Memojang data is never touched.
internal static class WindowTestHost
{
    private static readonly Lazy<Dispatcher> UiDispatcher = new(StartUiThread);

    public static void Run(Func<string, Task> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "Memojang.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Task task = UiDispatcher.Value.InvokeAsync(() => test(directory)).Task.Unwrap();
            task.WaitAsync(TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    public static MainWindow CreateWindow(string directory)
    {
        var window = new MainWindow(
            new AppSettingsStore(Path.Combine(directory, "settings.json")),
            new SessionStore(Path.Combine(directory, "session.json")));

        // Lay the content out off-screen: the text box only records undo once its template is applied.
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(1080, 720));
        content.Arrange(new Rect(0, 0, 1080, 720));
        content.UpdateLayout();
        return window;
    }

    private static Dispatcher StartUiThread()
    {
        var ready = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));

            // A plain Application, not Memojang's App: its startup would open the real window.
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (string source in new[] { "Themes/Light.xaml", "Styles/Controls.xaml" })
            {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"/Memojang.App;component/{source}", UriKind.Relative)
                });
            }

            ready.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    }
}
