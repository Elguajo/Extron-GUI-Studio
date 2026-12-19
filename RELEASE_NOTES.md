# Release notes

[Home](README.md) · [Roadmap](ROADMAP.md) · [Contribute](CONTRIBUTING.md) · [GitHub Releases](https://github.com/Elguajo/Extron-GUI-Studio/releases)

## Unreleased · Visual editor

[Visual preview of 0.3](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/) · Play the frame-rate comparison and switch between the Design and Logic inspectors. [Source HTML](docs/releases/0.3/index.html).

**Development preview for Windows x64** · [Build from source](README.md#run-from-source)

You can now explore a room controller on the canvas and follow its interactions across screens. The Studio build runs without a panel, GUI Designer or the external exporter. Export becomes available when Studio finds ExporterKit 0.8.8.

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
- Cached shadows, grid and screen drawing took the Audio sample from 30 to about 60 fps on a Radeon 780M at 135% scaling on a 60 Hz display. Both cached CPU and GPU paths reached the display limit. [Measurements and remaining driver checks](docs/history/04-005-canvas-speed.md)

### Move and resize controls

Open [Home](studio/extron/home.json) in **Design** and drag **Mute** with the Move tool. Pull a corner or side to resize it. Hold **Shift** to keep the proportions or **Alt** to resize from the centre. When moving, **Shift** keeps one axis. Arrow keys move the selection 1 px, or 10 px with **Shift**. **Esc** cancels a drag. Each drag is one undo step, and **Ctrl+Z** and **Ctrl+Y** undo and redo it. Positions and sizes stay in whole panel pixels at every zoom. **Export** writes the edited layout. Saving to the project file is not available yet, so edits last until the window closes. [Specification and tests](docs/history/05-003-move-resize.md) · [Tool research](docs/reference/DESIGN_TOOLS.ru.md)

### For developers

The core supports [undo and redo](docs/history/03-001-history.md), [revision checks and recovery](docs/history/03-002-local-storage.md). The [MCP server](desktop/Mcp/README.ru.md) exposes project operations over stdio. Some commands are still available only through code.

The [build workflow](.github/workflows/community.yml) builds the editor and MCP server and runs the desktop, GDL library and JS reference checks on Windows. [Build configurations and test results](docs/history/04-007-open-development.md)

### Compatibility and limits

- The inspector displays properties. Controls can be moved and resized on the canvas but not saved to the project file yet. Creating controls, drawing new links and editing their events are still on the [roadmap](ROADMAP.md).
- There is one build. **Export** turns on when Studio finds ExporterKit 0.8.8 at start ([04-013](docs/history/04-013-single-build.md)); without it the button is disabled and says why. GDL also needs an installed GUI Designer. Single-page Home A/B passed the [reference checks](studio/extron/README.ru.md). Manual editing, Verify and Save and Build in GUI Designer remain [open](docs/history/01-001-home-ab.md).
- Multi-page interactive documents are rejected by the export window to protect pages and behavior. No physical panel certification is claimed.
- The former ESP32 workflow remains in [PopkaStudio history](docs/UPSTREAM_ATTRIBUTION.md). Studio focuses on TouchLink Pro.

[Report a problem or share a test result](CONTRIBUTING.md#first-contributions) · [How we prepare a release](GOVERNANCE.md#releases)
