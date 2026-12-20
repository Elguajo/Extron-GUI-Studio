# Release notes

[Home](README.md) · [Roadmap](ROADMAP.md) · [Contribute](CONTRIBUTING.md) · [GitHub Releases](https://github.com/Elguajo/Extron-GUI-Studio/releases)

## 0.3.1 · Editor improvements · Unreleased

Next development updates will be recorded here as they are verified.

## 0.3 · Visual editor · 2026-12-20

[Features with screenshots](https://elguajo.github.io/Extron-GUI-Studio/features/) · Play the frame-rate comparison and switch between the Design and Logic inspectors. [Source HTML](docs/releases/0.3/index.html).

**Dev v0.3.0-preview for Windows x64** · [Installer and checksums](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.3.0-preview) · [Build from source](README.md#run-from-source)

The installer includes .NET Desktop Runtime 10.0.16. It is unsigned. This is the first public Dev release; Stable acceptance is still ahead.

The Windows editor was checked after installation: inspector editing, drag and resize, undo and redo, link conflict handling, saving and reopening Audio, and Try from Design and Logic. Both reference GDL hashes matched. Physical Escape during a held mouse drag, mixed-DPI monitors, clean Windows without system .NET, GUI Designer Home A/B acceptance and panel deployment remain open.

You can now build a room controller from scratch, link its screens, try it and save the project. Studio runs without a panel, GUI Designer or the external exporter, and exports one-page layouts based on Home to GDL.

![Boardroom panel in Design with the Mute button, its states and IDs in the inspector](docs/screenshots/studio-home-design.png)

### Draw a screen

Press **B**, **T**, **R** or **S** and drag on the canvas to draw a button, label, shape or slider. Edit position, text, colors, states and IDs in the inspector. Select several layers with **Shift** or a marquee, then move, duplicate, reorder or delete them together in one undo step. Edges and centers snap to the screen and to neighboring controls, and equal gaps show their size. Hold **Alt** to move freely. [Panels](docs/history/05-004-panel-actions.md) · [Snapping](docs/history/05-007-canvas.md) · [Group selection](docs/history/05-010-group-selection.md)

![Blank snaps into line with On and Off, with two equal gaps of 32 pixels](docs/screenshots/studio-snapping.png)

### Link screens

Open [Boardroom](desktop/Samples/Boardroom.studio.json) and switch to **Logic**. Press **L** and drag from a button to a page or popup. Click the behavior row in the inspector to change the event or remove the link. Undo brings it back.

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

Open [Audio](desktop/Samples/Audio.studio.json) and switch to **Logic**. Start **Try** on Home. Press **Аудио**, then **Громкость**. The Volume popup opens. Press **Закрыть** and release it to close the popup. Escape returns to Logic with the selection intact. Try keeps the project document unchanged.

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

- [Native export](desktop/Export/NativeHomeExport.cs) covers one-page layouts that start from Home. Projects made with **Ctrl+N** and projects with several pages, popups or links are refused with an explanation, so nothing is lost. Support is planned for stage 06.
- The optional comparison path requires ExporterKit 0.8.8 and GUI Designer. Acceptance of its Home A and B files in GUI Designer is still [open](docs/history/01-001-home-ab.md).
- Images cannot be added yet. Fonts other than Arial, bold text and other panel models are not exported. No file has been tested on a physical panel. [Compatibility matrix](COMPATIBILITY.md)
- The former ESP32 workflow remains in [PopkaStudio history](docs/UPSTREAM_ATTRIBUTION.md). Studio focuses on TouchLink Pro.

[Report a problem or share a test result](CONTRIBUTING.md#first-contributions) · [How we prepare a release](GOVERNANCE.md#releases)
