<p align="center">
  <img src="assets/ShortcutLauncher.png" alt="Shortcut Launcher Icon" width="96" />
</p>

<h1 align="center">Shortcut Launcher</h1>

<p align="center">
  A fast, lightweight native Windows desktop launcher for <strong>Website Links</strong> (with per-profile Chromium browser detection) and <strong>Local Apps / Files</strong>, summoned anywhere with <code>Ctrl + E</code> and launched with <code>Ctrl + 1</code> to <code>Ctrl + 99</code>.
</p>

<p align="center">
  <img src="assets/screenshot.png" alt="Shortcut Launcher Screenshot" width="760" />
</p>

---

## Features

- **Global Hotkey (`Ctrl + E`)**: Summon or hide Shortcut Launcher from anywhere in Windows. Lives quietly in the system tray when hidden.
- **Website Links & Local Apps (`LINK` / `APP`)**:
  - **Website Links**: Launch any URL inside a specific browser and profile. Every shortcut clearly shows **`LINK`** or **`APP`**, with quick **`All` / `Links` / `Apps`** filter pills.
  - **Local Apps & Files**: Launch `.exe` programs, `.lnk` shortcuts, `.bat`/`.cmd` scripts, or folders with optional launch arguments, or pick directly from Start Menu / Desktop / portable app folders.
- **Instant Keyboard Launch (`Ctrl + 1` to `Ctrl + 99`)**:
  - **Single-digit shortcuts (`1`–`9`)**: Launch immediately on key press if no two-digit shortcut shares that prefix (e.g., `10`–`19`).
  - **Two-digit shortcuts (`10`–`99`) & shared prefixes (e.g., `#1` and `#11` together)**:
    - Hold `Ctrl` and press both digits (e.g., `Ctrl + 1`, `1`) to launch **`#11`** immediately.
    - Release `Ctrl` (or press `Enter` / `Space`, or wait ~1.8s) after pressing `Ctrl + 1` to launch **`#1`**.
    - Matching shortcuts (`#1` and `#10`–`#19`) highlight live in the launcher and HUD while typing the chord.
- **Multi-Chromium Browser & Profile Detection**:
  - Automatically detects installed and portable Chromium browsers and their profiles:
    - **Google Chrome** (Stable, Beta, Canary)
    - **ungoogled-chromium** / **Chromium** (including portable paths such as `C:\portapps\...` and `User Data\Last Browser`)
    - **Microsoft Edge**
    - **Brave**
    - **Vivaldi**
    - **Opera** / **Opera GX**
    - **Thorium**
  - Accepts profile folder paths, `.lnk` shortcuts, `--profile-directory` / `--user-data-dir` flags, or friendly profile names.
- **Three Display Modes (`Ctrl + Tab` or Header Switcher)**:
  1. **Icon**: Medium cards showing the shortcut icon, `LINK`/`APP` badge, URL/path, and browser profile.
  2. **Thumbnail**: Larger cards with a custom thumbnail banner or a larger centered icon.
  3. **Simple Name**: Compact name-only list rows with no icons or thumbnails.
- **Hide Icons & Thumbnails Anytime (`Ctrl + I`)**:
  - Toggle **`Icons: On / Off`** right from the header (or in Settings) to disable icons and thumbnails across the full shortcut list.
- **Auto & Custom Icons + Thumbnails**:
  - Automatically extracts `.exe`/`.lnk` icons for Apps and fetches/caches website favicons for Links.
  - Optionally pick custom icon or thumbnail images per shortcut.
- **Full Screen & Normal Window Mode (`F11`)**:
  - Switch seamlessly between a centered **Normal Window** and **Full Screen** via the header button, `F11`, `Ctrl + Shift + F`, or double-clicking the header bar.
- **Start with Windows & Portable Config**:
  - Optional sign-in startup (`--minimized` to tray) in Settings.
  - Stores shortcuts in `cards.json` beside the executable (or `%LocalAppData%\ShortcutLauncher\cards.json` when installed in a read-only directory).
- **Windows Installer (`ShortcutLauncherSetup.exe`)**:
  - One-click dark-themed Windows installer with Desktop shortcut, Start Menu shortcut, Windows Startup option, and full **Apps & Features** uninstaller support.

---

## Installation

### Option 1: Windows Installer (Recommended)
1. Download **`ShortcutLauncherSetup.exe`** from the [Releases](../../releases) page (or root of this repository).
2. Run **`ShortcutLauncherSetup.exe`**.
3. Choose your install directory (defaults to `%LocalAppData%\Programs\ShortcutLauncher`, no admin rights required), shortcuts, and startup option, then click **Install Shortcut Launcher**.
4. You can uninstall anytime from **Windows Settings → Apps → Installed apps → Shortcut Launcher**.

### Option 2: Portable Executable
1. Download **`ShortcutLauncher.exe`**.
2. Place it in any folder and double-click to run (it creates `cards.json` beside itself).

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl + E` | Summon or hide Shortcut Launcher globally from anywhere in Windows |
| `Ctrl + 1` .. `Ctrl + 99` | Launch shortcut `#1`–`#99` (keep `Ctrl` held for 2-digit numbers; release `Ctrl` or press `Enter` for 1-digit when 2-digit shares prefix) |
| `Ctrl + Tab` | Cycle display mode: **Icon** → **Thumbnail** → **Simple Name** |
| `Ctrl + I` | Toggle **Icons: On / Off** (enable/disable icons & thumbnails in the list) |
| `F11` or `Ctrl + Shift + F` | Toggle **Full Screen** / **Normal Window** |
| `Ctrl + N` | Add a new Link or App shortcut |
| `Ctrl + F` | Focus the search/filter bar |
| `Esc` | Cancel chord / exit Full Screen / hide launcher to system tray |

---

## Build from Source

Requires only Windows with built-in **.NET Framework 4.x** (`csc.exe` — no external SDK or Visual Studio required):

```bat
build.bat
```

This compiles both:
- `ShortcutLauncher.exe` (standalone portable app with embedded icon)
- `ShortcutLauncherSetup.exe` (standalone Windows installer & uninstaller)

---

## Project Structure

```text
├── assets/
│   ├── screenshot.png            # Application screenshot for README
│   ├── ShortcutLauncher.ico      # Multi-resolution Windows app icon
│   └── ShortcutLauncher.png      # Embedded app icon image
├── installer/
│   └── InstallerProgram.cs       # Self-contained WPF Windows installer & uninstaller
├── src/
│   ├── AppIcon.cs                # Embedded icon loader for window & system tray
│   ├── CardEditorDialog.cs       # Add/Edit dialog for Links, Apps, icons, thumbnails & profiles
│   ├── ChromeLauncher.cs         # Multi-Chromium browser/profile detector & launcher
│   ├── ConfigStore.cs            # JSON persistence (cards.json)
│   ├── HotkeyManager.cs          # Global Ctrl+E hotkey & Windows Startup registry manager
│   ├── IconService.cs            # App icon extraction, favicon cache, & thumbnail loader
│   ├── MainWindow.cs             # Main launcher UI, 3 display views, chord engine & fullscreen
│   ├── Models.cs                 # AppConfig, LauncherCard, DetectedBrowser models
│   ├── Program.cs                # Single-instance entry point
│   ├── SettingsDialog.cs         # Settings & detected Chromium browsers overview
│   └── UiHelpers.cs              # Shared WPF dark-theme UI helpers
├── build.bat                     # Compiles ShortcutLauncher.exe & ShortcutLauncherSetup.exe
└── README.md
```
