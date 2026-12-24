# Projects and files

How Studio saves your work, recovers it after a crash and opens older projects.

## Save

**Ctrl+S** saves the project, **Ctrl+Shift+S** saves a copy under a new name. The status line says whether the file is saved. The examples open as examples: save your own copy to keep the changes.

If another program changed the file in the meantime, Studio does not write over it. It offers to save your version as a new file.

## File types

| File | What it is |
| --- | --- |
| `.sgdl` | A Studio project: screens, links and Extron IDs in one file |
| `.studio.json` | A project for Studio 0.3.5 and earlier. It opens, and you can still save to it |
| `.gdl` | A GUI Designer project. Studio [writes it](export.md), but does not open it yet |

## Recover unsaved changes

Studio writes a draft two seconds after a change. If it closes unexpectedly, the next start offers to restore the draft. You can restore it, delete it or decide later.

If the project file changed after the draft, save the recovered version as a copy.

## Work with several projects

Each project has a tab with its own undo history. **Ctrl+Tab** goes to the next one, **Ctrl+W** closes the current one. To open the last project at startup, switch on **Open the last project** in **Settings**.
