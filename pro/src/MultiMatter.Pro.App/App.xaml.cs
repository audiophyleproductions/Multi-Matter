using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace MultiMatter.Pro.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += UnhandledUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            WriteFailure("Fatal background error", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            WriteFailure("Unobserved background error", args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
    }

    private void UnhandledUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var path = WriteFailure("Unexpected user-interface error", e.Exception);
        MessageBox.Show("Multi-Matter Pro encountered an error.\n\n" + e.Exception.Message
            + "\n\nLog: " + path, "Multi-Matter Pro", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static string WriteFailure(string title, Exception? ex)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Multi-Matter Pro");
        var path = Path.Combine(folder, "startup-errors.log");
        try
        {
            Directory.CreateDirectory(folder);
            File.AppendAllText(path, $"[{DateTimeOffset.Now:O}] {title}\n{ex}\n\n");
        }
        catch { }
        return path;
    }
}
