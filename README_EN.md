<div align="center">
  <img src="Assets/halo-icon.png" alt="Halo / 光屿" width="116" height="116" />
  <h1>Halo · 光屿</h1>
  <p><strong>A cozy, lightweight Windows 10/11 focus-dimming utility (inspired by macOS HazeOver)</strong></p>
  <p>Automatically dims inactive windows and background monitors with smooth animations, featuring Cream Journal &amp; Classic Dark dual themes.</p>
  <p>
    <a href="https://github.com/OOaa-eeaa/Halo/releases/latest">
      <img src="https://img.shields.io/github/v/release/OOaa-eeaa/Halo?label=Download&color=FCD985&style=flat-square" alt="Latest Release" />
    </a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square" alt=".NET 8" />
    <img src="https://img.shields.io/badge/Language-%E7%AE%80%E4%BD%93%E4%B8%AD%E6%96%87%20%7C%20English-60CDFF?style=flat-square" alt="Bilingual" />
    <a href="LICENSE">
      <img src="https://img.shields.io/badge/License-MIT-green?style=flat-square" alt="MIT License" />
    </a>
  </p>
  <p><a href="README.md">简体中文</a> &nbsp;|&nbsp; <strong>English</strong></p>
</div>

---

## Quick Download

Head to the **[Releases Page](https://github.com/OOaa-eeaa/Halo/releases/latest)** to download a portable single-file executable:

| Edition | File | Size | Notes |
| --- | --- | --- | --- |
| **Standalone (Recommended)** | [`Halo-win-x64-standalone.exe`](https://github.com/OOaa-eeaa/Halo/releases/latest/download/Halo-win-x64-standalone.exe) | ~69 MB | Bundles .NET 8 Desktop Runtime — double-click and run on any Windows 10/11 PC |
| **Lite Single-File** | [`Halo.exe`](https://github.com/OOaa-eeaa/Halo/releases/latest/download/Halo.exe) | ~0.7 MB | Ultra-compact; requires [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |

---

## Preview

<div align="center">
  <img src="Assets/preview-card.png" alt="Halo Main Control Card (Cream Theme)" width="290" />
  &nbsp;&nbsp;
  <img src="Assets/preview-settings.png" alt="Halo Frameless Settings (Dual-Theme Hot-Switching)" width="440" />
</div>

---

## Features

### 1. Click-Through Dimming Engine & Visuals
- **Zero-Interference Overlays**: Tracks foreground focus via `SetWinEventHook` and renders overlays with `WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE` — 100% click-through, never steals focus, and never shows up in the taskbar or `Alt+Tab`.
- **Smooth Fade Animations**: Choose from 3 transition speeds (Fast `100ms` / Standard `180ms` / Smooth `280ms`). Closing or minimizing the top window automatically hands off highlight to the next visible window underneath (or fades out cleanly to the desktop).
- **Flexible Highlight Modes**:
  - **Single**: Highlights only the active window while automatically protecting parent-child dialogs (`GW_OWNER`) and transient popups (such as WPS/Qt filter dropdowns).
  - **Last 2 (Side-by-Side)**: Keeps the 2 most recently active windows bright across different apps (great for browser/PDF + VS Code/Word).
  - **Same App**: Keeps all visible windows of the active process bright and groups sandwiched windows cleanly.
  - **Pin Window**: Press `Ctrl + Alt + P` to pin/unpin any window to stay bright across apps.
- **Tints & Atmosphere**:
  - 4 atmosphere cards (🌙 Goodnight / 🕯️ Warm Study / 🫐 Blueberry / 🎨 Custom) + up to **8 saved custom color swatches** (full-gamut 2D H×S spectrum + dynamic brightness bar + live background preview; left-click to apply, right-click to remove).
  - **Follow Windows Light/Dark Theme**: Automatically switches between separate Day and Night presets.
  - **Subtle Background Blur**: Optional DWM blur via `SetWindowCompositionAttribute`.

### 2. Multi-Monitor & Per-Monitor DPI v2
- **Global Focus (Default)**: Highlights the active window(s) and dims all other monitors.
- **Independent per Monitor**: Each monitor keeps its own most recently active window bright.
- **Primary Monitor Only**: Applies dimming only to the primary display.

### 3. Fast Dimming, Gestures & Custom Shortcuts

| Default Shortcut | Action |
| --- | --- |
| `Ctrl + Alt + D` | Toggle dimming on/off |
| `Ctrl + Alt + Space` | **Hold to Peek**: temporarily fades out while held; restores immediately on release |
| `Ctrl + Alt + P` | **Pin / Unpin Window**: keep a window bright across apps |
| `Ctrl + Alt + Wheel / Two-Finger Scroll` | Smoothly adjust dim intensity (`0% ~ 95%`, `5%` or `10%` steps) with a floating pill HUD |

> Every global shortcut can be re-recorded in **Settings → Shortcuts** with visual keycap badges.

### 4. Smart Protection & Reliability
- **Hide in Screenshots & Screen Sharing (On by default)**: Uses Windows 10 2004+ `SetWindowDisplayAffinity (WDA_EXCLUDEFROMCAPTURE)` so the dim curtain stays visible to your eyes while remaining completely invisible to OBS, Teams, Zoom, and screenshot tools.
- **Two-Rule Whitelist**:
  - **Pause When Focused**: Automatically pauses dimming for games, fullscreen media, or capture tools (plus one-click "Ignore Recent App" in the tray menu).
  - **Always Stay Bright**: Keeps specified apps bright even when inactive (great for sticky notes, PureRef, desktop lyrics, or picture-in-picture windows).
- **Optional Taskbar Dimming**: Softly dims the Windows taskbar for distraction-free reading/writing while keeping all taskbar clicks 100% pass-through.
- **Sleep / Lock Self-Healing**: Listens to `PowerModeChanged` and `SessionSwitch` to automatically re-sync monitors, Z-order, and low-level hooks after wake or unlock.
- **Drag Auto-Fade & Fullscreen Auto-Pause**: Smoothly fades out when dragging windows or files (with an `I-Beam` cursor guard to avoid false triggers during text selection), and auto-pauses during fullscreen videos, games, or slideshows.

### 5. Dual-Theme Hot-Switching & Bilingual UI
- **Instant Dual-Theme Switching (No Restart)**: Switch live between **Cream Halo** (warm journal aesthetic, default) and **Classic Minimal** (crisp dark Win11 Fluent) via visual preview cards in Settings.
- Frameless rounded control card, Dynamic Island-style HUD pill, 3-tab settings window, full-gamut color picker, and custom WPF tray context menu.
- Live **English / 简体中文** switching (auto-follows system language), launch at startup, debounced JSON config persistence, and one-click JSON export/import.

---

## Security & Transparency

- **100% Local & Offline**: Halo makes **zero network requests**, collects no telemetry, and only reads/writes `%LocalAppData%\Halo\settings.json` (plus an optional current-user Startup registry entry).
- **Transparent Cloud Builds**: All binaries in GitHub Releases are built and unit-tested directly from this public repository by [GitHub Actions](.github/workflows/build-and-release.yml), accompanied by `SHA256SUMS.txt`.
- **Windows SmartScreen Notice**: Because this is an independent open-source project without a commercial code-signing certificate, Windows SmartScreen may show a warning on first run. You can inspect the source and build locally anytime via `dotnet build` or `publish.ps1`.

---

## Build & Publish

Requires Windows 10/11 + **.NET 8 Desktop SDK**:

```powershell
# Run in Debug mode
dotnet run --project Halo.csproj

# Run Unit Tests
dotnet test Halo.sln -c Release

# Publish Lite single-file Halo.exe (~0.7 MB)
powershell -ExecutionPolicy Bypass -File .\publish.ps1

# Publish Standalone self-contained Halo.exe (~69 MB, no .NET runtime required)
powershell -ExecutionPolicy Bypass -File .\publish.ps1 -SelfContained
```

---

## Project Structure

```text
Halo/
├── .github/workflows/build-and-release.yml  # GitHub Actions CI/CD, unit tests & dual-edition releases
├── Assets/                                  # Multi-res Halo.ico, halo-icon.png & UI preview PNGs
├── Core/                                    # DimmingEngine, WindowEventListener, WindowInspector, MonitorManager, FullscreenDetector, InputHookManager
├── Models/                                  # AppSettings, HotkeyBinding, MonitorInfo, Enums
├── Native/                                  # Win32 / DWM / DisplayAffinity P/Invoke & styling helpers
├── Resources/                               # Strings.zh-CN.xaml, Strings.en-US.xaml, Themes/CreamTheme.xaml & ClassicTheme.xaml
├── Services/                                # LocalizationService, SettingsService, StartupService, ThemeManager, ThemeService, TrayIconService
├── Views/                                   # DimOverlayWindow, TrayPopupWindow, SettingsWindow, ColorPickerDialog, HudOverlayWindow, TrayContextMenuWindow
├── Halo.Tests/                              # xUnit automated test suite
├── App.xaml / App.xaml.cs                   # Single-instance mutex, wake/unlock recovery & app lifecycle
├── Halo.csproj / Halo.sln                   # .NET 8 WPF project & solution
├── app.manifest                             # Per-Monitor DPI Aware v2 manifest
├── publish.ps1                              # Single-file publish helper (Lite / Standalone)
└── LICENSE                                  # MIT License
```

---

## License

Released under the [MIT License](LICENSE).
