using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using CanAssistant.ViewModels;

namespace CanAssistant;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }

    private void App_OnStartup(object sender, StartupEventArgs e)
    {
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleException("Dispatcher", e.Exception);
        e.Handled = true;
    }

    private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        HandleException("AppDomain", e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString()));
    }

    private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        HandleException("Task", e.Exception);
        e.SetObserved();
    }

    private static void HandleException(string source, Exception ex)
    {
        try
        {
            Log(source, ex);
            MessageBox.Show(
                $"{source} 异常：\n{ex.Message}\n\n详情已写入:\n{LogPath}",
                "CAN 调试助手",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
            /* ignore */
        }
    }

    public static string LogPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CanAssistant",
        "crash.log");

    public static void Log(string source, Exception ex)
    {
        var dir = Path.GetDirectoryName(LogPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var sb = new StringBuilder();
        sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}");
        sb.AppendLine(ex.ToString());
        sb.AppendLine();
        File.AppendAllText(LogPath, sb.ToString());
    }

    private void App_OnExit(object sender, ExitEventArgs e)
    {
        if (Current.MainWindow?.DataContext is MainViewModel vm)
        {
            vm.SaveConfig();
            vm.Dispose();
        }
    }
}
