# Floating Clock Overlay — Windows

A native Windows port of the always-on-top clock overlay, built with C# / WPF
(no Electron, no web wrapper).

## Features

A from-scratch WPF implementation with the same features as the macOS app
(AppKit code can't run on Windows, so each part is re-implemented):

- Borderless, transparent, always-on-top clock; drag to move, drag an edge to resize
- Click-through toggle (`Ctrl+Alt+C`), using `WS_EX_TRANSPARENT`
- 15 themes: Transparent, Glass, Dark, Light, Neon, Minimal, Custom, live Weather,
  and the animated pop-culture themes (Toy Story, F1 with team picker, Naruto,
  Weathering, Your Name, Frozen, One Piece)
- Clock, Timer and Stopwatch (with laps) modes; tray notification when a timer ends
- Fonts, weight, size, letter spacing, window opacity, accent and custom colors
- Size presets, Full Screen (tray › Size), and custom sizes
- Adaptive color, Show on All Displays, burn-in drift, DVD bounce
- Launch at Login, clock language with native digits, in-app updater
- Settings window with the same Clock / Look / Window / General tabs as the Mac

The Glass theme can't blur the desktop like macOS does, so it uses a tint
instead. The Weather theme uses Windows location when allowed (Toronto
otherwise). Settings text reuses the Mac app's `*.lproj/Localizable.strings`
translations, which are embedded at build time.

## Building

Requires Windows with the .NET 8 SDK (WPF only builds on Windows — it cannot
be compiled from macOS or Linux).

```powershell
dotnet build FloatingClockOverlay-Windows\FloatingClockOverlay.sln -c Release
```

To produce a single-file `.exe`:

```powershell
dotnet publish FloatingClockOverlay-Windows\FloatingClockOverlay\FloatingClockOverlay.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

## CI build

Pushing changes under `FloatingClockOverlay-Windows/` to `main` triggers
[`.github/workflows/windows-build.yml`](../.github/workflows/windows-build.yml),
which builds a self-contained `win-x64` executable on a `windows-latest`
GitHub Actions runner and uploads it as a workflow artifact.
