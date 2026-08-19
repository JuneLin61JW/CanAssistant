using System.Diagnostics;
using System.IO;
using System.Text.Json;
using CanAssistant.Models;
using CanAssistant.Services;

namespace CanAssistant;

internal static class DeviceProbe
{
    public const string Argument = "--find-devices";

    public static bool TryHandle(string[] args)
    {
        if (args.Length < 1 || !string.Equals(args[0], Argument, StringComparison.OrdinalIgnoreCase))
            return false;

        var outputPath = args.Length >= 2 ? args[1] : Path.Combine(Path.GetTempPath(), "can-devices.json");
        try
        {
            var devices = CanBusService.FindDevicesNative();
            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(outputPath, JsonSerializer.Serialize(devices));
            Environment.ExitCode = 0;
        }
        catch
        {
            Environment.ExitCode = 2;
        }

        return true;
    }

    public static IReadOnlyList<UsbCanDeviceInfo> QueryIsolated()
    {
        var outputPath = Path.Combine(Path.GetTempPath(), $"can-devices-{Guid.NewGuid():N}.json");
        try
        {
            using var process = Process.Start(CreateStartInfo(outputPath));
            if (process is null)
                return [];

            if (!process.WaitForExit(4000))
            {
                try { process.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return [];
            }

            if (process.ExitCode != 0 || !File.Exists(outputPath))
                return [];

            var json = File.ReadAllText(outputPath);
            return JsonSerializer.Deserialize<List<UsbCanDeviceInfo>>(json) ?? [];
        }
        catch
        {
            return [];
        }
        finally
        {
            try { File.Delete(outputPath); } catch { /* ignore */ }
        }
    }

    private static ProcessStartInfo CreateStartInfo(string outputPath)
    {
        var assembly = typeof(Program).Assembly.Location;
        var dir = Path.GetDirectoryName(assembly) ?? AppContext.BaseDirectory;
        var quotedOut = $"\"{outputPath}\"";
        var host = Environment.ProcessPath ?? "dotnet";

        ProcessStartInfo info;
        if (string.Equals(Path.GetFileNameWithoutExtension(host), "dotnet", StringComparison.OrdinalIgnoreCase))
        {
            info = new ProcessStartInfo
            {
                FileName = host,
                Arguments = $"exec \"{assembly}\" {Argument} {quotedOut}"
            };
        }
        else
        {
            info = new ProcessStartInfo
            {
                FileName = host,
                Arguments = $"{Argument} {quotedOut}"
            };
        }

        info.WorkingDirectory = dir;
        info.CreateNoWindow = true;
        info.UseShellExecute = false;
        info.Environment["_NO_DEBUG_HEAP"] = "1";
        return info;
    }
}
