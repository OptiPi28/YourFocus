# Your Focus

**Close distracting apps during your focus time — and get them back automatically afterwards.**

Your Focus shows your running apps as a tile grid. Pick the ones that distract you, set a
duration on the round time dial, hit *Start focus* — the selected apps are closed (in
parallel), and while focus is active Your Focus can block them from being restarted and
reopens them automatically when your focus time ends.

Both versions share the same dark, gradient-accented design with a glassmorphism UI and a
270° time dial.

| macOS (Swift / AppKit) | Windows (C# / WPF, .NET 8) |
|---|---|
| ![macOS screenshot](docs/screenshot-macos.png) | ![Windows screenshot](docs/screenshot-windows.png) |

## Features

- 🎛 Round 270° time dial + quick-duration chips (15/25/45/50/90 min, custom on macOS)
- 🧩 Live grid of running apps with their real icons — select which ones to close
- ⏳ Spinner + status while apps are being closed (closing runs in parallel, off the UI thread)
- 🚫 Optional: block closed apps from being restarted during focus
- 🔁 Optional: reopen the apps automatically when focus ends
- 🧰 Menu-bar (macOS) / system-tray (Windows) control: start, end, window, quit
- 🔔 Notifications on start/end and when a blocked app tries to restart

## Downloads

Grab the latest builds from the [Releases page](../../releases):

| File | Platform | Notes |
|---|---|---|
| `YourFocus_1.0.dmg` | macOS 13+ (Apple Silicon) | Signed with Developer ID, notarized by Apple — opens without warnings |
| `YourFocus_Setup_1.0.exe` | Windows 10/11 (x64) | Inno Setup installer; free build, not code-signed → on first run Windows SmartScreen may show *“More info” → “Run anyway”* |

## Repository layout

```
macos/     Swift/AppKit source (main.swift, icon generator, Info.plist template)
windows/   WPF/.NET 8 source (XAML UI, focus engine, app store, Inno Setup script)
docs/      Screenshots
```

## Building

### macOS

Requires Xcode command-line tools (no Xcode project needed):

```sh
swiftc -O src/main.swift -o YourFocus.app/Contents/MacOS/YourFocus
# icon: swiftc -O src/genicon.swift && run it, then:
# iconutil -c icns AppIcon.icon -o YourFocus.app/Contents/Resources/AppIcon.icns
```

### Windows

Requires the .NET 8 SDK:

```cmd
dotnet publish FokusZeit.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

Installer: `installer/YourFocus.iss` with [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`ISCC installer/YourFocus.iss`).

## Notes

- Settings are stored in `UserDefaults` (macOS) / `%APPDATA%\YourFocus\config.json` (Windows).
- The bundle identifiers (`com.rehaag.fokuszeit`) and installer App-ID are kept from the
  earlier *FokusZeit* name, so upgrading keeps your settings.

© 2026 Tom Rehaag
