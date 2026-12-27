<div align="center">

<h1>
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/brand/Jilo-dark.png">
  <img src="docs/brand/Jilo-light.png" alt="Jilo" width="260">
</picture>
</h1>

<h4>Draw the screens, connect the buttons and try the result. All on one canvas.</h4>

<p>A Windows editor for interactive interfaces: control panels, kiosks and app prototypes.</p>

[![Stage](https://img.shields.io/badge/stage-early%20preview-9436FA?style=flat)](#install)
[![Platform](https://img.shields.io/badge/Windows%20x64-.NET%2010-19132D?style=flat&logo=dotnet&logoColor=white)](#install)
[![License](https://img.shields.io/badge/license-MIT-19132D?style=flat)](LICENSE)

[Install](#install)&nbsp;&bull;&nbsp;[First two minutes](#your-first-two-minutes)&nbsp;&bull;&nbsp;[Editions](#editions)&nbsp;&bull;&nbsp;[Documentation](#documentation)&nbsp;&bull;&nbsp;[Report a problem](https://github.com/Jilo-App/jilo/issues/new)

**English** · [Русский](README.ru.md)

<br />

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/editor-dark.png">
  <img src="docs/screenshots/editor-light.png" alt="Hall audio screen of the Restaurant example in Design: sound sources, volume and zones on the canvas, screens and layers on the left, position and states of the selected Mute button on the right" width="100%">
</picture>

</div>

<br />

A drawing tool shows how a screen looks. Jilo also shows how it behaves. You work on one canvas with two modes, **Design** for the layout and **Logic** for what the buttons do, and start **Try** from either to press them. No device to choose, no code to write.

*Jilo* is an Uzbek word for shine. The two layers in the logo are design and logic, and the glint sits where they meet.

> [!NOTE]
> **Early preview.** You can build, link, try and save projects with many screens today. There is no release or installer yet, and the `.jilo` format may still change. Projects run inside the editor only.

## Projects

The house at the top left opens the Home page. Each project is a card with its start page: search by name, star the ones you need often, make a copy or rename one. Drop project files from Explorer into the window to open them. Four examples are there too.

<div align="center">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/projects-dark.png">
  <img src="docs/screenshots/projects-light.png" alt="The Home page with recent projects as cards, a starred project on the left and buttons for new Landscape, Portrait, Full HD and Tablet projects" width="80%">
</picture>
</div>

Every project has its own tab, with its own undo history and view. Start from Landscape, Portrait, Full HD or Tablet, or draw a canvas of any size.

## Design

Draw buttons, labels, shapes and sliders, then edit position, text and colors in the inspector. A button has three states, Normal, Feedback and Pressed: click one to see it on the canvas.

Edges and centers snap to the screen and to neighboring layers, and equal gaps show their size. Press **Alt** after the drag has started to move freely. Hold it before the drag to pull out a copy, then press **Ctrl+D** for the next one at the same distance.

<div align="center">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/snapping-dark.png">
  <img src="docs/screenshots/snapping-light.png" alt="Stage mics snaps into line with the buttons beside it; guides mark the shared edges and two equal gaps of 12 pixels" width="80%">
</picture>
</div>

Select several layers with **Shift** or a marquee, and one value goes to all of them. Align them to each other or to the screen, set equal gaps, give them the same size, or tidy them up into a row, a column or a grid. The fields accept fractions of a pixel, so three layers can share a width that does not divide evenly.

<div align="center">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/selection-dark.png">
  <img src="docs/screenshots/selection-light.png" alt="Four sound sources selected as one frame; the bar above the canvas shows alignment and spacing tools, and the inspector shows a gap of 12 pixels" width="80%">
</picture>
</div>

The window adapts to you. Panels dock at either edge, float, share one place as tabs or move to a second monitor. You choose which tools stand in them and which keys call them. The theme is dark or light, the interface English or Russian.

## Logic

All pages and popups sit side by side, and every link is an arrow. Press **L** and drag from a button to a screen. Let go on the empty canvas to add a new page or popup. Select a button and only its arrows stay bright. Click an arrow and press **Delete** to remove it, or drag its end to another screen.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/logic-dark.png">
  <img src="docs/screenshots/logic-light.png" alt="Logic with the five pages and the popup of the Restaurant example; the arrow of the selected Audio button is bright, the others are pale, and the inspector shows Press to Hall audio" width="100%">
</picture>

Drag a screen by its name to arrange the map. In a large project press **Ctrl+K** and type the name of a screen, a layer or a command.

## Try

Press the buttons as a visitor would. Pages switch, popups open and close, sliders move. **Esc** returns you to the mode you came from, and the project stays unchanged.

<div align="center">
<img src="docs/screenshots/try.gif" alt="Try in action: Video wall opens its page, Choose input opens a popup, the cross closes it, Main returns home, Audio opens its page and the volume slider moves up" width="80%">
<br />
<sub>Rendered from the Jilo window. The circle marks each touch.</sub>
</div>

## Files and agents

- **Your work is safe.** Undo and redo cover every edit. Jilo keeps a draft two seconds after a change, offers it back after a crash and does not overwrite a file changed by another program.
- **One readable file.** A `.jilo` project is JSON with the screens, layers and links together.
- **Earlier projects open.** Projects of earlier Jilo versions and `.studio.json` and `.sgdl` projects of Extron GUI Studio up to 0.4.2 open too. The first save converts them, and a copy of the earlier file is kept next to the settings.
- **Open to AI agents.** An [MCP server](desktop/Mcp/README.ru.md) lets agents read and edit projects in a folder you choose, with the same core operations as the editor. It is built separately.

## Install

Jilo runs on Windows x64. There is no release yet.

| Option | You need | How |
| :-- | :-- | :-- |
| **Preview build** | [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0) and a GitHub account | Open the latest successful [build on `main`](https://github.com/Jilo-App/jilo/actions/workflows/build.yml?query=branch%3Amain+is%3Asuccess), download `Jilo-win-x64` (kept for seven days), extract it and run `Jilo.exe`. |
| **From source** | Git and [.NET 10 SDK x64](https://dotnet.microsoft.com/download/dotnet/10.0) | Run the commands below. |

### Run from source

```powershell
git clone https://github.com/Jilo-App/jilo.git
cd jilo
dotnet run --project desktop/Windows -c Release
```

To get a folder with `Jilo.exe`, run `.\build.ps1`. It writes to `artifacts\Jilo`. Add `-Test` to run the checks as well.

### Your first two minutes

1. On the Home page choose **Examples** and open **Restaurant**, the project in these pictures. It has five pages, a popup and 20 links.
2. Pick **Hall audio** on the left, drag a source button in **Design** and watch the guides.
3. Switch to **Logic** and follow the arrows from Home.
4. Select **Home**, start **Try**, press **Video wall**, then **Choose input**.
5. Press **Ctrl+N** and draw a canvas of your own.

The restaurant is made up. **Boardroom** is a smaller example to start with.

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
| **Ctrl+Shift+C** · **Ctrl+Shift+B** | Copy · paste the appearance |
| **Alt+drag** | Pull out a copy |
| **Ctrl+G** · **Ctrl+Shift+G** | Group · ungroup |
| **Ctrl+2** · **Ctrl+3** | Lock · hide, with **Alt** unlock all · show all |
| **Ctrl+Z** · **Ctrl+Y** | Undo · redo |
| **Ctrl+N** · **Ctrl+O** · **Ctrl+S** | New canvas · open · save |
| **Ctrl+Tab** · **Ctrl+Shift+Tab** · **Ctrl+W** | Next · previous · close tab |
| **Ctrl+K** · **F10** · **Ctrl+/** | Find anything · open the menu · all shortcuts |
| **Ctrl+=** · **Ctrl+-** · **Ctrl+0** · **Ctrl+1** | Zoom in · out · fit everything · 100% |
| **Ctrl+\\** · **Ctrl+'** | Canvas only · dot grid |
| **Ctrl+Alt+0** | Put the panels back |
| **Ctrl+,** | Settings |

These are the usual keys. Choose your own in **Settings → Keys**.

</details>

## Editions

One editor can become several programs. An edition is a folder in [`editions`](editions/) with a description, `edition.json`, and an icon. It has its own name, executable and settings, and no C# changes are needed. Every edition opens projects made in another.

| Edition | Build | State |
| :-- | :-- | :-- |
| **Jilo** | `.\build.ps1` | The main program |
| **Jilo for Extron** | `.\build.ps1 -Edition JiloForExtron` | Preview of the edition mechanism |
| **Jilo for Crestron** | `.\build.ps1 -Edition JiloForCrestron` | Preview of the edition mechanism |

The two previews contain the full editor. They do not read or write device makers' formats such as GDL, and do not connect to hardware. To make an edition, copy `editions/Jilo` and follow the [guide (RU)](docs/editions.ru.md).

### Jilo and Extron GUI Studio

Jilo grew out of [Extron GUI Studio](https://github.com/Elguajo/Extron-GUI-Studio), and both programs share one editor core. Studio stays a separate program with its own releases. Choose Studio to design an Extron TouchLink Pro panel and export GDL. Choose Jilo when the interface is not tied to a device.

## Documentation

These guides are in Russian for now.

| Read | To find |
| :-- | :-- |
| [Architecture](docs/architecture.ru.md) | The parts of the editor and where to add something new |
| [Editions](docs/editions.ru.md) | How to build an edition and make your own |
| [Project format](docs/schema-4.ru.md) | What a `.jilo` file holds and how earlier versions are converted |
| [Shared core](docs/shared-core.ru.md) | How Jilo and Extron GUI Studio share changes |
| [Window tests](docs/window-tests.ru.md) | What the checks cover |

## Contributing

- [Report a bug or suggest an idea](https://github.com/Jilo-App/jilo/issues/new). Leave out customer names and project files you are not allowed to share.
- Before a pull request run `.\build.ps1 -Test`. It builds Jilo and checks the core and the windows.
- Everyone follows the [code of conduct](CODE_OF_CONDUCT.md). The people who helped are in [CONTRIBUTORS.md](CONTRIBUTORS.md).

<details>
<summary><b>Source layout</b></summary>
<br />

| Path | Contents |
| :-- | :-- |
| [`desktop/Core/`](desktop/Core/) | The document, editing, Try and project files. Knows no window |
| [`desktop/Canvas/`](desktop/Canvas/) | Canvas tools, snapping and drawing with SkiaSharp |
| [`desktop/Windows/`](desktop/Windows/) | The WPF program |
| [`desktop/Mcp/`](desktop/Mcp/) | MCP server for AI agents |
| [`desktop/Samples/`](desktop/Samples/) | The four examples |
| [`desktop/CoreTests/`](desktop/CoreTests/), [`desktop/Tests/`](desktop/Tests/) | Checks of the core and of the windows |
| [`editions/`](editions/) | Name, icon and canvas sizes of each edition |
| [`docs/`](docs/) | Guides, format and attribution |

</details>

## License and credits

[MIT](LICENSE). Jilo is based on Extron GUI Studio, whose concept and mechanics come from [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio) by PopaSpinka and contributors; see [credits and third-party notices](docs/UPSTREAM_ATTRIBUTION.md).

Jilo is an independent project, not affiliated with or endorsed by Extron or Crestron.
