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
    private UpdateWindow? _updateWindow;
    private bool _isClosedByUser;
    private Window? _dialog;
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
            _viewModel.Updates.PropertyChanged -= OnUpdatesPropertyChanged;
            _viewModel.BreakWaiting -= OnBreakWaiting;
            _viewModel.ReminderDue -= OnReminderDue;
        }
        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Updates.PropertyChanged += OnUpdatesPropertyChanged;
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
        // Once this change is complete: a window can't own another one while it's still being shown or hidden itself.
        if (change.Property == IsVisibleProperty || change.Property == WindowStateProperty)
            Dispatcher.UIThread.Post(RefreshUpdateWindow);
    }

    private bool HasUserFocus => IsActive && IsVisible && WindowState != WindowState.Minimized;

    /// <summary>
    /// Being in a dialog or the update window counts as looking at the app too. A hidden or minimized window can still report
    /// being active, so those count as not being looked at. A dialog is minimized along with this window.
    /// </summary>
    private void ReportFocus()
    {
        var isInDialog = _dialog is { IsActive: true } && WindowState != WindowState.Minimized;
        _viewModel?.SetUserIsLooking(HasUserFocus || isInDialog || _updateWindow is { IsActive: true });
        if (!HasUserFocus && IsVisible && _viewModel is { ShouldUseMiniTimer: true })
            SwitchToMiniTimerIfUserLeft();
    }

    /// <summary>Not with the window's Activated event, which is raised just before it reports being active.</summary>
    private void ReportFocusOf(Window window) => window.PropertyChanged += (_, e) =>
    {
        if (e.Property == IsActiveProperty)
            ReportFocus();
    };

    private async void SwitchToMiniTimerIfUserLeft()
    {
        await Task.Delay(LeaveConfirmDelay);
        if (!_isClosed && _dialog is null && !HasUserFocus && IsVisible && _viewModel is { ShouldUseMiniTimer: true })
            OpenMiniTimer();
    }

    public async void OpenStatistics()
    {
        if (_viewModel is not null)
            await OpenDialog(new StatisticsWindow { DataContext = _viewModel.CreateStatisticsViewModel() });
    }

    public async void OpenSettings()
    {
        if (_viewModel is null)
            return;

        var form = _viewModel.CreateSettingsViewModel();
        form.Applied += ApplySettings;
        await OpenDialog(new SettingsWindow { DataContext = form });
        form.Applied -= ApplySettings;
    }

    /// <summary>Shows a dialog and waits until it's closed. The update window waits too, as the dialog has the user's attention.</summary>
    private async Task OpenDialog(Window dialog)
    {
        _dialog = dialog;
        ReportFocusOf(dialog);
        RefreshUpdateWindow();
        await dialog.ShowDialog(this);
        _dialog = null;
        ReportFocus();
        RefreshUpdateWindow();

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

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        // Otherwise it's Windows shutting down, or an installer closing the app to update it.
        _isClosedByUser = e.CloseReason == WindowCloseReason.WindowClosing;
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
        if (_isClosedByUser)
            _viewModel?.Updates.AppClosed();
    }

    private void OnBreakWaiting(object? sender, EventArgs e)
    {
        // The mini timer is already on top, showing the break, and can start it. With a dialog open, this window couldn't do
        // that, but the reminder can.
        if (_miniWindow is null && _dialog is null)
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
    /// Shows the reminder while it's active. A dialog that's open doesn't hold it back: the reminder is only active while the
    /// user isn't in there (see <see cref="ReportFocus"/>), so the dialog has been left behind just like the timer.
    /// </summary>
    private void UpdateReminderWindow()
    {
        var shouldShow = _viewModel is { IsReminderActive: true };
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

    /// <summary>
    /// Asks about an update only between sessions and while this window is showing, so that it never interrupts a session
    /// or a break. If the moment passes, it asks again at the next one.
    /// </summary>
    private void RefreshUpdateWindow()
    {
        var shouldShow = _viewModel is { IsIdle: true, Updates.NeedsAttention: true }
                         && !_isClosed && _dialog is null && IsVisible && WindowState != WindowState.Minimized;
        if (shouldShow && _updateWindow is null)
        {
            _updateWindow = new UpdateWindow { DataContext = _viewModel!.Updates };
            _updateWindow.ClosedByUser += OnUpdateWindowClosedByUser;
            // Reading about the update counts as looking at the app, so no reminder appears over it.
            ReportFocusOf(_updateWindow);
            _updateWindow.PlaceOver(this);
            _updateWindow.Show(this);
        }
        else if (!shouldShow && _updateWindow is { } window)
        {
            _updateWindow = null;
            window.Withdraw();
        }
    }

    private void OnUpdateWindowClosedByUser(object? sender, EventArgs e)
    {
        _updateWindow = null;
        _viewModel?.Updates.RemindLaterCommand.Execute(null);
    }

    private void OnUpdatesPropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshUpdateWindow();

    /// <summary>Once this window has focus, the reminder removes itself: the user is now looking at the timer.</summary>
    private void OnReminderOpenRequested(object? sender, EventArgs e)
    {
        // A dialog left open blocks this window. Nothing is lost by closing it: what's changed in one applies right away.
        _dialog?.Close();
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
        if (e.PropertyName == nameof(MainViewModel.IsIdle))
            RefreshUpdateWindow();
        if (e.PropertyName == nameof(MainViewModel.IsBreakNear))
            UpdateBreakNotice();
        if (e.PropertyName == nameof(MainViewModel.ShouldUseMiniTimer) && _viewModel is { ShouldUseMiniTimer: true })
            OnMiniTimerWanted();
        if (e.PropertyName != nameof(MainViewModel.IsBreakTakeover) || _viewModel is null)
            return;
        if (_viewModel.IsBreakTakeover)
            BeginBreakTakeover();
        else
            EndBreakTakeover();
    }

    /// <summary>
    /// Opens the mini timer, or leaves that to <see cref="OpenDialog"/> if a dialog is open. The dialog stays open if the
    /// session started by itself. But if the reminder is still up at this point, the session was started from there: the
    /// user has moved on, so the dialog is closed for them.
    /// </summary>
    private void OnMiniTimerWanted()
    {
        if (_dialog is null)
            OpenMiniTimer();
        else if (_reminderWindow is not null)
            Dispatcher.UIThread.Post(() => _dialog?.Close()); // Once the reminder has finished handling the click.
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
        (_dialog ?? this).Activate(); // An open dialog blocks this window, so this one couldn't do anything with the focus.
    }
}
