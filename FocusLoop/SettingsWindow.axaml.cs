using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FocusLoop.Services;
using PomodoroTimer;

namespace FocusLoop;

public partial class SettingsWindow : Window
{
    private Config _loaded = new();

    public SettingsWindow()
    {
        InitializeComponent();
        LoadSettingsIntoForm();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        SaveFormToSettings();
        Close();
    }

    private void LoadSettingsIntoForm()
    {
        _loaded = AppConfig.Load();
        WorkDurationBox.Text = FormatTime(_loaded.WorkDuration);
        ShortBreakBox.Text = FormatTime(_loaded.ShortBreakDuration);
        LongBreakBox.Text = FormatTime(_loaded.LongBreakDuration);
        SessionsBeforeLongBreakBox.Text = _loaded.SessionsBeforeLongBreak.ToString(CultureInfo.InvariantCulture);

        AutoStartWorkToggle.IsChecked = _loaded.AutoStartWork;
        AutoStartBreakToggle.IsChecked = _loaded.AutoStartBreak;
        var ui = AppConfig.LoadUiOptions();
        ShowWindowOnBreakToggle.IsChecked = ui.ShowWindowOnBreak;
    }

    private static string FormatTime(TimeSpan ts)
        => new TimeSpan(0, ts.Hours + ts.Days * 24, ts.Minutes, ts.Seconds).ToString("hh\\:mm\\:ss");

    private void SaveFormToSettings()
    {
        var work = ParseTimeOrDefault(WorkDurationBox.Text, _loaded.WorkDuration);
        var shortB = ParseTimeOrDefault(ShortBreakBox.Text, _loaded.ShortBreakDuration);
        var longB = ParseTimeOrDefault(LongBreakBox.Text, _loaded.LongBreakDuration);
        var sessions = int.TryParse(SessionsBeforeLongBreakBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : _loaded.SessionsBeforeLongBreak;

        var updated = new Config
        {
            WorkDuration = work,
            ShortBreakDuration = shortB,
            LongBreakDuration = longB,
            SessionsBeforeLongBreak = sessions,
            AutoStartWork = AutoStartWorkToggle.IsChecked,
            AutoStartBreak = AutoStartBreakToggle.IsChecked
        };

        AppConfig.Save(updated);

        AppConfig.SaveUiOptions(new AppConfig.UiOptions
        {
            ShowWindowOnBreak = ShowWindowOnBreakToggle.IsChecked
        });
    }

    private static TimeSpan ParseTimeOrDefault(string? text, TimeSpan fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;

        if (TimeSpan.TryParseExact(text.Trim(), new[] { "mm\\:ss", "h\\:mm\\:ss", "hh\\:mm\\:ss" }, CultureInfo.InvariantCulture, out var ts))
            return ts;

        if (TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out ts))
            return ts;

        return fallback;
    }
}
