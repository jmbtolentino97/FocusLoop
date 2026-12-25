using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using FocusLoop.Core;

namespace FocusLoop.Controls;

/// <summary>Edits a duration in seconds or, with <see cref="IsCount"/>, a plain count. Only valid values ever reach <see cref="Value"/>.</summary>
public sealed partial class StepperBox : UserControl
{
    public static readonly StyledProperty<long> ValueProperty =
        AvaloniaProperty.Register<StepperBox, long>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> IsCountProperty =
        AvaloniaProperty.Register<StepperBox, bool>(nameof(IsCount));

    public static readonly StyledProperty<long> MinimumProperty =
        AvaloniaProperty.Register<StepperBox, long>(nameof(Minimum), (long)TimerSettings.MinDuration.TotalSeconds);

    public static readonly StyledProperty<long> MaximumProperty =
        AvaloniaProperty.Register<StepperBox, long>(nameof(Maximum), (long)TimerSettings.MaxDuration.TotalSeconds);

    public StepperBox()
    {
        InitializeComponent();
        Box.AddHandler(KeyDownEvent, OnBoxKeyDown, RoutingStrategies.Tunnel);
        Box.GotFocus += (_, _) => Box.SelectAll();
        Box.LostFocus += (_, _) => Commit();
    }

    public long Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public bool IsCount { get => GetValue(IsCountProperty); set => SetValue(IsCountProperty, value); }
    public long Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public long Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty || change.Property == IsCountProperty)
            ShowValue();
    }

    private void OnLessClicked(object? sender, RoutedEventArgs e) => Step(up: false);

    private void OnMoreClicked(object? sender, RoutedEventArgs e) => Step(up: true);

    private void Step(bool up)
    {
        ClearProblem();
        var next = IsCount
            ? Value + (up ? 1 : -1)
            : (long)(up ? DurationStep.Up(TimeSpan.FromSeconds(Value)) : DurationStep.Down(TimeSpan.FromSeconds(Value))).TotalSeconds;
        Value = Math.Clamp(next, Minimum, Maximum);
        ShowValue();
    }

    private void OnBoxKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                Commit();
                Box.SelectAll();
                e.Handled = true;
                break;
            case Key.Up:
                Commit();
                Step(up: true);
                Box.SelectAll();
                e.Handled = true;
                break;
            case Key.Down:
                Commit();
                Step(up: false);
                Box.SelectAll();
                e.Handled = true;
                break;
        }
    }

    /// <summary>Takes what was typed. Something invalid keeps the last good value and says what went wrong.</summary>
    private void Commit()
    {
        if (Box.Text == Display(Value))
            return;

        if (TryRead(Box.Text, out var value, out var problem))
        {
            ClearProblem();
            Value = value;
            ShowValue();
        }
        else
        {
            Problem.Text = problem;
            Problem.IsVisible = true;
            Box.Classes.Set("invalid", true);
            ShowValue();
        }
    }

    private bool TryRead(string? text, out long value, out string problem)
    {
        value = 0;
        problem = "";
        if (IsCount)
        {
            if (long.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= Minimum && value <= Maximum)
                return true;
            problem = $"Enter a whole number from {Minimum} to {Maximum}";
            return false;
        }

        if (!DurationFormat.TryParseFriendly(text, out var duration))
        {
            problem = "Try 25, 45 sec or 1h 30m";
            return false;
        }
        value = (long)Math.Floor(duration.TotalSeconds);
        if (value >= Minimum && value <= Maximum)
            return true;
        problem = $"Must be from {Display(Minimum)} to {Display(Maximum)}";
        return false;
    }

    private void ShowValue() => Box.Text = Display(Value);

    private void ClearProblem()
    {
        Problem.IsVisible = false;
        Box.Classes.Set("invalid", false);
    }

    private string Display(long value) => IsCount
        ? value.ToString(CultureInfo.InvariantCulture)
        : DurationFormat.FormatFriendly(TimeSpan.FromSeconds(value));
}
