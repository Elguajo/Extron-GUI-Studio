# Extron GUI Studio

[Project website](https://elguajo.github.io/Extron-GUI-Studio/) · [Visual Editor 0.3 preview](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/)

[Roadmap](ROADMAP.md) · [Release notes](RELEASE_NOTES.md) · [Developer blog](docs/blog/README.md) · [Community](COMMUNITY.md) · [Get involved](CONTRIBUTING.md) · [Issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) · [Русский](README.ru.md)

An independent Windows editor for AV designers and integrators working with Extron TouchLink Pro panels. Explore a layout in **Design**, inspect button actions in **Logic** and run the interaction in **Try** without connecting hardware.

![Design mode showing Home, layers and the inspector for Mute](docs/screenshots/studio-design.png)

**Development preview · Stage 04** — The samples are interactive. Property editing and drawing links are still planned. Our goal is editable GDL projects for [GUI Designer](https://www.extron.com/product/software/guidesigner). Manual acceptance of Home exports is open.

## Run the editor

The inspector, settings window, Hand and Space navigation and the GPU canvas described in the [0.3 preview](https://elguajo.github.io/Extron-GUI-Studio/releases/0.3/) are awaiting publication on `main`. The [download page](https://elguajo.github.io/Extron-GUI-Studio/download/) shows the latest Community build.

**Preview builds** · Each successful [Community workflow](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml?query=branch%3Amain+is%3Asuccess) run on `main` keeps a Windows artifact for seven days. Sign in to GitHub to download it. Extract the entire archive and run `Extron.Studio.exe` with .NET 10 Desktop Runtime x64 installed. These builds are for testing.

On Windows x64 with Git and the **.NET 10 SDK x64**, run these commands in PowerShell.

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Community
```

Select **Mute** on Home. Switch to **Logic** and look for Control ID **8101**. Start **Try**, then press **Esc**. You should return to Logic with Mute still selected.

For a second demo, open [Audio.studio.json](desktop/Samples/Audio.studio.json) with **Ctrl+O** and [try the popup sequence](RELEASE_NOTES.md#follow-a-link-without-connecting-equipment).

Community includes the editor and samples. Export is disabled in this configuration. See [Build and test](CONTRIBUTING.md#build-and-test) for the external kit and A/B verification.

## Help with the next milestone

[Try a first task](CONTRIBUTING.md#first-contributions), [find a module](GOVERNANCE.md#modules) or review the [engineering criteria (RU)](docs/DEVELOPMENT_ROADMAP.ru.md). The TLP Pro 1025M is our initial reference profile. The 1035M is a planned hardware pilot.

## Source layout

| Path | Contents |
| --- | --- |
| [`desktop/`](desktop/) | WPF editor for Windows: document core, export, window and tests. |
| [`lib/ExtronStudio.GDL/`](lib/ExtronStudio.GDL/) | Independent GDL reader and writer. |
| [`studio/extron/`](studio/extron/) | Export adapter, Home sample and the JS reference model for A/B comparison. |
| [`tools/gdl_lab/`](tools/gdl_lab/) | GDL research scripts. |
| [`docs/`](docs/) | Roadmap, plans, task history and upstream attribution. |

See the [contribution guide](CONTRIBUTING.md) for reporting issues and documenting verification.

## License and attribution

The source is distributed under the [MIT license](LICENSE). Extron GUI Studio builds on [PopkaStudio](https://github.com/PopaSpinka/PopkaStudio) by PopaSpinka and contributors. [Upstream credits and third-party notices](docs/UPSTREAM_ATTRIBUTION.md)
