# Focus Loop in detail

Exactly how everything behaves, and how the code is organised. For the overview, see the [README](../README.md).

- [Behaviour](#behaviour)
- [Build and project layout](#build-and-project-layout)
- [Publishing a new version](#publishing-a-new-version)
- [Microsoft Store package](#microsoft-store-package)
- [Design notes](#design-notes)

## Behaviour

- Work → short break → work … with a long break after every *N* completed work sessions.
- A phase that ends on its own auto-starts the next one only if the matching auto-start setting is on. Skipping a phase
  follows the same setting for the phase after it.
- Any running phase can be paused. Breaks can be skipped at any time. A paused focus session can be reset, or skipped: that
  moves on to the next break and counts as a completed session. The mini timer's menu can also skip one that's still
  running, since it takes two deliberate clicks.
- The mini timer (button next to Settings) is a tiny always-on-top pill showing just the progress and the time. Its
  background is see-through, so what's behind it stays readable, and turns solid while hovered.
  While the timer runs it shows time without ticking seconds (`25m`, `1h 30m`) until the last minute, which counts down in
  full (`00:59`); hover for the exact time at any point.
  Hover to reveal play/pause inside the ring; drag to move (it reopens where you left it); double-click to return to the
  full window. Right-click for a menu that does the same, skips the focus session or break, or quits.
  While it is open, the full window is hidden (not in the taskbar or Alt+Tab).
- **Full-screen breaks** (Settings): while a break is running, a window covers the screen and stays on top, even if the
  mini timer was showing. Pausing the break, or a break that hasn't been started yet, leaves the computer usable; whatever
  was showing before comes back, and resuming covers the screen again. A break waiting to be started (**Auto-start breaks**
  off) brings the normal window to the front, unless the mini timer is showing. While the screen is covered, the mini
  timer and settings buttons are hidden; Skip still ends the break early.
- **Break notice** (Settings, 1 minute by default): for this long before a running focus session ends (or throughout a
  shorter session), a thin line of light runs around the screen's usable area, slowly brightening to the coming break's
  colour, with a small "Short break soon" label at the top whose bar fills as the break approaches. The label's **+5 min**
  button adds **Focus extension** (Settings, 5 minutes by default) to this session only, as often as needed. The line ignores
  the mouse, and nothing takes focus when it appears, so work carries on underneath. It all disappears if the session is
  paused. It's opaque by design, because transparent windows can render black on some desktops. Click-through is
  platform-specific (`Services/ClickThrough`); if it's unavailable, or the line ever receives a click, the notice turns
  itself off rather than get in the way, and prints the reason to the terminal.
- **Reminders** (Settings → Breaks & reminders, 5 minutes by default): after each interval the timer spends paused or not
  started, in any phase, a banner at the top of the screen and a notification say so. The banner stays on top and never
  times out: running the timer, closing it or returning to the app removes it. While it's up it flashes and re-notifies
  every interval. Double-clicking it opens the main window. Nothing appears while the main window, Settings, Statistics or
  the update window has focus, since the user is already looking at the app, or while the screen is locked (Windows only),
  since they left on purpose; locking also removes a banner that's up. The mini timer doesn't count, because it keeps the
  focus after being clicked. After looking away, unlocking or closing the banner, if the timer still isn't running, the
  next one comes a full interval later. The rest of the screen stays usable.
  If Settings or Statistics was left open in the background, double-clicking the banner closes it to get to the main
  window. So does starting a focus session from the banner, if the mini timer takes over.
- **Use mini timer during focus** (Settings, off by default): whenever a focus session starts or resumes, the main window is
  swapped for the mini timer. Double-clicking the mini timer brings the main window back as usual; leaving the main window
  while the session runs swaps it back again. Paused sessions and breaks don't trigger this.
- **Statistics** (chart button in the header): focus today, sessions today, streak and average, focus time per day over 7 or
  30 days, and recent activity. Focus time is time actually spent, without pauses, and includes skipped and interrupted
  sessions; "sessions" counts those that ran to the end. A day is the local date a session ended. History is kept in
  `history.jsonl` next to `settings.json`, one entry per line.
- Themes (palette button in the header, or Settings → Appearance). The palette button also works while the timer runs.
  Each theme has its own layout, typeface and mini timer, and comes in light and dark:
  - **Classic**: soft cards around a progress ring.
  - **Tide**: a two-colour poster. The colour field drains as time passes, and the huge numerals swap colour at the waterline.
  - **Instrument**: a desk timer. One turn of the dial is the phase's exact length, so the hand always starts at the top
    and the wedge shrinks back to it as time runs out. Also has a readout window, phase lamps and hardware keys.
- Mode (Settings → Appearance): System (follows the OS light/dark setting), Light or Dark.
- **Updates** (Settings → Updates): an installed copy asks GitHub for the newest release shortly after it starts and then once
  a day, unless **Check for updates automatically** is off. If there's a newer one, a window shows what's new and offers:
  - **Update now**: downloads the installer, runs it, and opens the new version. Windows asks for permission first; refusing
    leaves everything as it was.
  - **Update on close**: downloads it quietly, and installs it once the app is closed. Not when Windows is shutting down: then
    the app offers it again next time.
  - **Remind me later** (or closing the window): asks again after a day, or the next time the app starts.

  The window only appears while no session or break is running or paused, next to the main window and without taking focus.
  Nothing is downloaded before a choice is made. A download only runs if its SHA-256 fingerprint is the one GitHub published.
  Apart from this check and the download, the app doesn't use the network. Copies that weren't installed, and Linux, don't
  check. Neither does a copy from the Microsoft Store (an MSIX package), since the Store updates it; Settings → Updates says so.
- Settings can be changed at any time and apply as they're made. A session already under way keeps its length; new durations
  apply from the next one. Durations step with − and + (hold to repeat), or take typed forms like `25`, `45 sec` or `1h 30m`.
  They're stored in `%APPDATA%\FocusLoop\settings.json`
  (Windows) or `~/.config/FocusLoop/settings.json` (Linux). Invalid or missing values fall back to defaults.

## Build and project layout

```sh
dotnet run --project src/FocusLoop   # run the app
dotnet test                          # run the tests
installer/build.ps1                  # make the Windows installer in dist/
```

The installer needs Windows and [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`). It
installs to Program Files with .NET included. Running a newer one replaces the installed version. Updating and uninstalling
both leave settings and history alone.

On Windows the app targets `net10.0-windows10.0.19041.0` to show toast notifications. On other platforms it targets plain
`net10.0` without notifications. To compile-check the Windows build elsewhere: `dotnet build src/FocusLoop -p:WindowsToasts=true`.

| Path | Purpose |
| --- | --- |
| `src/FocusLoop.Core` | UI-free timer logic: `PomodoroTimer` state machine, `IdleReminder`, `ActivityLog`, `ActivityStats`, `TimerSettings`, `DurationFormat`, and for updates `AppUpdater`, `GitHubReleaseFeed`, `AppRelease`. Fully unit-tested. |
| `src/FocusLoop` | Avalonia app (MVVM): `Views/`, `ViewModels/`, `Controls/`, `Services/SettingsStore`, `Notifications/`. |
| `src/FocusLoop/Themes` | Per-theme palette, fonts and control styles, layered over `Styles/` by `ThemeService`. |
| `src/FocusLoop/Views/Faces` | The main window's layout for each theme. All of them bind to the same `MainViewModel`. |
| `src/FocusLoop/Assets` | Bundled fonts (Anton, Barlow, B612) with their SIL Open Font License texts, and the logo. `Logo/logo.svg` is the master; `Logo/logo-small.svg` is a bolder cut for sizes up to 32px. `focusloop.ico` is built from both. |
| `tests/FocusLoop.Core.Tests` | xUnit tests for the core, using a fake clock. |
| `docs/screenshots` | The images in the README. |
| `installer` | `FocusLoop.iss` describes the Windows installer, and `build.ps1` publishes the app and packs it. |
| `packaging/store` | The Microsoft Store package: `AppxManifest.xml`, its icons, and `build-msix.ps1`, which publishes the app and packs it. |
| `.github/workflows/release.yml` | Builds and publishes a release when a version tag is pushed. |
| `.github/workflows/store-package.yml` | Builds the Store package for each version tag, or when run by hand, and keeps it as a download. |

## Publishing a new version

1. Raise `<Version>` in `src/FocusLoop/FocusLoop.csproj`.
2. Add a section for it to `CHANGELOG.md`. People see it in the app before they update.
3. Commit and push, then push a tag with the same version:

   ```sh
   git tag v1.2.0
   git push origin v1.2.0
   ```

GitHub then runs the tests, builds the installer and publishes the release. It stops if the tag, the version and the
changelog don't match. Installed copies find the new version within a day.

To try updating without publishing, build an older version with `-p:Version=1.0.0 -p:UpdateFeed=http://localhost:8080/latest`,
install it, and serve an answer in the shape of
[GitHub's](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) at that address.

## Microsoft Store package

The Store copy is the same app in an MSIX package, listed as "Focus Loop: Pomodoro Timer". The Store signs and updates it, so
the built-in updater stays off there and Settings → Updates says so.

1. Get the package: pushing a version tag runs the **Store package** workflow, or start it from the Actions tab with
   **Run workflow**. Download `store-package` from the run's Artifacts. On Windows you can also run
   `packaging/store/build-msix.ps1`, which needs the Windows SDK.
2. Upload `FocusLoop-Store-<version>.msix` in Partner Center as a new submission. Its version is `<Version>` with `.0` added.

The identity in `packaging/store/AppxManifest.xml` comes from Partner Center (Product management → Product identity) and must
match it exactly.

To try the package on your own PC before uploading it, sign it with a test certificate whose subject is the manifest's
`Publisher`. Once, in PowerShell as administrator:

```powershell
$cert = New-SelfSignedCertificate -Type Custom -KeyUsage DigitalSignature -CertStoreLocation "Cert:\CurrentUser\My" `
    -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}") `
    -Subject "CN=5599DD7C-F6B8-4275-A8C6-8061911514DE" -FriendlyName "Focus Loop test signing"
Export-Certificate -Cert $cert -FilePath focusloop-test.cer
Import-Certificate -FilePath focusloop-test.cer -CertStoreLocation "Cert:\LocalMachine\TrustedPeople"
```

Then sign a copy of the package and install it (`signtool` comes with the Windows SDK):

```powershell
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq "CN=5599DD7C-F6B8-4275-A8C6-8061911514DE"
Copy-Item FocusLoop-Store-1.2.1.msix FocusLoop-Store-test.msix
signtool sign /fd SHA256 /sha1 $cert.Thumbprint FocusLoop-Store-test.msix
Add-AppxPackage .\FocusLoop-Store-test.msix
```

Upload the unsigned package, not the test-signed one. Remove the test copy with
`Get-AppxPackage *FocusLoopPomodoroTimer* | Remove-AppxPackage`.

## Design notes

- `PomodoroTimer` owns no threads. The UI calls `Tick()` from a `DispatcherTimer`, and each tick adds the elapsed
  wall-clock time (from an injectable `TimeProvider`). Everything runs on the UI thread, the countdown doesn't drift,
  and time keeps passing while the machine sleeps. If the clock is set backwards, that jump is ignored.
- `AppUpdater` decides everything about updates and is tested without a network or an installer. The installer does the
  replacing, because a running program can't replace its own files: it closes the app, swaps the files and opens it again.
  Before opening it, the installer waits for the virus scan that new files get, since that briefly locks them.
- `TimerSettings` validates on construction, so an invalid configuration can't reach the timer.
