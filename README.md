# Cordless

Lightweight Windows system tray utility that automatically mirrors your selected **Default Audio Device** (`eConsole`) to your **Default Communication Device** (`eCommunications`), so apps like Discord follow your Windows taskbar sound switcher automatically.

## Why?

Windows keeps two separate default audio roles:

1. **Default Device** — changed when you pick speakers, headphones, or a microphone from the Windows taskbar or Sound settings.
2. **Default Communication Device** — used by Discord (and similar VoIP apps) when their audio device is set to **`Default`**.

Because the Windows taskbar only updates the *Default Device*, Discord can stay stuck on the previous headset or microphone. Cordless listens for Windows default device changes and mirrors them to the *Default Communication Device*.

## Setup

1. In Discord, open **User Settings → Voice & Video**:
   - Set **Output Device** to **`Default`**.
   - Set **Input Device** to **`Default`**.
2. Run **Cordless**. It lives quietly in the Windows system tray and automatically syncs both playback and recording devices whenever you switch them in Windows.

## Tray Menu

- **Enabled** — Pause or resume automatic syncing (default: on).
- **Sync Playback** — Mirror default output device (default: on).
- **Sync Recording** — Mirror default microphone (default: on).
- **Sync Now** — Immediately check and sync both enabled flows.
- **Start with Windows** — Toggle per-user autostart via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (no admin required).
- **Open Log Folder** — Open `%LocalAppData%\Cordless`.
- **Exit** — Unregister notifications and quit cleanly.

## Build & Test

Requires the **.NET 10 SDK** on Windows.

```powershell
dotnet build
dotnet test
dotnet publish src/Cordless/Cordless.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -o publish
```

## Notes

- Zero third-party runtime dependencies (uses direct Windows Core Audio COM interop).
- Uses the undocumented `IPolicyConfig::SetDefaultEndpoint` COM interface (stable across Windows 7–11) because Windows does not expose a public API to change default audio endpoints.
- Unsigned executables may trigger a Windows SmartScreen warning.
