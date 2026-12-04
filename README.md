# Wellness Flag for Windows

A lightweight Windows tray app with an original vector trail explorer (boy with a cap or girl with a headband, both carrying a small backpack) holding a long reminder flag. No network connection, accounts, or external image assets required.

## Install

Download **`WellnessFlag-Setup.exe`** from the [GitHub Releases](https://github.com/meruvakirankumar/Wellness_Alert/releases) page and run it.

- **Self-contained for Windows 10/11 (64-bit):** bundles the .NET 11 Desktop Runtime, so nothing else needs to be installed.
- **No administrator prompt required:** installs per-user into `%LOCALAPPDATA%\Programs\WellnessFlag`, creates a Start Menu shortcut (and optional Desktop shortcut), and registers a clean uninstaller in Windows **Installed Apps** that stops the tray app and removes the startup entry.

## Run

Launch **Wellness Flag** from the Start Menu (or open `dist\WellnessFlag.exe` after publishing locally).

- Water reminders: every **60 minutes** by default.
- Walk and gentle stretch reminders: every **90 minutes** by default.
- A realistic, anatomically proportioned side-profile boy or girl jogs across the **middle of the screen** from left to right on a slim red running track, with speed-coupled stride biomechanics (forward lean, articulated ankles, knee drive, arm swing, pole grip, and natural breathing/blinking at rest). The track is laid down under their feet as they run in, and wiped away behind them as they run off. The compact fabric flag, with a pole sleeve and stitching, waves behind them and is **blue for water**, **green for walk/stretch**, and blue-to-green when both are due; the runner's shirt matches the flag. They stop in the centre so the message is easy to read, and are gone after **30 seconds**. Choose 30-60 seconds in Settings, or click Dismiss. Reminders never take keyboard focus, and the empty area around them stays click-through. If Windows animations are turned off, the reminder appears without motion.
- Select **Boy** or **Girl**, optionally enter a **Name on the flag** (up to 40 characters, shown as "Hey <name>!"), adjust intervals, and use **Save & preview** to try it immediately.
- Closing Settings keeps the app running. Right-click the flower icon in the system tray (possibly under the hidden-icons arrow) for settings, previews, pause/resume, or Exit.
- **Start when I sign in** is on by default and is registered the first time the app runs. It starts silently in the tray. Uncheck it and save to turn it off.

Countdowns begin when the app starts. Changing an interval or resuming after pause starts fresh countdowns. Changing only the character or display duration does not reset them. Simultaneous reminders share one flag; missed reminders after sleep are combined rather than replayed. Windows cannot display the character while asleep or on the secure lock screen. This app does not prevent sleep or change your screen saver.

Preferences are stored at `%LOCALAPPDATA%\WellnessFlag\settings.json`. Startup uses only your user's `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\WellnessFlag` entry, refreshed with the current app path on every launch. Before removing the app, disable startup and exit from the tray.

## Build and validate

With the .NET 11 SDK on Windows:

```powershell
dotnet publish .\WellnessFlag.csproj -c Release -o .\dist
dotnet run --project .\Tests\WellnessFlag.Tests.csproj -c Release
dotnet run --project .\Tests\WellnessFlag.Tests.csproj -c Release -- --ui
```

To build the self-contained Windows installer (`installer\output\WellnessFlag-Setup.exe`):

```powershell
.\installer\build-installer.ps1
```

If Inno Setup 6 is not installed locally, the script automatically restores the portable `Tools.InnoSetup` compiler via NuGet.

The focused checks cover exact due times, repeat intervals, simultaneous reminders, sleep recovery, resume, custom settings, JSON round-tripping, and invalid preferences.
The optional `--ui` check briefly opens test windows and verifies settings callbacks, both character overlays, dismissal, screen placement, and a real 30-second auto-hide.
