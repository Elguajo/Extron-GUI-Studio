# Roadmap

[Home](README.md) · [Release notes](RELEASE_NOTES.md) · [Get involved](CONTRIBUTING.md) · [Engineering plan and acceptance criteria (RU)](docs/DEVELOPMENT_ROADMAP.ru.md)

**In development · Visual editor · Stages 04–05**

Our first editing milestone is a room controller you can build from scratch. You can already draw its controls, align and space them, link its screens, run it in Try and save it. [0.3.1](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.1/) added the arrange panel and links you can redirect. [0.3.2](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.2/) follows the scale of each monitor and adds a status bar with problems and saving. [0.3.3](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.3/) puts every command in one menu with a search. [0.3.4](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.4/) adds a Control Panel you can arrange and side panels that dock and float. [0.3.5](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.5/) lets you fill the toolbar and the inspector yourself. [0.3.6](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.6/) opens several projects in tabs, draws a canvas of any size, saves projects as `.sgdl` and adds a light theme. [0.3.7](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.7/) puts GUI Designer's alignment tools on the Control Panel and gives the toolbar tools for size, order and appearance. [0.3.8](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.3.8/) resizes several controls together, selects all controls of one type and puts the side panels in tabs. [0.4.0](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.4.0/) adds a Home page, cut and paste, groups, layer locks and your own keys. [0.4.1](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.4.1/) links several buttons at once, exports several pages to GDL and shows every state of a button on the canvas. [0.4.2](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.4.2/) puts handles on even rows and grids, counts in the size fields and gives a side panel its own window. [0.5.0](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.0/) shows the edges of covered controls, warns about wrong IDs and keeps a copy of earlier projects. [0.5.1](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.1/) edits text on the canvas and zooms smoothly. [0.5.2](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.2/) updates itself from the title bar. [0.5.3](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.3/) rotates and flips controls, finds layers by name and keeps panel layouts as workspaces. [0.5.4](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.4/) arranges by a key object, opens a menu on the canvas and follows a touchpad. [0.5.5](https://elguajo.github.io/Extron-GUI-Studio/download/release-notes/0.5.5/) gives groups names and rows that fold, and shows what is new in the editor.

![Logic shows the Boardroom sample: Home, Audio, Lighting and the End meeting popup joined by arrows](docs/screenshots/studio-boardroom-logic-light.png)

*In Logic, press L and drag from a button to a screen. Inspect the event, run Try, then remove the link and undo.*

## Where help matters now

| Track | What works | What would finish the check |
| --- | --- | --- |
| [04 · Canvas](docs/history/04-003-home-canvas.md) | Select a layer and switch modes without losing it. | Compare panels and type at 100% and 150% Windows scaling. Record any clipping or movement. |
| [04 · Navigation](docs/history/04-006-bottom-toolbar.md) | Move and Hand switch with V and H. Space temporarily pans. | Drag across Mute with Hand and Space in a live window. Confirm the selection stays put and releasing Space restores Move. |
| [05 · Design tools](docs/history/05-007-canvas.md) | Draw, snap, align, space, group-select and undo controls in whole panel pixels. | Check the toolbar at 150% Windows scaling. Move the window between monitors with different scaling and resize Mute. |
| [01 · Export acceptance](docs/history/01-001-home-ab.md) | Both reference GDL files match their expected hashes. | Reopen, edit, Verify and Save and Build both in GUI Designer. This evidence is required for stage 05. |

[Choose a first contribution](CONTRIBUTING.md#first-contributions) or [see open issues](https://github.com/Elguajo/Extron-GUI-Studio/issues).

## Milestones

Versions group related work. They are provisional targets. Only [published releases](https://github.com/Elguajo/Extron-GUI-Studio/releases) establish a release date. Older PopkaStudio tags belong to the upstream project.

| Target | Stage | State | Demonstration |
| --- | --- | --- | --- |
| 0.1 | 01 | Awaiting GUI Designer | Edit four native objects in Home A and B, preserve IDs and build both projects. |
| 0.2 | 02–03 | Complete in the core | Reopen a project, undo an edit and recover a conflicting save while preserving IDs and links. |
| **0.3–0.5** | **04–05** | **[Dev preview 0.5.5](https://github.com/Elguajo/Extron-GUI-Studio/releases/tag/v0.5.5-preview); 04–05 active** | Build Home with the inspector, layers and page tree. Move, resize, snap, align and distribute controls in whole panel pixels. Test a link and undo its removal. |
| 0.6 | 06 | Planned | Use native controls, states and resources. Open and close one shared popup from two pages. |
| 0.7 | 07 | Planned | Trace events in Try and distinguish a press from delayed or missing device feedback. |
| 0.8 | 08 | Planned | Import an existing GDL, edit it and reopen the result in GUI Designer. |
| 0.9–1.0 | 09 | Planned | Verify applicable GUI Designer features per panel profile on clean Windows, including the 1025M and the 1035M pilot. |
| 2.0 | 10 | After stage 09 acceptance | Add equipment logic and verify Global Configurator bindings survive layout updates. |

An AI assistant is an exploration for a possible 3.0. The [MCP command server](desktop/Mcp/) already works with project files. Equipment and processor integration stay in stage 10.

**Figma plugin, an idea for later.** Move selected objects from Figma to Studio in one click and send a screen back as editable layers, much as [Overlord](https://battleaxe.co/overlord) moves shapes between apps. Object IDs, Control IDs and links should survive the round trip. It needs the images of stage 06 and the import work of stage 08, so it does not change the order above. [Outline in Russian](docs/DEVELOPMENT_ROADMAP.ru.md#идея-плагин-для-figma)

## Shared plans for Studio and Jilo

Every general-purpose Studio feature should also be available in Jilo. We build it once in Studio and check the same user workflow in both applications. Each product ships independently.

- **Design** — Auto Layout, constraints, adaptive layouts for different panel sizes, reusable components, variants and inherited styles.
- **[Guides](docs/reference/DESIGN_TOOLS.ru.md#ручные-направляющие)** — press Shift + R to toggle rulers. Drag from the top ruler for a horizontal guide or the left ruler for a vertical one. Drop it on a screen to keep it local or outside to align objects across screens. Right-click anywhere on the canvas and choose Add guide → Horizontal or Vertical to place one at the pointer.
  - Drag to see the coordinate or double-click to enter an exact value. Hold Alt while moving objects to bypass snapping. Lock guides to prevent movement or hide them independently of rulers.
  - Press Delete on a selected guide or drag it back to the ruler. Ctrl + Z undoes edits. Guides stay in the project and are hidden in Try and excluded from GDL export.
- **Logic and Try** — visual programming with nodes, simulated devices and support for multiple manufacturers through separate integrations.
- **Creation and sharing** — generate editable interfaces from text and find components and extensions in a marketplace.

These are [long-term goals with example checks (RU)](docs/DEVELOPMENT_ROADMAP.ru.md#общие-возможности-studio-и-jilo). GDL export, Extron IDs and GCP/IPCP integration stay specific to Studio.

## Independent GDL export

The [stages 04–09 plan](docs/DEVELOPMENT_ROADMAP.ru.md#независимый-экспорт-gdl) starts with [Home on the TLP Pro 1025M](docs/history/04-015-native-home.md). Native export already works without a kit for the pages of a TLP Pro 1025M project. Popups are refused until their part of stage 06. The [remaining work by stage and priority (RU)](docs/DEVELOPMENT_ROADMAP.ru.md#паритет-с-gui-designer-по-приоритетам) covers additional controls, resources, popups, the Offline Page, preview checks and editing existing GDL files. We will retire ExporterKit from the editor once each supported profile passes editing, Verify, Save and Build, and reopening in GUI Designer. The goal is to create editable files on Windows without installing GUI Designer or supplying a donor project.

## Community & Open Development

**Planned developer experience improvements**

- **Stage 05.** Start with one-command setup and diagnostics. Pilot one small coding issue through independent review, then use it to prepare 5–10 starter issues. Reduce overlapping edits to the editor window and check the website and documentation before merge. Test GitHub monitoring and handoffs between people and authorized agents.
- **Stage 06.** Extend the control catalog and give each active module a guide, a contact and a focused test.
- **Stages 07–09.** Expand regression and compatibility tests and compare performance with the previous release.
- **After GUI Designer parity.** Evaluate an extension SDK once the control catalog and operation APIs are stable.

We aim for three minutes to choose a task, ten minutes from a clone to a passing test and fifteen to open the editor. These targets still need measurements on fresh machines. Use the [current setup guide](docs/development/GETTING_STARTED.md) until the new commands are verified.

| Stage | What a new contributor should be able to do |
| --- | --- |
| 04–05 | [Choose by time](CONTRIBUTING.md#first-contributions), [build a clean copy](docs/development/GETTING_STARTED.md) and report one step. Find a module and run its test independently. |
| 06–07 | Trace a control from its native properties to rendering and Try. Submit a reference note, patch or test separately. |
| 08–09 | Report round trips on sanitized samples and distinguish automated results from GUI Designer and panel checks. |
| 10 | After parity, choose equipment checks with explicit access and hardware requirements. |

Review open instructions when workflows change and before releases. [Acknowledge the result](CONTRIBUTORS.md), explain its impact and offer one optional follow-up. Our references are Blender for module ownership, Godot for accessible developer guides and VS Code for issue workflows. PopkaStudio and Figma inform canvas interactions.

Alongside the editor milestones, [Community & Open Development](COMMUNITY.md) helps people find a [module](GOVERNANCE.md#modules), reproduce a test and share evidence. The [developer blog](docs/blog/README.md) explains the design and implementation behind the samples. The [compatibility matrix](COMPATIBILITY.md) lists which panels and GUI Designer versions have been checked.

## How the map changes

The [engineering roadmap](docs/DEVELOPMENT_ROADMAP.ru.md) owns stage criteria and the [current task](docs/CURRENT.md) records the next engineering check. When evidence changes a milestone, update the corresponding row here in the same pull request. Record user-visible changes in the [release notes](RELEASE_NOTES.md).
