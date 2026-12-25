# Figma → GUI Studio

A plugin for Figma Desktop. It reads a control panel layout, recognizes buttons, sliders, texts and popups by their layer names, assigns Extron IDs and saves the result as an `.exui` file.

**Status: preparation.** Studio cannot open `.exui` files yet, and nothing goes back to Figma. The plan is in the [roadmap (RU)](../../docs/DEVELOPMENT_ROADMAP.ru.md#идея-плагин-для-figma). The plugin's own interface is in Russian.

## Build and try

You need Node.js 22.18 or newer and Figma Desktop. In this folder run:

```powershell
npm ci
npm run verify
```

`verify` checks the types, runs the tests and builds `dist/`. Then in Figma Desktop choose **Plugins → Development → Import plugin from manifest…** and pick `manifest.json` from this folder. After a change run `npm run build` and start the plugin again.

`npm run test:browser` and `npm run test:numbering-browser` check the plugin's window in a browser. To use the Edge already in Windows, first run `$env:BROWSER_CHANNEL = 'msedge'`. Otherwise install Chromium once with `npx playwright install chromium`.

## What is where

| Folder | Contents |
| --- | --- |
| `src/` | The plugin: `code.ts` works with the Figma document, `ui.ts` and `ui.html` are its window |
| `assets/` | Demo screens, icons and the data of the component kit it can create |
| `docs/` | Layer names, button states, texts and the `.exui` format |
| `test/` | Tests with a stand-in for the Figma API |

Start with the [layer names](docs/PREFIXES.md#english), then the [button states](docs/BUTTON_STATES.md#english).

## Origin and license

Adapted from [figma-extron-exporter](https://github.com/Elguajo/figma-extron-exporter) 0.8.9, commit `4dcd35d`, which goes on separately. Changed here: the name and plugin ID, the folder layout and the names in examples. Tests that need its command-line converter stayed there.

Figma keeps saved IDs separately for each plugin, so this one does not see IDs that the original saved in a layout. Recognition by layer names works the same.

This folder has its own [LICENSE](LICENSE), not the MIT license of Studio. Parts by others are listed in [THIRD_PARTY_NOTICES](THIRD_PARTY_NOTICES.md).
