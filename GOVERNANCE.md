# How Studio is developed

[Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md) · [Conduct](CODE_OF_CONDUCT.md)

## Modules

Codex and Claude Code are the module maintainers. The table gives each module a default agent, and the [repository owner](https://github.com/Elguajo) can assign either agent to a particular issue. These are agents invoked for a work or review session by the owner. GitHub permissions and final decisions belong to the owner.

| Module | Who can help | First contribution | Maintainer |
| --- | --- | --- | --- |
| Core | C# developers | [Open Core tasks](https://github.com/Elguajo/Extron-GUI-Studio/labels/module%3A%20Core) | Codex |
| Canvas & Rendering | SkiaSharp and GPU developers | [#8 — Compare CPU and GPU panning](https://github.com/Elguajo/Extron-GUI-Studio/issues/8) | Codex |
| UI & UX | Designers and WPF developers | [#4 — Check display scaling](https://github.com/Elguajo/Extron-GUI-Studio/issues/4), [#14 — Test Hand and Space](https://github.com/Elguajo/Extron-GUI-Studio/issues/14) | Claude Code |
| GDL Compatibility | Extron programmers | [#9 — Complete Home A/B acceptance](https://github.com/Elguajo/Extron-GUI-Studio/issues/9) | Codex |
| Component Library · stage 06 | AV integrators and designers | [#10 — Research native slider states and properties](https://github.com/Elguajo/Extron-GUI-Studio/issues/10) | Claude Code |
| Logic & Simulation | Control system developers | [Open Logic tasks](https://github.com/Elguajo/Extron-GUI-Studio/labels/module%3A%20Logic%20%26%20Simulation) | Codex |
| Localization | Translators | [#12 — Check English and Russian captions](https://github.com/Elguajo/Extron-GUI-Studio/issues/12) | Claude Code |
| Documentation | Technical writers | [#3 — Build from a clean clone](https://github.com/Elguajo/Extron-GUI-Studio/issues/3) | Claude Code |
| Hardware Testing | Panel owners | [#13 — Prepare a 1035M pilot protocol](https://github.com/Elguajo/Extron-GUI-Studio/issues/13) | Claude Code |
| Website | Web developers | [#5 — Review the website on a phone](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) | Claude Code |
| AI & MCP | Tool developers | [#6 — Reproduce an external revision conflict](https://github.com/Elguajo/Extron-GUI-Studio/issues/6) | Codex |

See [all current module issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) for further tasks. The [maintainer: Codex](https://github.com/Elguajo/Extron-GUI-Studio/labels/maintainer%3A%20Codex) and [maintainer: Claude Code](https://github.com/Elguajo/Extron-GUI-Studio/labels/maintainer%3A%20Claude%20Code) labels identify the responsible review agent. The owner changes the label when switching agents. The GitHub assignee field remains available for the contributor working on the task.

### Module responsibilities

- A maintainer helps reproduce reports, checks proposed work against the roadmap, keeps module issues ready for contributors, reviews code and test evidence, and keeps release notes accurate.
- The owner starts the relevant agent session and records the agent, reviewed commit, findings and remaining checks in the issue or pull request. If an agent implemented the change, the owner can ask the other agent to review it independently.
- Human contributors choose issues, supply reports or patches, and receive credit. The maintainer can help prepare follow-up work. The owner accepts changes, resolves cross-module decisions and authorizes publication.
- Evidence requiring a device, GUI Designer or manual inspection stays pending until someone with the required environment performs it.

See [Community & Open Development](COMMUNITY.md) for the coordination plan.

## Keeping issues ready

- Give each task a module, prerequisites, a small first step, a sample, expected behavior and a way to report partial results. Keep manual checks distinct from implementation. No contributor needs an AI subscription.
- Split work at testable boundaries. Link dependencies, name shared files and agree on who edits them. Only one active task edits `EditorWindow.xaml.cs` at a time. Each patch leaves the editor usable.
- When commands, sample locations, UI or prerequisites change, check affected open issues against the public branch. Repeat before a Dev or Stable release. Record the reviewed commit, agent, observed result and remaining checks. Preserve older reports with their revision. Keep unpublished instructions clearly marked.
- Follow up with a specific thank-you, the impact and one optional next step. Ask separately for permission to list a name in [Contributors](CONTRIBUTORS.md) and release notes. Without permission, describe the result without naming the person.

## Decisions

Anyone can propose a change. Discuss the user scenario, alternatives and acceptance check in a public issue. Maintainers review the relevant code and tests. The owner resolves disagreements about scope, compatibility and releases, recording the reasoning in the issue or pull request. A proposal enters the roadmap when accepted.

[PopkaStudio](docs/UPSTREAM_ATTRIBUTION.md) informs editor interactions. GUI Designer establishes native file behavior. Explain intentional interaction differences and preserve format constraints. Hardware control follows GUI Designer parity.

## Releases

Studio has two channels. **Dev** is for development and testing. **Stable** is for everyday engineering work. The owner decides when a tested Dev build is ready for Stable.

Before promoting a build, run the regression suite and verify the main editing workflow in the candidate. Open projects from supported earlier versions, save copies, reopen them and check IDs, links and supported exports. Compare performance with the previous Stable build on the same projects and hardware. For the first Stable release, record a baseline. A broken critical workflow, data loss or an unexplained significant slowdown blocks promotion.

The [0.3 visual preview](docs/releases/0.3/index.html) accompanies the written notes and is the website's Features page. For each feature, pair a reproducible example with a capture from the target build. Label simulations separately from live measurements. Check both inspector states, video playback, links and credits before publishing.

1. During development, keep [Unreleased](RELEASE_NOTES.md) organized by user task. Its heading reads `## <version> · <name> · Unreleased`, and the release date replaces `Unreleased`. The website builds one page per version from these headings. Include a sample, screenshot where useful, source or PR link, limitations and contributor credit.
2. Before tagging, review the milestone against [stage criteria](docs/DEVELOPMENT_ROADMAP.ru.md). Record the commit, build configuration, passing checks and unverified environments. Keep unsupported compatibility claims out of the release.
3. The owner selects a version and date, moves shipped entries to a dated section, credits authors and testers by their chosen public names with their consent and publishes the matching tag and GitHub release. Carry unfinished work forward.
4. Keep a fresh Unreleased section above the dated history. Link the release from the roadmap. A successful CI build alone does not mark a milestone complete.
