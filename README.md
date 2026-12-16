# Extron GUI Studio

[Русская версия](README.ru.md)

Extron GUI Studio is a planned WPF desktop editor for Windows for designing Extron TouchLink Pro interfaces. The goal is to give AV designers and integrators a direct path from a visual layout to an editable GDL project for Extron GUI Designer.

## Project status

[WPF export window for Windows x64](desktop/README.ru.md) · Build and verification notes in Russian.

Before development, check the [roadmap and acceptance criteria](docs/DEVELOPMENT_ROADMAP.ru.md). The adapter reproduced both Home GDLs. Stage 02 focuses on the Extron document after the [core audit](docs/POPKA_CORE_AUDIT.ru.md). GUI Designer acceptance for A/B remains open.

The repository starts from the PopkaStudio visual editor. The checked-in application still runs the upstream ESP32 workflow. The TLP Pro 1025M is the initial profile for the Windows export check. The TLP Pro 1035M is the target for the first pilot on current hardware. Both panels have a resolution of 1280 × 800.

1. Prove native GDL export with a small layout containing a label, a shape, a Mute button with three states, and a volume slider.
2. Adapt the canvas, inspector, and preview in WPF to the Extron project model. Preserve control IDs across visual edits and export.
3. Reach full GUI Designer parity for every supported panel profile. Verify native controls, pages, resources, and editing existing GDL files.
4. After accepting GUI Designer parity, add Global Configurator features and verify actions and feedback.

[Adaptation plan](docs/EXTRON_ADAPTATION_PLAN.md) · [Feasibility assessment and roadmap (Russian)](docs/EXTRON_FEASIBILITY_AND_ROADMAP.ru.md) · [Extron GUI Designer](https://www.extron.com/product/software/guidesigner)

## Source layout

| Path | Contents |
| --- | --- |
| [`studio/web/`](studio/web/) | Browser editor, canvas interactions, inspector, and preview code used as the starting point. |
| [`studio/studio.py`](studio/studio.py) | Upstream local helper with project storage and the ESP32 build workflow. |
| [`studio/engine/`](studio/engine/) | Inherited WASM preview engine built from PopkaStudio firmware. |
| [`docs/`](docs/) | Adaptation plan and upstream attribution. |

See the [contribution guide](CONTRIBUTING.md) for reporting issues and documenting verification.

## License and attribution

The source is distributed under the [MIT license](LICENSE). Extron GUI Studio builds on [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio) by PopaSpinka and contributors. [Upstream credits and third-party notices](docs/UPSTREAM_ATTRIBUTION.md)
