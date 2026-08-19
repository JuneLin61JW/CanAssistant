using System.IO;
using System.Text.Json;
using CanAssistant.Models;

namespace CanAssistant.Services;

public static class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string ConfigPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CanAssistant",
        "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
                return CreateDefault();
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? CreateDefault();
        }
        catch
        {
            return CreateDefault();
        }
    }

    public static void Save(AppConfig config)
    {
        var dir = Path.GetDirectoryName(ConfigPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(config, JsonOptions));
    }

    private static AppConfig CreateDefault() => new()
    {
        Commands =
        [
            new SendCommandItem
            {
                Name = "心跳",
                IdHex = "100",
                DataHex = "01 00 00 00",
                IntervalMs = 1000
            }
        ],
        AutoReplies =
        [
            new AutoReplyRule
            {
                Name = "应答示例",
                Enabled = false,
                MatchIdHex = "123",
                ReplyIdHex = "456",
                ReplyDataHex = "AA 55"
            }
        ]
    };
}
