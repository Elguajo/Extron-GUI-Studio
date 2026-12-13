# Extron GUI Studio

[Русская версия](README.ru.md)

Extron GUI Studio is a browser-based editor in development for designing Extron TouchLink Pro interfaces. The goal is to give AV designers and integrators a direct path from a visual layout to an editable GDL project for Extron GUI Designer.

## Project status

The repository starts from the PopkaStudio visual editor. The checked-in application still runs the upstream ESP32 workflow. The first Extron milestone targets the TLP Pro 1025M (1280 × 800) and a Windows export workflow.

1. Prove native GDL export with a small layout containing a label, a shape, a Mute button with three states, and a volume slider.
2. Adapt the browser canvas, inspector, and preview to the Extron project model. Preserve control IDs across visual edits and export.
3. Add pages, popups, and design resources. Verify the resulting layout in GUI Designer and check configured action and feedback bindings in Global Configurator.

[Adaptation plan](docs/EXTRON_ADAPTATION_PLAN.md) · [Extron GUI Designer](https://www.extron.com/product/software/guidesigner)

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
