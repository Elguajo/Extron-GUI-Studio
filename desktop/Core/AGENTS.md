# Core

- This folder is shared with Jilo: nothing in it knows Extron. What GDL and the IDs need belongs to `integrations/extron` and `editions/ExtronStudio`. See [the shared core](../../docs/development/ARCHITECTURE.md#the-shared-core).
- Start with the operation in [Project structure](../../docs/development/PROJECT_STRUCTURE.md), then its decisions and tests. Use Serena for the required symbols and references, falling back to `rg -n` and targeted reads if it cannot resolve them.
- Keep document rules and validation independent of WPF. Reuse `Document` operations through `EditorSession` and `EditHistory` for editor and `Agent/EditorCommands.cs` entry points.
- Edit shared document versions through `Draft` in `Model/Document.Parts.cs`. Preserve identity and links, validate a whole operation before committing and keep one history step per completed edit.
- Keep simulated state in `TryRun`. Keep the file migration boundaries described in [format status](../../docs/format/README.ru.md).
- Check the relevant Core test first with `./dev.ps1 test core` from the repository root. For a format change, repeat the older-version copy and reopen checks. See [TESTING](../../docs/development/TESTING.md).
