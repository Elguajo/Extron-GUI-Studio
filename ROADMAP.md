# Roadmap

[Home](README.md) · [Release notes](RELEASE_NOTES.md) · [Get involved](CONTRIBUTING.md) · [Engineering plan and acceptance criteria (RU)](docs/DEVELOPMENT_ROADMAP.ru.md)

**In development · Visual editor · Stages 04–05**

Our first editing milestone is a room controller you can build from scratch. Draw a link from Home to Audio, run it in Try, then remove the link and undo. Check single-page Home export separately.

![Logic shows the existing Home to Audio link and a Volume popup in the Audio sample](docs/screenshots/studio-logic.png)

*In Logic, press L and drag from a button to a screen. Inspect the event, run Try, then remove the link and undo.*

## Where help matters now

| Track | What works | What would finish the check |
| --- | --- | --- |
| [04 · Canvas](docs/history/04-003-home-canvas.md) | Select a layer and switch modes without losing it. | Compare panels and type at 100% and 150% Windows scaling. Record any clipping or movement. |
| [04 · Navigation](docs/history/04-006-bottom-toolbar.md) | Move and Hand switch with V and H. Space temporarily pans. | Drag across Mute with Hand and Space in a live window. Confirm the selection stays put and releasing Space restores Move. |
| [04 · Logic](desktop/Samples/Audio.studio.json) | Inspect existing links and play the sample. | Connect a selected button to a page or popup, change the event in Logic and test from either mode. |
| [01 · Export acceptance](docs/history/01-001-home-ab.md) | Both reference GDL files match their expected hashes. | Reopen, edit, Verify and Save and Build both in GUI Designer. This evidence is required for stage 05. |

[Choose a first contribution](CONTRIBUTING.md#first-contributions) or [see open issues](https://github.com/Elguajo/Extron-GUI-Studio/issues).

## Milestones

Versions group related work. They are provisional targets. Only [published releases](https://github.com/Elguajo/Extron-GUI-Studio/releases) establish a release date. Older PopkaStudio tags belong to the upstream project.

| Target | Stage | State | Demonstration |
| --- | --- | --- | --- |
| 0.1 | 01 | Awaiting GUI Designer | Edit four native objects in Home A and B, preserve IDs and build both projects. |
| 0.2 | 02–03 | Complete in the core | Reopen a project, undo an edit and recover a conflicting save while preserving IDs and links. |
| **0.3** | **04–05** | **04 active · 05 planned** | Build Home with the inspector, layers and page tree. Move, resize, snap, align and distribute controls in whole panel pixels. Test a link and undo its removal. |
| 0.4–0.5 | 06 | Planned | Use native controls, states and resources. Open and close one shared popup from two pages. |
| 0.6 | 07 | Planned | Trace events in Try and distinguish a press from delayed or missing device feedback. |
| 0.7 | 08 | Planned | Import an existing GDL, edit it and reopen the result in GUI Designer. |
| 0.8–1.0 | 09 | Planned | Verify applicable GUI Designer features per panel profile on clean Windows, including the 1025M and the 1035M pilot. |
| 2.0 | 10 | After stage 09 acceptance | Add equipment logic and verify Global Configurator bindings survive layout updates. |

An AI assistant is an exploration for a possible 3.0. The [MCP command server](desktop/Mcp/) already works with project files. Equipment and processor integration stay in stage 10.

## Independent GDL export

The [stages 04–09 plan](docs/DEVELOPMENT_ROADMAP.ru.md#независимый-экспорт-gdl) starts with [Home on the TLP Pro 1025M](docs/history/04-015-native-home.md). Native export already works for supported single-page layouts without a kit. We plan to extend coverage to controls, resources, pages and popups, compare previews and test edits to existing GDL files. We will retire ExporterKit from the editor once each supported profile passes editing, Verify, Save and Build, and reopening in GUI Designer. The goal is to create editable files on Windows without installing GUI Designer or supplying a donor project.

## Community & Open Development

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
