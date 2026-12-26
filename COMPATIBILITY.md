# Hardware compatibility

[Roadmap](ROADMAP.md) · [Community](COMMUNITY.md) · [GDL research (RU)](docs/research/gdl/README.ru.md) · [Report a test](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml)

Studio makes no compatibility claim until a check is recorded. Each cell names the evidence or says what is missing. Updated 26 December 2026. Stage 09 closes this matrix for every profile Studio supports, including the 1025M and the 1035M pilot.

## Panel profiles

| Panel | Studio profile | Edit in Studio | Editor export → GDL | Research GDL in GUI Designer | Physical panel |
| --- | --- | --- | --- | --- | --- |
| TLP Pro 1025M · 1280 × 800 | `tlp-pro-1025m`, reference profile | Home and Audio samples in Design, Logic and Try, with automated tests on every pull request. Boardroom checked by hand. | Pages with shapes, labels, buttons and sliders, without the kit: five one-page test layouts opened, passed Verify with 0 errors and 0 warnings, and built in GUI Designer 1.28.0.7. Two of them were also reopened there ([05-001](docs/history/05-001-native-export-button.md)). A project with three pages opens there with its pages and controls, Verify and Save and Build not checked yet ([06-011](docs/history/06-011-pages-export.md)). Popups and an Offline Page that is switched on are refused. Comparison files Home A and B, made with the external kit: 71 checks each, reference hashes match, GUI Designer acceptance [still open](docs/history/01-001-home-ab.md). | Generated Home opens, edits, reopens, passes Verify with 0 errors and 0 warnings, and builds in GUI Designer 1.28.0.7 ([E-006](docs/research/gdl/EXPERIMENTS.ru.md#e-006--home-правка-save-reopen-verify-save-and-build--2026-12-16), [E-012](docs/research/gdl/EXPERIMENTS.ru.md#e-012--итоговый-генератор-home--2026-12-16)). | Not tested |
| TLP Pro 300M · 320 × 480 portrait | `tlp-pro-300m-portrait`, page size only | A new document gets the right size. No sample or canvas check yet. | Not tested. The external exporter ships a 300M portrait donor; the independent generator accepts only the 1025M. | An existing project saved by GUI Designer, renamed by the C# library, opens and passes Verify 0/0 ([E-014](docs/research/gdl/EXPERIMENTS.ru.md#e-014--генератор-home-на-c-и-правка-существующего-проекта--2026-12-16)). Generating new 300M files is planned for a later research level. | Not tested |
| TLP Pro 1035M | None | — | — | — | Planned hardware pilot for stage 09 |

A project can also have a canvas of its own size, without a panel profile. It can be edited and tried, but GDL export is refused until you choose a panel ([05-054](docs/history/05-054-project-tabs.md)).

Studio 0.3.6 saves projects as `.sgdl` and still opens and saves `.studio.json`. Versions up to 0.3.5 open only `.studio.json` ([06-007](docs/history/06-007-sgdl-files.md)).

Other TouchLink Pro models are not supported. Their files may open in Studio only if they use one of the profiles above, which Studio does not check.

## Software

| Component | Checked version | Where |
| --- | --- | --- |
| GUI Designer | 1.28.0.7 | GDL research E-004…E-030 |
| Windows | Windows 11 x64; `windows-latest` in CI | Local runs and [build workflow](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml) |
| .NET | SDK 10.0.403 locally, 10.0.x in CI | [04-019](docs/history/04-019-community-entry.md) |
| Global Configurator, ControlScript Deployment Utility | Not used before stage 10 | [Roadmap](ROADMAP.md#milestones) |

## How to add a result

Use the [test results form](https://github.com/Elguajo/Extron-GUI-Studio/issues/new?template=verification.yml). State the panel model and firmware, GUI Designer version, Studio commit and configuration, and the result of each step. Omit serial numbers, customer names and project files you are not allowed to share. A maintainer updates this page from the issue and links it as evidence. A missing step stays “Not tested”.
