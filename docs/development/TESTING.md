# Pick a test

Run from the repository root with .NET 10 SDK. For setup see [Getting started](GETTING_STARTED.md). The Windows runner is a console executable that loads WPF.

| Scope | Short | The same command in full |
| --- | --- | --- |
| Core without WPF | `.\dev.ps1 test core` | `dotnet run --project desktop/CoreTests -c Release` |
| Tools and selection | `.\dev.ps1 test canvas` | `dotnet run --project desktop/Tests -c Release -p:Edition=Jilo -- --canvas --arrange` |
| Control Panel | `.\dev.ps1 test control` | `dotnet run --project desktop/Tests -c Release -p:Edition=Jilo -- --control --toolbar` |
| Editor and Try | `.\dev.ps1 test window` | `dotnet run --project desktop/Tests -c Release -p:Edition=Jilo -- --editor --tabs` |
| Studio itself: native export, IDs, touch panels and available kit checks | `.\dev.ps1 test export` | `dotnet run --project desktop/Tests -c Release -- --smoke --export --extron` |
| Full Windows run including Core | `.\dev.ps1 test` | `dotnet run --project desktop/Tests -c Release -p:Edition=Jilo`, then the row above |
| GDL library | `.\dev.ps1 test gdl` | `dotnet test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release` |
| `dev.ps1` itself | | `pwsh tools/dev.Tests.ps1` |

The common editor is checked on the neutral edition `editions/Jilo`, which has no touch panels and no IDs. The Studio edition checks only what it adds, so running every part on it fails. `--list` prints the parts.

`dev.ps1` counts PASS and SKIP and keeps the output in `build/dev`. With the full command read `$LASTEXITCODE` immediately after it. Zero means the executed checks passed. Include any SKIP line. The full runner repeats Core tests, so do not add the two counts. Test totals depend on the commit.

For a defect, show the failing example first, then run the same case after the fix. Include a control case that already worked. For pointer, focus or DPI changes, also test in the published window. Record the Windows scale separately from the canvas zoom.

[Kit comparison and A/B](../../CONTRIBUTING.md#full-export-checks) have additional prerequisites. Automated output checks, manual GUI Designer acceptance and physical panel testing are separate results. Mark unavailable checks as untested.

For a GUI Designer run, set the following optional environment variables to fresh output directories before running `--export`. Open copies so the generated files remain available for comparison.

- `EXTRON_STUDIO_NATIVE_OUT` keeps the native examples, including `Two-rooms.gdl`, `Reordered.gdl`, `Duplicated.gdl` and `Deleted.gdl`. Each variation starts from the same three-page project.
- `EXTRON_STUDIO_AB_OUT` keeps `A.gdl` and `B.gdl` after both kit checks pass. This requires `EXTRON_STUDIO_DONORS`. Existing files are never overwritten.
