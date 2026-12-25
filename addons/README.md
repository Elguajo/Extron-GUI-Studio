# Add-ons

Tools that work with Extron GUI Studio but are not part of the editor. Each one has its own folder with its source, tests, README and license. The editor builds and runs without them.

| Add-on | What it does | Status |
| --- | --- | --- |
| [Figma](figma/README.md) | Saves a panel layout from Figma as an `.exui` file | Preparation: Studio cannot open the file yet |

The folder follows the idea of Blender's bundled add-ons. Studio has no way to load add-ons into the editor yet: the API for that [comes after GUI Designer parity (RU)](../docs/DEVELOPMENT_ROADMAP.ru.md#что-пока-не-делаем).
