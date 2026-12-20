# Troubleshooting a first run

[Setup](GETTING_STARTED.md) · [Test scopes](TESTING.md)

| What you see | Check next |
| --- | --- |
| No compatible SDK | Run `dotnet --list-sdks` and `dotnet --info` in the checkout. Confirm a .NET 10 SDK x64 is available. A runtime alone cannot build Studio. |
| Project file not found | Run `git rev-parse --show-toplevel` and return to that directory. Commands use paths relative to the repository root. |
| EXUI and GDL export checks skipped | With no ExporterKit, the external comparison is skipped. Check native Home separately. Record the exact SKIP line. |
| Home does not appear at launch | Choose Home under Examples or open the published copy at `build/Studio/Samples/Home.json`. Startup preferences can reopen a project. |
| Drawing glitches | Compare the default renderer with the CPU run below. Keep project, zoom, window size and display scaling fixed. |
| A gesture fails only in the window | Record the starting selection, mode, keys held, pointer path and release order. Compare against [tool tests](../../desktop/Tests/CanvasToolTests.cs). |

After publishing, open a fresh PowerShell window at the checkout root for the CPU run. Close that shell afterward to discard the override.

```powershell
$env:EXTRON_STUDIO_CANVAS = 'cpu'
.\build\Studio\Extron.Studio.exe
```

The default renderer can fall back to CPU. Report an unknown renderer as unknown. Share the first error with a bundled sample, commit and steps. Redact account paths, customer information and credentials.
