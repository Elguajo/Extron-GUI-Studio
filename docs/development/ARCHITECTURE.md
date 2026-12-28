# How an edit reaches the file

[Project map](PROJECT_STRUCTURE.md) · [Tools](ADDING_A_TOOL.md) · [Control types](ADDING_A_CONTROL.md)

Follow **Move Mute** in the Home example.

1. [EditorWindow](../../desktop/Windows/EditorWindow.xaml.cs) receives WPF input and owns pointer capture. [SelectionTool](../../desktop/Canvas/SelectionTool.cs) resolves the target on the shared Design and Logic canvas.
2. [MoveResizeTool](../../desktop/Canvas/MoveResizeTool.cs) translates pointer movement into panel coordinates and previews geometry. Esc discards the preview.
3. [EditorSession](../../desktop/Core/Editing/EditorSession.cs) coordinates the edit and selection. [Document](../../desktop/Core/Model/Document.cs) owns project data. [EditHistory](../../desktop/Core/Editing/EditHistory.cs) makes a completed move one undo step. Versions of a document [share the layers an edit left alone](../../desktop/Core/Model/Document.Parts.cs), so a new operation changes them only through `Draft`, never in place.
4. [ProjectFile](../../desktop/Core/Model/ProjectFile.cs) handles project persistence. Native GDL output follows a separate [export path](../../integrations/extron/Export/NativeHomeExport.cs). Saving a project does not require exporting it.

**Boundaries.** Core holds document rules without WPF. Canvas handles gestures and drawing. Windows owns controls, dialogs and input. The MCP server uses [Core commands](../../desktop/Core/Agent/EditorCommands.cs). Reuse the document operation when exposing a new entry point.

**Check the boundary.** Move Mute, undo, redo, save a copy and reopen it. Object ID and Control ID must survive. Try can change the simulated state without editing the project. See [the main scenario](../../desktop/Tests/MainScenarioTests.cs).

## Where a new design feature goes

A feature that helps someone who has never heard of Extron is common: write it once in the [shared core](#the-shared-core). If explaining it takes the words GDL or Control ID, it belongs to Studio.

| What you add | Where |
| --- | --- |
| A document rule or its data: styles, components, a grid | [desktop/Core](../../desktop/Core) |
| A gesture, guides, drawing | [desktop/Canvas](../../desktop/Canvas) |
| Buttons, panels, fields, keys | [desktop/Windows](../../desktop/Windows) |
| Its translation to GDL and the warnings at export | [integrations/extron](../../integrations/extron) |
| Touch panels, rules for Object ID and Control ID | [editions/ExtronStudio](../../editions/ExtronStudio) |
| Exchange with Figma | [addons/figma](../../addons/figma/README.md) |

1. **Write one example.** Change the color Accent: Mute and Volume follow, one undo brings both back.
2. **Decide what reaches the GDL before writing code:** a native control, final values, or a picture named in the export report. Nothing visible may be lost silently.
3. **Write the common part here,** in the shared folders. Start with the operation in Core, its test and undo, then add the gesture and the button. The editor, keys and agent commands call the same operation.
4. **Add the export** as a separate commit and check the GDL.
5. **Jilo takes the common part by itself,** as described below.

Fractional coordinates work this way. The project keeps hundredths of a pixel, [GdlSource](../../integrations/extron/Export/GdlSource.cs) rounds them, and the export window names the rounded controls.

A feature that changes the project file needs its data structure agreed first, and a [sample of the previous version](../../desktop/CoreTests/Versions/README.md) that still opens.

## The shared core

Studio and [Jilo](https://github.com/Jilo-App/jilo) are two programs on one editor. [paths.txt](../../tools/shared/paths.txt) lists the shared folders. Lines starting with `!` keep each product's own guides. `BoundaryTests` checks assembly references in Core and Canvas and layer dependencies in Core. It also keeps words of Extron out of them: only `EarlierVersions.cs`, which reads older projects, may name it. Put new Extron rules in Studio. An integration sees what the core makes public, mainly `Document`, `ProjectFile` and `ProjectFormat`.

| Studio's own | Where |
| --- | --- |
| Name, icons, links, settings folder, touch panels, which IDs a control has, the Offline Page | [editions/ExtronStudio](../../editions/ExtronStudio/edition.json) |
| The export command, its window and words that differ from the common ones | [integrations/extron/Window](../../integrations/extron/Window/ExtronIntegration.cs) |
| The document as GDL needs it, GDL and EXUI | [integrations/extron/Export](../../integrations/extron/Export/GdlSource.cs) |
| The draft ZIP container | [integrations/extron/Sgdl](../../integrations/extron/Sgdl/SgdlFile.cs) |

A project keeps Object ID and Control ID under `integrations.extron.ids` of an element and its touch panel under `canvas.preset`. `GdlSource` puts them back where the export expects them.

**Work on it once, in Studio.** Put a common change and an Extron change in separate commits. Every hour [a workflow of Jilo](https://github.com/Jilo-App/jilo/blob/main/.github/workflows/take-studio.yml) looks for the newest commit on `main` that passed the checks of Studio. It merges the shared folders, runs the checks of Jilo and only then moves Jilo's `main`. To have it at once, run `gh workflow run take-studio.yml -R Jilo-App/jilo`.

**When it fails.** Nothing reaches Jilo's `main`, and GitHub reports the failed run. If the checks failed, the merge stays on Jilo's branch `studio-core`: fix the core in Studio, and the next hour takes the fix. If both programs changed the same lines, make the merge by hand.

**By hand.** Leave the core alone in Jilo. A change that did begin there comes to Studio as a merge, never by copying files:

```powershell
git fetch https://github.com/Jilo-App/jilo.git main
./tools/shared/take.ps1 FETCH_HEAD
```

Start with a clean checkout and no Git operation in progress. Review changes to the shared path list and moves across its boundary separately. The script takes only shared changes and makes one local merge commit. Resolve shared conflicts and commit, or use `git merge --abort`. After a failed commit, inspect `git status` before retrying.

Compare committed snapshots from two local clones with `./tools/shared/compare.ps1 'D:/DEV/Jilo/jilo'`. Use `-HereRef` and `-OtherRef` to select commits. Exit codes are 0 for equal, 1 for differences and 2 for a failed comparison. Local edits are outside this check. A reverted merge is still in Git history. To restore its changes, review and revert the revert commit.

Run `pwsh -NoProfile -File ./tools/shared/take.tests.ps1` and `pwsh -NoProfile -File ./tools/shared/compare.tests.ps1` to test both commands in temporary repositories.
