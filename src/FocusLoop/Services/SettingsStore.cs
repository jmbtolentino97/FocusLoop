using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using FocusLoop.Core;

namespace FocusLoop.Services;

/// <summary>
/// Reads and writes <see cref="AppSettings"/> as a flat, hand-editable JSON file.
/// Loading never throws: a missing or unreadable file yields defaults, and each invalid
/// field falls back to its default individually. Saving is atomic.
/// </summary>
public sealed class SettingsStore(string filePath)
{
    private const string DurationFormat = "c"; // [d.]hh:mm:ss

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private static class Keys
    {
        public const string WorkDuration = nameof(WorkDuration);
        public const string ShortBreakDuration = nameof(ShortBreakDuration);
        public const string LongBreakDuration = nameof(LongBreakDuration);
        public const string SessionsBeforeLongBreak = nameof(SessionsBeforeLongBreak);
        public const string AutoStartWork = nameof(AutoStartWork);
        public const string AutoStartBreak = nameof(AutoStartBreak);
        public const string ShowWindowOnBreak = nameof(ShowWindowOnBreak);
        public const string MiniTimerDuringFocus = nameof(MiniTimerDuringFocus);
        public const string ReminderInterval = nameof(ReminderInterval);
        public const string BreakNoticeLead = nameof(BreakNoticeLead);
        public const string FocusExtension = nameof(FocusExtension);
        public const string CheckForUpdates = nameof(CheckForUpdates);
        public const string Theme = nameof(Theme);
        public const string Design = nameof(Design);
    }

    public string FilePath { get; } = filePath;

    /// <summary>Per-user location: %APPDATA%\FocusLoop on Windows, ~/.config/FocusLoop on Linux.</summary>
    public static SettingsStore CreateDefault()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
        if (string.IsNullOrEmpty(appData))
            appData = Path.GetTempPath(); // No user profile: never fall back to a path relative to the working directory.
        return new SettingsStore(Path.Combine(appData, "FocusLoop", "settings.json"));
    }

    /// <summary>The history lives next to the settings.</summary>
    public ActivityLog CreateActivityLog() => new(Path.Combine(Path.GetDirectoryName(FilePath)!, "history.jsonl"));

    public AppSettings Load()
    {
        Dictionary<string, JsonElement> json;
        try
        {
            if (!File.Exists(FilePath))
                return new AppSettings();
            json = ReadProperties(File.ReadAllText(FilePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning($"Could not read settings from '{FilePath}', using defaults: {ex.Message}");
            return new AppSettings();
        }

        var defaults = new TimerSettings();
        return new AppSettings
        {
            Timer = new TimerSettings
            {
                WorkDuration = ReadDuration(json, Keys.WorkDuration, defaults.WorkDuration),
                ShortBreakDuration = ReadDuration(json, Keys.ShortBreakDuration, defaults.ShortBreakDuration),
                LongBreakDuration = ReadDuration(json, Keys.LongBreakDuration, defaults.LongBreakDuration),
                SessionsBeforeLongBreak = ReadSessionCount(json, Keys.SessionsBeforeLongBreak, defaults.SessionsBeforeLongBreak),
                AutoStartWork = ReadBool(json, Keys.AutoStartWork, defaults.AutoStartWork),
                AutoStartBreak = ReadBool(json, Keys.AutoStartBreak, defaults.AutoStartBreak),
            },
            ShowWindowOnBreak = ReadBool(json, Keys.ShowWindowOnBreak, false),
            MiniTimerDuringFocus = ReadBool(json, Keys.MiniTimerDuringFocus, false),
            ReminderInterval = ReadDuration(json, Keys.ReminderInterval, new AppSettings().ReminderInterval),
            BreakNoticeLead = ReadDuration(json, Keys.BreakNoticeLead, BreakNotice.DefaultLead),
            FocusExtension = ReadDuration(json, Keys.FocusExtension, new AppSettings().FocusExtension),
            CheckForUpdates = ReadBool(json, Keys.CheckForUpdates, true),
            Theme = ReadEnum(json, Keys.Theme, AppTheme.System),
            Design = ReadEnum(json, Keys.Design, AppDesign.Classic),
        };
    }

    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The location is not writable.</exception>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var timer = settings.Timer;
        var json = new JsonObject
        {
            [Keys.WorkDuration] = timer.WorkDuration.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.ShortBreakDuration] = timer.ShortBreakDuration.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.LongBreakDuration] = timer.LongBreakDuration.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.SessionsBeforeLongBreak] = timer.SessionsBeforeLongBreak,
            [Keys.AutoStartWork] = timer.AutoStartWork,
            [Keys.AutoStartBreak] = timer.AutoStartBreak,
            [Keys.ShowWindowOnBreak] = settings.ShowWindowOnBreak,
            [Keys.MiniTimerDuringFocus] = settings.MiniTimerDuringFocus,
            [Keys.ReminderInterval] = settings.ReminderInterval.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.BreakNoticeLead] = settings.BreakNoticeLead.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.FocusExtension] = settings.FocusExtension.ToString(DurationFormat, CultureInfo.InvariantCulture),
            [Keys.CheckForUpdates] = settings.CheckForUpdates,
            [Keys.Theme] = settings.Theme.ToString(),
            [Keys.Design] = settings.Design.ToString(),
        };

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json.ToJsonString(WriteOptions));
        File.Move(tempPath, FilePath, overwrite: true);
    }

    /// <summary>Top-level properties of a JSON object; a repeated key keeps its last value. Non-objects yield none.</summary>
    private static Dictionary<string, JsonElement> ReadProperties(string text)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        using var document = JsonDocument.Parse(text);
        if (document.RootElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in document.RootElement.EnumerateObject())
                properties[property.Name] = property.Value.Clone();
        }
        return properties;
    }

    private static TimeSpan ReadDuration(Dictionary<string, JsonElement> json, string key, TimeSpan fallback)
    {
        if (json.TryGetValue(key, out var value)
            && value.ValueKind == JsonValueKind.String
            && TimeSpan.TryParseExact(value.GetString(), DurationFormat, CultureInfo.InvariantCulture, out var duration))
        {
            // Whole seconds only, matching what the settings dialog can express.
            duration = TimeSpan.FromSeconds(Math.Floor(duration.TotalSeconds));
            if (TimerSettings.IsValidDuration(duration))
                return duration;
        }
        return fallback;
    }

    private static int ReadSessionCount(Dictionary<string, JsonElement> json, string key, int fallback) =>
        json.TryGetValue(key, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var count)
        && TimerSettings.IsValidSessionCount(count)
            ? count
            : fallback;

    /// <summary>Reads an enum stored by name (case-insensitive); numbers and unknown names fall back.</summary>
    private static TEnum ReadEnum<TEnum>(Dictionary<string, JsonElement> json, string key, TEnum fallback)
        where TEnum : struct, Enum =>
        json.TryGetValue(key, out var value)
        && value.ValueKind == JsonValueKind.String
        && Enum.TryParse(value.GetString(), ignoreCase: true, out TEnum result)
        && Enum.IsDefined(result)
        && !int.TryParse(value.GetString(), out _)
            ? result
            : fallback;

    private static bool ReadBool(Dictionary<string, JsonElement> json, string key, bool fallback) =>
        json.TryGetValue(key, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : fallback;
}
