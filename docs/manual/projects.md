# Projects and files

How Studio saves your work, recovers it after a crash and opens older projects.

## The Home page

Studio starts on the Home page. The house at the top left brings you back to it at any time, and your open projects stay in their tabs. Click a tab or press **Esc** to return to work.

![The Home page with recent projects as cards: typing in the search leaves the Lobby project, clearing it brings all of them back](../screenshots/studio-demo-projects.gif)

- **Recents** shows the last 24 projects with their start page and the time of the last change.
- **Starred** keeps the projects you need often. Point at a project and click the star.
- **Search projects**, or **Ctrl+K**, looks in the names and folders of recent projects, starred projects and examples. **Enter** opens the first one found.
- **New project.** Click **TLP Pro 1025M** or **TLP Pro 300M**. Studio asks for a file name at the first save.
- **Examples** holds four finished projects: **Home**, **Audio**, **Restaurant** and **Boardroom**.
- **Order and panel.** Above the projects choose the last opened, the last edited or the name, and the projects of one panel.
- **Grid or list.** The two buttons on the right switch the view. The list also shows the folder and the panel.

The version at the bottom left opens **What's new**: what changed in the Studio you have and in the versions before it. It is also under **Help** in the main menu. When there is a newer version, a download icon appears across from it: [update Studio](installation.md#built-in-updates).

You can also drag project files from Explorer into the window. Each opens in its own tab.

### Copy or rename a project

Right-click a project on the Home page.

- **Make a copy…** asks for a name and puts the copy beside the original. If the project is open, the copy includes its unsaved changes. The copy keeps the Object IDs and Control IDs.
- **Rename…** changes the name of the file. An open project stays open with its unsaved changes. If another Studio window has it open, close it there first.
- **Remove from recents** takes it off the list. The file itself stays.

## Save

**Ctrl+S** saves the project, **Ctrl+Shift+S** saves a copy under a new name. The status line says whether the file is saved: click **Not saved** there to save. A project with unsaved changes also has a dot on its tab. The examples open as examples: save your own copy to keep the changes.

If another program changed the file in the meantime, Studio does not write over it. It offers to save your version as a new file.

## File types

| File | What it is |
| --- | --- |
| `.sgdl` | A Studio project: screens, links and Extron IDs in one file |
| `.studio.json` | A project of Studio 0.3.5 and earlier. It opens, and you can still save to it |
| `.gdl` | A GUI Designer project. Studio [writes it](export.md), but does not open it yet |

### Packed projects

A `.sgdl` file can also be a ZIP package with the project inside. Studio opens it and shows its picture on the home page. It cannot save into the package yet: the status line says **Saves as a copy**, and **Ctrl+S** asks for a new file name. The copy is a usual project file, and the package stays as it was. A package with pictures inside does not open yet.

### Projects from Studio 0.4.2 and earlier

They open as before, with the same screens, links, Object IDs and Control IDs. The first save writes the file in the current format, which Studio 0.4.2 and earlier cannot open. Studio puts a copy of the earlier file into `%LOCALAPPDATA%\Extron GUI Studio\Before jilo-4` first. If that folder cannot be written, the copy goes beside the project. If no copy can be made, the project is not saved and the file stays as it was.

## Recover unsaved changes

Studio writes a draft two seconds after a change. If it closes unexpectedly, the next start offers to restore the draft. You can restore it, delete it or decide later.

If the project file changed after the draft, save the recovered version as a copy.

## Work with several projects

Each project has a tab with its own undo history. **Ctrl+Tab** goes to the next one, **Ctrl+W** closes the current one. To open the last project at startup, switch on **Open the last project** in **Settings**.
