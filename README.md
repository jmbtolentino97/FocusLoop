<p align="center">
  <img src="src/FocusLoop/Assets/Logo/logo-512.png" width="112" alt="Focus Loop logo">
</p>

<h1 align="center">Focus Loop</h1>

<p align="center">A Pomodoro timer that stays out of your way while you work, and gets in it when it's time to stop.</p>

<p align="center">
  <img src="docs/screenshots/demo.gif" width="560" alt="The Instrument and Tide themes counting down a focus session, moving into a break, and starting the next session">
</p>

## Three completely different looks

Each theme has its own layout, typeface and mini timer, in light and dark. Switch any time, even mid-session.

<p align="center">
  <img src="docs/screenshots/themes-light.png" alt="Instrument, a desk timer with a dial and hardware keys. Tide, a two-colour poster with huge numerals. Classic, a soft progress ring. All in light mode.">
</p>
<p align="center">
  <img src="docs/screenshots/themes-dark.png" alt="The same three themes in dark mode">
</p>

<p align="center"><b>Instrument</b> &nbsp;·&nbsp; <b>Tide</b> &nbsp;·&nbsp; <b>Classic</b></p>

## A mini timer that doesn't distract

A small, see-through, always-on-top timer with no ticking seconds until the last minute. Hover for the exact time. It can take over automatically whenever a focus session runs.

<p align="center">
  <img src="docs/screenshots/mini-timers.png" width="700" alt="The mini timer in each theme, in dark and light, showing 25m">
</p>

## A gentle heads-up before each break

A line of light slowly brightens around your screen. Clicks and typing go straight through it. Need longer? One click adds more time.

<p align="center">
  <img src="docs/screenshots/break-notice.png" alt="A green line around the edge of the screen while code is being edited, with a Short break soon label and a +5 min button at the top">
</p>

## Breaks you actually take

Optionally, a running break fills the screen and stays on top until it's over.

<table>
  <tr>
    <td><img src="docs/screenshots/break-instrument.png" alt="A full-screen short break in the Instrument theme"></td>
    <td><img src="docs/screenshots/break-tide.png" alt="A full-screen short break in the Tide theme"></td>
  </tr>
</table>

## A nudge if you forget to start

Left the timer paused or never started it? A banner lets you know, unless you're already looking at the app.

<p align="center">
  <img src="docs/screenshots/reminder.png" width="560" alt="A banner reading Focus is paused, with Resume, Skip and close buttons">
</p>

## See where your time went

Your focus today, your streak, time per day over 7 or 30 days, and your recent sessions.

<p align="center">
  <img src="docs/screenshots/statistics.png" width="640" alt="The statistics window with headline numbers, a bar chart of focus time over 30 days and a list of recent activity">
  <br><sub>Shown with sample data.</sub>
</p>

## Settings that are easy to change

Step with `−` and `+`, or just type `25`, `45 sec` or `1h 30m`. Changes apply instantly, even while the timer runs.

<table>
  <tr>
    <td><img src="docs/screenshots/settings-timer.png" alt="The Timer settings page with steppers for focus, short break, long break and sessions"></td>
    <td><img src="docs/screenshots/settings-breaks.png" alt="The Breaks and reminders settings page"></td>
  </tr>
</table>

## Get it

On Windows 10 or 11, download `FocusLoop-Setup` from the [latest release](https://github.com/jmbtolentino97/FocusLoop/releases/latest) and run it. Windows may say it doesn't know the publisher, because the installer isn't signed: choose **More info**, then **Run anyway**.

After that, Focus Loop tells you when there's a new version. You choose whether to update now, when you close it, or later.

Focus Loop keeps everything on your computer. See [Privacy](PRIVACY.md).

## Run it from source

You'll need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Focus Loop is built with [Avalonia](https://avaloniaui.net/) for Windows and Linux.

```sh
dotnet run --project src/FocusLoop
```

Desktop notifications are Windows only. On Linux, you still get the on-screen reminders and notices.

## Want the details?

[The guide](docs/GUIDE.md) covers exactly how everything behaves, how the code is organised, and how to run the tests (`dotnet test`).
