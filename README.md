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

Open **Examples → Restaurant**, choose Logic and start Try. Return to Design and save a copy as a .jilo project. Use Ctrl+N for an empty canvas. The preliminary JSON format retains internal numeric identifiers, integer pixel geometry and the offline screen from Studio. Jilo does not claim SGDL or GDL compatibility.

## Build another edition

```powershell
.\build.ps1 -Edition JiloForExtron -Test
.\build.ps1 -Edition JiloForCrestron -Test
```

These independent previews share the full editor and have separate executables and settings. They do not implement vendor formats, hardware protocols or deployment. The original Extron GUI Studio remains independent. No vendor endorsement is implied.

To build another edition, copy [Jilo.json](editions/Jilo.json) under a new alphanumeric name. Change the display name and optionally add a preset such as `{"key":"example-900","label":"Example 900","width":900,"height":600}` to presets. Pass the filename without its extension as -Edition. Preserve keys and dimensions once projects use them.

[Руководство на русском](docs/editions.ru.md) · [Source and credits](docs/UPSTREAM_ATTRIBUTION.md) · [MIT](LICENSE)
