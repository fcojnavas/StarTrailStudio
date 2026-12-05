# StarTrail Studio

[Español](README.es.md) · [User guide](docs/USER_GUIDE.en.md)

A Windows desktop application for developing night-sky photographs, stacking star trails, reviewing aircraft and satellite trails, and exporting timelapse videos. The interface and offline manual are available in English and Spanish.

![StarTrail Studio](docs/manual-assets/workspace.en.jpg)

Features include non-destructive development, sky and ground masks, regional stacking, comet effects, trail detection and correction, gap filling, light-pollution reduction and sky noise reduction. Projects use `.stproj`; output supports JPEG, PNG, TIFF, H.264 MP4 and image sequences.

## Project status and AI-assisted development

StarTrail Studio is a personal, experimental project. Its code has been developed almost entirely with the assistance of ChatGPT AI. The author started this project with no prior experience in Windows application development, as an exercise in learning and exploring what could be built with these tools.

The application still needs substantial development and extensive testing with real photographic sequences and different stacking scenarios. Automated tests cover specific cases; they do not establish that every combination of photographs, settings and processing methods produces correct results. Treat the application as experimental, inspect its output and keep backups of your original photographs.

## Download 0.1.0 (pre-release)

- [Windows 11 x64 installer](https://github.com/fcojnavas/StarTrailStudio/releases/download/v0.1.0/StarTrailStudio-0.1.0-Setup.exe)
- [Release notes and SHA256 checksums](https://github.com/fcojnavas/StarTrailStudio/releases/tag/v0.1.0)

The installer includes .NET and the offline manuals in English and Spanish. Administrator permissions are required. This experimental pre-release is not digitally signed and has not been tested for installation, upgrade or uninstallation in a clean environment.

## Requirements

- Windows 11 x64 for the distributed application.
- .NET SDK 10.0.202 or a compatible patch selected by `global.json` for development.
- PowerShell 7 for documentation and packaging scripts; NuGet access for the initial restore.
- Inno Setup 6 only for building the installer; ImageMagick only for regenerating icons.

The regular development build needs the .NET 10 Desktop Runtime. The installer script creates a self-contained application. RAW decoding uses the bundled Windows x64 LibRaw library.

## Build and run

Run from the repository root on Windows:

```powershell
dotnet build src/StarTrailStudio.App/StarTrailStudio.App.csproj -c Release
dotnet run --project src/StarTrailStudio.App/StarTrailStudio.App.csproj -c Release --no-build
```

Keep the executable together with its DLLs, resources and `docs` folder.

## Tests

Tests use a console regression runner, rather than a `dotnet test` project:

```powershell
dotnet build tests/StarTrailStudio.Tests/StarTrailStudio.Tests.csproj -c Release
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll
```

For a small end-to-end image check:

```powershell
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter 'PNG files decode'
```

The default regression run includes WPF checks and should run in an interactive Windows session. Tests generate temporary synthetic fixtures. Optional sample-review commands in technical notes require your own photographs; photographic sample sequences and historical processing artifacts are not included.

## Documentation and packaging

- [English manual](docs/USER_GUIDE.en.md) and [Spanish manual](docs/GUIA_USUARIO.es.md).
- Open `docs/USER_GUIDE.en.html` or `docs/GUIA_USUARIO.es.html` for the offline HTML manual, keeping the adjacent assets and topic pages together.
- Run `./tools/Generate-UserGuides.ps1` after editing manual sources.
- Run `./tools/Export-UserDocumentation.ps1` to validate HTML references and create an offline manual ZIP.
- See [installer instructions](installer/README.md), [quality checks](docs/code-quality.md), [RAW processing](docs/develop-and-raw.md), and [timelapse and stacking](docs/timelapse-and-processing.md).

## Structure

| Directory | Purpose |
| --- | --- |
| `src/StarTrailStudio.App` | WPF interface, localization and Windows integration |
| `src/StarTrailStudio.Core` | Models and shared contracts |
| `src/StarTrailStudio.Imaging` | Image buffers and operations |
| `src/StarTrailStudio.Infrastructure` | Persistence and infrastructure |
| `src/StarTrailStudio.Processing` | Processing pipelines |
| `tests` | Regression runner and synthetic fixtures |
| `docs` | Offline manuals, assets and technical notes |
| `tools` | App packaging, manual generation and icon utilities |
| `installer` | Inno Setup sources |

## Limitations

Review automatically detected trails before applying corrections. Classification is approximate; faint or overlapping trails may remain, and corrections can affect stars at crossings. Temporal correction needs neighboring frames. Registration supports small translations rather than rotation or perspective changes. Consult the manuals for RAW support, precision and processing limits. Keep backups of original photographs.

## Third-party components and licensing

LibRaw 0.22.3 is bundled unmodified with its copyright, licenses and corresponding upstream source distribution; see [LibRaw notices](src/StarTrailStudio.App/Resources/LibRaw/README.md). Preserve these files when redistributing it.

The application's own code is distributed under the [MIT License](LICENSE), copyright (c) 2026 Elessar. Third-party components retain their own licenses. In particular, the bundled LibRaw library remains under CDDL 1.0; the MIT License does not replace its license, copyright notices or source-distribution requirements.
