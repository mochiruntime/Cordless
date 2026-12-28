<div align="center">

# Cordless

**Keep Discord in sync with your Windows sound switcher.**

A lightweight Windows system tray utility that automatically mirrors your **Default Audio Device** to your **Default Communication Device** whenever you switch speakers, headphones, or microphones.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?logo=windows&logoColor=white)
![License](https://img.shields.io/badge/License-MIT-10B981)
![Dependencies](https://img.shields.io/badge/Runtime%20Deps-Zero-5865F2)

</div>

---

## ✨ Why Cordless?

Windows tracks **two separate default audio roles**:

| Role | Changed by Windows taskbar? | Used by |
| --- | :---: | --- |
| **Default Device** (`eConsole`) | Yes | Games, browsers, media apps |
| **Default Communication Device** (`eCommunications`) | No | Discord, Teams, Zoom *(when set to `Default`)* |

Because the taskbar switcher only updates the *Default Device*, Discord often stays stuck on the previous headset or mic. **Cordless** listens for Windows default-device changes and mirrors them to the *Default Communication Device* automatically.

## Features

- **Automatic playback & mic sync** — Reacts instantly to Windows taskbar and Sound Settings changes via Core Audio notifications (no polling).
- **Independent toggles** — Pause all syncing or toggle **Playback** and **Recording** separately from the tray menu.
- **Burst debouncing & loop prevention** — Coalesces rapid USB/Bluetooth connect events and skips redundant writes when devices already match.
- **Modern Windows-style tray menu** — Rounded corners on Windows 11 with automatic light/dark theme matching and a **Corner Sync Badge** icon.
- **Tiny & self-contained** — Zero third-party runtime dependencies (~204 KB framework-dependent single-file `.exe`).
- **Low-friction lifecycle** — Single-instance guard, per-user autostart (`HKCU`), sleep/resume re-sync, and no admin rights required.

## 🚀 Quick Start

1. In **Discord**, go to **User Settings → Voice & Video**:
   - Set **Output Device** to **`Default`** *(shown as `Default (<device name>)` in the dropdown)*.
   - Set **Input Device** to **`Default`** *(shown as `Default (<device name>)` in the dropdown)*.
2. Run `Cordless.exe`. It sits quietly in the system tray and syncs both defaults on startup.
3. Switch your audio device from the **Windows taskbar** as usual — Discord follows automatically.
4. *(Optional)* Move `Cordless.exe` to a permanent folder, then right-click the tray icon and check **Start with Windows** to launch it automatically on sign-in.

> **Tip:** If Discord stays on the old device during an active call, check **Voice & Video → Audio Subsystem** and ensure it is set to `Standard`.

## Tray Menu

| Item | Description |
| --- | --- |
| **Enabled** | Pause or resume automatic syncing *(default: on)* |
| **Sync Playback** | Mirror default output device *(default: on)* |
| **Sync Recording** | Mirror default input device *(default: on)* |
| **Sync Now** | Immediately check and sync both enabled flows |
| **Start with Windows** | Toggle per-user autostart via `HKCU\...\Run` *(default: off, no admin required)* |
| **Open Log Folder** | Open `%LocalAppData%\Cordless` (settings & rolling log) |
| **Exit** | Unregister Core Audio callbacks and quit cleanly |

## 🛠️ Build & Test

Requires the **.NET 10 SDK** on Windows.

```powershell
# Build & run all unit/smoke tests
dotnet test

# Publish a framework-dependent single-file executable
dotnet publish src/Cordless/Cordless.csproj `
  -c Release -r win-x64 --no-self-contained `
  -p:PublishSingleFile=true -o publish
```

## Technical Notes

- **Core Audio API:** Windows does not provide a public API to *change* default audio endpoints. Like SoundSwitch and EarTrumpet, Cordless uses the undocumented `IPolicyConfig::SetDefaultEndpoint` COM interface (stable across Windows 7–11).
- **Files & Registry:** Settings (`settings.json`) and a bounded rolling log (`cordless.log`) live under `%LocalAppData%\Cordless\`. Autostart writes a quoted executable path to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **SmartScreen:** Unsigned binaries may show a Windows SmartScreen warning if downloaded from GitHub.

## 🙏 Credits

Built by [mochiruntime](https://github.com/mochiruntime) with the assistance of **Antigravity (Gemini Helium)**.

## 📄 License

Released under the [MIT License](LICENSE).
