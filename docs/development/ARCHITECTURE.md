# How an edit reaches the file

[Project map](PROJECT_STRUCTURE.md) · [Tools](ADDING_A_TOOL.md) · [Control types](ADDING_A_CONTROL.md)

Follow **Move Mute** in the Home example.

1. [EditorWindow](../../desktop/Windows/EditorWindow.xaml.cs) receives WPF input and owns pointer capture. [SelectionTool](../../desktop/Canvas/SelectionTool.cs) resolves the target on the shared Design and Logic canvas.
2. [MoveResizeTool](../../desktop/Canvas/MoveResizeTool.cs) translates pointer movement into panel coordinates and previews geometry. Esc discards the preview.
3. [EditorSession](../../desktop/Core/EditorSession.cs) coordinates the edit and selection. [StudioDocument](../../desktop/Core/StudioDocument.cs) owns project data. [EditHistory](../../desktop/Core/EditHistory.cs) makes a completed move one undo step. Versions of a document [share the layers an edit left alone](../../desktop/Core/StudioDocument.Parts.cs), so a new operation changes them only through `Draft`, never in place.
4. [ProjectFile](../../desktop/Core/ProjectFile.cs) handles project persistence. Native GDL output follows a separate [export path](../../desktop/Export/NativeHomeExport.cs). Saving a project does not require exporting it.

**Boundaries.** Core holds document rules without WPF. Canvas handles gestures and drawing. Windows owns controls, dialogs and input. The MCP server uses [Core commands](../../desktop/Core/Agent/StudioCommands.cs). Reuse the document operation when exposing a new entry point.

**Check the boundary.** Move Mute, undo, redo, save a copy and reopen it. Object ID and Control ID must survive. Try can change the simulated state without editing the project. See [the main scenario](../../desktop/Tests/MainScenarioTests.cs).
