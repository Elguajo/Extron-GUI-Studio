# First code tasks

> Draft. These tasks are not open yet: the project owner decides which of them become issues.

Small changes for a first patch. Each one was checked in the code on 26 December 2026.

Start with the first step of a task. That step alone is a useful patch. The project owner reviews it. Before you begin, [build a copy](GETTING_STARTED.md#build-a-copy). The times are estimates.

| Task | You need | Time |
| --- | --- | --- |
| [1. Say "bold text", not font.bold](#1-say-bold-text-not-fontbold) | A little C# | 30 minutes |
| [2. Stop on an unknown test scope](#2-stop-on-an-unknown-test-scope) | C# | 1 hour |
| [3. Field errors in Russian](#3-field-errors-in-russian) | C#, English and Russian | 1 hour for one message |
| [4. Hold the slider under a popup](#4-hold-the-slider-under-a-popup) | C# | 1–2 hours |
| [5. Several pages from the command line](#5-several-pages-from-the-command-line) | C# | 2 hours |
| [6. Find broken links before a merge](#6-find-broken-links-before-a-merge) | Python or Node.js, GitHub Actions | 2–3 hours |

## 1. Say "bold text", not font.bold

When a project cannot be exported, the dialog names the property. Most have a name, `font.bold` does not, so the user reads the name from the file.

- **Example.** Open Home, set `"bold": true` for a label in a copy of the file and choose **Export GDL…**. Now: `Title: font.bold is true`. Expected: `Title: bold text is true`, and the same in Russian.
- **Files.** The `Prop.` texts in [Loc.cs](../../desktop/Windows/Loc.cs). A check in [NativeExportTests.cs](../../integrations/extron/Tests/NativeExportTests.cs), beside the ones that call `Refused`.
- **First step.** Add the text and one check for it.
- **Check.** `.\dev.ps1 test export`

## 2. Stop on an unknown test scope

A typing error in a scope runs all the checks for minutes instead of saying that there is no such scope.

- **Example.** `dotnet run --project desktop/Tests -c Release -- --canvs`. Now: the whole run starts. Expected: a line with the known scopes at once and an exit code other than 0. The two file paths of the [A/B comparison](../../CONTRIBUTING.md#full-export-checks) keep working.
- **Files.** `Run` in [Program.cs](../../desktop/Tests/Program.cs).
- **First step.** Refuse an argument that begins with `--` and is not known.
- **Check.** The example, then `.\dev.ps1 test canvas`

## 3. Field errors in Russian

With the Russian interface a wrong value in a field is explained in English.

- **Example.** Settings → General → Русский. Give a button the Control ID of another one. Now: "Enter an unused Control ID from 1 to 65535." Expected: the same in Russian. With English nothing changes.
- **Files.** The messages come from [Document.Editing.cs](../../desktop/Core/Model/Document.Editing.cs), the dialog from `Refuse` in [EditorWindow.Bars.cs](../../desktop/Windows/EditorWindow.Bars.cs). Core stays in English and knows no interface language. The export already does this: its refusal carries a `Reason`, and [ExportWindow](../../integrations/extron/Window/ExportWindow.xaml.cs) finds the words in `Explain`.
- **First step.** This one message. Agree on the way in a comment before the rest.
- **Check.** `.\dev.ps1 test core` and `.\dev.ps1 test window`

## 4. Hold the slider under a popup

In Try the buttons under an open popup do nothing, as the [manual](../manual/popups.md) says. A slider there still moves.

- **Example.** A page with a slider and a popup that leaves it uncovered. Start **Try**, open the popup and drag the slider. Now: it moves. Expected: it stays, and it moves again after the popup is closed.
- **Files.** [TryRun.cs](../../desktop/Core/Editing/TryRun.cs) and [TryTests.cs](../../desktop/CoreTests/TryTests.cs).
- **First step.** A test that fails today.
- **Ask first.** Rules for [popups with their own size](../reference/POPUPS.ru.md) are being decided and may change what the page does.
- **Check.** `.\dev.ps1 test core`

## 5. Several pages from the command line

The GDL library writes several pages, its command line tool still takes one.

- **Example.** `gdl create-home project.json out.gdl` with `startPage` and two `pages` in the file. Now: the file is not read. Expected: a GDL with both pages. A file with one page gives the same bytes as before.
- **Files.** `CreateHome` in [Program.cs](../../lib/ExtronStudio.GDL/tools/ExtronStudio.GDL.Cli/Program.cs), `ProjectSpec` in [HomeSpec.cs](../../lib/ExtronStudio.GDL/src/ExtronStudio.GDL/Generation/HomeSpec.cs). An example of the data is `Three()` in [GeneratorTests.cs](../../lib/ExtronStudio.GDL/tests/ExtronStudio.GDL.Tests/GeneratorTests.cs).
- **First step.** Read both forms in the library, with a test.
- **Check.** `.\dev.ps1 test gdl`

## 6. Find broken links before a merge

A pull request with a wrong link or anchor in a Markdown file passes the checks today.

- **Example.** Point a link in this file to `NOWHERE.md`. Expected: the check fails and names the file and the link. With the right link it passes. Web addresses are not opened.
- **Files.** A script in `tools`, a step in [community.yml](../../.github/workflows/community.yml). The manual's site has its own [check-links.mjs](../../docs-site/scripts/check-links.mjs) for built pages.
- **First step.** The script alone, run on `docs/development`.
- **Check.** Both cases of the example
