<div align="center">

<h1>Extron GUI Studio</h1>

<h4>Lay out a TouchLink Pro panel, follow its logic and press its buttons without hardware.</h4>

<p>
  An independent Windows editor for AV designers and integrators who build Extron TouchLink Pro interfaces.
</p>

[![Build](https://img.shields.io/github/actions/workflow/status/Elguajo/Extron-GUI-Studio/community.yml?branch=main&style=flat&logo=github&label=Build&color=3B82F6)](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain)
[![Stage](https://img.shields.io/badge/stage-04%20·%20preview-3B82F6?style=flat)](ROADMAP.md)
[![Platform](https://img.shields.io/badge/Windows%20x64-.NET%2010-0B1A33?style=flat&logo=dotnet&logoColor=white)](#install)
[![License](https://img.shields.io/badge/license-MIT-0B1A33?style=flat)](LICENSE)
[![Discussions](https://img.shields.io/badge/GitHub-Discussions-0B1A33?style=flat&logo=github&logoColor=white)](https://github.com/Elguajo/Extron-GUI-Studio/discussions)

<br />

[**Website**](https://elguajo.github.io/Extron-GUI-Studio/)&nbsp;&bull;&nbsp;[0.3 preview](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/)&nbsp;&bull;&nbsp;[Roadmap](ROADMAP.md)&nbsp;&bull;&nbsp;[Release notes](RELEASE_NOTES.md)&nbsp;&bull;&nbsp;[Developer blog](docs/blog/README.md)&nbsp;&bull;&nbsp;[Contributing](CONTRIBUTING.md)

**English** · [Русский](README.ru.md)

<br />

<img src="docs/screenshots/studio-logic.png" alt="Audio sample in Logic: Home links to Audio, Audio opens the Volume popup, and the inspector shows the selected button's action, IDs and JSON" width="100%" />

</div>

<br />

## Why Extron GUI Studio

GUI Designer defines what a TouchLink Pro project is: its controls, Object and Control IDs, and the GDL files that have to pass Verify and Save and Build. Studio keeps that format exactly and replaces the editing workflow with one canvas and two modes taken from [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio). The goal is a GDL project you can open, verify and build in [GUI Designer](https://www.extron.com/product/software/guidesigner) after editing it in Studio.

**Development preview · Stage 04.** The samples are interactive. Property editing and drawing links are still planned. Manual acceptance of the Home export in GUI Designer is open. See the [roadmap](ROADMAP.md) for what comes next.

## Features

### Design: the layout and its properties

Select a control on the canvas or in the layer list. The inspector shows its position, size, the Normal, Feedback and Pressed states, type settings and both IDs. Design only shows a button's behavior. Actions are edited in Logic.

<img src="docs/screenshots/studio-design.png" alt="Home in Design with the Mute button selected; the inspector lists its position, three states, text and Control ID 8101" width="100%" />

### Logic: links between screens

Switch modes and the selection stays put. Logic draws every page and popup side by side with arrows for each link. For the same button the inspector shows its event and target, Object ID, Control ID and the Studio JSON. Clear the selection to see which controls link to the current screen.

<table>
  <tr>
    <td align="center"><img src="docs/releases/0.3/design.png" alt="Mute in the Design inspector: position, layout, states, text and IDs" width="276" /><br /><b>Mute in Design</b></td>
    <td align="center"><img src="docs/releases/0.3/logic.png" alt="Mute in the Logic inspector: behavior, IDs, colors and Studio JSON" width="276" /><br /><b>Mute in Logic</b></td>
  </tr>
</table>

### Try: press the buttons without a panel

Start **Try** from either mode. Buttons respond to presses, pages switch, and popups open and close. **Esc** returns you to the mode you came from with the selection intact. Try never changes the project document.

### A canvas that keeps up

Press **H** to pan, **V** to select, or hold **Space** for a temporary hand. **Ctrl+,** opens settings for the interface language (English or Russian), the grid and reopening the last project. Cached drawing took the Audio sample from 30 to about 60 fps at 135% scaling ([measurements](docs/history/04-005-canvas-speed.md)).

### Built on the GUI Designer format

The independent [GDL library](lib/ExtronStudio.GDL/) reads and writes GUI Designer files. The Home export for the TLP Pro 1025M passes 71 automated checks for each of its two reference projects, and their hashes match. The core supports [undo and redo](docs/history/03-001-history.md) and [revision checks with recovery](docs/history/03-002-local-storage.md). An [MCP server](desktop/Mcp/README.ru.md) exposes project operations to AI agents over stdio.

#### Supported panels

Studio makes no compatibility claim until a check is recorded. The [compatibility matrix](COMPATIBILITY.md) links the evidence for each cell.

| Panel | Profile | Status |
| :-- | :-- | :-- |
| TLP Pro 1025M · 1280 × 800 | `tlp-pro-1025m` | Reference profile. Home and Audio samples work in Design, Logic and Try. |
| TLP Pro 300M · 320 × 480 portrait | `tlp-pro-300m-portrait` | Page size only. |
| TLP Pro 1035M | — | Planned hardware pilot for stage 09. |

## Install

There is no Studio release yet. Use a preview build or run the editor from source. Both need Windows x64. The [download page](https://elguajo.github.io/Extron-GUI-Studio/download/) shows the latest build.

| Option | You need | Get it |
| :-- | :-- | :-- |
| Preview build | .NET 10 Desktop Runtime x64 and a GitHub account | Artifact of a successful [build on `main`](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain+is%3Asuccess), kept for seven days. Extract the whole archive and run `Extron.Studio.exe`. |
| From source | Git and .NET 10 SDK x64 | The commands below. |

Preview builds are for testing.

### Run from source

```powershell
# Windows x64 · Git · .NET 10 SDK x64
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

Select **Mute** on Home. Switch to **Logic** and find Control ID **8101**. Start **Try**, then press **Esc**. You return to Logic with Mute still selected.

For a second demo, open [Audio.studio.json](desktop/Samples/Audio.studio.json) with **Ctrl+O** and [follow the popup sequence](RELEASE_NOTES.md#follow-a-link-without-connecting-equipment).

There is one build with the editor and samples. **Export** writes a GDL for GUI Designer from the open one-page project on TLP Pro 1025M: shapes, labels, buttons and sliders in any number and order. It needs no GUI Designer or ExporterKit. For anything it cannot carry over yet, it explains why and writes no file. The previous export through ExporterKit 0.8.8 stays in the same window for comparison; [Build and test](CONTRIBUTING.md#build-and-test) explains the external kit and the A/B export checks.

## Documentation

| Document | Start here when you need |
| :-- | :-- |
| [Roadmap](ROADMAP.md) | Milestones, the current stage and where help matters now |
| [Release notes](RELEASE_NOTES.md) | What changed in the editor and how to try it |
| [Compatibility](COMPATIBILITY.md) | Which panels and GUI Designer versions have been checked |
| [Developer blog](docs/blog/README.md) | The design and implementation behind the samples |
| [Engineering roadmap (RU)](docs/DEVELOPMENT_ROADMAP.ru.md) | Stage criteria and acceptance |
| [GDL research (RU)](docs/research/gdl/README.ru.md) | How the GUI Designer format was studied, experiment by experiment |
| [Extron reference (RU)](docs/reference/README.ru.md) | GUI Designer features compared with Studio, and editor check scenarios |

## Contributing

A designer with a laptop can check screen scaling today, and a developer can investigate the same problem in WPF. Start with a [first contribution](CONTRIBUTING.md#first-contributions), [pick a module](GOVERNANCE.md#modules) or take a check [labelled no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware).

Each pull request runs the desktop, GDL library and JS reference checks on Windows. [From proposal to pull request](CONTRIBUTING.md#from-proposal-to-pull-request) describes how work is reviewed and recorded.

### Report a bug or a test result

Search the [existing issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) first, then use one of the [issue forms](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose). Results from a real panel or GUI Designer go through the [test results form](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml). Leave out serial numbers, customer names and project files you are not allowed to share.

### Source layout

| Path | Contents |
| :-- | :-- |
| [`desktop/`](desktop/) | WPF editor for Windows: document core, export, window and tests |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Independent GDL reader and writer |
| [`studio/extron/`](studio/extron/) | Export adapter, Home sample and the JS reference model for A/B comparison |
| [`tools/gdl_lab/`](tools/gdl_lab/) | GDL research scripts |
| [`docs/`](docs/) | Roadmap, plans, task history and upstream attribution |

## Community

Ask questions and share ideas in [GitHub Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions). Bugs, test results and proposals go to [GitHub Issues](https://github.com/Elguajo/Extron-GUI-Studio/issues). [Community & Open Development](COMMUNITY.md) lists open tests and how work moves. Everyone follows the [code of conduct](CODE_OF_CONDUCT.md).

## License

The source is distributed under the [MIT license](LICENSE). Extron GUI Studio builds on [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio) by PopaSpinka and contributors; see [upstream credits and third-party notices](docs/UPSTREAM_ATTRIBUTION.md). Studio is an independent project and is not affiliated with or endorsed by Extron.
