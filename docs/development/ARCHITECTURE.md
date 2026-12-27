# How an edit reaches the file

[Project map](PROJECT_STRUCTURE.md) · [Tools](ADDING_A_TOOL.md) · [Control types](ADDING_A_CONTROL.md)

Follow **Move Mute** in the Home example.

1. [EditorWindow](../../desktop/Windows/EditorWindow.xaml.cs) receives WPF input and owns pointer capture. [SelectionTool](../../desktop/Canvas/SelectionTool.cs) resolves the target on the shared Design and Logic canvas.
2. [MoveResizeTool](../../desktop/Canvas/MoveResizeTool.cs) translates pointer movement into panel coordinates and previews geometry. Esc discards the preview.
3. [EditorSession](../../desktop/Core/Editing/EditorSession.cs) coordinates the edit and selection. [Document](../../desktop/Core/Model/Document.cs) owns project data. [EditHistory](../../desktop/Core/Editing/EditHistory.cs) makes a completed move one undo step. Versions of a document [share the layers an edit left alone](../../desktop/Core/Model/Document.Parts.cs), so a new operation changes them only through `Draft`, never in place.
4. [ProjectFile](../../desktop/Core/Model/ProjectFile.cs) handles project persistence. Native GDL output follows a separate [export path](../../integrations/extron/Export/NativeHomeExport.cs). Saving a project does not require exporting it.

**Boundaries.** Core holds document rules without WPF. Canvas handles gestures and drawing. Windows owns controls, dialogs and input. The MCP server uses [Core commands](../../desktop/Core/Agent/EditorCommands.cs). Reuse the document operation when exposing a new entry point.

**Check the boundary.** Move Mute, undo, redo, save a copy and reopen it. Object ID and Control ID must survive. Try can change the simulated state without editing the project. See [the main scenario](../../desktop/Tests/MainScenarioTests.cs).

## The shared core

Studio and [Jilo](https://github.com/Jilo-App/jilo) are two programs on one editor. [paths.txt](../../tools/shared/paths.txt) lists the shared folders. Nothing in them knows Extron: `BoundaryTests` fails if it does.

| Studio's own | Where |
| --- | --- |
| Name, icons, links, settings folder, touch panels, which IDs a control has | [editions/ExtronStudio](../../editions/ExtronStudio/edition.json) |
| The export command, its window and words that differ from the common ones | [integrations/extron/Window](../../integrations/extron/Window/ExtronIntegration.cs) |
| The document as GDL needs it, GDL and EXUI | [integrations/extron/Export](../../integrations/extron/Export/GdlSource.cs) |
| The draft ZIP container | [integrations/extron/Sgdl](../../integrations/extron/Sgdl/SgdlFile.cs) |

A project keeps Object ID and Control ID under `integrations.extron.ids` of an element and its touch panel under `canvas.preset`. `GdlSource` puts them back where the export expects them.

**Work on it once.** Put a common change and an Extron change in separate commits. Take the other program's common changes as a merge, never by copying files:

```powershell
git fetch https://github.com/Jilo-App/jilo.git main
./tools/shared/take.ps1 FETCH_HEAD
```

The script takes the shared folders only and makes one local commit. On a conflict it lists the files and leaves the decision to you.
