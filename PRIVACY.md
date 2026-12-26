# Privacy

Focus Loop doesn't collect, send or share any personal information. There are no accounts, ads or analytics.

## What stays on your computer

- Your settings, in `settings.json`.
- Your focus history (sessions and breaks, with their times), in `history.jsonl`. The Statistics window is made from it.

Both are in `%APPDATA%\FocusLoop` on Windows and `~/.config/FocusLoop` on Linux. A copy from the Microsoft Store keeps them in
its own folder, which Windows removes when you uninstall it. Nothing in them leaves your computer.

## When it goes online

A copy set up with the Windows installer from GitHub checks GitHub once a day for a new version, unless you turn that off in
Settings → Updates. If you choose to update, it downloads the new installer from GitHub. Like any website, GitHub sees your
IP address and the app's version for these requests. See
[GitHub's privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

A copy from the Microsoft Store never checks for updates itself; the Store updates it. Copies on Linux, and copies built from
source, don't go online at all.

## Questions

Open an issue on [the project's GitHub page](https://github.com/jmbtolentino97/FocusLoop/issues).
