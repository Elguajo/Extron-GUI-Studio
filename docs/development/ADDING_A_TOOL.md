# Adding a canvas tool

Start with an agreed gesture. For a first patch, reproduce a problem in [MoveResizeTool](../../desktop/Canvas/MoveResizeTool.cs) before introducing a new tool.

1. Write a case in [CanvasToolTests](../../desktop/Tests/CanvasToolTests.cs). For example, move a selected control, press Esc, then verify its original rectangle and undo history.
2. Follow [ICanvasTool](../../desktop/Canvas/ICanvasTool.cs). Keep start state and preview in the gesture. Update receives view coordinates and modifiers. Return true when repainting is needed. DrawOver can draw temporary guides.
3. Add an entry to [ToolCatalog](../../desktop/Canvas/ToolCatalog.cs): name, title, key, mode and the gesture a press begins. Add its icon `Icon<Title>` to [EditorWindow.xaml](../../desktop/Windows/EditorWindow.xaml) and its `<Title>ToolTip` in both languages to [Loc](../../desktop/Windows/Loc.cs). The bar and keys follow from the entry; EditorWindow.xaml.cs stays as it is.
4. Use the existing BeginTool and FinishTool path in [EditorWindow](../../desktop/Windows/EditorWindow.xaml.cs). Only one gesture owns input. When IsCurrent becomes false, cancel and release resources. Keep pointer capture in Windows.
5. Commit a valid edit through the session once. Disposing a cancelled gesture must leave the document and redo branch intact.
6. Run the [canvas checks](TESTING.md). In the built editor repeat at 50%, 100% and 200% zoom. Check Shift, Alt, Esc, release outside the shape and loss of capture. Report which display scales you actually used.

For a reviewable patch, separate a new Core operation from the toolbar and avoid simultaneous changes to EditorWindow.xaml.cs.
