# Theme Scheduler

Automatically switches Windows between Light and Dark mode based on sunset. Light mode activates at a configurable morning time (default 8:00 AM), and Dark mode activates at astronomical sunset calculated for your location.

Built by [Double232 Studios](https://github.com/Double232).

## Features

- Astronomical sunset calculation based on latitude/longitude (no API calls needed)
- System tray app with sun/moon icon that reflects current theme
- Auto-detects your location via IP geolocation on first run
- Configurable light mode start time and sunset offset
- Optional "Start with Windows" via registry
- CLI mode for scripting (`theme-scheduler light`, `theme-scheduler dark`)
- Broadcasts `WM_SETTINGCHANGE` so apps update immediately
- Single 50 MB self-contained exe -- no .NET runtime install required

## Install

Download `theme-scheduler.exe` from [Releases](../../releases) and double-click it. On first launch, the settings dialog opens with your auto-detected location. Click **Save** and it sits in your system tray.

Check **Start with Windows** in settings to run automatically at boot.

## Usage

### Tray App (default)

Double-click the exe to launch. The tray icon shows a sun (light mode) or crescent moon (dark mode). Right-click for:

- **Light Mode / Dark Mode** -- switch immediately
- **Settings...** -- configure location and schedule
- **Exit** -- close the tray app (theme stays as-is until next launch)

### CLI

```
theme-scheduler light    # switch to Light mode
theme-scheduler dark     # switch to Dark mode
theme-scheduler auto     # apply correct mode for current time
theme-scheduler status   # show current config and state
theme-scheduler help     # show commands
```

## Configuration

Config is stored at `%APPDATA%\ThemeScheduler\config.json`:

```json
{
  "latitude": 26.3683,
  "longitude": -80.1289,
  "light_mode_hour": 8,
  "light_mode_minute": 0,
  "sunset_offset_minutes": 0
}
```

| Field | Description |
|---|---|
| `latitude` / `longitude` | Your location for sunset calculation |
| `light_mode_hour` / `light_mode_minute` | When to switch to Light mode |
| `sunset_offset_minutes` | Delay dark mode by N minutes after sunset (e.g. 20 for civil twilight) |

## How It Works

The app calculates sunset using the astronomical hour-angle formula:

```
cos(H) = -tan(latitude) * tan(solar_declination)
```

This is accurate to ~10 minutes for non-polar latitudes. A 60-second timer checks the current time against the light/dark boundaries and flips the Windows theme via the registry keys `AppsUseLightTheme` and `SystemUsesLightTheme` under `HKCU\...\Themes\Personalize`.

## Build from Source

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download) (or later).

```bash
cd ThemeScheduler
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

Output: `bin/Release/net10.0-windows/win-x64/publish/theme-scheduler.exe`

## License

MIT Non-Commercial -- free to use, modify, and share, but not for commercial distribution. See [LICENSE](LICENSE).
