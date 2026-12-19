# Contributing to Extron GUI Studio

[Roadmap](ROADMAP.md) · [Release notes](RELEASE_NOTES.md) · [Modules and decisions](GOVERNANCE.md) · [Code of conduct](CODE_OF_CONDUCT.md)

A five-minute test on your Windows machine can help us catch problems before a release. English and Russian reports are welcome. Use the included samples and keep customer data, credentials, licensed files and vendor binaries out of public reports.

## First contributions

Pick an issue labelled [good first issue](https://github.com/Elguajo/Extron-GUI-Studio/labels/good%20first%20issue) or [no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware) and comment that you are taking it. Add your evidence there or [open a report](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose). Ask questions in [Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions/categories/q-a).

| Choose a task | What to do | Useful result |
| --- | --- | --- |
| [Build from a clean clone](https://github.com/Elguajo/Extron-GUI-Studio/issues/3) · Documentation | Follow the steps below on a machine that has never built Studio. | PASS count, exit code and any unclear step. |
| [Check display scaling](https://github.com/Elguajo/Extron-GUI-Studio/issues/4) · UI & UX | Compare the window at 100% and 150% Windows scaling. | Cropped screenshot pairs of anything clipped or moved. |
| [Review the website on a phone](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) · Website | Open each page at about 390 px and use it by touch. | Device, browser and a screenshot per problem. |
| [Connect an MCP client](https://github.com/Elguajo/Extron-GUI-Studio/issues/6) · AI & MCP | Edit a disposable project, change it outside the server, edit again. | The refused call and proof the outside change survived. |
| [Verify Home A/B](https://github.com/Elguajo/Extron-GUI-Studio/issues/9) · GDL Compatibility | With authorized access to the full kit and GUI Designer, check the [acceptance list](docs/DEVELOPMENT_ROADMAP.ru.md#критерии-приёмки). | Record versions, profile, native object editing, IDs after reopening, Verify and Save and Build results for A and B separately. |

The [module task list](GOVERNANCE.md#modules) also includes small C# regression tests, localization, rendering, Hand and Space, and research for future stages.

## Build and test

Use Windows x64, Git and .NET 10 SDK x64. Run from the checkout root in PowerShell. The JS reference tests also need Node.js (CI uses 24). There is one build. It needs no external exporter, account or hardware: **Export** writes GDL itself, and without ExporterKit only the comparison path through the kit is off.

```powershell
dotnet run --project desktop/Windows -c Release
```

Close the editor after the [Home walkthrough](README.md#run-from-source). Run the checks relevant to your change.

```powershell
dotnet run --project desktop/Tests -c Release
dotnet test lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests -c Release
node --test studio/extron/tests/model.test.mjs
dotnet build desktop/Mcp -c Release
dotnet publish desktop/Windows -c Release -o build/Studio
```

The desktop runner is an executable. Expect PASS lines and exit code 0. Without the kit it prints one SKIP line for the EXUI and GDL export checks. The GDL library tests use a separate test runner. Launch the published editor with `.\build\Studio\Extron.Studio.exe`. To diagnose display issues, set `$env:EXTRON_STUDIO_CANVAS = 'cpu'` in a fresh PowerShell window and compare the same sample.

### Full export checks

The comparison export and the A/B checks use a separately obtained [figma-extron-exporter](https://github.com/Elguajo/figma-extron-exporter) 0.8.8 kit and, for GDL, an installed GUI Designer. Studio finds the kit when it starts and runs its `Extron.Cli.dll` in a separate process. Nothing from the kit is built into Studio. Studio looks in `ExporterKit` (the CLI folder with `Extron.Cli.dll` and `Extron.Adapter.dll`), then in an `exporter` folder next to `Extron.Studio.exe`, then in a sibling `figma-extron-exporter` checkout. For A/B use a prepared donor registry. The example assumes the sibling checkout layout specified in [desktop build notes](desktop/README.ru.md#сборка-и-проверка).

```powershell
$env:ExporterKit = (Resolve-Path ../figma-extron-exporter/output/releases/0.8.8/smoke-kit/cli).Path
node studio/extron/prepare.mjs studio/extron/home.json | Set-Content build/Home-reference.json -Encoding utf8
dotnet run -c Release --project desktop/Tests -- ../figma-extron-exporter/samples/donors.json build/Home-reference.json
```

Without arguments the Release runner skips donor generation and the JS comparison. Report GUI Designer and physical panel checks separately. Never commit donor files or the kit.

## From proposal to pull request

1. For a new interaction or format change, describe a concrete input and expected outcome in an issue first. Include the [stage](ROADMAP.md) and any compatibility constraints. Small fixes can go straight to a pull request.
2. Fork the repository, branch from `main` and make one focused change. Keep existing IDs and document behavior stable. Add a regression test for a bug when possible.
3. Share the sample, steps, OS and relevant versions, observed results and outstanding checks. For UI changes add a screenshot or short clip. A maintainer can run the full export checks if you lack the kit.
4. For user-visible changes add a short entry to [Unreleased](RELEASE_NOTES.md) with a reproducible example and a link to the issue, PR or source. Update the [roadmap](ROADMAP.md) when acceptance evidence changes.
5. Open a pull request against `main`. Link the issue and respond to review in the same thread. The owner invokes the module maintainer agent and records the review evidence according to [Governance](GOVERNANCE.md#module-responsibilities).

## Commit attribution

When another contributor helped create a change, keep their `Co-authored-by: Name <email>` trailer in the commit message, including when squashing a pull request. Use the email associated with their GitHub account. Credit a contributor on the commit that contains their work. GitHub excludes empty commits from its [Contributors graph](https://docs.github.com/en/repositories/viewing-activity-and-data-for-your-repository/viewing-a-projects-contributors).

Contributions use the [MIT license](LICENSE). Preserve [upstream notices](docs/UPSTREAM_ATTRIBUTION.md). Report issues with the original ESP32, watch apps or firmware to [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio/issues).
