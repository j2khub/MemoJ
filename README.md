<p align="center"><img src="src/MemoJ/Assets/MemoJ_preview.png" width="96" alt="MemoJ icon"></p>

<h1 align="center">MemoJ</h1>

<p align="center"><b>Lightweight sticky notes that live on your Windows desktop.</b><br>
Always on top, plain Markdown files on disk, no account, no cloud.</p>

<p align="center">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white">
  <img alt=".NET 8 WPF" src="https://img.shields.io/badge/.NET%208-WPF-512BD4?logo=dotnet&logoColor=white">
  <img alt="No dependencies" src="https://img.shields.io/badge/NuGet%20dependencies-0-2ea44f">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

<p align="center"><b>English</b> · <a href="README.ko.md">한국어</a> · <a href="README.ja.md">日本語</a> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center"><img src="docs/images/hero.png" width="860" alt="MemoJ sticky notes on the desktop: checklists, Markdown formatting, a reminder and a collapsed note"></p>

## Why MemoJ

Writing something down should not mean switching apps. MemoJ keeps small notes on the desktop, starts with Windows and stays out of the way.

- **Light**: about 60–70 MB of memory with a desktop full of notes. The first build used 439 MB, and it now starts at 57 MB (see [How it stays light](#how-it-stays-light)).
- **Yours**: every note is a `.md` file next to the app. Copy the `data` folder and your notes move with it.
- **Quick**: type `[ ]` and it becomes a checkbox. Click a formatted note and you are editing it at that line.

## Features

| Feature | What it does |
|---|---|
| **Desktop notes** | Always on top, color palette, opacity, collapse to the title bar, edge snapping |
| **Text and checklists** | `[ ]` turns into a checkbox, click to tick it |
| **Markdown view** | Headings, bold, lists, checkboxes, `code`, strikethrough and links are rendered while you are not editing |
| **Reminders** | Per-note reminder, once or repeating daily, weekly or monthly |
| **Note manager** | Card or list view, color filter, search, trash with restore, backup and restore |
| **App-only scaling** | Make MemoJ 100 / 110 / 125 / 150% without touching the Windows scale setting |
| **Themes** | Follow Windows, light or dark |
| **Small comforts** | Per-note text size (Ctrl + wheel), global hotkeys you choose, Ctrl + click to open links, tray icon, start with Windows |
| **Multi-monitor memory** | Notes go back to where you left them for each monitor layout, for example laptop alone versus docked |
| **Crash recovery** | A small watchdog process restarts MemoJ after an unexpected exit, and ignores normal Windows shutdowns |

## Screenshots

<table>
  <tr>
    <td width="50%"><img src="docs/images/manager_light.png" alt="Note manager in the light theme, card view with color filter"></td>
    <td width="50%"><img src="docs/images/manager_dark.png" alt="Note manager in the dark theme"></td>
  </tr>
  <tr>
    <td align="center">Note manager, light theme</td>
    <td align="center">Dark theme</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/images/settings.png" alt="Settings: start with Windows, Markdown view, theme and app-only scale"></td>
  </tr>
  <tr>
    <td colspan="2" align="center">Settings, including the app-only scale</td>
  </tr>
</table>

> The interface is currently in Korean. Note contents can be in any language.

## Your notes are plain files

Notes are saved in `data/notes/` next to `MemoJ.exe`, one Markdown file per note with a small YAML header (shortened here):

```markdown
---
id: s3shop
color: "#FFD1DC"
x: 670
y: 70
w: 255
h: 250
alwaysOnTop: true
reminderAt: 2026-12-10T18:30:00+09:00
---
Groceries
- [ ] Oat milk
- [x] Apples
```

Settings live in `data/settings.json`. There is no account, sync or telemetry.

## Install

Windows 10 or 11.

| Build | Size | Requirement |
|---|---|---|
| Self-contained | about 70 MB | none, just run `MemoJ.exe` |
| Lightweight | about 0.5 MB | [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |

Build either one from source as shown below. The executable is not code-signed, so SmartScreen may warn you on first launch (More info → Run anyway).

## Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
# Development build. Uses data/ at the repository root and can run next to an installed copy.
dotnet build src\MemoJ\MemoJ.csproj -c Debug

# Self-contained single exe
dotnet publish src\MemoJ\MemoJ.csproj -c Release

# Lightweight single exe (needs the .NET 8 Desktop Runtime)
dotnet publish src\MemoJ\MemoJ.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=false -o publish
```

MemoJ uses WPF plus WinForms for the tray icon. It has no NuGet packages.

## How it stays light

A first build used about 439 MB of memory. Profiling showed that the cause was not the notes. With hardware rendering, WPF mapped a render buffer of about 61 MB per monitor on an integrated GPU, so the cost grew with every screen attached. Sticky notes are static UI, so MemoJ switches the process to software rendering (`RenderOptions.ProcessRenderMode = SoftwareOnly`). Memory dropped to 57 MB at startup with no visible difference. Drop shadows and translucent backgrounds were left out for the same reason.

The crash watchdog exists because of a known WPF bug: Korean IME (TSF) text queries can trigger a `FailFast` inside `TextBoxView` ([dotnet/wpf#11460](https://github.com/dotnet/wpf/issues/11460)). The app cannot catch it, so a separate 5 MB process restarts MemoJ instead. Autosave runs 600 ms after you stop typing, so a crash loses at most that much input.

## Project documents

Written in Korean.

- [RELEASE_NOTES.md](RELEASE_NOTES.md): changes per version
- [PRD.md](PRD.md): product requirements
- [changelog/](changelog/): dated development log

## License

[MIT](LICENSE) © 2026 Jacob
