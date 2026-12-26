# Canvas

- Start with the gesture in [Project structure](../../docs/development/PROJECT_STRUCTURE.md) and [Adding a tool](../../docs/development/ADDING_A_TOOL.md). Use Serena symbol and reference lookups, falling back to `rg -n` and targeted reads as needed.
- Canvas owns tools, previews, snapping and drawing, with WPF input and capture in `desktop/Windows` and document edits in Core. Follow `ICanvasTool` and existing `ToolCatalog` entries.
- Keep preview changes separate from document commits. Follow the tool's release, cancellation and capture-loss semantics and test the transition to Try.
- Check `./dev.ps1 test canvas` from the repository root and the affected gesture in the published window. Record Windows DPI and canvas zoom, and which modifiers and capture paths were exercised. See [TESTING](../../docs/development/TESTING.md).
