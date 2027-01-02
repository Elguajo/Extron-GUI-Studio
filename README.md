<div align="center">

<img src="docs/screenshots/studio-logo.png" alt="" width="80" />

<h1>Extron GUI Studio</h1>

<h4>Design a TouchLink Pro panel, link its screens and press its buttons. No hardware needed.</h4>

<p>An independent Windows editor for AV designers and integrators who build Extron TouchLink Pro interfaces.</p>

[![Build](https://img.shields.io/github/actions/workflow/status/Elguajo/Extron-GUI-Studio/community.yml?branch=main&style=flat&logo=github&label=Build&color=3B82F6)](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain)
[![Stage](https://img.shields.io/badge/stage-05%20·%20preview-3B82F6?style=flat)](ROADMAP.md)
[![Platform](https://img.shields.io/badge/Windows%20x64-.NET%2010-0B1A33?style=flat&logo=dotnet&logoColor=white)](#install)
[![License](https://img.shields.io/badge/license-MIT-0B1A33?style=flat)](LICENSE)

[**Website**](https://elguajo.github.io/Extron-GUI-Studio/)&nbsp;&bull;&nbsp;[Install](#install)&nbsp;&bull;&nbsp;[Roadmap](ROADMAP.md)&nbsp;&bull;&nbsp;[Developer blog](docs/blog/README.md)&nbsp;&bull;&nbsp;[Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions)&nbsp;&bull;&nbsp;[Contributing](CONTRIBUTING.md)

**English** · [Русский](README.ru.md)

<br />

<img src="docs/screenshots/studio-demo-modes.gif" alt="The Restaurant sample in Studio: a button selected in Design, the map of all screens in Logic, then Try opens the Audio page and moves the volume slider" width="100%" />

</div>

<br />

Extron GUI Designer defines the format of a TouchLink Pro project: its controls, Object and Control IDs, and the GDL files that have to pass Verify and Save and Build. Studio keeps that format and replaces the editing workflow. You work on one canvas with two modes, **Design** for the layout and **Logic** for behavior, and start **Try** from either.

> [!NOTE]
> **Development preview.** You can build, link, try and save multi-page projects today. Export to GDL covers the pages of a TLP Pro 1025M project, without popups. The [roadmap](ROADMAP.md) shows what comes next.

## Projects

The house at the top left opens the Home page. Each project is a card with its start page: search by name or folder, star the ones you need often, make a copy or rename one. Drop project files from Explorer into the window to open them. Four examples are there too.

<div align="center">
<img src="docs/screenshots/studio-demo-projects.gif" alt="The Home page with recent projects as cards: typing in the search leaves the Lobby project, clearing it brings all of them back" width="80%" />
</div>

Every project has its own tab, with its own undo history and view. The plus opens an empty canvas. Choose a touch panel on the right, or draw a canvas of any size and choose the panel later.

<div align="center">
<img src="docs/screenshots/studio-demo-tabs.gif" alt="The plus opens a new tab with an empty field, and a canvas is drawn on it with the mouse" width="80%" />
</div>

## Design

Draw buttons, labels, shapes and sliders. Double-click a button or a label to type its text on the canvas. Edit position, text, colors and the Normal, Feedback and Pressed states in the inspector. Select several layers with **Shift** or a frame that touches them and move, copy or reorder them together. **Ctrl+G** keeps them as a group. Paste them on another screen, in another project tab or on every page: a control you cut keeps its Extron IDs, and a copy gets its own where they are taken. Right-click the canvas for a menu of what is under the mouse, and press **F2** to rename it in the list.

Edges and centers snap to the screen and to neighboring controls. Equal gaps show their size. Press **Alt** after the drag has started to move freely. Hold it before the drag to pull out a copy, then press **Ctrl+D** for the next one at the same distance.

Drag a row in the layer list to change what stands in front. Lock a background with **Ctrl+2** so the canvas passes over it, or hide a layer with **Ctrl+3**. Hold a lock or an eye and drag over other rows to change them too. A group has its own row: name it with a double click and fold it with the arrow.

<div align="center">
<img src="docs/screenshots/studio-demo-groups.gif" alt="The volume controls become one group: one click selects them all and they move together" width="80%" />
</div>

<div align="center">
<img src="docs/screenshots/studio-demo-layers.gif" alt="A group of volume controls is named Volume and folds into one row, then one drag over the locks locks the five layers below it" width="80%" />
</div>

The Control Panel under the menu shows the colors, text and font size of what you selected. The states of a button are in the inspector on the right: click Normal, Feedback or Pressed to see the button in that state on the canvas. With nothing selected, it lists the controls of the screen by type, and a click selects all of one type. With one selected, the first tool selects every control on the screen that looks the same. With several controls selected, one value goes to all of them, and the panel shows the alignment tools you know from GUI Designer: align the controls to each other or to the screen, and make the gaps equal, larger, smaller or none. **Alt+click** one of them, and it stays in place while the others follow it. Drag a corner or a side of the frame to resize them together. Click **☰** to choose what stands there and in what order. The button beside it closes the panel.

<div align="center">
<img src="docs/screenshots/studio-demo-align.gif" alt="Four sound sources stand at different heights; Align top in the Control Panel brings them into one row" width="80%" />
</div>

The toolbar on the left gives the selected controls the same size, tidies them up into a row, a column or a grid, copies the appearance of one control to others and changes the layer order. Click **…** under its tools to choose which of them stand there. The inspector has the same **…** for its sections, and beside **Rotation** it turns the selection by 90° or flips it. The toolbar and the side panels dock at either edge or float, dragged by the dots at the top. Drag a side panel past the edge of the Studio window, and it gets its own window for a second monitor. Drop one side panel on the other and they share one place as tabs. **Window → Workspace** keeps a panel layout under a name. Drag the inner edge of a side panel to change its width.

Every command is in one menu behind the Studio icon. Press **Ctrl+K** to find a command by name, **Ctrl+F** to find a screen or a layer, **Ctrl+/** to see and change every shortcut, and **Ctrl+\\** to leave only the canvas. The window is dark or light: **Settings → General → Theme**.

<div align="center">
<img src="docs/screenshots/studio-toolbar-list-light.png" alt="The list of tools open beside the toolbar: Size, Tidy up, Layer order, Copy appearance and Paste appearance are chosen" width="80%" />
</div>

<div align="center">
<img src="docs/screenshots/studio-demo-snapping.gif" alt="Stage mics is dragged back into line with the buttons beside it; guides mark the shared edges and equal gaps" width="80%" />
</div>

Press **Ctrl+Y** to see the screen in lines and press it again to bring the colors back. A button under a shape shows up, and a click on its line selects it.

<div align="center">
<img src="docs/screenshots/studio-demo-outline.gif" alt="

All pages and popups sit side by side, and every link is an arrow. Press **L** and drag from a button, or from several selected ones, to a screen. Let go on the empty canvas to add a new page or popup. Select a button and only its arrows stay bright. Click an arrow and press **Delete** to remove it, or drag its end to another screen. **Ctrl+C** and **Ctrl+V** give the links of one button to others. Drag a screen by its name to arrange the map, and press **Ctrl+K** to find a screen or a Control ID. Object ID, Control ID and the Studio JSON are in the same panel.

<img src="docs/screenshots/studio-demo-logic.gif" alt="Logic: with the Link tool an arrow is dragged from the Audio button to the Hall audio screen" width="100%" />

## Try

Press the buttons as you would on the panel. Pages switch, popups open and close, sliders move. **Esc** returns you to the mode you came from, and the project stays unchanged.

<div align="center">
<img src="docs/screenshots/studio-try.gif" alt="Try in action: Audio opens its page, the Program level goes up, Home returns, End meeting opens a confirmation popup and Cancel closes it" width="80%" />
<br />
<sub>Recorded in Studio. The circle marks each touch.</sub>
</div>

## Files, export and agents

- **Your work is safe.** Undo and redo cover every edit. Studio saves a draft two seconds after a change, offers it back after a crash and [never overwrites a file changed elsewhere](docs/history/05-006-project-files.md).
- **Its own project file.** Studio saves projects as `.sgdl`: screens, links and Extron IDs in one file. Older `.studio.json` projects still open. The next structure of the file is a [draft (RU)](docs/format/SGDL_SPEC.ru.md).
- **Export without GUI Designer.** Studio writes a GDL from the shapes, labels, buttons and sliders of all pages and lists the links for the program on the processor. Popups cannot be exported yet. Five exported one-page test layouts passed Verify with 0 errors and 0 warnings, then Save and Build, in [GUI Designer 1.28.0.7](docs/history/05-001-native-export-button.md). If something cannot be carried over yet, Studio says why and writes no file.
- **Open to AI agents.** An [MCP server](desktop/Mcp/README.ru.md) lets agents read and edit projects over stdio with the same core operations as the editor.

### Supported panels

| Panel | Edit and Try | Export to GDL |
| :-- | :-- | :-- |
| **TLP Pro 1025M** · 1280 × 800 | Yes, the reference panel | Pages, without popups |
| **TLP Pro 300M** · 320 × 480 portrait | New projects get the right size, canvas not checked yet | Not yet |
| **TLP Pro 1035M** | Planned hardware pilot | Not yet |
| **Your own canvas size** | Yes | After you choose a panel, within the limits above |

No file has been tested on a physical panel yet. The [compatibility matrix](COMPATIBILITY.md) links the evidence for each check.

## Install

Studio runs on Windows x64. There is no stable release yet.

| Option | You need | How |
| :-- | :-- | :-- |
| **Dev v0.5.5-preview** | Windows x64 | Download the [installer](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.5-preview). It includes the .NET Desktop Runtime. |
| **Preview build** | [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) and a GitHub account | Open the latest successful [build on `main`](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain+is%3Asuccess), download the artifact (kept for seven days), extract it and run `Extron.Studio.exe`. |
| **From source** | Git and [.NET 10 SDK x64](https://dotnet.microsoft.com/download/dotnet/10.0) | Run the commands below. |
| **Your own installer** | .NET 10 SDK, PowerShell 7 and NSIS 3.13 | Follow the [installer guide (RU)](desktop/Installer/README.ru.md). |

### Run from source

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

### Your first two minutes

1. On the Home page choose **Examples** and open [Restaurant](editions/ExtronStudio/samples/Restaurant.json), the project in most of these pictures. It has five pages, a popup and 20 links.
2. Pick **Hall audio** on the left, drag a source button in **Design** and watch the guides.
3. Switch to **Logic** and follow the arrows from Home.
4. Select **Home**, start **Try**, press **Video wall**, then **Choose input**.

<div align="center">
<img src="docs/screenshots/studio-restaurant-screens.png" alt="Four screens of the Restaurant sample: Home with three sections, a video wall split between two inputs, the Choose input popup and six scenes" width="80%" />
</div>

The restaurant is made up. [Boardroom](editions/ExtronStudio/samples/Boardroom.json) is a smaller project to start with.

<details>
<summary><b>Keyboard shortcuts</b></summary>
<br />

| Keys | Action |
| :-- | :-- |
| **1** · **2** · **3** | Design · Logic · Try |
| **V** · **H** · hold **Space** | Move · Hand · temporary Hand |
| **F** | Draw a canvas or add a page |
| **B** · **T** · **R** · **S** | Draw a button · label · shape · slider |
| **L** | Draw a link in Logic |
| **Alt+A** · **H** · **D** | Align left · center · right |
| **Alt+W** · **V** · **S** | Align top · middle · bottom |
| **Ctrl+Alt+H** · **Ctrl+Alt+V** | Equal horizontal · vertical gaps |
| **Ctrl+]** · **Ctrl+[** | One step forward · back, with **Shift** to the front · to the back |
| **Arrows** · **Shift+Arrows** | Move by 1 px · 10 px |
| **Ctrl+A** · **Ctrl+D** · **Delete** | Select the whole screen · duplicate or repeat the last copy · delete |
| **Ctrl+X** · **Ctrl+C** · **Ctrl+V** | Cut · copy · paste |
| **Ctrl+Shift+V** · **Ctrl+Alt+Shift+V** | Paste in place · on all pages |
| **Alt+drag** | Pull out a copy |
| **Alt+click** a selected control | Set or release the key object |
| **F2** · **Right click** | Rename · menu of what is under the mouse |
| **Ctrl+G** · **Ctrl+Shift+G** | Group · ungroup |
| **Ctrl+2** · **Ctrl+3** | Lock · hide, with **Alt** unlock all · show all |
| **Ctrl+Z** · **Ctrl+Shift+Z** | Undo · redo |
| **Ctrl+N** · **Ctrl+O** · **Ctrl+S** | New canvas · open · save |
| **Ctrl+Tab** · **Ctrl+Shift+Tab** · **Ctrl+W** | Next · previous · close tab |
| **Ctrl+K** · **F10** · **Ctrl+/** | Find a command · open the menu · all shortcuts |
| **Ctrl+=** · **Ctrl+-** · **Ctrl+0** · **Ctrl+1** | Zoom in · out · fit everything · 100% |
| Two fingers · pinch on a touchpad | Move the canvas · zoom |
| **Ctrl+Y** | Outline view on and off |
| **Ctrl+\\** · **Ctrl+'** | Canvas only · dot grid |
| **Ctrl+Alt+0** | Put the panels back |
| **Ctrl+Alt+E** | Export GDL |
| **Ctrl+,** | Settings, including the theme and English or Russian interface |

These are the usual keys. Choose your own in **Settings → Keys**.

</details>

## Documentation

| Read | To find |
| :-- | :-- |
| [User manual](https://elguajo.github.io/Extron-GUI-Studio/docs/) | How to install and use Studio, step by step. Also [in this repository](docs/manual/README.md) |
| [Developer guides](docs/development/README.md) | How to build it and prepare a change |
| [Roadmap](ROADMAP.md) | Milestones and where help matters now |
| [Release notes](RELEASE_NOTES.md) | What changed in the editor |
| [Compatibility](COMPATIBILITY.md) | Panels and GUI Designer versions checked so far |
| [Developer blog](docs/blog/README.md) | How the editor is designed and built |
| [GDL research (RU)](docs/research/gdl/README.ru.md) | How the GUI Designer format was studied, experiment by experiment |
| [Engineering roadmap (RU)](docs/DEVELOPMENT_ROADMAP.ru.md) | Stages and acceptance criteria |

## Contributing

You can help without a panel or any code: check the window at 100% and 150% Windows scaling, or open an exported file in GUI Designer. Developers can [pick a module](GOVERNANCE.md#modules).

- [Make a first contribution](CONTRIBUTING.md#first-contributions) or take a check labelled [no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware).
- [Report a bug](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose) or [send a test result](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml). Leave out serial numbers, customer names and project files you are not allowed to share.
- Ask and share ideas in [Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions). Everyone follows the [code of conduct](CODE_OF_CONDUCT.md).

<details>
<summary><b>Source layout</b></summary>
<br />

| Path | Contents |
| :-- | :-- |
| [`desktop/`](desktop/) | WPF editor: document core, canvas, export, window, MCP server, installer and tests |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Independent GDL reader and writer |
| [`studio/extron/`](studio/extron/) | Home sample, export adapter and the JS reference model |
| [`addons/`](addons/) | Tools that work with Studio, with their own licenses. The first is a Figma plugin in preparation |
| [`tools/gdl_lab/`](tools/gdl_lab/) | GDL research scripts |
| [`docs/`](docs/) | Plans, research, task history and attribution |

[Build and test](CONTRIBUTING.md#build-and-test) lists the checks to run before a pull request.

</details>

## License and credits

[MIT](LICENSE), except [`addons/figma`](addons/figma/), which has [its own license](addons/figma/LICENSE). The editor's concept and mechanics come from [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio) by PopaSpinka and contributors; see [credits and third-party notices](docs/UPSTREAM_ATTRIBUTION.md).

Extron GUI Studio is an independent project, not affiliated with or endorsed by Extron.
