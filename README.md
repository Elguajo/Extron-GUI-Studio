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

Jilo and [Extron GUI Studio](https://github.com/Elguajo/Extron-GUI-Studio) will ship independently. We plan to share editing operations, starting with spacing. Extron panel profiles and GDL compatibility stay in Extron GUI Studio.

The target is one repository with two independent builds. Migration has not started. Extron GUI Studio development continues in its current repository.

| Document | English | Русский |
| --- | --- | --- |
| Repository structure and module ownership | [Architecture](docs/shared-core.md) | [Архитектура](docs/shared-core.ru.md) |
| Migration steps, acceptance checks and recovery | [Migration plan](docs/migration.md) | [План перехода](docs/migration.ru.md) |
