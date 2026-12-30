![Fluxor: cursor effects for Windows](docs/screenshots/fluxor-logo-banner.png)

# Fluxor 0.3.0

**Layer cursor trails, light and click effects on Windows.** Try a motion in Studio, compare it with your current setup and apply it when it feels right.

[**Download for Windows x64**](https://github.com/Vistores/Fluxor/releases/download/v0.3.0/Fluxor-Setup-v0.3.0.exe) · [Portable ZIP](https://github.com/Vistores/Fluxor/releases/download/v0.3.0/Fluxor-v0.3.0-win-x64.zip) · [itch.io](https://dokzya.itch.io/fluxor) · [Release notes](https://github.com/Vistores/Fluxor/releases/tag/v0.3.0)

![Seven stock effects and the live Silk preview](docs/screenshots/library.png)

## Pick a starting point

![Seven built-in cursor effects in motion, shown as four compositions](docs/screenshots/Fluxor-built-in.gif)

| Effect | What it draws |
| :--- | :--- |
| Silk | A soft ribbon with overlapping strands |
| Frost | A fine trail that sheds ice crystals |
| Brush Trail | A broad stroke with bristled edges |
| Basic | A clean line with an adjustable taper |
| Firefly | Glowing particles that drift behind the pointer |
| Glow | A pool of light around the pointer |
| Ripple | Expanding rings on click |

## Compare the same gesture

Open **Studio**, add a layer and change its color, size or fade time. Move your cursor over the preview to draw, or record a gesture inside the canvas and replay it. **A/B** shows the applied profile on the left and your draft on the right. **Apply** updates the desktop.

![Original and edited Silk trails on the same path](docs/screenshots/studio.png)

## Switch profiles by app

Try **Presentation** for click feedback, **Polar Night** for a cool trail, or **Ember** for sparks over a warm brush stroke. Use **Eco** for a simple 30 FPS target. Each profile can have its own display, target frame rate and application rule.

![Five starting profiles and display settings](docs/screenshots/profiles.png)

## Install or upgrade

- **Windows x64:** run the installer, or extract the entire ZIP and open `Studio\Fluxor.App.exe`. Both downloads include the .NET 10 desktop runtime. Choose just one.
- **Upgrading:** exit any running copy from the tray first. Version 0.3 uses its own settings under `%LOCALAPPDATA%\Fluxor\v0.3.0`. Keep your earlier profiles; this release does not convert legacy `.fluxorprofile` archives or load older plugin APIs.
- **Languages:** English and Ukrainian. Closing the window keeps the effects running in the system tray. Choose **Exit** to stop Fluxor.
- **Overlays:** a hidden system pointer suppresses drawing. Exclusive fullscreen and mixed-DPI setups can behave differently. Frame rates are targets, not guarantees.

## Extend Fluxor

The base download contains **seven effects and no external plugins**. Export one layer as a `.fluxorpack` to share a preset with its assets. A pack depends on the corresponding renderer. For custom drawing, implement [IFluxorPlugin and IEffect](Fluxor.Core/Contract.cs) against Fluxor.Core 0.3 and import the DLL. Only import DLLs you trust: they run inside the application.

### Optional plugin showcase

**Preview only.** Cinnabar, Sakura, Prism Rake, Solar Orbit and Spark Ribbon are separate experiments. Neither their source nor their DLLs are included in this release.

![Separate plugin demos: ink, petals, rainbow strands and an orbit](docs/screenshots/Fluxor-add-ons.gif)

## Build and verify

Windows, .NET 10 SDK and PowerShell 7. Packaging also requires Inno Setup 6.

```powershell
./Build.ps1
dotnet run --project Fluxor.App -c Release
```

The build runs the WPF smoke tests in a temporary profile. Use `./Build.ps1 -Package` in a clean checkout for the self-contained installer, ZIP and SHA-256 checksums in `artifacts/release`. Run `dotnet run --project Fluxor.QA -c Release -- --bench` for local timing measurements.

| Project | Responsibility |
| :--- | :--- |
| [Fluxor.App](Fluxor.App) | WPF library, editor, profiles, import and persistence |
| [Fluxor.Core](Fluxor.Core) | Plugin contracts, cursor history and stroke geometry |
| [Fluxor.Effects](Fluxor.Effects) | Built-in effects |
| [Fluxor.Rendering](Fluxor.Rendering) | Per-monitor overlays and frame scheduling |
| [Fluxor.Platform](Fluxor.Platform) | Windows cursor input and display services |
| [Fluxor.QA](Fluxor.QA) | Rendering checks, UI captures and benchmarks |

Copyright (c) 2026 Dokzya_dev. All rights reserved. This is a public portfolio repository, not an open-source license. See [LICENSE](LICENSE) and [Lucide credits](Fluxor.App/LICENSE).
