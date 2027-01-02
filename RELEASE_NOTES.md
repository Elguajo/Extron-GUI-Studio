# Release notes

[Home](README.md) · [Roadmap](ROADMAP.md) · [Contribute](CONTRIBUTING.md) · [GitHub Releases](https://github.com/Elguajo/Extron-GUI-Studio/releases)

## 0.5.5 · Named groups and What's new · 2027-01-02

**Dev v0.5.5-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.5-preview) · [Build from source](README.md#run-from-source)

Give a group a name and fold it into one row. Lock or hide several layers with one drag, and read what changed in your version without leaving Studio.

With 0.5.2 or later installed, choose **Update available** in the title bar. From 0.5.1 or earlier, run the installer once. The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Groups in the Layers list

A group has a row of its own above its controls. Click it to select the whole group, or drag it to move the group forward or back.

![A group of volume controls is named Volume and folds into one row, then one drag over the locks locks the five layers below it](docs/screenshots/studio-demo-layers.gif)

- **Name it.** Double-click the row or press **F2**. Until then it is called **Group 1**, **Group 2** and so on. The name also stands at the top of the inspector.
- **Fold it** with the arrow. Select one of its controls on the canvas, and the group opens again.
- **Lock or hide the whole group** with the lock and the eye in its row.

The name is saved in the project and never reaches the GDL file. Studio 0.5.4 opens such a project and keeps the name when it saves, though it does not show it.

To try it, open the Restaurant sample, go to **Hall audio**, select the volume controls and press **Ctrl+G**.

[Details and tests](docs/history/05-145-layer-groups.md) · [Manual](docs/manual/design.md#group-controls)

### Lock and hide with one drag

Press a lock or an eye, hold the button and drag over other rows. Each of them gets what the first one got. One **Ctrl+Z** takes it all back.

[Manual](docs/manual/design.md#order-lock-and-hide-layers)

### Control ID in the list

A button or a slider shows its Control ID beside its name. Turn this off in **Settings → General → Control ID in the Layers list**.

### What's new

Click the version at the bottom left of the Home page, or choose **Help → What's new** in the main menu. The window opens at the version you have, and the ones before it are in the list on the left. The notes are in English in both languages of the editor.

[Details and tests](docs/history/05-142-whats-new.md) · [Manual](docs/manual/projects.md#the-home-page)

### Better

- **Selected rows** that stand together join into one block, and the controls of a selected group are paler than its row.
- **Moving every layer of a large screen** takes about half the time. With 1,000 layers a step took 40 ms and now takes 23 ms. [Measurements](docs/reference/PERFORMANCE.ru.md)
- **AI agents** can name a group through the [MCP server](desktop/Mcp/).

### Checked for this release

The editor passed 4,035 checks, and both reference GDL files matched their expected hashes. Projects keep the format of 0.5.4 with one optional field for the name of a group, and each version opens the files of the other. The new animation comes from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-146-dev-release-0-5-5.md)

Switching between screens of 1,000 layers became slower: 13–15 ms in the median instead of 10.

Still open: a second monitor and 150% scaling, Verify and Save and Build in GUI Designer of a project with several pages, a clean Windows without .NET and a physical panel.

### Every change since 0.5.4

| Change | Commit |
| --- | --- |
| Group rows with names, drags over locks and eyes, joined selection | [1e48afc](https://github.com/Elguajo/Extron-GUI-Studio/commit/1e48afc) |
| Control ID in the list and the group name in `.sgdl` | [889a945](https://github.com/Elguajo/Extron-GUI-Studio/commit/889a945) |
| What's new | [a7a16f6](https://github.com/Elguajo/Extron-GUI-Studio/commit/a7a16f6), [e77c730](https://github.com/Elguajo/Extron-GUI-Studio/commit/e77c730) |
| Faster moves and selection on large screens | [3e87a9c](https://github.com/Elguajo/Extron-GUI-Studio/commit/3e87a9c) |
| Licenses of the icons and fonts on both sites | [a143116](https://github.com/Elguajo/Extron-GUI-Studio/commit/a143116) |
| Repository tools and their checks, not in the editor | [a3bf846](https://github.com/Elguajo/Extron-GUI-Studio/commit/a3bf846), [8e74399](https://github.com/Elguajo/Extron-GUI-Studio/commit/8e74399), [7d65b81](https://github.com/Elguajo/Extron-GUI-Studio/commit/7d65b81) |
| GDL research files, not in the editor | [477d6a6](https://github.com/Elguajo/Extron-GUI-Studio/commit/477d6a6) |

## 0.5.4 · Key object, canvas menu and touchpad · 2027-01-01

**Dev v0.5.4-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.4-preview) · [Build from source](README.md#run-from-source)

Line up a row by the one button that must not move. Right-click the canvas for the commands you need there, and move around it with two fingers.

With 0.5.2 or 0.5.3 installed, choose **Update available** in the title bar. From 0.5.1 or earlier, run the installer once. The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Arrange by a key object

Select several controls and **Alt+click** the one that is already in the right place. It gets a thick frame and stays, while alignment, gaps and equal sizes follow it.

![Four sound sources stand at different heights; Alt+click makes the third one the key object, and Align top brings the others to it](docs/screenshots/studio-demo-key-object.gif)

- **Release it** with another **Alt+click** or a click on its name in the Control Panel.
- **Prefer a plain click?** Turn on **Settings → Canvas → Click sets the key object**.
- **Same size** now always takes the size of the control you selected first. After you dragged a group it could take another one's.

To try it, open the Restaurant sample, go to **Hall audio** and select the four sound sources.

[Details and tests](docs/history/05-136-key-object.md) · [Manual](docs/manual/arrange.md#key-object)

### Right-click on the canvas

In Design the right button opens a menu for the control or the screen under the mouse. **Select layer** lists everything at that point, so you can reach a control that lies under another one. **Paste here** puts the copy where you clicked.

- **Rename in the list.** Double-click a layer or a screen, or press **F2**.
- **Backspace** deletes, as **Delete** does.
- **The Layers list** scrolls to the control you select on the canvas.

[Details and tests](docs/history/05-134-canvas-menu-and-names.md) · [Manual](docs/manual/design.md#right-click-on-the-canvas)

### Copy, reorder and delete screens

Right-click a page or a popup to duplicate or delete it, or drag its row to change the order. A deleted screen takes the links that lead to it along, and the line at the bottom says how many. **Ctrl+Z** brings everything back in one step. The pages keep the order of the list in the GDL file.

[Manual](docs/manual/logic-and-try.md#copy-reorder-and-delete-screens)

### Two fingers on a touchpad

Slide two fingers to move the canvas in any direction, and pinch to zoom at the pointer. The mouse wheel zooms as before. This needs a precision touchpad. An older one may still zoom when you slide.

[Details and tests](docs/history/05-135-touchpad.md)

### Selecting and copying

- **The selection frame** takes every control it touches, even by a corner. Before, it had to cover a control whole. A card behind other controls joins them only when the frame covers all of it. [Details](docs/history/05-138-marquee-touch.md)
- **Hold Alt over a control**, and a second arrow under the pointer says that a drag will copy it. [Details](docs/history/05-139-copy-cursor.md)

### Fixed

- A setting, the grid or the outline view switched by a screen reader or another assistive program is now kept. Before, only the switch changed. [Details](docs/history/05-137-switches-without-click.md)
- A tool you move with the keyboard keeps its place under the keys when another window takes the keyboard. [Details](docs/history/05-130-toolbar-focus.md)
- **AI agents** can delete, duplicate and reorder screens, and arrange layers by a key object, through the [MCP server](desktop/Mcp/).

### Checked for this release

The editor passed 3,928 checks, and both reference GDL files matched their expected hashes. Projects keep the format of 0.5.3: 25 projects edited in both versions came out the same, and each version opens the files of the other, with copied and reordered pages too. The new animation comes from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-140-dev-release-0-5-4.md)

Still open: the canvas menu, the new selection frame and the copy pointer with a physical mouse, other touchpads and Windows 10, a second monitor and 150% scaling, Verify and Save and Build in GUI Designer of a project with several pages, a clean Windows without .NET and a physical panel.

### Every change since 0.5.3

| Change | Commit |
| --- | --- |
| Key object for alignment, gaps and size | [60870c1](https://github.com/Elguajo/Extron-GUI-Studio/commit/60870c1) |
| Menu on the canvas, names typed in the lists, screens deleted, copied and reordered | [2f43379](https://github.com/Elguajo/Extron-GUI-Studio/commit/2f43379), [666615e](https://github.com/Elguajo/Extron-GUI-Studio/commit/666615e) |
| Two fingers move the canvas, a pinch zooms | [17bec10](https://github.com/Elguajo/Extron-GUI-Studio/commit/17bec10) |
| The selection frame takes what it touches | [8136aa5](https://github.com/Elguajo/Extron-GUI-Studio/commit/8136aa5) |
| Alt over a layer shows that a drag will copy it | [63656fc](https://github.com/Elguajo/Extron-GUI-Studio/commit/63656fc) |
| A switch turned without a click is kept | [78dc121](https://github.com/Elguajo/Extron-GUI-Studio/commit/78dc121) |
| A moved tool keeps the keyboard | [4798ad7](https://github.com/Elguajo/Extron-GUI-Studio/commit/4798ad7) |
| Outside Windows: of two copies saved at once under one name none is lost | [f4bc2b7](https://github.com/Elguajo/Extron-GUI-Studio/commit/f4bc2b7) |
| Animations in place of stills on the site, in the README and the manual | [d6d549e](https://github.com/Elguajo/Extron-GUI-Studio/commit/d6d549e), [895a662](https://github.com/Elguajo/Extron-GUI-Studio/commit/895a662) |
| Steadier checks, not in the editor | [79cde3c](https://github.com/Elguajo/Extron-GUI-Studio/commit/79cde3c), [1c6e089](https://github.com/Elguajo/Extron-GUI-Studio/commit/1c6e089) |
| Plans, not in the editor: ruler guides, shared features of Studio and Jilo, GUI Designer parity | [257b7ce](https://github.com/Elguajo/Extron-GUI-Studio/commit/257b7ce), [de1abd4](https://github.com/Elguajo/Extron-GUI-Studio/commit/de1abd4), [f687621](https://github.com/Elguajo/Extron-GUI-Studio/commit/f687621) |

## 0.5.3 · Rotate, search and workspaces · 2026-12-31

**Dev v0.5.3-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.3-preview) · [Build from source](README.md#run-from-source)

Turn a volume row into a fader with two clicks. Find a layer by name, and keep a panel layout for each way you work.

With 0.5.2 installed, choose **Update available** in the title bar. From 0.5.1 or earlier, run the installer once. The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Rotate and flip

Three buttons beside **Rotation** in the inspector turn the selection 90° to the right or flip it. They work on one control or on several as one piece, and **Ctrl+Z** takes each step back.

![A minus button, the Volume slider and a plus button turn into a column with one click, and a second click flips it so that plus stands on top](docs/screenshots/studio-demo-turn.gif)

- **Flip from the keyboard.** **Shift+H** swaps left and right, **Shift+V** swaps top and bottom.
- **Texts stay level.** A button swaps its width and height, and its text stays easy to read.
- **Quarter turns only.** A control in a GDL file has no angle, so Studio does not offer one.

A slider you turned or flipped, or a label you flipped, works in Studio and in Try. The GDL export refuses it by name until you turn it back.

To try it, open the Restaurant sample, go to **Hall audio** and select **Quieter**, **Volume** and **Louder**.

[Details and tests](docs/history/05-126-turn-and-flip.md) · [Manual](docs/manual/arrange.md#rotation)

### Find a screen or a layer

Press **Ctrl+F** or click the magnifier beside **Screens**, then type a name, the text on a control or its Control ID. Click a heading to fold its list and give the other one more room. Studio remembers which lists you folded.

[Details and tests](docs/history/05-122-screens-fold-search.md) · [Manual](docs/manual/window.md#find-a-command-a-screen-or-a-control)

### A layout for each way you work

A workspace keeps where the panels stand and which of them are shown. **Essentials** is the usual one, and **Compact** puts both side panels on the right as tabs. Arrange the panels your way and choose **Window → Workspace → New workspace…** to keep your own.

**Ctrl+Alt+0** now returns the current workspace to its saved layout. The six commands that detach a panel left the menu: drag the panel by its dots, or find the command with **Ctrl+K**.

[Details and tests](docs/history/05-125-workspaces.md) · [Manual](docs/manual/window.md#workspaces)

### Scrolling without jumps

Lists and panels now glide under the wheel. A touchpad scrolled ten times too fast, and that is fixed. With animations turned off in Windows, the content moves at once.

So far this is measured with simulated input. If it feels wrong with your mouse or touchpad, [tell us](https://github.com/Elguajo/Extron-GUI-Studio/issues).

[Details and tests](docs/history/05-128-smooth-scroll.md)

### Also new

- **Tooltips** show the name of a tool and its key. To read what a tool does as well, turn on **Settings → General → Tool descriptions**. [Details](docs/history/05-123-tooltips.md)
- **Settings → Keys** opens about four times faster, and the shortcuts window three times. [Details](docs/history/05-124-key-lists.md)
- **Project tabs** start in the same place whether the left panel is open or closed. [Details](docs/history/05-054-project-tabs.md)
- **A project packed in a ZIP** opens from a `.sgdl` file. **Ctrl+S** saves a copy as a usual project, and the package stays as it was. [Manual](docs/manual/projects.md)
- **A manual page** covers [alignment, rotation, position and size](docs/manual/arrange.md).
- **AI agents** can rotate and flip with the new `turnLayers` operation of the [MCP server](desktop/Mcp/).

### Checked for this release

The editor passed 3,719 checks, and both reference GDL files matched their expected hashes. Projects keep the format of 0.5.2: both versions open each other's files, one with a turned slider included. The new pictures and the animation come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-129-dev-release-0-5-3.md)

Still open: scrolling and tooltips with a physical mouse and touchpad, a second monitor and 150% scaling, Verify and Save and Build in GUI Designer of a project with several pages or with rounded controls, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel.

### Every change since 0.5.2

| Change | Commit |
| --- | --- |
| Rotate by 90° and flip, in the inspector, the menu and for an agent | [8d46c24](https://github.com/Elguajo/Extron-GUI-Studio/commit/8d46c24) |
| The GDL export refuses a turned slider by name | [6e0fb67](https://github.com/Elguajo/Extron-GUI-Studio/commit/6e0fb67) |
| Lists of screens and layers fold, the search takes their place | [9ee838c](https://github.com/Elguajo/Extron-GUI-Studio/commit/9ee838c) |
| Workspaces take the place of the Detach commands | [3c3a05a](https://github.com/Elguajo/Extron-GUI-Studio/commit/3c3a05a) |
| Lists and panels scroll smoothly | [35ffa7d](https://github.com/Elguajo/Extron-GUI-Studio/commit/35ffa7d) |
| Tooltips in the look of the editor, descriptions by choice | [e3e7b73](https://github.com/Elguajo/Extron-GUI-Studio/commit/e3e7b73), [90eff47](https://github.com/Elguajo/Extron-GUI-Studio/commit/90eff47) |
| Lists of keys build only the rows in view | [6d4789b](https://github.com/Elguajo/Extron-GUI-Studio/commit/6d4789b) |
| The row of tabs starts in one place | [4eba35b](https://github.com/Elguajo/Extron-GUI-Studio/commit/4eba35b) |
| Projects packed in a ZIP open and save as a copy | [257f2f1](https://github.com/Elguajo/Extron-GUI-Studio/commit/257f2f1), [376b854](https://github.com/Elguajo/Extron-GUI-Studio/commit/376b854) |
| Manual page on alignment, rotation, position and size | [6bde652](https://github.com/Elguajo/Extron-GUI-Studio/commit/6bde652), [f0717dd](https://github.com/Elguajo/Extron-GUI-Studio/commit/f0717dd) |
| Research, not in the editor: macOS, the exchange with Figma, target compatibility | [78cab70](https://github.com/Elguajo/Extron-GUI-Studio/commit/78cab70), [393d2df](https://github.com/Elguajo/Extron-GUI-Studio/commit/393d2df), [e7b2556](https://github.com/Elguajo/Extron-GUI-Studio/commit/e7b2556), [28f18de](https://github.com/Elguajo/Extron-GUI-Studio/commit/28f18de) |

## 0.5.2 · Updates inside the editor · 2026-12-30

**Dev v0.5.2-preview.3 for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.2-preview.3)

Install this version manually if you already have Studio 0.5.1 or earlier. Future Dev updates will appear in the title bar. Select **Update available**, keep editing while the installer downloads, then select **Update and restart**. Save changes when asked. Cancel keeps the editor open.

Studio checks the signed release description and installer digest before running the existing installer. It reopens saved project files after a restart. The Windows installer includes .NET Desktop Runtime 10.0.16 and is unsigned.

The released installer was tested on Windows using the public GitHub update feed. Studio detected the update, verified the download, restarted and restored two saved project tabs. [Installation guide](docs/manual/installation.md#built-in-updates) · [Release record](docs/history/05-121-desktop-updates.md).

## 0.5.1 · Type on the canvas · 2026-12-28

**Dev v0.5.1-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.1-preview) · [Build from source](README.md#run-from-source)

Double-click a button and type. The wheel now zooms smoothly to the spot under your mouse.

Projects keep the format of 0.5.0, so both versions open the same files. Coming from 0.4.2 or earlier, read [Before you update](#050--outline-view-and-safer-projects--2026-12-27) first.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Type where the text stands

Double-click a label or a button and change its text right there, in its own font, size and color. Press **Esc** or click elsewhere to keep it. **Ctrl+Z** takes the whole edit back.

![A double click on the Stage mics button opens its text on the canvas, Band mics is typed in its place, and one undo brings the old text back](docs/screenshots/studio-demo-text.gif)

- **Replace all the words.** Select the control, press **Enter** and type.
- **Write a new label.** Press **T**, click an empty place and type.
- **All three states at once.** A button gets the new text in Normal, Feedback and Pressed while they have the same one. If the texts differ, only the state you see changes.
- **One line.** **Enter** finishes the text. Text of several lines is not supported yet.

To try it, open the Restaurant sample, go to **Hall audio** and double-click **Stage mics**.

[Details and tests](docs/history/05-118-canvas-text.md) · [Manual](docs/manual/design.md#edit-text-on-the-canvas)

### A smooth zoom

Each turn of the wheel used to jump by 16%. Now the canvas glides to the new size, and the spot under the mouse stays in place. The keys **Ctrl+=**, **Ctrl+-** and **Ctrl+1** and the buttons in the status line move the same way.

With animations turned off in Windows the size changes at once, as before. A touchpad was not tested. If the zoom feels slow or sharp with your mouse, [tell us](https://github.com/Elguajo/Extron-GUI-Studio/issues).

[Details and tests](docs/history/05-119-smooth-zoom.md) · [Manual](docs/manual/window.md)

### Also new

- **Project tabs** end before **Find** and no longer move when you resize the right panel. [Details](docs/history/05-054-project-tabs.md)
- **AI agents** can change the text of a control with the new `setText` operation of the [MCP server](desktop/Mcp/).

### Checked for this release

The editor passed 3,311 checks, and both reference GDL files matched their expected hashes. The new animation comes from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-120-dev-release-0-5-1.md)

Still open: the zoom with a physical mouse and a touchpad, installing over 0.4.2, a second monitor and 150% scaling, Verify and Save and Build in GUI Designer of a project with several pages or with rounded controls, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel.

### Every change since 0.5.0

| Change | Commit |
| --- | --- |
| The row of tabs ends before the search | [7bdaf82](https://github.com/Elguajo/Extron-GUI-Studio/commit/7bdaf82) |
| The zoom glides to its goal | [6b3e7ba](https://github.com/Elguajo/Extron-GUI-Studio/commit/6b3e7ba) |
| A double click edits the text of a label or a button | [72d8e83](https://github.com/Elguajo/Extron-GUI-Studio/commit/72d8e83) |
| Groundwork for shared styles and button components, not in the editor yet | [92b3797](https://github.com/Elguajo/Extron-GUI-Studio/commit/92b3797) |

## 0.5.0 · Outline view and safer projects · 2026-12-27

**Dev v0.5.0-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.0-preview) · [Build from source](README.md#run-from-source)

See every control in lines, also one under another, get a warning about IDs the control program could confuse, and keep a copy of each earlier project.

**Before you update.** Projects from 0.4.2 and earlier open as before. The first save writes a new format that 0.4.2 cannot open, so Studio keeps a copy of the earlier file first. Update every computer that shares a project.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

**Updated three times on 2026-12-28.** The installer was built again with the changes under [Updated on December 28](#updated-on-december-28). The version number is the same, so if you already have 0.5.0, download it once more. Projects saved in any of these builds open in the others.

### See through the design

A transparent button or one under a shape is hard to find on the canvas. Press **Ctrl+Y**, as in Illustrator, and Design shows every control in lines. Press it again to bring the colors back.

![Outline view in action: Ctrl+Y shows the Hall audio screen in lines, the Mute button under a shape is taken by its line and moved out, and Ctrl+Y brings the colors back](docs/screenshots/studio-demo-outline.gif)

- **Pick a covered control.** Click its line. Inside overlapping controls a click takes the smallest one.
- **Work as usual.** Select, move and resize. Your colors, Logic, Try and the export stay as they are.
- **See more.** **View**, **Outlines** can include hidden layers and the whole area of labels, sliders and ellipses.
- **Redo is now Ctrl+Shift+Z.** Ctrl+Y belongs to the outline view. In a text field it still repeats your typing.

To try it, open the Restaurant sample, go to **Hall audio** and press **Ctrl+Y**.

[Details and tests](docs/history/05-117-outline-view-full.md) · [Manual](docs/manual/design.md#outline-view)
### Wrong IDs are named

Two buttons with one Control ID look the same to the control program. Studio now warns about them in the status line as soon as the project opens, along with IDs that GUI Designer does not take. Click the number to see the controls.

Studio never changes an ID by itself, because your program may rely on it. The export still refuses such a project and names the control and the allowed range.

[Details and tests](docs/history/05-112-extron-in-shared-core.md) · [How to correct an ID](docs/manual/troubleshooting.md#correct-an-id)

### Your earlier project stays

Before the first save in the new format Studio copies the earlier file to `%LOCALAPPDATA%\Extron GUI Studio\Before jilo-4`, or beside the project if that folder cannot be written. If no copy can be made, it does not save.

[Manual](docs/manual/projects.md#projects-from-studio-042-and-earlier)

### Between two pixels

Place a control of an odd width exactly in the middle. **X**, **Y**, **W** and **H** keep two decimals: `100/3` gives 33.33. In 0.4.2 Studio refused such a result.

A GDL holds whole pixels, so the export rounds the sides and the export window names the controls. The project keeps its own numbers.

[Details and tests](docs/history/05-110-whole-pixels-in-gdl.md) · [Manual](docs/manual/export.md#parts-of-a-pixel)

### Also new

- **Popups in Try.** A tap beside the controls of an open popup no longer moves a slider on the page under it.
- **Offline Page.** An empty one keeps its ID when you switch it off and on again.
- **Screen readers** say the names of screens, layers and links in the lists.
- **One core with Jilo.** Studio now shares its canvas and editing tools with [Jilo](https://github.com/Jilo-App/jilo), our editor for other interfaces. GDL, Extron IDs and touch panels stay in Studio. [Details](docs/history/05-109-shared-core.md)
- **AI agents.** The commands of the [MCP server](desktop/Mcp/) are now called `editor_…` instead of `studio_…`. If you connected it, update the path and the skill.

### Updated on December 28

- **Outline view in full.** The earlier builds of 0.5.0 showed only the edges, with **Ctrl+Shift+O**. That key still works. Now you see letters, the parts of a slider and what stands out of the screen, and **Ctrl+Y** switches the view instead of repeating a step.
- **Faster arrow keys.** In the first builds of 0.5.0 each press read the IDs of the whole project again. On a page with 1,000 controls, moving one or 50 of them now takes about half the time. Moving all 1,000 at once is faster too, but still slower than we want.
- **IDs for new kinds of controls.** When Studio learns a new control, earlier projects will give it the right IDs too. The IDs you have stay the same.
- **Copying from an old version.** Controls copied in Studio 0.4.2 or earlier can no longer be pasted. Open the project in the new version and copy them there.
- **AI agents** create new projects only as `.sgdl`. They still open the earlier `.studio.json` files.

[Details and tests](docs/history/05-112-extron-in-shared-core.md) · [Measurements](docs/reference/PERFORMANCE.ru.md#28122026--парные-серии-память-и-регрессия-в-050)

### Checked for this release

The editor passed 3,134 checks, and both reference GDL files matched their expected hashes. The new animation comes from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-114-dev-release-0-5-0.md)

Still open: installing over 0.4.2, a second monitor and 150% scaling, Verify and Save and Build in GUI Designer of a project with several pages or with rounded controls, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel.

### Changes since 0.4.2

The main changes. The [full list](https://github.com/Elguajo/Extron-GUI-Studio/compare/v0.4.2-preview...v0.5.0-preview) has every commit.

| Change | Commit |
| --- | --- |
| A held key turns a switch once | [f4c08bf](https://github.com/Elguajo/Extron-GUI-Studio/commit/f4c08bf) |
| The outline view shows forms and picks by the line, Ctrl+Y | [8ac582a](https://github.com/Elguajo/Extron-GUI-Studio/commit/8ac582a) |
| An arrow key no longer reads the IDs of the whole project | [7b1d7e2](https://github.com/Elguajo/Extron-GUI-Studio/commit/7b1d7e2) |
| Studio itself gives the rules of its IDs and the Offline Page | [dc86fd3](https://github.com/Elguajo/Extron-GUI-Studio/commit/dc86fd3) |
| A project keeps its IDs without the rules | [b4265e2](https://github.com/Elguajo/Extron-GUI-Studio/commit/b4265e2) |
| Layers copied in an earlier version are not pasted | [32a7391](https://github.com/Elguajo/Extron-GUI-Studio/commit/32a7391) |
| What is opened and what a new project may be called are two lists | [fd0d412](https://github.com/Elguajo/Extron-GUI-Studio/commit/fd0d412) |
| Outline view | [548150f](https://github.com/Elguajo/Extron-GUI-Studio/commit/548150f) |
| Repeated and out-of-range IDs are named | [e09e55c](https://github.com/Elguajo/Extron-GUI-Studio/commit/e09e55c) |
| Studio's own largest IDs, manual pages | [d3b7989](https://github.com/Elguajo/Extron-GUI-Studio/commit/d3b7989) |
| An AI agent reads projects with parts of a pixel | [05fef48](https://github.com/Elguajo/Extron-GUI-Studio/commit/05fef48) |
| The export names a Control ID or a page ID out of range | [4440fcd](https://github.com/Elguajo/Extron-GUI-Studio/commit/4440fcd) |
| The copy of an earlier project is always kept | [7fa05f5](https://github.com/Elguajo/Extron-GUI-Studio/commit/7fa05f5) |
| The last free ID is given | [415f685](https://github.com/Elguajo/Extron-GUI-Studio/commit/415f685) |
| An empty Offline Page keeps its ID | [3c74c63](https://github.com/Elguajo/Extron-GUI-Studio/commit/3c74c63) |
| An open popup covers the page under it in Try | [8561294](https://github.com/Elguajo/Extron-GUI-Studio/commit/8561294) |
| The export rounds to whole pixels and names the controls | [bcd66bf](https://github.com/Elguajo/Extron-GUI-Studio/commit/bcd66bf) |
| Places and sizes keep two decimals | [0941374](https://github.com/Elguajo/Extron-GUI-Studio/commit/0941374) |
| Names of list rows for screen readers | [40cabbf](https://github.com/Elguajo/Extron-GUI-Studio/commit/40cabbf) |
| MCP commands are called editor_… | [4d07d07](https://github.com/Elguajo/Extron-GUI-Studio/commit/4d07d07) |
| Studio on the core it shares with Jilo | [27bba4f](https://github.com/Elguajo/Extron-GUI-Studio/commit/27bba4f) |

## 0.4.2 · Even rows and panel windows · 2026-12-27

**Dev v0.4.2-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.4.2-preview) · [Build from source](README.md#run-from-source)

Space and reorder a row of buttons right on the canvas, let the size fields count, and put a side panel on a second monitor. Files from 0.4.0 and 0.4.1 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Space and reorder an even row

Select a row, a column or a grid with even gaps and move the mouse over it. Pink handles appear.

![Four sound sources in an even row: a pink ring in the middle of each button and a pink bar in each gap](docs/screenshots/studio-smart-row-light.png)

- **Drag a bar** to change all gaps in that direction.
- **Drag a ring** to put a control in another place. The others make room. Hold **Ctrl** to swap two controls.
- **Click a ring**, then drag a side of that control to resize it. The gaps stay.
- **Gaps** in the inspector now works with grids too.

[Details and tests](docs/history/05-106-smart-selection.md) · [Manual](docs/manual/arrange.md#even-rows-and-grids)

### Let the fields count

- **Type a sum.** `1280/4` in **W** gives 320. **X**, **Y**, **W** and **H** take `+`, `-`, `*` and `/`. If the result is not a whole number of pixels, Studio names the two nearest ones and changes nothing.
- **Drag the letter** of a field to the right or left to change its value. **Shift** goes by 10, **Esc** cancels, and one undo takes the change back.

[Details and tests](docs/history/05-104-geometry-fields.md) · [Manual](docs/manual/arrange.md#let-studio-count)

### A side panel in its own window

Drag **Pages and layers** or the inspector past the edge of the Studio window and let go.

![The Studio window with the Hall audio screen, and beside it the inspector in a window of its own showing the Mute button](docs/screenshots/studio-panel-window-light.png)

- **It stays there.** Studio opens the panel in the same place next time. If that monitor is gone, the window comes to the one you have.
- **Both panels** can have a window each, or share one as tabs.
- **Bring it back** with the arrow at its top, or put all panels in their usual places with **Ctrl+Alt+0**.

We tested it on one monitor. If you have two, especially with different scaling, [tell us how it works](https://github.com/Elguajo/Extron-GUI-Studio/issues).

[Details and tests](docs/history/05-015-panel-layout.md) · [Manual](docs/manual/window.md#arrange-the-panels)

### Also new

- **Screen names on the map.** After **Arrange screens by links** the names of the lower screens no longer run into the screens above them. A long name is cut short on a small map. [Details](docs/history/05-102-screen-names-on-map.md)

### Checked for this release

The editor passed 2,763 checks, and both reference GDL files matched their expected hashes. The pictures come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-108-dev-release-0-4-2.md)

Still open: a second monitor and 150% scaling, a swap with **Ctrl** with a real mouse, Verify and Save and Build of a project with several pages, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel.

### Every change since 0.4.1

| Change | Commit |
| --- | --- |
| Screen names on the map keep clear of other screens | [404a060](https://github.com/Elguajo/Extron-GUI-Studio/commit/404a060) |
| Handles on even rows, columns and grids | [9d1a4b6](https://github.com/Elguajo/Extron-GUI-Studio/commit/9d1a4b6) |
| Fields that count, names to drag, side panels in their own windows | [33d0575](https://github.com/Elguajo/Extron-GUI-Studio/commit/33d0575) |

## 0.4.1 · Faster linking, pages in GDL and button states · 2026-12-26

**Dev v0.4.1-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.4.1-preview) · [Build from source](README.md#run-from-source)

Link several buttons at once in Logic, export a project with several pages to GDL, and see every state of a button on the canvas. Large projects answer faster. Files from 0.3.6 and 0.4.0 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### What moved

- **Object ID** left the inspector in Design. It stands in Logic. To see it in Design too, click **…** in the inspector and add it.
- **A copy keeps its links.** Until now a copied button had none. A copy pasted into another project still has none.
- **Several buttons** can be selected in Logic, with **Shift** or a frame. Before, it was one at a time.

### Link faster in Logic

Select a button and only its arrows stay bright.

![Four screens of the Boardroom sample in Logic; the arrow from the selected Audio button is bright, the other arrows are pale](docs/screenshots/studio-boardroom-logic-light.png)

- **Several buttons at once.** Select them, press **L** and drag from any of them. One undo takes all the new links back.
- **Copy links** from one button to others with **Ctrl+C** and **Ctrl+V**.
- **Any screen.** Drag an arrow straight across other pages. At the edge of the window the canvas scrolls. Let go on the empty canvas to choose a new page, a new popup or a screen you have.
- **Remove a link.** Click its arrow and press **Delete**.
- **Your own map.** Drag a screen by its name, or choose **Arrange screens by links** under **Screen** in the main menu. The panel does not see the map.
- **Find a control** with **Ctrl+K**: type the name of a screen or a control, or a Control ID such as `8101`.
- **Dead ends.** The status line warns about a page or popup that no link leads to, and about one that nothing leaves.

Studio 0.4.0 refuses to export a project whose screens you moved.

[Links, map and search](docs/history/05-084-logic-tools.md) · [Arrows across pages](docs/history/05-082-link-across-pages.md)

### Export several pages

**Export GDL…** writes all pages of a TLP Pro 1025M project, and the panel starts with your start page.

![The export window after the export: two pages and four controls were written, and two links are listed with their page, button, Control ID and target page](docs/screenshots/studio-export-light.png)

- **Links for the programmer.** A GDL holds no links. After the export Studio lists each one with its page, button, Control ID, event and target page.
- **Not yet.** A project with popups or with its Offline Page switched on is refused, and no file is written.
- **White pages.** A page without a background is white in the GDL, as on the canvas.

A project with three pages opened in GUI Designer 1.28.0.7. Its Verify and Save and Build are not checked yet, so check your own there.

[Details and tests](docs/history/06-011-pages-export.md) · [Manual](docs/manual/export.md)

### See every state of a button

![The Mute button on the Restaurant panel in its gold Feedback colors; the name Feedback is highlighted in the inspector](docs/screenshots/studio-button-states-light.png)

- **Click Normal, Feedback or Pressed** in the inspector, and the selected buttons show that state on the canvas. A field of a state shows it too. The project does not change.
- **One ID in Design.** The inspector shows the Control ID, the number that GUI Designer calls ID.

[Details and tests](docs/history/05-079-feedback-and-id.md) · [Manual](docs/manual/design.md#set-the-states-of-a-button)

### Quicker in large projects

On a test project with 3,000 controls, the middle results on our computer were:

| Action | Before | Now |
| --- | --- | --- |
| Undo | 113 ms | 4 ms |
| Move with an arrow key | 70 ms | 5 ms |
| Save | 178 ms | 64 ms |

They were measured without the graphics card, and yours will differ. Pages with a thousand controls are quicker too, but dragging all of them at once can still lag.

[How it was measured](docs/history/05-019-performance.md)

### Also new

- **One look for every window.** The export opens as a card over the editor, and **Esc** closes it. Search fields, switches and buttons look the same everywhere. [Details](docs/history/05-078-one-look.md)
- **A field follows undo again.** After **Esc** or a refused value, a field in the inspector kept its old number when you undid a change. [Details](docs/history/05-099-field-after-escape.md)
- **Changelog.** The documentation has a [short list of changes](https://elguajo.github.io/Extron-GUI-Studio/docs/changelog/) by version. [Details](docs/history/05-090-changelog.md)
- **For developers.** `dev.ps1` prepares a fresh clone in one command. [Details](docs/history/05-087-dev-script.md)

### Checked for this release

The editor passed 2,469 checks, and both reference GDL files matched their expected hashes. The pictures come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-100-dev-release-0-4-1.md)

Still open: the new Logic gestures with a real mouse, 150% scaling and a second monitor, Verify and Save and Build of a project with several pages, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel.

### Every change since 0.4.0

| Change | Commit |
| --- | --- |
| Edits, undo and saving stay quick in large projects | [610c782](https://github.com/Elguajo/Extron-GUI-Studio/commit/610c782) |
| One look for every window | [24df372](https://github.com/Elguajo/Extron-GUI-Studio/commit/24df372) |
| Every state of a button on the canvas | [fc17a26](https://github.com/Elguajo/Extron-GUI-Studio/commit/fc17a26) |
| One ID in Design | [df3e5b3](https://github.com/Elguajo/Extron-GUI-Studio/commit/df3e5b3) |
| Arrows across pages, the canvas scrolls at its edge | [de40133](https://github.com/Elguajo/Extron-GUI-Studio/commit/de40133) |
| Links for several buttons and in copies, the map, search and warnings | [580dd15](https://github.com/Elguajo/Extron-GUI-Studio/commit/580dd15) |
| Several pages in GDL, with a list of links | [9622702](https://github.com/Elguajo/Extron-GUI-Studio/commit/9622702) |
| Files of 0.3.6 and 0.4.0 checked | [d61a6cb](https://github.com/Elguajo/Extron-GUI-Studio/commit/d61a6cb) |
| One-command setup for developers | [75396c8](https://github.com/Elguajo/Extron-GUI-Studio/commit/75396c8) |
| Measurements in CI | [ff1c7c8](https://github.com/Elguajo/Extron-GUI-Studio/commit/ff1c7c8) |
| Changelog in the documentation | [a4d2f18](https://github.com/Elguajo/Extron-GUI-Studio/commit/a4d2f18) |
| Pages of a thousand controls stay quick | [3c24e41](https://github.com/Elguajo/Extron-GUI-Studio/commit/3c24e41) |
| Control Panel and inspector as parts of their own | [fa09047](https://github.com/Elguajo/Extron-GUI-Studio/commit/fa09047) |
| Commands of the Layer menu outside the editor window | [ae0ae67](https://github.com/Elguajo/Extron-GUI-Studio/commit/ae0ae67) |
| A field follows undo after Esc | [b10509e](https://github.com/Elguajo/Extron-GUI-Studio/commit/b10509e) |

## 0.4.0 · Home page, clipboard, groups and your own keys · 2026-12-25

**Dev v0.4.0-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.4.0-preview) · [Build from source](README.md#run-from-source)

Your projects have a Home page now. Controls can be cut, pasted, grouped, locked and hidden, and every key can be changed. Files from 0.3.8 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### What moved

- **Save** left the top bar, and the house took its place. Press **Ctrl+S**, use the menu or click **Not saved** in the status line.
- **Paste appearance** is on **Ctrl+Shift+B**. **Ctrl+Shift+V** pastes controls in the same place now.
- **Alt held before a drag** pulls out a copy. To switch snapping off, press **Alt** after the drag has started.

### Home page

The house at the top left opens your projects. Each card shows the start page of the project and when it last changed.

![The Home page with recent projects as cards, starred projects on the left and new projects by touch panel](docs/screenshots/studio-home-page-light.png)

- **Find a project** by its name or folder, star the ones you need often, and switch between a grid and a list. Sort by the last opened, the last edited or the name, or show one panel's projects.
- **Copy or rename.** Right-click a project. A copy goes beside the original. An open project stays open when you rename it, with its unsaved changes.
- **Drag files in.** Drop project files from Explorer anywhere in the window, and each opens in its own tab.
- **New project without a question.** Click a touch panel and start. Studio asks for the file at the first save.
- **Four examples.** Restaurant and Boardroom join Home and Audio.

[Details and tests](docs/history/05-074-home-page.md)

### Cut, copy, paste and group

Controls go to another screen, another project tab or another Studio window.

![The volume controls of the Hall audio screen selected as one group; a line marks their rows in the layer list](docs/screenshots/studio-groups-light.png)

- **Paste** in the middle of the view with **Ctrl+V**, in the same place with **Ctrl+Shift+V** or on every page with **Ctrl+Alt+Shift+V**.
- **IDs stay safe.** A control you cut and paste keeps its Object ID and Control ID. A copy beside the original gets new ones.
- **Group** with **Ctrl+G**: one click selects and moves all of it. Hold **Ctrl** and click to take one control inside. **Ctrl+Shift+G** takes the group apart. The GDL file does not change.
- **Repeat a copy.** Pull a copy out with **Alt**, then press **Ctrl+D** for the next one at the same distance.

[Clipboard](docs/history/05-075-clipboard-keys.md) · [Groups](docs/history/05-076-groups.md) · [Repeated copies](docs/history/05-070-copy-repeat.md)

### Order, lock and hide layers

- **Drag a row** in the layer list to change what stands in front.
- **Lock** a background with its lock or **Ctrl+2**, and the canvas passes over it. **Hide** a layer with its eye or **Ctrl+3**. **Ctrl+Alt+2** and **Ctrl+Alt+3** bring back everything on the screen.
- **Hidden layers are exported.** Hiding works only in Studio, so the panel shows them. The export window names them first.

Studio 0.3.8 and earlier do not know locks, hiding and groups, and refuse to export a project that uses them.

[Order](docs/history/05-069-layer-list-drag.md) · [Lock and hide](docs/history/05-071-lock-hide.md)

### Your own keys

![The list of keyboard shortcuts with a search, a group and the keys of every command](docs/screenshots/studio-shortcuts-light.png)

- **Change any key** of a command or a tool in **Settings → Keys**. If another command has it, Studio asks first.
- **See them all** with **Ctrl+/** or the keyboard at the bottom right. Search by name or by key, or show only the keys you changed.
- **Use my own shortcuts** switches between your keys and the usual ones. Yours are kept.

[Changing keys](docs/history/05-067-custom-keys.md) · [The list](docs/history/05-073-shortcuts-window.md)

### Also new

- **Select similar.** Select a button and click the first tool on the Control Panel: every layer on the screen with the same look is selected. In the Restaurant sample, **Radio** on **Hall audio** gives 8 buttons. [Details](docs/history/05-068-control-panel-fields.md)
- **Less repetition.** X, Y, W, H and Control ID stand only in the inspector. To bring them back to the Control Panel, click **☰**. [Details](docs/history/05-068-control-panel-fields.md)
- **Clearer selection.** One sharp line marks the selection, and pointing at a row in the layer list outlines its layer on the canvas. [Details](docs/history/05-066-selection-frame.md)
- **About Studio** is at the end of the main menu. Click the version to copy it for a report. [Details](docs/history/05-072-about-menu.md)
- **Documentation.** The [manual and developer guides](https://elguajo.github.io/Extron-GUI-Studio/docs/) are a site of their own.

### Checked for this release

The editor passed 2,045 checks, and both reference GDL files matched their expected hashes. The pictures come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-077-dev-release-0-4-0.md)

Still open: the Home page, clipboard, groups and pulling out a copy with a real mouse, 150% scaling and a second monitor, a comparison with GUI Designer itself, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.8

| Change | Commit |
| --- | --- |
| Sharper selection line, layers outlined from the list | [fa443cd](https://github.com/Elguajo/Extron-GUI-Studio/commit/fa443cd) |
| Your own keys in Settings | [e82d68a](https://github.com/Elguajo/Extron-GUI-Studio/commit/e82d68a) |
| Select similar, fewer fields on the Control Panel | [152417a](https://github.com/Elguajo/Extron-GUI-Studio/commit/152417a) |
| Manual and developer guides as a site | [4f6d7e1](https://github.com/Elguajo/Extron-GUI-Studio/commit/4f6d7e1) |
| Layer order by dragging, repeated copies, lock and hide | [5f18d18](https://github.com/Elguajo/Extron-GUI-Studio/commit/5f18d18) |
| About Studio in the main menu | [eb7de14](https://github.com/Elguajo/Extron-GUI-Studio/commit/eb7de14) |
| Home page | [4e35ac7](https://github.com/Elguajo/Extron-GUI-Studio/commit/4e35ac7) |
| Clipboard, groups, the list of shortcuts, the new About window | [a8aea1f](https://github.com/Elguajo/Extron-GUI-Studio/commit/a8aea1f) |

## 0.3.8 · Panel tabs, group resize and select by type · 2026-12-24

**Dev v0.3.8-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.8-preview) · [Build from source](README.md#run-from-source)

Several selected controls now resize together, one click selects all buttons or labels of a screen, and the two side panels can share one place as tabs. Projects keep their format, so files from 0.3.7 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Resize several controls together

Drag a corner or a side of the frame around the selected controls. Their places and sizes change together, and equal buttons stay equal.

![Four sound sources selected on the Hall audio screen, with a point on each corner of the frame around them](docs/screenshots/studio-group-light.png)

- **Shift** keeps the proportions, **Alt** resizes from the center and **Esc** cancels.
- **Font sizes, corners and lines stay** as they are, as with a single control.
- **Whole pixels.** GDL stores whole numbers, so after a resize two gaps may differ by 1 pixel. The equal gaps button on the Control Panel evens them out.
- **What changed.** A press right on the corner or the edge of a group now resizes it. Drag from the middle to move it.

AI agents can do the same through the [MCP server](desktop/Mcp/README.ru.md). [Details and tests](docs/history/05-061-group-resize.md)

### Select all controls of one type

With nothing selected, the Control Panel shows what is on the screen: how many buttons, labels, shapes and sliders. Click one to select them all, then give them a color or a size together.

![Home with nothing selected; the Control Panel lists 26 controls, 3 buttons, 6 labels and 17 shapes](docs/screenshots/studio-select-by-type-light.png)

- **The screen background moved.** It used to stand here too. It is in the inspector on the right.
- **The states of a button moved.** Normal, Feedback and Pressed are only in the inspector now, all three at once. With several buttons selected you can change the colors of a state for all of them. If the inspector is collapsed or behind a tab, open it first.
- **Colors of the project.** Click any color swatch in the inspector to choose from them.

[Details and tests](docs/history/05-063-select-by-kind.md)

### Side panels in tabs

Drag **Pages and layers** onto the middle of the inspector, or the other way round. Both take one place, each behind its tab, and the canvas gets the free side.

![Pages and layers and the inspector in one panel on the right, each behind its tab; the inspector shows the selected Mute button](docs/screenshots/studio-panel-tabs-light.png)

- **Click a tab** to show its panel. **Drag a tab** to take that panel out again. The dots beside the tabs move both.
- **Change the width.** Drag the edge of a panel beside the canvas. Double-click the edge for the usual width.
- **From the menu.** **Window → Panels in tabs** does the same, and so does a right click on the top of a panel.
- **Ctrl+Alt+0** puts both panels back at their own edges. If you change nothing, they stay where they were.

[Details and tests](docs/history/05-062-panel-tabs.md)

### Checked for this release

The editor passed 1,688 checks, and both reference GDL files matched their expected hashes. Group resize and panel tabs were tried with a real mouse at 135% scaling. The pictures come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-064-dev-release-0-3-8.md)

Still open: select by type and the states of several buttons with a real mouse, Shift, Alt and Esc with a real mouse while a group is resized, 150% scaling and a second monitor, a comparison with GUI Designer itself, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.7

| Change | Commit |
| --- | --- |
| Resize several controls together | [a2e93e4](https://github.com/Elguajo/Extron-GUI-Studio/commit/a2e93e4) |
| Select by type, button states in the inspector | [87d3c17](https://github.com/Elguajo/Extron-GUI-Studio/commit/87d3c17) |
| Side panels in tabs, with a width you set | [0ac0f99](https://github.com/Elguajo/Extron-GUI-Studio/commit/0ac0f99) |
| Where the time goes on a large project; nothing in the editor changed | [d2907ad](https://github.com/Elguajo/Extron-GUI-Studio/commit/d2907ad) |

## 0.3.7 · Alignment and new toolbar tools · 2026-12-24

**Dev v0.3.7-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.7-preview) · [Build from source](README.md#run-from-source)

GUI Designer's alignment tools now stand on the Control Panel, one click away. The toolbar on the left got new tools in their place: same size, tidy up, and copying the appearance of a control. Projects keep their format, so files from 0.3.6 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Align and space from the Control Panel

Select several controls and the Control Panel shows three groups of buttons, in the order GUI Designer has them.

![Four sound sources selected on the Hall audio screen; the Control Panel shows the buttons that align them, place them on the screen and change the gaps between them](docs/screenshots/studio-align-light.png)

- **Align to each other.** Left, center, right, top, middle and bottom. The **Alt** keys do the same and now always go by the selection.
- **Align to the screen.** The selected controls move together, as one group. Before, each one went to the edge by itself. The switch between selection and screen is gone. For a single control only this group is shown.
- **Gaps.** Make them equal, larger, smaller or none, across and down. A click changes a gap by 1 pixel, and with **Shift** by 10. You can still type an exact number.
- **What moved behind "…".** With several controls selected, colors and font size may not fit in the row. They are behind **…** and in the inspector.

[Details and tests](docs/history/05-057-align-tools.md)

### New tools on the toolbar

![The toolbar with its list open: Size, Tidy up, Copy appearance, Paste appearance and Layer order are chosen, the align and gap tools are below](docs/screenshots/studio-toolbar-tools-light.png)

- **Size.** Give the selected controls the width, the height or the whole size of the one you selected first.
- **Tidy up.** Put controls into a row, a column or a grid with even gaps. Their sizes stay as they are.
- **Copy and paste appearance.** Copy the font, colors of every state, corners and lines to other controls with **Ctrl+Shift+C** and **Ctrl+Shift+V**, also in another project tab. Labels, positions, Object ID and Control ID stay.
- **Layer order** stays on the toolbar. The align and gap tools are still in the list behind **…**.
- **A tool you cannot use yet** says what it needs, such as a second selected control.

AI agents can do the same through the [MCP server](desktop/Mcp/README.ru.md). [Details and tests](docs/history/05-058-toolbar-tools.md)

### Larger points on the selection

The points on the corners of a selected control were hard to see. They are almost twice as large now and grow with the zoom. The point beside the mouse grows by half, and you can take it anywhere you see it. Several controls selected together have no points: Studio moves a group but does not resize it by dragging. [Details and tests](docs/history/05-060-selection-points.md)

### If you arranged the panels yourself

Studio keeps your own set of tools, so the new ones do not appear by themselves. Add them from **☰** on the Control Panel and **…** on the toolbar, or press **Reset** there.

### Smaller fix

The lines under the top bar, project tabs and Control Panel and above the status line no longer let the background show through. [Details](docs/history/05-053-panel-seam.md)

### Checked for this release

The editor passed 1,595 checks, and both reference GDL files matched their expected hashes. The pictures come from the code of this release. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-059-dev-release-0-3-7.md)

Still open: the new tools with a real mouse, a comparison with GUI Designer itself, 150% scaling and a second monitor, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.6

| Change | Commit |
| --- | --- |
| Solid lines around the bars | [937bcde](https://github.com/Elguajo/Extron-GUI-Studio/commit/937bcde) |
| Alignment tools on the Control Panel | [b4921ba](https://github.com/Elguajo/Extron-GUI-Studio/commit/b4921ba) |
| Size, tidy up and appearance on the toolbar | [c58feaa](https://github.com/Elguajo/Extron-GUI-Studio/commit/c58feaa) |
| Larger points on the selection | [fff9f08](https://github.com/Elguajo/Extron-GUI-Studio/commit/fff9f08) |
| Core reads and writes the draft `.sgdl` package; the editor does not use it yet | [565378c](https://github.com/Elguajo/Extron-GUI-Studio/commit/565378c), [06a7106](https://github.com/Elguajo/Extron-GUI-Studio/commit/06a7106) |

## 0.3.6 · Project tabs, SGDL files and a light theme · 2026-12-24

**Dev v0.3.6-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.6-preview) · [Build from source](README.md#run-from-source)

Several projects stay open in one window. A new project starts as an empty canvas, for a touch panel or in any size you draw. Studio saves it in its own file type, **.sgdl**. The editor also has a light theme.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Project tabs

Every project you open gets a tab in the top bar, with its own undo history, selection, mode and view. Opening another project no longer closes the first one.

- **Switch and close.** **Ctrl+Tab** goes to the next tab and **Ctrl+Shift+Tab** to the one before it. **Ctrl+W**, the cross or the middle mouse button closes a tab. Drag a tab to change the order.
- **Unsaved work.** A dot marks a project with unsaved changes. Studio asks about it when you close its tab or the window, not when you open another file.
- **Shorter top bar.** **Save** is an icon now, and the command search says **Find**.
- **Not yet.** After a restart Studio opens the last project, not every tab.

### A canvas of any size

The plus beside the tabs, or **Ctrl+N**, opens an empty canvas. Choose a touch panel on the right, or drag on the empty field to draw a canvas from 1 to 10,000 pixels a side. **Shift** keeps it square and **Alt** draws from the middle.

![Restaurant, Boardroom and Untitled in tabs; on the empty canvas a frame of 480 × 300 pixels is being drawn, and the touch panels are listed on the right](docs/screenshots/studio-new-canvas-light.png)

- **Choose the panel later.** Your controls stay where they are, and one undo takes the choice back. A touch panel you have already chosen cannot be changed.
- **More pages.** In a project with pages, the **Canvas** tool (**F**) adds a page of the same size.
- **No file name at the start.** Studio asks for it when you save. Until then it keeps a recovery copy.
- **GDL needs a touch panel.** Without one, export says why and writes no file.
- **Older versions.** Projects made for a touch panel keep their format. A project with its own canvas size does not open in 0.3.5 or earlier.

[Tabs and canvas: details and tests](docs/history/05-054-project-tabs.md)

### Projects in .sgdl

New projects and **Save as** now write `.sgdl`, the extension of Studio's own project files. A project in it keeps the screens, the links and the Extron IDs together. It is separate from `.gdl`, the layout file you export for GUI Designer.

- **Your older projects.** Files ending in `.studio.json` open as before, and **Ctrl+S** saves them in place. **Save as** makes an `.sgdl` copy and leaves the old file alone.
- **Opening it in 0.3.5.** Choose **Studio 0.3.5 and earlier (*.studio.json)** in the save window. A canvas of its own size still needs 0.3.6.
- **What is inside.** In 0.3.6 the content is the same readable JSON as before. The next structure, a package with pictures and shared components, is a [draft for discussion (RU)](docs/format/SGDL_SPEC.ru.md). The editor does not write it yet. If you get such a file later, 0.3.6 says that it needs a newer Studio.
- **AI agents** can create, read and edit `.sgdl` projects through the [MCP server](desktop/Mcp/README.ru.md).
- **Not yet.** Double-clicking an `.sgdl` file in Windows does not open Studio. Use **Ctrl+O**. Studio cannot open `.gdl` files either.

[Details and tests](docs/history/06-007-sgdl-files.md)

### Light theme

**Settings → General → Theme** switches the editor between dark and light at once. Dark stays the default. The theme colors the editor only, so your project and its GDL do not change. The export window looks the same in both themes. [Details and tests](docs/history/05-049-light-theme.md)

![The Restaurant sample in the light theme: screens and layers on the left, the Hall audio page on the canvas, properties of Mute on the right](docs/screenshots/studio-home-design-light.png)

### The canvas after sleep

After the computer slept, the canvas could stay black until you restarted Studio. Studio now notices that the graphics card dropped the picture and makes the canvas again. The project, selection and zoom stay as they were. We tested this by taking the picture away on purpose. **Nobody has checked a real sleep yet**, so please [tell us](https://github.com/Elguajo/Extron-GUI-Studio/issues) if the canvas stays black. [Details and tests](docs/history/05-050-canvas-after-sleep.md)

### Toolbar and Control Panel

- **Only tools on the toolbar.** Its list now holds the align, gap and layer order tools. Menu commands you put there in 0.3.5, such as **Duplicate**, no longer show. They are still in the menu, and the Control Panel still takes them. [Details and tests](docs/history/05-046-fill-panels.md)
- **Close the Control Panel.** The button at its right end closes it. The same button then stands in the top bar and brings it back. [Details and tests](docs/history/05-051-close-control-panel.md)

![The toolbar list with groups and single align and gap tools; Align left, Equal vertical gaps and Send to back stand on the toolbar](docs/screenshots/studio-toolbar-light.png)

### Smaller fixes

- The canvas no longer shows through between docked panels at display scaling such as 135%. [Details](docs/history/05-053-panel-seam.md)
- The dashed line around the canvas after a key press is gone. [Details](docs/history/05-052-canvas-focus-line.md)

### Checked for this release

The editor passed 1,418 checks, and both reference GDL files matched their expected hashes. The pictures come from this build. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-055-dev-release-0-3-6.md)

Still open: drawing a canvas and dragging a tab with a real mouse, a real sleep, 150% scaling and a second monitor, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.5

| Change | Commit |
| --- | --- |
| Light theme | [8fe7714](https://github.com/Elguajo/Extron-GUI-Studio/commit/8fe7714) |
| No focus line around the canvas | [6c50492](https://github.com/Elguajo/Extron-GUI-Studio/commit/6c50492) |
| No canvas between docked panels | [ac6dc5c](https://github.com/Elguajo/Extron-GUI-Studio/commit/ac6dc5c) |
| Project tabs and a canvas of any size | [07d52fa](https://github.com/Elguajo/Extron-GUI-Studio/commit/07d52fa) |
| Projects in `.sgdl` | [ea47aa8](https://github.com/Elguajo/Extron-GUI-Studio/commit/ea47aa8) |
| The canvas comes back after sleep | [688adce](https://github.com/Elguajo/Extron-GUI-Studio/commit/688adce) |
| Only tools on the toolbar, a button that closes the Control Panel | [2b1f17e](https://github.com/Elguajo/Extron-GUI-Studio/commit/2b1f17e) |

## 0.3.5 · Panels you fill yourself · 2026-12-23

**Dev v0.3.5-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.5-preview) · [Build from source](README.md#run-from-source)

You choose the tools on the left and the properties on the right. The window lost the buttons and labels that repeated each other, so the lists and the canvas have more room. Projects keep the same format, so files from 0.3 open as before.

**The installer was replaced on 2026-12-23.** In the first 0.3.5 setup the buttons that fold the side panels were white double arrows. If you downloaded it, download 0.3.5 again and run it over the installed copy. The current setup matches the checksum in `SHA256SUMS.txt`.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Fill the toolbar

The vertical toolbar on the left takes any command of the main menu. Click **…** under its tools, then drag a tool onto it, along it or off it. A click in the list adds or removes a tool, and **Reset** brings back the usual set.

![The toolbar list open beside the toolbar: groups and menu commands with a search, and Duplicate, Delete and Fit added to the toolbar](docs/screenshots/studio-toolbar.png)

- **Docked or floating.** Docked, the toolbar is a flat column beside a side panel, on the left or the right. Drag it off by the dots and it becomes a card over the canvas. A blue zone shows where it will dock.
- **Your earlier choice stays.** Groups you took off in 0.3.4 stay off.
- **Not yet.** You cannot combine tools into your own groups.

[Filling](docs/history/05-046-fill-panels.md) · [Docking](docs/history/05-041-arrange-dock.md)

### Choose what the inspector shows

Click **…** under the properties to take off the sections you do not need and put the rest in your order. The choice applies to every layer in Design and does not change the project. Logic keeps its own view.

![The inspector being arranged: its sections as a list on the right and the same sections with check marks beside it](docs/screenshots/studio-inspector.png)

[Details and tests](docs/history/05-046-fill-panels.md)

### More room, less repetition

- **The Control Panel stands between the side panels.** Docked side panels run from the top bar to the status line. Detach or fold one and the Control Panel takes its room. The name of the selected layer is gone from it, so more sections fit. [Layout](docs/history/05-042-control-panel-between.md) · [Name](docs/history/05-045-selection-name.md)
- **The side panels start with their content.** The **Add** and **Panel** tiles, the project name and the row with the model and **Export** are gone. In Try both panels are hidden. [Tiles](docs/history/05-039-less-repetition.md) · [Project name](docs/history/05-043-project-name-row.md) · [Model and Export](docs/history/05-044-right-panel-head.md)
- **Quieter fold buttons.** The buttons that fold and unfold the side panels show the same panel icon as the **Panels** menu, in the style of the other buttons. The tip says **Collapse** or **Expand**. Most pictures here still show the old arrows. [Details and tests](docs/history/05-048-fold-buttons.md)

Where the commands are now:

| Before | Now |
| --- | --- |
| **Export** on the right panel | **Export GDL** in the menu behind the Studio icon, or **Ctrl+Alt+E** |
| **Screens** and **Controls** tiles | **+ New** above the screens and the bottom bar |
| Start page and Offline Page | The panel model in the status bar |
| Project name | The tip of **Saved** in the status bar |

### Smoother panning

The canvas now moves between the steps of the mouse and stops exactly where you let go. [Details and tests](docs/history/05-040-pan.md)

### A larger sample

[Restaurant](editions/ExtronStudio/samples/Restaurant.json) is a made-up venue with five pages, a popup, 170 layers and 20 links: audio for two zones, a video wall and scenes. Open it with **Ctrl+O** from a copy of the repository. The installer does not include it. GDL export does not cover projects with several pages yet.

### Reset

**Ctrl+Alt+0** returns every panel to its place. It no longer changes which tools stand on the toolbar. The toolbar, the inspector and the Control Panel each have a **Reset** in their own list.

### Checked for this release

The editor passed 1,252 checks, and both reference GDL files matched their expected hashes. In the built application, tools and sections were added and removed on a copy of the Audio sample through UI Automation, without a real mouse. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-047-dev-release-0-3-5.md)

Still open: dragging tools and sections with a real mouse, 150% scaling and a second monitor, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.4

| Change | Commit |
| --- | --- |
| Smoother panning | [e94c1d0](https://github.com/Elguajo/Extron-GUI-Studio/commit/e94c1d0) |
| Toolbar and inspector filled by the user, docked toolbar, less repetition | [e5daf6a](https://github.com/Elguajo/Extron-GUI-Studio/commit/e5daf6a) |
| Release preparation | [1f05467](https://github.com/Elguajo/Extron-GUI-Studio/commit/1f05467) |
| Restaurant sample and new pictures | [c7ab62d](https://github.com/Elguajo/Extron-GUI-Studio/commit/c7ab62d) |
| Fold buttons in the style of the window | [6f903c0](https://github.com/Elguajo/Extron-GUI-Studio/commit/6f903c0) |

## 0.3.4 · Control Panel and movable panels · 2026-12-23

**Dev v0.3.4-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.4-preview) · [Build from source](README.md#run-from-source)

A new row under the menu shows what you change most often in the selection, and you choose what stands on it. The side panels can now come off the edges. Projects keep the same format, so files from 0.3 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### Edit the selection from the top

Select a button in **Design**. The Control Panel shows its state, colors, text, position, size and Control ID. In **Logic** it shows the action, the link button and the IDs.

![Three source buttons selected on the Restaurant panel: the Control Panel shows their shared colors and font size, and the inspector shows a gap of 12 pixels](docs/screenshots/studio-arrange.png)

- **Several layers at once.** Select a group and type a value to give it to every layer. A dash means that the layers differ.
- **Same size.** Two buttons give the group the width or height of the layer you selected first.
- **Align to the screen.** Choose **To screen** beside the alignment buttons to move each layer of a group to the edge or center of its screen.
- **Project colors.** Click a swatch to pick a color already used in the project.
- What does not fit in the window waits behind **…**.

### Arrange the Control Panel

Click **☰** at the right end of the panel. Drag sections and commands onto the panel, along it or off it. A click in the list adds or removes an item, and the search finds any command of the main menu. Design and Logic keep separate sets, and **Reset** brings back the original one. The arrows, **Space** and **Tab** work here too.

![The Control Panel being arranged: its sections as chips under the menu, and the list of sections with a search on the right](docs/screenshots/studio-control-panel.png)

[Details and tests](docs/history/05-037-control-panel.md)

### Move the side panels

Pages and layers and the inspector are now docked flush with the edges and take their full height. Drag a panel by its top strip to float it over the canvas. Near either edge a blue zone shows where it will dock, also beside the other panel. Double-click the strip to collapse the panel, or right-click it for the same commands. **Ctrl+Alt+0** puts everything back.

![The inspector floating over the Restaurant panel while screens and layers stay docked on the left](docs/screenshots/studio-panels.png)

Places saved for the side panels in earlier versions are not used. [Details and tests](docs/history/05-015-panel-layout.md)

### Save from the top bar

**Save** stands beside the Studio icon and turns light while there are unsaved changes. Undo, redo, panels and settings are next to it, the file name is in the middle and the command search is on the right. Settings now name the languages **English** and **Русский**. [Details and tests](docs/history/05-034-menu-bar.md)

### For developers

- Agents get the new operations through [MCP](desktop/Mcp/README.ru.md): `setProperties`, `matchLayers` and `alignLayersToScreen`.
- `Studio.Tests.exe --sides` and `--control` run only the side panel and Control Panel checks. The independent parts can run at the same time.
- [Boardroom opens in a browser](docs/format/preview.html) without Studio, from the draft of an open project format. The [architecture](docs/format/STUDIO_ARCHITECTURE.ru.md) and [research of 12 editors](docs/research/editors/README.ru.md) behind it are proposals. Studio's own file format has not changed.

### Checked for this release

The editor passed 1,165 checks, and both reference GDL files matched their expected hashes. The Control Panel, the side panels, saving and Try were also tried together with a mouse and keyboard on one monitor at about 135% scaling. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-038-dev-release-0-3-4.md)

Still open: 150% scaling and a second monitor, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.3

| Change | Commit |
| --- | --- |
| Control Panel and its settings, operations for several layers | [162b041](https://github.com/Elguajo/Extron-GUI-Studio/commit/162b041) |
| Side panels dock and float, Save and the tools beside the icon | [d00d5e3](https://github.com/Elguajo/Extron-GUI-Studio/commit/d00d5e3) |
| Both together | [819f874](https://github.com/Elguajo/Extron-GUI-Studio/commit/819f874) |
| Release preparation, checks independent of the screen size | [7ee56f7](https://github.com/Elguajo/Extron-GUI-Studio/commit/7ee56f7), [b037a0d](https://github.com/Elguajo/Extron-GUI-Studio/commit/b037a0d) |
| Browser viewer for the open format draft, research of 12 editors | [dfa1185](https://github.com/Elguajo/Extron-GUI-Studio/commit/dfa1185) |
| Studio's own behavior is the reference for new work | [4225723](https://github.com/Elguajo/Extron-GUI-Studio/commit/4225723) |
| Research and draft of an open project format | [f37a8e1](https://github.com/Elguajo/Extron-GUI-Studio/commit/f37a8e1) |

## 0.3.3 · One menu and command search · 2026-12-23

**Dev v0.3.3-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.3-preview) · [Build from source](README.md#run-from-source)

Every editor command is now in one menu, and you can find it by name. Projects keep the same format, so files from 0.3 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### One menu for every command

The top bar replaces the Windows title bar and the old **File** button. Click the Studio icon or press **F10** to open the menu.

![The main menu open at Layer, then Align: six alignment commands with their shortcuts](docs/screenshots/studio-menu.png)

- **Same places every time.** The menu lists the same commands in Design and Logic. A command that cannot run now is dimmed, and each one shows its shortcut.
- **Unsaved changes.** A dot appears before the file name.
- **Undo and redo** have buttons on the right.
- **The window** still moves by the bar, maximizes with a double-click and offers Windows 11 Snap layouts over the maximize button.

[Details and tests](docs/history/05-034-menu-bar.md)

### Find a command by name

Press **Ctrl+K** and type part of the name. Each result shows where the command is in the menu and its shortcut. **Enter** runs it.

![Command search with the word align: six commands, their place in the menu and their shortcuts](docs/screenshots/studio-search.png)

### Hide the panels

**Panels** on the right shows or hides pages and layers, the arrange panel and the inspector. **Ctrl+\\** leaves only the canvas, and pressing it again brings the panels back.

### New shortcuts

| Keys | Action |
| --- | --- |
| **F10** | Open the menu |
| **Ctrl+K** | Find a command |
| **Ctrl+\\** | Canvas only |
| **Ctrl+=** · **Ctrl+-** | Zoom in · out |
| **Ctrl+0** · **Ctrl+1** | Fit everything · 100% |
| **Ctrl+'** | Dot grid |
| **Ctrl+Alt+E** | Export GDL |

**Help → About Studio** now shows the version you have.

### For developers

- Commands are described once, in [EditorWindow.Commands.cs](desktop/Windows/EditorWindow.Commands.cs). The menu, shortcuts, search, arrange panel and right-click menus are built from that table.
- `Studio.Tests.exe --top` runs only the top bar checks.
- Plans for [speed on large projects](docs/reference/PERFORMANCE.ru.md), [security fixes](docs/history/05-019-security-plan.md), an [easier first contribution](docs/DEVELOPMENT_ROADMAP.ru.md#удобство-разработки-по-этапам) and [pasting from Figma](docs/history/06-001-figma-paste.md) are published. None of them is built yet.

### Checked for this release

The editor passed 1016 checks, and both reference GDL files matched their expected hashes. The menu, search and window controls were also tried with a mouse and keyboard on one monitor at about 135% scaling. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-035-dev-release-0-3-3.md)

Still open: the top bar at 150% scaling and on a second monitor, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.2

| Change | Commit |
| --- | --- |
| Menu, command search and window buttons in the top bar | [1af8a38](https://github.com/Elguajo/Extron-GUI-Studio/commit/1af8a38) |
| Plans for speed, security, contributors and Figma paste | [c40f81d](https://github.com/Elguajo/Extron-GUI-Studio/commit/c40f81d) |

## 0.3.2 · Status bar and scaling on every monitor · 2026-12-22

**Dev v0.3.2-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.2-preview) · [Build from source](README.md#run-from-source)

Studio has a status bar, and it now draws itself at the scale of the monitor its window is on. Projects keep the same format, so files from 0.3 open as before.

**The installer was replaced on 2026-12-22.** The first 0.3.2 setup had no status bar. If you downloaded it, download 0.3.2 again and run it over the installed copy. The current setup matches the checksum in `SHA256SUMS.txt`.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

### See problems and saving at a glance

A status bar now runs under the canvas.

![Boardroom with a button past the edge of the panel: the status bar counts one warning and its list names the layer and screen](docs/screenshots/studio-status.png)

- **On the left:** the panel model, the number of errors and warnings, and whether the project is saved. Click the numbers to see the list, then click a line to go to its layer, even on another screen. Click **Not saved** to save.
- **On the right:** the screen and how many layers are selected, the pointer position in panel pixels, the dot grid and the zoom.

A broken link counts as an error. A layer that reaches past the edge of the panel counts as a warning. The zoom, the "Copied" message and the hint in Try used to float over the canvas and are now part of the bar. [Details and tests](docs/history/05-016-status-bar.md)

### Move the window to a monitor with another scale

Until now Studio used one scale for all monitors. On a monitor with a different scale Windows stretched the finished picture, which makes a window look blurry. Now Studio follows the scale of each monitor, and the canvas is drawn again when the scale changes.

The smallest window size also depends on the monitor. At 200% on a Full HD screen the old limit was larger than the screen. [Details and tests](docs/history/05-032-per-monitor-dpi.md)

We checked this with the message Windows sends when the scale changes, not yet with two real monitors. If you have two monitors with different scaling, drag the window across, open a menu and [tell us what you see](https://github.com/Elguajo/Extron-GUI-Studio/issues/4).

### Space lets go of the Hand

Hold **Space** for a temporary Hand. If you let go of it during Try or in Settings, the Hand used to stay on afterwards while the toolbar showed another tool. Now it goes away with the key. [Details and tests](docs/history/05-029-space-release.md)

### For developers

- A tool or a control property is described once. The toolbar, shortcuts, tooltips and the inspector are built from that description, so adding one no longer means editing the main window. Guides: [add a tool](docs/development/ADDING_A_TOOL.md), [add a control](docs/development/ADDING_A_CONTROL.md).
- The canvas code now decides which tool takes a press and what is under the mouse. These rules have tests that do not open a window. [Details](docs/history/05-028-descriptions.md)
- `Studio.Tests.exe --dpi` runs only the scaling checks, `--status` only those of the status bar.
- `Studio.Bench` starts again. It stopped with an error after the canvas tools moved.

### Checked for this release

The editor passed 977 checks, and both reference GDL files matched their expected hashes. [Windows and Linux CI](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain) runs on every commit. [Release record](docs/history/05-033-dev-release-0-3-2.md)

Still open: two real monitors with different scaling, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3.1

| Change | Commit |
| --- | --- |
| Status bar in the editor window | [04e0e6b](https://github.com/Elguajo/Extron-GUI-Studio/commit/04e0e6b) |
| Window drawn at the scale of its monitor | [33b6bc1](https://github.com/Elguajo/Extron-GUI-Studio/commit/33b6bc1) |
| Hand goes away when Space is released in Try or Settings | [a87d411](https://github.com/Elguajo/Extron-GUI-Studio/commit/a87d411) |
| Tools and properties described once | [641d70d](https://github.com/Elguajo/Extron-GUI-Studio/commit/641d70d) |
| Chosen tool and temporary Hand kept in the canvas code | [3d67219](https://github.com/Elguajo/Extron-GUI-Studio/commit/3d67219) |
| Canvas code picks the tool for a press | [4f63d2a](https://github.com/Elguajo/Extron-GUI-Studio/commit/4f63d2a) |
| Tools draw their own preview | [5617b03](https://github.com/Elguajo/Extron-GUI-Studio/commit/5617b03) |
| Drawing tools ask to return to Move | [e87cfab](https://github.com/Elguajo/Extron-GUI-Studio/commit/e87cfab) |
| A click on a selected layer is settled in the move tool | [a0a7371](https://github.com/Elguajo/Extron-GUI-Studio/commit/a0a7371) |
| Review and scaling checks | [1e27eed](https://github.com/Elguajo/Extron-GUI-Studio/commit/1e27eed) |

## 0.3.1 · Arrange and link faster · 2026-12-22

**Dev v0.3.1-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.1-preview) · [Build from source](README.md#run-from-source)

You can now line up and space a group of controls in one step, draw several links in a row and point an existing link at another screen. Projects keep the same format, so files from 0.3 open as before.

The installer is unsigned and includes .NET Desktop Runtime 10.0.16. This is a Dev release for testing.

![Three source buttons selected on the Restaurant panel, with the toolbar beside the layers and a gap of 12 pixels in the inspector](docs/screenshots/studio-arrange.png)

### Align controls

Open [Boardroom](editions/ExtronStudio/samples/Boardroom.json) in **Design** and select **Laptop**, **Wireless** and **Room PC** with **Shift**. Press **Alt+A**, **H** or **D** to align them left, center or right, and **Alt+W**, **V** or **S** for top, middle or bottom. A group aligns to its common frame. A single layer aligns to its screen. Each command is one undo step. [Details and tests](docs/history/05-010-group-selection.md)

### Set equal gaps

With three or more layers selected, **Ctrl+Alt+H** and **Ctrl+Alt+V** share the free space equally and keep the outer edges in place. To set an exact distance, type it under **Gaps** in the inspector. The first layer stays where it is. This works from two layers. [Details and tests](docs/history/05-010-group-selection.md)

### Arrange from a panel

Alignment, gaps and layer order now have their own panel beside the layers in Design. Hold a button to see every command in its group, or **Alt+click** to switch to the next one without moving anything. Drag the panel by its strip to place it anywhere, and double-click the strip to put it back. Studio remembers its place, its width and the groups you hide under **…**. These commands moved here from the right-click menu.

New **Bring to front** and **Send to back** move a layer to the end of the order with **Ctrl+Shift+]** and **Ctrl+Shift+[**. Without **Shift** a layer moves one step. [Details and tests](docs/history/05-014-tools-panel.md)

### Draw several links, move an arrow

In **Logic**, press **L** and draw one link after another. The tool stays on until **V** or **Esc**. Hover over the end of an arrow and drag the circle to another page or popup: the button and its event stay the same, and one undo brings the link back. Clicking a button without dragging no longer links it to its own page. [Details and tests](docs/history/05-017-links.md)

### Clearer questions

Studio's own dialogs replace the old Windows message boxes. Buttons say what they do: **Save**, **Don't save**, **Restore**, **Delete draft**, **Save as new file**. **Enter**, **Esc** and **Ctrl+C** work as before. [Details and tests](docs/history/05-018-app-dialogs.md)

### For developers

- Agents get the same operations through [MCP](desktop/Mcp/README.ru.md): `alignLayers`, `distributeLayers`, `spaceLayers`, `stackLayers` and `retargetLink`. A changed link now appears in the list of changes.
- A [design system for the desktop app](desktop/DESIGN.md) sets colors, type and component states. It also defines a light theme, which is not in the editor yet.
- The website has a new light design and its own [design system](website/DESIGN.md).

### Checked for this release

The editor passed 863 checks, and both reference GDL files matched their expected hashes. The GDL library passed 61 tests. [Release record](docs/history/05-021-dev-release-0-3-1.md)

Still open: Windows scaling at 150%, monitors with different scaling, a clean Windows without .NET, Home A/B acceptance in GUI Designer and a physical panel. The start of an arrow cannot be moved to another button yet. The export limits of [0.3](#compatibility-and-limits) still apply.

### Every change since 0.3

| Change | Commit |
| --- | --- |
| Dialogs in the app's own style | [f6ba575](https://github.com/Elguajo/Extron-GUI-Studio/commit/f6ba575) |
| Link tool stays on, the end of a link can be moved | [2f2849e](https://github.com/Elguajo/Extron-GUI-Studio/commit/2f2849e) |
| Arrange panel, bring to front and send to back | [f240fc6](https://github.com/Elguajo/Extron-GUI-Studio/commit/f240fc6) |
| Equal and exact gaps | [1f3b741](https://github.com/Elguajo/Extron-GUI-Studio/commit/1f3b741) |
| Alignment to the common frame or the screen | [347c585](https://github.com/Elguajo/Extron-GUI-Studio/commit/347c585) |
| Test that Esc cancels a drag in a shown window | [737c311](https://github.com/Elguajo/Extron-GUI-Studio/commit/737c311) |
| Editor architecture steps closed | [c31a33c](https://github.com/Elguajo/Extron-GUI-Studio/commit/c31a33c) |
| Desktop design system, label color settled | [5e32a36](https://github.com/Elguajo/Extron-GUI-Studio/commit/5e32a36), [2bb4151](https://github.com/Elguajo/Extron-GUI-Studio/commit/2bb4151) |
| Website: light design, header fix, design system | [5a79bef](https://github.com/Elguajo/Extron-GUI-Studio/commit/5a79bef), [950e061](https://github.com/Elguajo/Extron-GUI-Studio/commit/950e061), [38f83e9](https://github.com/Elguajo/Extron-GUI-Studio/commit/38f83e9) |
| Status bar model and its tests, not in the window | [336ae82](https://github.com/Elguajo/Extron-GUI-Studio/commit/336ae82) |
| Research on movable panels | [d2061fd](https://github.com/Elguajo/Extron-GUI-Studio/commit/d2061fd) |

## 0.3 · Visual editor · 2026-12-20

[Features of the current version](https://elguajo.github.io/Extron-GUI-Studio/features/) · [Play the frame-rate comparison](docs/releases/0.3/pan.mp4).

**Dev v0.3.0-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.0-preview) · [Build from source](README.md#run-from-source)

The installer includes .NET Desktop Runtime 10.0.16. It is unsigned. This is the first public Dev release; Stable acceptance is still ahead.

The Windows editor was checked after installation: inspector editing, drag and resize, undo and redo, link conflict handling, saving and reopening Audio, and Try from Design and Logic. Both reference GDL hashes matched. Physical Escape during a held mouse drag, mixed-DPI monitors, clean Windows without system .NET, GUI Designer Home A/B acceptance and panel deployment remain open.

You can now build a room controller from scratch, link its screens, try it and save the project. Studio runs without a panel, GUI Designer or the external exporter, and exports one-page layouts based on Home to GDL.

![Hall audio in Design with the Mute button and its states in the inspector](docs/screenshots/studio-home-design.png)

### Draw a screen

Press **B**, **T**, **R** or **S** and drag on the canvas to draw a button, label, shape or slider. Edit position, text, colors, states and IDs in the inspector. Select several layers with **Shift** or a marquee, then move, duplicate, reorder or delete them together in one undo step. Edges and centers snap to the screen and to neighboring controls, and equal gaps show their size. Hold **Alt** to move freely. [Panels](docs/history/05-004-panel-actions.md) · [Snapping](docs/history/05-007-canvas.md) · [Group selection](docs/history/05-010-group-selection.md)

![Blank snaps into line with On and Off, with two equal gaps of 32 pixels](docs/screenshots/studio-snapping.png)

### Link screens

Open [Boardroom](editions/ExtronStudio/samples/Boardroom.json) and switch to **Logic**. Press **L** and drag from a button to a page or popup. Click the behavior row in the inspector to change the event or remove the link. Undo brings it back.

![Logic with Home, Audio, Lighting and the End meeting popup joined by arrows](docs/screenshots/studio-boardroom-logic.png)

### Save and recover a project

Create, open and save projects from the start screen or with **Ctrl+N**, **Ctrl+O** and **Ctrl+S**. Studio saves a draft two seconds after a change, offers it back after a crash and refuses to overwrite a file changed elsewhere. [File handling and tests](docs/history/05-006-project-files.md)

### Export without GUI Designer

Open Home, change it and click **Export**. Studio writes a GDL for the TLP Pro 1025M from one page with shapes, labels, buttons and sliders. Five test layouts passed Verify with 0 errors and 0 warnings, then Save and Build, in [GUI Designer 1.28.0.7](docs/history/05-001-native-export-button.md).

### Inspect a button in two modes

Open [Home](studio/extron/home.json) and select **Mute**. Design shows its position, three visual states and type settings. Switch to **Logic** to inspect the same button’s behavior, Object ID, Control ID and JSON. Clear the selection to inspect the screen and see which controls link to it.

![Home with Mute selected, its three button states and Control ID 8101](docs/screenshots/studio-design.png)

[Editor and inspector changes](docs/history/04-003-home-canvas.md) · [Inspector source](desktop/Windows/Inspector.cs)

### Follow a link without connecting equipment

Open [Audio](editions/ExtronStudio/samples/Audio.json) and switch to **Logic**. Start **Try** on Home. Press **Аудио**, then **Громкость**. The Volume popup opens. Press **Закрыть** and release it to close the popup. Escape returns to Logic with the selection intact. Try keeps the project document unchanged.

![Audio project in Logic with two pages, one popup and the Press action selected](docs/screenshots/studio-logic.png)

[Sample walkthrough and tests](desktop/Tests/EditorTests.cs) · [Initial editor implementation](https://github.com/Elguajo/Extron-GUI-Studio/commit/56cbd05)

### Navigate the canvas

- Press **H** to pan with the left mouse button. **V** returns to selection. Hold **Space** for a temporary hand. Try hides the toolbar. [Toolbar notes](docs/history/04-006-bottom-toolbar.md)
- Open settings with **Ctrl+,** to switch between English and Russian, toggle the grid or reopen the last project. [Window implementation](desktop/Windows/EditorWindow.xaml.cs)
- Drag the File and modes bar by its dots to move it. The other panels stay in place. The double arrow folds the side panels.
- Selecting a control on a 304-layer project takes about 13–15 ms on average, down from 90 ms. [Measurements](docs/history/05-005-editor-responsiveness.md)
- Cached shadows, grid and screen drawing took the Audio sample from 30 to about 60 fps on a Radeon 780M at 135% scaling on a 60 Hz display. Both cached CPU and GPU paths reached the display limit. [Measurements and remaining driver checks](docs/history/04-005-canvas-speed.md)

### Move and resize controls

Open [Home](studio/extron/home.json) in **Design** and drag **Mute** with the Move tool. Pull a corner or side to resize it. Hold **Shift** to keep the proportions or **Alt** to resize from the centre. When moving, **Shift** keeps one axis. Arrow keys move the selection 1 px, or 10 px with **Shift**. **Esc** cancels a drag. Each drag is one undo step, and **Ctrl+Z** and **Ctrl+Y** undo and redo it. Positions and sizes stay in whole panel pixels at every zoom. [Specification and tests](docs/history/05-003-move-resize.md) · [Tool research](docs/reference/DESIGN_TOOLS.ru.md)

### For developers

Thanks to the [clean build report in #3](https://github.com/Elguajo/Extron-GUI-Studio/issues/3), contributors can now report the build and the [interactive walkthrough](docs/development/GETTING_STARTED.md) separately. A contributor also added regression tests for [moving a linked layer between screens](https://github.com/Elguajo/Extron-GUI-Studio/issues/7) and for [stopping Try while a button is pressed](https://github.com/Elguajo/Extron-GUI-Studio/issues/11).

The core supports [undo and redo](docs/history/03-001-history.md), [revision checks and recovery](docs/history/03-002-local-storage.md). The [MCP server](desktop/Mcp/README.ru.md) exposes project operations over stdio. Agents use the same operations as the editor window.

The [build workflow](.github/workflows/community.yml) builds the editor and MCP server and runs the desktop, GDL library and JS reference checks on Windows. [Build configurations and test results](docs/history/04-007-open-development.md)

### Compatibility and limits

- [Native export](integrations/extron/Export/NativeHomeExport.cs) covers one-page layouts that start from Home. Projects made with **Ctrl+N** and projects with several pages, popups or links are refused with an explanation, so nothing is lost. Support is planned for stage 06.
- The optional comparison path requires ExporterKit 0.8.8 and GUI Designer. Acceptance of its Home A and B files in GUI Designer is still [open](docs/history/01-001-home-ab.md).
- Images cannot be added yet. Fonts other than Arial, bold text and other panel models are not exported. No file has been tested on a physical panel. [Compatibility matrix](COMPATIBILITY.md)
- The former ESP32 workflow remains in [PopkaStudio history](docs/UPSTREAM_ATTRIBUTION.md). Studio focuses on TouchLink Pro.

[Report a problem or share a test result](CONTRIBUTING.md#first-contributions) · [How we prepare a release](GOVERNANCE.md#releases)
