<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/brand/Jilo-dark.png">
    <img alt="Jilo" src="docs/brand/Jilo-light.png" width="260">
  </picture>
</p>

<p align="center"><strong>Design interactive interfaces on one canvas.</strong></p>

Jilo is a design tool in early development. Our first goal is a two-screen prototype you can build and try without choosing a device.

## First prototype

1. Draw two screens and place three buttons on the first.
2. Space the buttons evenly. Undo and redo the change.
3. Connect a button to the second screen and try the interaction.
4. Exit the preview, save a copy and reopen it with the link intact.

This repository currently contains the project plan and branding. There is no runnable Jilo build yet.

## Development

Jilo develops here. [Extron GUI Studio](https://github.com/Elguajo/Extron-GUI-Studio) continues in its own repository with its own releases. Jilo can explore fractional layout and new design tools independently of Extron panel and GDL constraints.

We plan to share a versioned geometry library, starting with equal spacing. The library is not available yet. The first Jilo milestone is a device-free canvas with three selectable objects and undo.

| Document | English | Русский |
| --- | --- | --- |
| Product boundaries and shared library | [Architecture](docs/shared-core.md) | [Архитектура](docs/shared-core.ru.md) |
| Parallel work, integration checks and rollback | [Development plan](docs/migration.md) | [План разработки](docs/migration.ru.md) |
