# How Studio is developed

[Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md) · [Conduct](CODE_OF_CONDUCT.md)

## Modules

Until a module has its own maintainer, the [repository owner](https://github.com/Elguajo) reviews it, shown as *Owner (interim)*. To volunteer for recurring review of a module, open an issue that links your past work there. When you agree to the role, your public name replaces the interim entry in that row.

| Module | Who can help | First contribution | Maintainer |
| --- | --- | --- | --- |
| Core | C# developers | Check that undo preserves IDs in [history tests](desktop/Tests/HistoryTests.cs). | Owner (interim) |
| Canvas & Rendering | SkiaSharp and GPU developers | Compare CPU and GPU panning on [Audio](docs/blog/canvas.md). | Owner (interim) |
| UI & UX | Designers and WPF developers | Compare the editor panels at 100% and 150% Windows scaling ([04-003](docs/history/04-003-home-canvas.md)). | Owner (interim) |
| GDL Compatibility | Extron programmers | Check [Home A/B](docs/blog/gdl.md) in GUI Designer and document the exact versions. | Owner (interim) |
| Component Library · stage 06 | AV integrators and designers | Document one control’s states against the [reference material](docs/reference/README.ru.md) for later review. | Owner (interim) |
| Logic & Simulation | Control system developers | Reproduce the [press and release sequence](docs/blog/modes.md) and report mismatched events. | Owner (interim) |
| Localization | Translators | Compare English and Russian labels in [Loc.cs](desktop/Windows/Loc.cs) with the running window. | Owner (interim) |
| Documentation | Technical writers | Follow a [developer article](docs/blog/README.md) from a clean checkout and clarify a confusing step. | Owner (interim) |
| Hardware Testing | Panel owners | Fill a gap in the [compatibility matrix](COMPATIBILITY.md) or describe a reproducible check for the planned 1035M pilot. Include model and firmware, omit serial numbers. | Owner (interim) |
| Website | Web developers | Review [the Astro website](website/README.md) and test navigation on mobile. | Owner (interim) |
| AI & MCP | Tool developers | Test a revision conflict with the [command server](docs/blog/agents.md) using a disposable project. | Owner (interim) |

A module maintainer reviews contributions, helps newcomers reproduce problems and keeps release notes accurate. A review role does not automatically grant repository permissions. See [Community & Open Development](COMMUNITY.md) for the coordination plan.

## Decisions

Anyone can propose a change. Discuss the user scenario, alternatives and acceptance check in a public issue. Maintainers review the relevant code and tests. The owner resolves disagreements about scope, compatibility and releases, recording the reasoning in the issue or pull request. A proposal enters the roadmap when accepted.

[PopkaStudio](docs/UPSTREAM_ATTRIBUTION.md) informs editor interactions. GUI Designer establishes native file behavior. Explain intentional interaction differences and preserve format constraints. Hardware control follows GUI Designer parity.

## Releases

The [0.3 visual preview](docs/releases/0.3/index.html) accompanies the written notes. For each feature, pair a reproducible example with a capture from the target build. Label simulations separately from live measurements. Check both inspector states, video playback, links and credits before publishing.

1. During development, keep [Unreleased](RELEASE_NOTES.md) organized by user task. Include a sample, screenshot where useful, source or PR link, limitations and contributor credit.
2. Before tagging, review the milestone against [stage criteria](docs/DEVELOPMENT_ROADMAP.ru.md). Record the commit, build configuration, passing checks and unverified environments. Keep unsupported compatibility claims out of the release.
3. The owner selects a version and date, moves shipped entries to a dated section, credits authors and testers by their chosen public names and publishes the matching tag and GitHub release. Carry unfinished work forward.
4. Keep a fresh Unreleased section above the dated history. Link the release from the roadmap. A successful CI build alone does not mark a milestone complete.
