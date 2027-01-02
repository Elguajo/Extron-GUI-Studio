# Where to work

[Start here](GETTING_STARTED.md) · [Module owners](../../GOVERNANCE.md#modules) · [Test commands](TESTING.md)

| Task | Start in | Confirm with |
| --- | --- | --- |
| Design tools, project reuse and panel conversion | [Interaction research (RU)](../reference/STUDIO_TOOL_RESEARCH.ru.md) | [Editor fixtures](../reference/STUDIO_TOOL_RESEARCH.ru.md#math), [project cases](../reference/STUDIO_TOOL_RESEARCH.ru.md#compare) and [panel checks](../reference/STUDIO_TOOL_RESEARCH.ru.md#panel) |
| Undo, identity or document edits | [Core](../../desktop/Core) · [EditHistory](../../desktop/Core/Editing/EditHistory.cs) | [HistoryTests](../../desktop/CoreTests/HistoryTests.cs) · [#7](https://github.com/Elguajo/Extron-GUI-Studio/issues/7) |
| Jilo document and button instances | [Format (RU)](../format/JILO_PROJECT.ru.md) · [Jilo5](../../desktop/Core/Model/Jilo5.cs) · [Library](../../desktop/Core/Model/ComponentLibrary.cs) · [Operations](../../desktop/Core/Model/Document.Components.cs) | [Inheritance](../../desktop/CoreTests/ComponentInstanceTests.cs) · [Editing](../../desktop/CoreTests/InstanceEditingTests.cs) |
| Jilo integration bindings | [Format (RU)](../format/JILO_INTEGRATIONS.ru.md) · [Validation](../../desktop/Core/Model/IntegrationBindings.cs) · [Operations](../../desktop/Core/Model/Document.Bindings.cs) | [Bindings](../../desktop/CoreTests/IntegrationBindingTests.cs) · [Clipboard](../../desktop/CoreTests/BindingClipboardTests.cs) |
| The .sgdl container (draft) | [SgdlPackage](../../integrations/extron/Sgdl/SgdlPackage.cs) · [SgdlProject](../../integrations/extron/Sgdl/SgdlProject.cs) · [SgdlFile](../../integrations/extron/Sgdl/SgdlFile.cs) · [specification (RU)](../format/SGDL_SPEC.ru.md) | [SgdlTests](../../integrations/extron/Tests/SgdlTests.cs) |
| Pointer gesture | [Canvas](../../desktop/Canvas) · [tool guide](ADDING_A_TOOL.md) | [CanvasToolTests](../../desktop/Tests/CanvasToolTests.cs) and live input |
| Desktop updates | [Service](../../desktop/Windows/UpdateService.cs) · [Button on the Home page](../../desktop/Windows/EditorWindow.Updates.cs) · [Installer handoff](../../desktop/Windows/InstallUpdate.ps1) | [Update tests](../../desktop/Tests/UpdateTests.cs) · [Release checklist](../../tools/shared/updates.md) |
| What's new | [Text from RELEASE_NOTES.md](../../desktop/Windows/ReleaseNotes.cs) · [Window](../../desktop/Windows/EditorWindow.WhatsNew.cs) | [WhatsNewTests](../../desktop/Tests/WhatsNewTests.cs) |
| Captions or panels | [Loc](../../desktop/Windows/Loc.cs) · [WPF layout](../../desktop/Windows/EditorWindow.xaml) · [Control Panel](../../desktop/Windows/ControlPanel.xaml.cs) · [Inspector](../../desktop/Windows/InspectorPanel.xaml.cs) | [#12](https://github.com/Elguajo/Extron-GUI-Studio/issues/12) at 150% |
| Try and links | [EditorSession](../../desktop/Core/Editing/EditorSession.cs) · [Audio](../../editions/ExtronStudio/samples/Audio.json) | [EditorTests](../../desktop/Tests/EditorTests.cs) |
| Control properties | [Document editing](../../desktop/Core/Model/Document.Editing.cs) · [control guide](ADDING_A_CONTROL.md) | [NativeExportTests](../../integrations/extron/Tests/NativeExportTests.cs) |
| Studio's own name, icons, touch panels and IDs | [edition.json](../../editions/ExtronStudio/edition.json) · [Extron integration](../../integrations/extron) | `./dev.ps1 test export` |
| Native output | [Export](../../integrations/extron/Export) · [GDL library](../../lib/ExtronStudio.GDL) | Library tests and manual [A/B acceptance](https://github.com/Elguajo/Extron-GUI-Studio/issues/9) |
| Agent commands | [Core operations](../../desktop/Core/Agent) · [MCP](../../desktop/Mcp) | [AgentTests](../../desktop/CoreTests/AgentTests.cs) |
| Documentation site | [Setup and writing a page](../../docs-site/README.md) | `node docs-site/scripts/check-links.mjs` after a build |
| Public site | [Website setup](../../website/README.md) | [Mobile check](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) |

Use [Architecture](ARCHITECTURE.md) to trace an interaction across folders. Generated files in build, bin and obj are local outputs.

`desktop/Core`, `Canvas`, `Windows`, `Mcp`, `Bench`, the common tests, `editions/Jilo` and `tools/shared` are shared with [Jilo](https://github.com/Jilo-App/jilo). See [the shared core](ARCHITECTURE.md#the-shared-core) before changing them.

## Operation routes

From the repository root, use Python 3.10 or later to read one route. Links in the route are relative to `docs/development/`.

```sh
python tools/context.py current
python tools/context.py list
python tools/context.py feature spacing
python tools/context.py check
```

See [Decisions](DECISIONS.md) for applicable constraints. Each lowercase level-three heading is a lookup key. When moving an operation, update its implementation and test links here. The last command checks local links in the task card, map, decision index and module instructions.

For source code, use Serena `get_symbols_overview`, `find_symbol` and `find_referencing_symbols` in the linked files, then read the required symbol bodies. If Serena is unavailable or cannot resolve a symbol, use `rg -n` within the listed paths and read the matching lines with surrounding context. Expand the search when the route is incomplete.

### spacing

The gap menu, its key and its step are declared in `SpacingCommands.Create` in [SpacingCommands.cs](../../desktop/Windows/SpacingCommands.cs), numeric gaps use `InspectorModel.Apply` in [InspectorModel.cs](../../desktop/Core/Panels/InspectorModel.cs). Equal and numeric gaps call `EditorSession.SpaceSelection` in [EditorSession.cs](../../desktop/Core/Editing/EditorSession.cs), then `Document.SpaceLayers` in [Document.cs](../../desktop/Core/Model/Document.cs) and `LayerGeometry.Space` in [LayerGeometry.cs](../../desktop/Core/Model/LayerGeometry.cs).
Agent `spaceLayers` and `distributeLayers` enter the same document operation through [EditorCommands.cs](../../desktop/Core/Agent/EditorCommands.cs). Check [SpacingTests.cs](../../desktop/CoreTests/SpacingTests.cs), [SpacingCommandTests.cs](../../desktop/Tests/SpacingCommandTests.cs) and [ControlBarTests.cs](../../desktop/Tests/ControlBarTests.cs).

### smart-selection

Pink handles of an even row, column or grid. `SmartLayout.Of` in [SmartLayout.cs](../../desktop/Core/Model/SmartLayout.cs) recognises it and lays it out, [Document.Smart.cs](../../desktop/Core/Model/Document.Smart.cs) has the document operations, [EditorSession.Smart.cs](../../desktop/Core/Editing/EditorSession.Smart.cs) the marks. The canvas side is [SmartHandles.cs](../../desktop/Canvas/SmartHandles.cs), [SmartGapTool.cs](../../desktop/Canvas/SmartGapTool.cs), [SmartOrderTool.cs](../../desktop/Canvas/SmartOrderTool.cs) and [SmartSizeTool.cs](../../desktop/Canvas/SmartSizeTool.cs).
Check [the core tests](../../desktop/CoreTests/SmartSelectionTests.cs) and [the canvas and window tests](../../desktop/Tests/SmartSelectionTests.cs) with `./dev.ps1 test canvas`. Expected behaviour is in [05-106 (RU)](../history/05-106-smart-selection.md).

### canvas-text

Typing the text of a label or a button on the canvas. `EditorSession.BeginText` and `EndText` in [EditorSession.Text.cs](../../desktop/Core/Editing/EditorSession.Text.cs) decide which states change, `Document.WithText` in [Document.Text.cs](../../desktop/Core/Model/Document.Text.cs) writes them; agent `setText` enters there. The field over the canvas is [CanvasText.cs](../../desktop/Windows/CanvasText.cs), opened from [EditorWindow.Text.cs](../../desktop/Windows/EditorWindow.Text.cs). Where the words are drawn comes from `PlaceOf` in [LayerPainters.cs](../../desktop/Canvas/Rendering/LayerPainters.cs), so the field and the canvas cannot differ.
Check [TextTests.cs](../../desktop/CoreTests/TextTests.cs) and [CanvasTextTests.cs](../../desktop/Tests/CanvasTextTests.cs) with `./dev.ps1 test core` and `./dev.ps1 test canvas`, plus live focus: the layer menu, a click in the inspector, zoom while typing. Expected behaviour is in [05-118 (RU)](../history/05-118-canvas-text.md).

### layer-menu

Each group of the Layer menu declares its texts in both languages, lines, keys and conditions in its own file: [AlignmentCommands.cs](../../desktop/Windows/AlignmentCommands.cs), [KeyObjectCommand.cs](../../desktop/Windows/KeyObjectCommand.cs), [SpacingCommands.cs](../../desktop/Windows/SpacingCommands.cs), [SizeCommands.cs](../../desktop/Windows/SizeCommands.cs), [TidyCommands.cs](../../desktop/Windows/TidyCommands.cs), [TurnCommands.cs](../../desktop/Windows/TurnCommands.cs), [OrderCommands.cs](../../desktop/Windows/OrderCommands.cs) and [LayerStateCommands.cs](../../desktop/Windows/LayerStateCommands.cs) for groups, lock and hide. `EditorWindow.SetupCommands` in [EditorWindow.Commands.cs](../../desktop/Windows/EditorWindow.Commands.cs) connects them, [Loc.cs](../../desktop/Windows/Loc.cs) lists their `Texts` in `Parts`.
The right-click menu of the canvas takes the same commands in [EditorWindow.CanvasMenu.cs](../../desktop/Windows/EditorWindow.CanvasMenu.cs); what it selects is `CanvasInput.Menu`.
Shared checks are in [CommandChecks.cs](../../desktop/Tests/CommandChecks.cs). Run `./dev.ps1 test canvas`, for the menu of the canvas [CanvasMenuTests.cs](../../desktop/Tests/CanvasMenuTests.cs).

### screens

A page or popup deleted, copied or put elsewhere in the list: [Document.Screens.cs](../../desktop/Core/Model/Document.Screens.cs), entered from `EditorSession` and by the agent's `deleteScreen`, `duplicateScreen` and `reorderScreen`. The list is [ScreenList.cs](../../desktop/Core/Panels/ScreenList.cs), its drag [EditorWindow.ScreenRows.cs](../../desktop/Windows/EditorWindow.ScreenRows.cs), names typed in the rows [EditorWindow.Rows.cs](../../desktop/Windows/EditorWindow.Rows.cs).
Check [ScreenTests.cs](../../desktop/CoreTests/ScreenTests.cs) with `./dev.ps1 test core`, and the order of pages in GDL with `./dev.ps1 test export`. Expected behaviour is in [05-134 (RU)](../history/05-134-canvas-menu-and-names.md).

### resize

`MoveResizeTool.Update` and `Commit` in [MoveResizeTool.cs](../../desktop/Canvas/MoveResizeTool.cs) preview, then apply resize through `EditorSession.ScaleSelection` or `SetRects` in [EditorSession.cs](../../desktop/Core/Editing/EditorSession.cs). Geometry is in `LayerGeometry.Resize` and `Scale` in [LayerGeometry.cs](../../desktop/Core/Model/LayerGeometry.cs), with snapping in [Snapping.cs](../../desktop/Canvas/Snapping.cs).
Check [MoveResizeToolTests.cs](../../desktop/Tests/MoveResizeToolTests.cs) and [GroupSelectionTests.cs](../../desktop/Tests/GroupSelectionTests.cs), plus live grip, modifier and capture behavior.

### undo

The Undo and Redo commands in [EditorWindow.Commands.cs](../../desktop/Windows/EditorWindow.Commands.cs) call `EditorSession.Undo` and `Redo` in [EditorSession.cs](../../desktop/Core/Editing/EditorSession.cs), which coordinate [EditHistory.cs](../../desktop/Core/Editing/EditHistory.cs) and selection. Shared document versions and `Draft` live in [Document.Parts.cs](../../desktop/Core/Model/Document.Parts.cs).
Check [HistoryTests.cs](../../desktop/CoreTests/HistoryTests.cs), [MainScenarioTests.cs](../../desktop/Tests/MainScenarioTests.cs) and [IdentityTests.cs](../../desktop/CoreTests/IdentityTests.cs).

### try

`EditorWindow.ToggleTry` in [EditorWindow.xaml.cs](../../desktop/Windows/EditorWindow.xaml.cs) calls `EditorSession.StartTry` and `StopTry` in [EditorSession.cs](../../desktop/Core/Editing/EditorSession.cs). Runtime pointer input flows to `TryRun.Press`, `Move` and `Release` in [TryRun.cs](../../desktop/Core/Editing/TryRun.cs).
Check [TryTests.cs](../../desktop/CoreTests/TryTests.cs) for simulation isolation and [EditorTests.cs](../../desktop/Tests/EditorTests.cs) for the window.

### sgdl

Editor files use [EditorWindow.Files.cs](../../desktop/Windows/EditorWindow.Files.cs) and `ProjectFile.Open`, `Save` and `Decode` in [ProjectFile.cs](../../desktop/Core/Model/ProjectFile.cs). A `.sgdl` is JSON or a ZIP with `jilo/5` inside, told by the content. [ProjectPackage.cs](../../desktop/Core/Model/ProjectPackage.cs) reads the ZIP; it opens for saving as a copy only, writing a ZIP comes later. Check [PackageTests.cs](../../desktop/CoreTests/PackageTests.cs), [VersionTests.cs](../../desktop/CoreTests/VersionTests.cs) and [StorageTests.cs](../../desktop/CoreTests/StorageTests.cs), in the window [PackedProjectTests.cs](../../desktop/Tests/PackedProjectTests.cs).
The draft structure `sgdl/0.1` is separate, the editor does not open it. It uses `SgdlFile.Open` and `Save` in [SgdlFile.cs](../../integrations/extron/Sgdl/SgdlFile.cs), `SgdlProject.Read` in [SgdlProject.cs](../../integrations/extron/Sgdl/SgdlProject.cs) and `SgdlPackage.Read` in [SgdlPackage.cs](../../integrations/extron/Sgdl/SgdlPackage.cs). Check [SgdlTests.cs](../../integrations/extron/Tests/SgdlTests.cs) and the [format status](../format/README.ru.md).

### links

`DrawLinkTool.Commit` in [DrawLinkTool.cs](../../desktop/Canvas/DrawLinkTool.cs) and `RetargetLinkTool.Commit` in [RetargetLinkTool.cs](../../desktop/Canvas/RetargetLinkTool.cs) call `EditorSession.CreateLinks` and `RetargetLink` in [EditorSession.Logic.cs](../../desktop/Core/Editing/EditorSession.Logic.cs). `Document.AddLink` and `RetargetLink` in [Document.Editing.cs](../../desktop/Core/Model/Document.Editing.cs) own document rules.
Check [LogicTests.cs](../../desktop/CoreTests/LogicTests.cs) and [CanvasToolTests.cs](../../desktop/Tests/CanvasToolTests.cs).

### clipboard

`EditorSession.CopySelection`, `CutSelection` and `Paste` in [EditorSession.Clipboard.cs](../../desktop/Core/Editing/EditorSession.Clipboard.cs) use `Document.TakeLayers` and `PasteLayers` in [Document.Clipboard.cs](../../desktop/Core/Model/Document.Clipboard.cs).
Check [ClipboardTests.cs (Core)](../../desktop/CoreTests/ClipboardTests.cs) and [ClipboardTests.cs (window)](../../desktop/Tests/ClipboardTests.cs), including real Windows clipboard input.

### export

Native GDL export enters from [ExportWindow.xaml.cs](../../integrations/extron/Window/ExportWindow.xaml.cs) through `NativeHomeExport.ExportGdl` and `ToSpec` in [NativeHomeExport.cs](../../integrations/extron/Export/NativeHomeExport.cs) using the [GDL library](../../lib/ExtronStudio.GDL).
Both exports read the document through [GdlSource.cs](../../integrations/extron/Export/GdlSource.cs), which also rounds parts of a pixel. A new refusal in `ToSpec` needs its words as `Refuse.<Reason>` in [ExtronTexts.cs](../../integrations/extron/Window/ExtronTexts.cs), a new note belongs in `ExportWindow.Check`.
Check [NativeExportTests.cs](../../integrations/extron/Tests/NativeExportTests.cs), library tests and manual GUI Designer Verify / Save and Build according to [TESTING.md](TESTING.md).
