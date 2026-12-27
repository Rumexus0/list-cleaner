<p align="center">
  <img src="assets/banner.jpg" alt="List Cleaner Banner" width="100%" />
</p>

# List Cleaner

A lightweight, open-source Windows standby memory monitor and cleaner written in pure C# (.NET Framework 4.x / WPF) with zero external dependencies.

Inspired by the workflow of **ISLC (Intelligent Standby List Cleaner)**, featuring a redesigned modern dashboard UI.

## Features

- **Real-time Memory Telemetry** — Displays Total Memory, Available Memory, Standby List size, Free Memory, and Page File usage.
- **Automatic Standby List Purge** — Purges the Windows standby list via `NtSetSystemInformation` when `Standby List >= threshold` **and** `Free Memory <= threshold`.
- **Custom Timer Resolution** — Optional high-precision timer resolution control via `NtSetTimerResolution` / `NtQueryTimerResolution` with live `CUR` / `MIN` / `MAX` readouts.
- **Process Exclusion List** — Automatically pauses purging while specified applications or games are running.
- **Global Purge Hotkey** — Configurable keyboard shortcut to purge the standby list on demand.
- **System Tray & Auto-Start** — Minimize to system tray, optional Always-on-Top pin, and Task Scheduler integration for launching at logon.
- **Dark & Light Themes** — Instant theme switching with Windows DWM dark title bar support.
- **Zero Dependencies** — Compiles into a single ~60 KB native x64 executable using Windows' built-in `csc.exe`.

## Command Line Arguments

| Flag | Description |
| :--- | :--- |
| `-minimized` | Start minimized to the system tray and auto-start monitoring |
| `-polling <ms>` | Override the memory polling rate (in milliseconds) |
| `-listsize <mb>` | Purge standby list when list size is at least this value (MB) |
| `-freememory <mb>` | Purge standby list when free memory is lower than this value (MB) |
| `-runonce` | Poll once, purge if thresholds match, and exit |
| `-purge` | Immediately purge the standby list and exit (works even if already running via IPC) |

> `-listsize` and `-freememory` work as a pair. If both are not provided, values from `config.json` are used.

Example:

```powershell
"List Cleaner.exe" -minimized -polling 500 -listsize 1024 -freememory 1024
```

## Build from Source

No Visual Studio or NuGet packages required — just Windows with .NET Framework 4.x:

```powershell
.\build.ps1
```

This compiles `src/*.cs` into `List Cleaner.exe` using `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.

## Requirements

- Windows 10 / 11 (x64)
- .NET Framework 4.x (pre-installed on Windows)
- Administrator privileges (required by Windows for `SeProfileSingleProcessPrivilege` / `NtSetSystemInformation`)

## Disclaimer

This is an independent open-source implementation written from scratch for educational and utility purposes. It is not affiliated with or endorsed by Wagnardsoft / ISLC.

## License

[MIT](LICENSE)
