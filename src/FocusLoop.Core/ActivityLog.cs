using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FocusLoop.Core;

/// <summary>
/// History, kept as one JSON object per line. Appending never rewrites what's already there, so a crash can damage at most
/// the last line, and a damaged line only costs that one entry. Nothing here throws: losing history must never stop the timer.
/// </summary>
public sealed class ActivityLog(string filePath)
{
    public string FilePath { get; } = filePath;

    public void Append(ActivityEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var json = new JsonObject
        {
            ["phase"] = entry.Phase.ToString(),
            ["started"] = entry.StartedAt.ToString("O", CultureInfo.InvariantCulture),
            ["ended"] = entry.EndedAt.ToString("O", CultureInfo.InvariantCulture),
            ["seconds"] = Math.Round(entry.Active.TotalSeconds),
            ["outcome"] = entry.Outcome.ToString(),
        };

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Starting on a fresh line keeps this entry intact if the previous write was cut off.
            var separator = EndsWithNewline() ? "" : Environment.NewLine;
            File.AppendAllText(FilePath, separator + json.ToJsonString() + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Could not record activity in '{FilePath}': {ex.Message}");
        }
    }

    /// <summary>Every readable entry, oldest first.</summary>
    public IReadOnlyList<ActivityEntry> Load()
    {
        string[] lines;
        try
        {
            if (!File.Exists(FilePath))
                return [];
            lines = File.ReadAllLines(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Could not read activity from '{FilePath}': {ex.Message}");
            return [];
        }

        var entries = new List<ActivityEntry>(lines.Length);
        foreach (var line in lines)
        {
            if (TryParse(line) is { } entry)
                entries.Add(entry);
        }
        entries.Sort((a, b) => a.EndedAt.CompareTo(b.EndedAt));
        return entries;
    }

    private bool EndsWithNewline()
    {
        if (!File.Exists(FilePath))
            return true;
        using var stream = File.OpenRead(FilePath);
        if (stream.Length == 0)
            return true;
        stream.Seek(-1, SeekOrigin.End);
        return stream.ReadByte() == '\n';
    }

    private static ActivityEntry? TryParse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !Enum.TryParse<Phase>(root.GetProperty("phase").GetString(), out var phase) || !Enum.IsDefined(phase)
                || !Enum.TryParse<ActivityOutcome>(root.GetProperty("outcome").GetString(), out var outcome) || !Enum.IsDefined(outcome)
                || !DateTimeOffset.TryParse(root.GetProperty("started").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var started)
                || !DateTimeOffset.TryParse(root.GetProperty("ended").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var ended))
                return null;
            var seconds = root.GetProperty("seconds").GetDouble();
            return seconds is >= 0 and < 31_536_000
                ? new ActivityEntry(phase, started, ended, TimeSpan.FromSeconds(seconds), outcome)
                : null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
