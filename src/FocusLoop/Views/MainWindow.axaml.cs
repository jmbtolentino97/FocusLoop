using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using FocusLoop.Controls;
using FocusLoop.Services;
using FocusLoop.ViewModels;
using FocusLoop.Views.Faces;

namespace FocusLoop.Views;

public sealed partial class MainWindow : Window
{
    private MainViewModel? _viewModel;
    private MiniWindow? _miniWindow;
    private bool _isClosed;
    private BreakWindow? _breakWindow;
    private ReminderWindow? _reminderWindow;
    private bool _isDialogOpen;
    private readonly List<BreakNoticeWindow> _noticeWindows = [];
    private bool _isNoticeUnavailable;

    // Set when a break ended while the mini timer was showing: the next time this window appears, it is centred.
    private bool _centerOnNextShow;
    private PixelPoint? _miniPosition;

    // A window can lose focus for an instant while it opens, so leaving only counts if it still holds after this long.
    private static readonly TimeSpan LeaveConfirmDelay = TimeSpan.FromMilliseconds(200);

    public MainWindow()
    {
        InitializeComponent();
        ShowCurrentDesign();
        ThemeService.DesignChanged += OnDesignChanged;
    }

    private void OnDesignChanged(object? sender, EventArgs e) => ShowCurrentDesign();

    private void ShowCurrentDesign()
    {
        Content = FaceFactory.Create(ThemeService.Design);
        var size = FaceFactory.NormalSize(ThemeService.Design);
        Width = size.Width;
        Height = size.Height;
    }

    /// <summary>Switches design from the toolbar's theme menu, which is available even while the timer runs.</summary>
    public void ChooseDesign(AppDesign design)
    {
        _viewModel?.SaveDesign(design);
        // The menu that called this lives in the face being replaced, so let it finish closing first.
        Dispatcher.UIThread.Post(() => ThemeService.Apply(design));
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.BreakWaiting -= OnBreakWaiting;
            _viewModel.ReminderDue -= OnReminderDue;
        }
        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.BreakWaiting += OnBreakWaiting;
            _viewModel.ReminderDue += OnReminderDue;
        }
        if (_miniWindow is not null)
            _miniWindow.DataContext = _viewModel;
        ReportFocus();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty || change.Property == IsVisibleProperty || change.Property == WindowStateProperty)
            ReportFocus();
    }

    private bool HasUserFocus => IsActive && IsVisible && WindowState != WindowState.Minimized;

    /// <summary>A hidden or minimized window can still report being active, so those count as not being looked at.</summary>
    private void ReportFocus()
    {
        _viewModel?.SetMainWindowFocused(HasUserFocus);
        if (!HasUserFocus && IsVisible && _viewModel is { ShouldUseMiniTimer: true })
            SwitchToMiniTimerIfUserLeft();
    }

    private async void SwitchToMiniTimerIfUserLeft()
    {
        await Task.Delay(LeaveConfirmDelay);
        if (!_isClosed && !_isDialogOpen && !HasUserFocus && IsVisible && _viewModel is { ShouldUseMiniTimer: true })
            OpenMiniTimer();
    }

    public async void OpenStatistics()
    {
        if (_viewModel is null)
            return;

        _isDialogOpen = true;
        UpdateReminderWindow();
        await new StatisticsWindow { DataContext = _viewModel.CreateStatisticsViewModel() }.ShowDialog(this);
        _isDialogOpen = false;
        UpdateReminderWindow();
        if (_viewModel is { ShouldUseMiniTimer: true })
            OpenMiniTimer();
    }

    public async void OpenSettings()
    {
        if (_viewModel is null)
            return;

        _isDialogOpen = true;
        UpdateReminderWindow();
        var form = _viewModel.CreateSettingsViewModel();
        form.Applied += ApplySettings;
        await new SettingsWindow { DataContext = form }.ShowDialog(this);
        form.Applied -= ApplySettings;
        _isDialogOpen = false;
        UpdateReminderWindow();

        // A focus session may have started while the dialog was open, and the dialog's owner couldn't be hidden then.
        if (_viewModel is { ShouldUseMiniTimer: true })
            OpenMiniTimer();
    }

    private void ApplySettings(AppSettings settings)
    {
        _viewModel?.ApplySettings(settings);
        ThemeService.Apply(settings.Theme);
        if (settings.Design != ThemeService.Design)
            ThemeService.Apply(settings.Design);
    }

    /// <summary>
    /// Swaps the full window for the always-on-top mini timer. The full window is hidden (not just minimized),
    /// so it can't be reached from the taskbar or Alt+Tab; the mini timer is the only way back.
    /// </summary>
    public void OpenMiniTimer()
    {
        if (_miniWindow is null)
        {
            // Deliberately not owned by this window: owned windows are hidden along with their owner.
            _miniWindow = new MiniWindow { DataContext = _viewModel };
            // Back where the user last left it, since this can now happen many times in a session.
            if (_miniPosition is { } position)
                _miniWindow.Position = position;
            else
                _miniWindow.PlaceTopRight(Screens.ScreenFromWindow(this) ?? Screens.Primary);
            _miniWindow.ExpandRequested += (_, _) => _miniWindow?.Close();
            _miniWindow.QuitRequested += (_, _) => Close();
            _miniWindow.Closed += OnMiniWindowClosed;
            _miniWindow.Show();
        }

        Hide();
    }

    /// <summary>
    /// However the mini timer closes (expand, Alt+F4, …) the full window comes back, so the app can never be
    /// left running with no visible window. The exception is when the app itself is shutting down.
    /// </summary>
    private void OnMiniWindowClosed(object? sender, EventArgs e)
    {
        _miniPosition = _miniWindow?.LastPosition;
        _miniWindow = null;
        if (!_isClosed)
            BringToFront();
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        _viewModel?.RecordActivityInProgress();
        ThemeService.DesignChanged -= OnDesignChanged;
        _miniWindow?.Close();
        _breakWindow?.EndBreak();
        _reminderWindow?.Withdraw();
        CloseBreakNotice();
        base.OnClosed(e);
    }

    private void OnBreakWaiting(object? sender, EventArgs e)
    {
        // The mini timer is already on top, showing the break, and can start it. An open dialog already has the user's attention.
        if (_miniWindow is null && !_isDialogOpen)
            BringToFront();
    }

    /// <summary>The notice runs around all four edges of every screen, since the user could be working on any of them.</summary>
    private void UpdateBreakNotice()
    {
        var shouldShow = _viewModel is { IsBreakNear: true } && !_isNoticeUnavailable;
        if (!shouldShow)
        {
            CloseBreakNotice();
            return;
        }
        if (_noticeWindows.Count > 0)
            return;

        foreach (var screen in Screens.All)
        {
            foreach (var edge in Enum.GetValues<ScreenEdge>())
            {
                if (!ShowNoticeWindow(window => window.TryPrepare(screen, edge)))
                    return;
            }
            ShowNoticeWindow(window =>
            {
                window.PrepareLabel(screen);
                return true;
            });
        }
    }

    private bool ShowNoticeWindow(Func<BreakNoticeWindow, bool> prepare)
    {
        var window = new BreakNoticeWindow { DataContext = _viewModel };
        if (!prepare(window))
        {
            Console.Error.WriteLine("Focus Loop: the break notice can't ignore the mouse on this system, so it won't be shown.");
            _isNoticeUnavailable = true;
            window.Close();
            CloseBreakNotice();
            return false;
        }
        window.Unusable += OnBreakNoticeUnusable;
        _noticeWindows.Add(window);
        window.Show();
        return true;
    }

    private void OnBreakNoticeUnusable(object? sender, EventArgs e)
    {
        _isNoticeUnavailable = true;
        CloseBreakNotice();
    }

    private void CloseBreakNotice()
    {
        // A copy, since closing a window while it reports a problem can re-enter this.
        var windows = _noticeWindows.ToArray();
        _noticeWindows.Clear();
        foreach (var window in windows)
            window.Close();
    }

    private void OnReminderDue(object? sender, EventArgs e) => _reminderWindow?.DrawAttention();

    /// <summary>
    /// Shows the reminder while it's active. It waits while a dialog is open, since the user is already in the app.
    /// </summary>
    private void UpdateReminderWindow()
    {
        var shouldShow = _viewModel is { IsReminderActive: true } && !_isDialogOpen;
        if (shouldShow && _reminderWindow is null)
        {
            _reminderWindow = new ReminderWindow { DataContext = _viewModel };
            _reminderWindow.ClosedByUser += OnReminderClosedByUser;
            _reminderWindow.OpenRequested += OnReminderOpenRequested;
            var reference = _miniWindow is { } mini ? (WindowBase)mini : this;
            _reminderWindow.PlaceTopCenter(Screens.ScreenFromWindow(reference) ?? Screens.Primary);
            _reminderWindow.Show();
            _reminderWindow.DrawAttention();
        }
        else if (!shouldShow && _reminderWindow is not null)
        {
            _reminderWindow.Withdraw();
            _reminderWindow = null;
        }
    }

    /// <summary>Once this window has focus, the reminder removes itself: the user is now looking at the timer.</summary>
    private void OnReminderOpenRequested(object? sender, EventArgs e)
    {
        if (_miniWindow is not null)
            _miniWindow.Close(); // Brings this window back (see OnMiniWindowClosed).
        else
            BringToFront();
    }

    private void OnReminderClosedByUser(object? sender, EventArgs e)
    {
        _reminderWindow = null;
        _viewModel?.DismissReminder();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsReminderActive))
            UpdateReminderWindow();
        if (e.PropertyName == nameof(MainViewModel.IsBreakNear))
            UpdateBreakNotice();
        if (e.PropertyName == nameof(MainViewModel.ShouldUseMiniTimer) && !_isDialogOpen && _viewModel is { ShouldUseMiniTimer: true })
            OpenMiniTimer();
        if (e.PropertyName != nameof(MainViewModel.IsBreakTakeover) || _viewModel is null)
            return;
        if (_viewModel.IsBreakTakeover)
            BeginBreakTakeover();
        else
            EndBreakTakeover();
    }

    /// <summary>Covers the screen for the break, hiding the mini timer if that's what was showing.</summary>
    private void BeginBreakTakeover()
    {
        // The break appears on the screen the user was looking at.
        var screen = _miniWindow is { } mini ? Screens.ScreenFromWindow(mini) : Screens.ScreenFromWindow(this);
        screen ??= Screens.Primary;

        _miniWindow?.Hide();
        _breakWindow = new BreakWindow { DataContext = _viewModel };
        if (screen is not null)
            _breakWindow.Position = screen.Bounds.Position;
        _breakWindow.ClosedByUser += (_, _) => Close();
        _breakWindow.Show();
    }

    /// <summary>
    /// Puts back whatever was showing before the break: the mini timer, or this window.
    /// Happens when the break ends or is paused, so the computer is usable again.
    /// </summary>
    private void EndBreakTakeover()
    {
        if (_miniWindow is not null)
        {
            _miniWindow.Reappear();
            _centerOnNextShow = true;
        }
        else
        {
            BringToFront();
        }

        _breakWindow?.EndBreak();
        _breakWindow = null;
    }

    /// <summary>Centres the window on the screen the mini timer was on, as at startup.</summary>
    private void CenterOnScreen()
    {
        var screen = (_miniPosition is { } position ? Screens.ScreenFromPoint(position) : null)
                     ?? Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
            return;
        var size = PixelSize.FromSize(FrameSize ?? ClientSize, screen.Scaling);
        Position = screen.WorkingArea.CenterRect(new PixelRect(size)).Position;
    }

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        if (_centerOnNextShow)
        {
            _centerOnNextShow = false;
            CenterOnScreen();
        }
        Show();
        // Toggling Topmost reliably raises the window even when the OS restricts focus stealing.
        Topmost = true;
        Topmost = false;
        Activate();
    }
}
