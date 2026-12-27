<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/Jilo-dark.png">
    <img alt="Jilo" src="docs/brand/Jilo-light.png" width="260">
  </picture>
</p>

Jilo is a standalone Windows editor derived from [Extron GUI Studio](https://github.com/Elguajo/Extron-GUI-Studio/tree/d6d57d410b58c763e2b11d1e3f165189489130b9). Design screens, arrange layers, connect buttons in Logic and test navigation in Try. No device selection is required.

## Run Jilo

Use Windows x64, PowerShell and the .NET 10 SDK. The published folder requires .NET Desktop Runtime 10 x64.

```powershell
.\build.ps1 -Test
.\artifacts\Jilo\Jilo.exe
```

Open **Examples → Restaurant**, choose Logic and start Try. Return to Design and save a copy as a .jilo project. Use Ctrl+N for an empty canvas. The JSON format is preliminary. Device numbers and the Offline Page are optional, layers can stand at fractions of a pixel. Projects of earlier Jilo versions open as before; the first save converts them, and a copy of the earlier file is kept next to the settings. Jilo does not claim SGDL or GDL compatibility.

## Build another edition

```powershell
.\build.ps1 -Edition JiloForExtron -Test
.\build.ps1 -Edition JiloForCrestron -Test
```

These independent previews share the full editor and have separate executables and settings. They do not implement vendor formats, hardware protocols or deployment. The original Extron GUI Studio remains independent. No vendor endorsement is implied.

An edition is one folder in [editions](editions): a description (`edition.json`) and an icon. To add one, copy `editions/Jilo` under a new name, change its name, executable and data folder, and pass the folder name as -Edition. No C# changes are needed. Canvas sizes of an edition are stored in projects as plain sizes, so every other edition opens them.

[Руководство на русском](docs/editions.ru.md) · [Архитектура](docs/architecture.ru.md) · [Source and credits](docs/UPSTREAM_ATTRIBUTION.md) · [MIT](LICENSE)
