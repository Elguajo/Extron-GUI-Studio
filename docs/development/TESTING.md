# Pick a test

Run from the repository root with .NET 10 SDK. For setup see [Getting started](GETTING_STARTED.md). The Windows runner is a console executable that loads WPF.

| Scope | PowerShell command |
| --- | --- |
| Core without WPF | `dotnet run --project desktop/CoreTests -c Release` |
| Tools and selection | `dotnet run --project desktop/Tests -c Release -- --canvas` |
| Editor and Try | `dotnet run --project desktop/Tests -c Release -- --window` |
| Native export and available kit checks | `dotnet run --project desktop/Tests -c Release -- --export` |
| Full Windows run including Core | `dotnet run --project desktop/Tests -c Release` |
| GDL library | `dotnet test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release` |

Read `$LASTEXITCODE` immediately after the command. Zero means the executed checks passed. Include any SKIP line. The full runner repeats Core tests, so do not add the two counts. Test totals depend on the commit.

For a defect, show the failing example first, then run the same case after the fix. Include a control case that already worked. For pointer, focus or DPI changes, also test in the published window. Record the Windows scale separately from the canvas zoom.

[Kit comparison and A/B](../../CONTRIBUTING.md#full-export-checks) have additional prerequisites. Automated output checks, manual GUI Designer acceptance and physical panel testing are separate results. Mark unavailable checks as untested.
