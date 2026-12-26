# Where to work

[Start here](GETTING_STARTED.md) · [Module owners](../../GOVERNANCE.md#modules) · [Test commands](TESTING.md)

| Task | Start in | Confirm with |
| --- | --- | --- |
| Undo, identity or document edits | [Core](../../desktop/Core) · [EditHistory](../../desktop/Core/EditHistory.cs) | [HistoryTests](../../desktop/CoreTests/HistoryTests.cs) · [#7](https://github.com/Elguajo/Extron-GUI-Studio/issues/7) |
| The .sgdl container (draft) | [SgdlPackage](../../desktop/Core/SgdlPackage.cs) · [SgdlProject](../../desktop/Core/SgdlProject.cs) · [SgdlFile](../../desktop/Core/SgdlFile.cs) · [specification (RU)](../format/SGDL_SPEC.ru.md) | [SgdlTests](../../desktop/CoreTests/SgdlTests.cs) |
| Pointer gesture | [Canvas](../../desktop/Canvas) · [tool guide](ADDING_A_TOOL.md) | [CanvasToolTests](../../desktop/Tests/CanvasToolTests.cs) and live input |
| Captions or panels | [Loc](../../desktop/Windows/Loc.cs) · [WPF layout](../../desktop/Windows/EditorWindow.xaml) · [Control Panel](../../desktop/Windows/ControlPanel.xaml.cs) · [Inspector](../../desktop/Windows/InspectorPanel.xaml.cs) | [#12](https://github.com/Elguajo/Extron-GUI-Studio/issues/12) at 150% |
| Try and links | [EditorSession](../../desktop/Core/EditorSession.cs) · [Audio](../../desktop/Samples/Audio.studio.json) | [EditorTests](../../desktop/Tests/EditorTests.cs) |
| Control properties | [Document editing](../../desktop/Core/StudioDocument.Editing.cs) · [control guide](ADDING_A_CONTROL.md) | [NativeExportTests](../../desktop/Tests/NativeExportTests.cs) |
| Native output | [Export](../../desktop/Export) · [GDL library](../../lib/ExtronStudio.GDL) | Library tests and manual [A/B acceptance](https://github.com/Elguajo/Extron-GUI-Studio/issues/9) |
| Agent commands | [Core operations](../../desktop/Core/Agent) · [MCP](../../desktop/Mcp) | [AgentTests](../../desktop/CoreTests/AgentTests.cs) |
| Documentation site | [Setup and writing a page](../../docs-site/README.md) | `node docs-site/scripts/check-links.mjs` after a build |
| Public site | [Website setup](../../website/README.md) | [Mobile check](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) |

Use [Architecture](ARCHITECTURE.md) to trace an interaction across folders. Generated files in build, bin and obj are local outputs.
