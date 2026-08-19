using System.Windows;

namespace CanAssistant;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (DeviceProbe.TryHandle(args))
            return Environment.ExitCode;

        var app = new App();
        app.InitializeComponent();
        app.Run();
        return 0;
    }
}
