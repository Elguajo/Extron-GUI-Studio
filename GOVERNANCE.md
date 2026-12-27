# How Studio is developed

[Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md) · [Conduct](CODE_OF_CONDUCT.md)

## Modules

The [repository owner](https://github.com/Elguajo) can choose any available, authorized agent or human contributor for any module. Choose separately for triage, drafting replies, implementation and review. Match the work to the tools and evidence it needs. For example, a reviewer with source access can inspect a canvas change, while a tester with a Windows build checks pointer capture.

| Module | Who can help | First contribution |
| --- | --- | --- |
| Core | C# developers | [Open Core tasks](https://github.com/Elguajo/Extron-GUI-Studio/labels/module%3A%20Core) |
| Canvas & Rendering | SkiaSharp and GPU developers | [#8 — Compare CPU and GPU panning](https://github.com/Elguajo/Extron-GUI-Studio/issues/8) |
| UI & UX | Designers and WPF developers | [#4 — Check display scaling](https://github.com/Elguajo/Extron-GUI-Studio/issues/4), [#14 — Test Hand and Space](https://github.com/Elguajo/Extron-GUI-Studio/issues/14) |
| GDL Compatibility | Extron programmers | [#9 — Complete Home A/B acceptance](https://github.com/Elguajo/Extron-GUI-Studio/issues/9) |
| Component Library · stage 06 | AV integrators and designers | [#10 — Research native slider states and properties](https://github.com/Elguajo/Extron-GUI-Studio/issues/10) |
| Logic & Simulation | Control system developers | [Open Logic tasks](https://github.com/Elguajo/Extron-GUI-Studio/labels/module%3A%20Logic%20%26%20Simulation) |
| Localization | Translators | [#12 — Check English and Russian captions](https://github.com/Elguajo/Extron-GUI-Studio/issues/12) |
| Documentation | Technical writers | [#3 — Build from a clean clone](https://github.com/Elguajo/Extron-GUI-Studio/issues/3) |
| Hardware Testing | Panel owners | [#13 — Prepare a 1035M pilot protocol](https://github.com/Elguajo/Extron-GUI-Studio/issues/13) |
| Website | Web developers | [#5 — Review the website on a phone](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) |
| AI & MCP | Tool developers | [#6 — Reproduce an external revision conflict](https://github.com/Elguajo/Extron-GUI-Studio/issues/6) |

Use the module labels on [open issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) to find work. Existing `maintainer:` labels suggest an initial contact. The owner can switch agents without relabeling the issue. GitHub assignees identify human contributors. The task record below identifies who performed each role.

### Module responsibilities

- A maintainer helps reproduce reports, checks proposed work against the roadmap, keeps module issues ready for contributors, reviews code and test evidence, and keeps release notes accurate.
- Record the implementer and reviewer separately. Include the tool and model when known, reviewed commit, checks run, results and gaps. A different model or a human can review the same commit. Mark self-checks as such.
- When handing off work, share the issue, acceptance example, commit, changed files, test results and one next step. Verify the commit before continuing. Keep one writer per shared file. The owner controls GitHub permissions, public replies and merges.
- Human contributors choose issues, supply reports or patches, and receive credit. The maintainer can help prepare follow-up work. The owner accepts changes, resolves cross-module decisions and authorizes publication.
- Evidence requiring a device, GUI Designer or manual inspection stays pending until someone with the required environment performs it.

See [Community & Open Development](COMMUNITY.md) for the coordination plan.

## Keeping issues ready

- Give each task a module, prerequisites, a small first step, a sample, expected behavior and a way to report partial results. Keep manual checks distinct from implementation. No contributor needs an AI subscription.
- Split work at testable boundaries. Link dependencies, name shared files and agree on who edits them. Only one active task edits `EditorWindow.xaml.cs` at a time. Each patch leaves the editor usable.
- When commands, sample locations, UI or prerequisites change, check affected open issues against the public branch. Repeat before a Dev or Stable release. Record the reviewed commit, agent, observed result and remaining checks. Preserve older reports with their revision. Keep unpublished instructions clearly marked.
- Follow up with a specific thank-you, the impact and one optional next step. Ask separately for permission to list a name in [Contributors](CONTRIBUTORS.md) and release notes. Without permission, describe the result without naming the person.

## First patches and review

Keep at least five verified starter coding tasks available when possible. Label them `good first issue`, identify the relevant files, estimate the effort and name a review contact. Keep tasks for reports and manual checks open to people without a development environment. Aim to give a useful first reply within 24 hours.

The owner can invite regular contributors to coordinate a module as they gain experience. A coordinator maintains its guide, helps with triage and finds reviewers. For each change, identify who implements it, who tests the scenario, who updates the guide and who reviews the result. One person may cover multiple roles. An independent reviewer must be someone other than the implementer. An authorized AI assistant can help in any module within its access limits. Record the scope of delegated decisions in the issue. Repository access, acceptance, public replies and merges remain under the owner's control.

For each PR, check the current revision, record automated results and list manual gaps. Ask a different reviewer to reproduce the example on that revision for independent review. If a check is missing, say which one and why. A new commit needs a fresh assessment of affected checks.

## Decisions

Anyone can propose a change. Discuss the user scenario, alternatives and acceptance check in a public issue. Maintainers review the relevant code and tests. The owner resolves disagreements about scope, compatibility and releases, recording the reasoning in the issue or pull request. A proposal enters the roadmap when accepted.

Studio's own behavior and [design system](desktop/DESIGN.md) are the reference for editor interactions. They grew out of [PopkaStudio](docs/UPSTREAM_ATTRIBUTION.md), which new work no longer has to match. GUI Designer establishes native file behavior. Explain intentional interaction differences and preserve format constraints. Hardware control follows GUI Designer parity.

## Releases

Studio has two channels. **Dev** is for development and testing. **Stable** is for everyday engineering work. The owner decides when a tested Dev build is ready for Stable.

Before promoting a build, run the regression suite and verify the main editing workflow in the candidate. Open projects from supported earlier versions, save copies, reopen them and check IDs, links and supported exports. Compare performance with the previous Stable build on the same projects and hardware. For the first Stable release, record a baseline. A broken critical workflow, data loss or an unexplained significant slowdown blocks promotion.

The website's [Features page](website/src/pages/features.astro) shows what the current version can do. The changes of each version stay in the written notes. For each feature, pair a reproducible example with a capture from the target build. Label simulations separately from live measurements. Check both inspector states, the Try animation, links and credits before publishing.

1. During development, keep [Unreleased](RELEASE_NOTES.md) organized by user task. Its heading reads `## <version> · <name> · Unreleased`, and the release date replaces `Unreleased`. The website builds one page per version from these headings, and the documentation adds each dated version to its [Changelog](docs-site/README.md#the-changelog). Include a sample, screenshot where useful, source or PR link, limitations and contributor credit.
2. Before tagging, review the milestone against [stage criteria](docs/DEVELOPMENT_ROADMAP.ru.md). Record the commit, build configuration, passing checks and unverified environments. Keep unsupported compatibility claims out of the release.
3. The owner selects a version and date, moves shipped entries to a dated section, credits authors and testers by their chosen public names with their consent and publishes the matching tag and GitHub release. Carry unfinished work forward.
4. Keep a fresh Unreleased section above the dated history. Link the release from the roadmap. A successful CI build alone does not mark a milestone complete.
