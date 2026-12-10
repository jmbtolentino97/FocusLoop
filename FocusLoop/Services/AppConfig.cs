using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using PomodoroTimer;

namespace FocusLoop.Services;

public static class AppConfig
{
    public static Config Load()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appSettings.json", optional: true)
            .Build();
        return new Config
        {
            WorkDuration = TimeSpan.Parse(configuration["WorkDuration"] ?? "00:25:00"),
            ShortBreakDuration = TimeSpan.Parse(configuration["ShortBreakDuration"] ?? "00:05:00"),
            LongBreakDuration = TimeSpan.Parse(configuration["LongBreakDuration"] ?? "00:15:00"),
            SessionsBeforeLongBreak = int.Parse(configuration["SessionsBeforeLongBreak"] ?? "4"),
            AutoStartWork = bool.TryParse(configuration["AutoStartWork"], out var asw) && asw,
            AutoStartBreak = bool.TryParse(configuration["AutoStartBreak"], out var asb) && asb
        };
    }

    public sealed class UiOptions
    {
        public bool ShowWindowOnBreak { get; set; }
    }

    public static UiOptions LoadUiOptions()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appSettings.json", optional: true)
            .Build();
        return new UiOptions
        {
            ShowWindowOnBreak = bool.TryParse(configuration["ShowWindowOnBreak"], out var v) && v
        };
    }

    public static void Save(Config config)
    {
        var obj = LoadJsonObject();
        obj["WorkDuration"] = Format(config.WorkDuration);
        obj["ShortBreakDuration"] = Format(config.ShortBreakDuration);
        obj["LongBreakDuration"] = Format(config.LongBreakDuration);
        obj["SessionsBeforeLongBreak"] = config.SessionsBeforeLongBreak.ToString();
        obj["AutoStartWork"] = config.AutoStartWork;
        obj["AutoStartBreak"] = config.AutoStartBreak;
        SaveJsonObject(obj);
    }

    private static string Format(TimeSpan ts)
        => new TimeSpan(0, ts.Hours + ts.Days * 24, ts.Minutes, ts.Seconds).ToString("hh\\:mm\\:ss");

    public static void SaveUiOptions(UiOptions options)
    {
        var obj = LoadJsonObject();
        obj["ShowWindowOnBreak"] = options.ShowWindowOnBreak;
        SaveJsonObject(obj);
    }

    private static JsonObject LoadJsonObject()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appSettings.json");
        if (File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                var node = JsonNode.Parse(json) as JsonObject;
                if (node is not null)
                    return node;
            }
            catch { }
        }
        return new JsonObject();
    }

    private static void SaveJsonObject(JsonObject obj)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appSettings.json");
        var json = obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }
}
