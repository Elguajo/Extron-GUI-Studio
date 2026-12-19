# Community & Open Development

[Choose a module](GOVERNANCE.md#modules) · [First contributions](CONTRIBUTING.md#first-contributions) · [Developer blog](docs/blog/README.md) · [Code of conduct](CODE_OF_CONDUCT.md)

This work runs alongside the [editor roadmap](ROADMAP.md). A designer with a laptop can help with screen scaling today. A developer can investigate the same problem in WPF. Both can share a single issue and agree on the example that proves the fix.

## Join a test

Open checks that need no panel are [labelled no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware). Comment on the issue before you start.

### Verify temporary Hand with Space in Design and Logic

Hand and Space are part of the window update awaiting publication on `main` ([04-006](docs/history/04-006-bottom-toolbar.md)). Run this check once a Community build includes it.

1. [Run Community](README.md#run-the-editor). In Design on Home, press V for Move and select Mute.
2. Hold Space. Drag across Mute with the left mouse button. Release the mouse, then Space.
3. Check that the canvas panned, Mute stayed selected and the toolbar returned to Move. Click the Volume slider on the canvas. Volume should now be selected.
4. Switch to Logic, select Mute again and repeat steps 2 and 3. Report the outcome for each mode separately.

Look for an [existing report](https://github.com/Elguajo/Extron-GUI-Studio/issues). Include the build commit, Windows scaling, input device and selection after each step. If behavior differs at 100% and 150%, attach two cropped screenshots at the same window size. Remove identifying details. A successful check on a new configuration is useful too.

## How work moves

Use one issue for the reproducible example. A reviewer identifies the module and stage. Link the PR, attach test evidence, then record user-visible changes in [Unreleased](RELEASE_NOTES.md). Keep milestone decisions in the [engineering roadmap](docs/DEVELOPMENT_ROADMAP.ru.md). See [review responsibilities](GOVERNANCE.md#modules).

## Channels and rollout

| Channel | Status on 19 December 2026 | What belongs there |
| --- | --- | --- |
| [GitHub Issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) | Enabled, four first issues | Bugs, test results and proposals. [Forms](.github/ISSUE_TEMPLATE/) and module labels. |
| GitHub Projects | Studio board awaiting setup | Track existing issues by status, module and milestone. |
| [GitHub Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions) | Enabled | Questions, early ideas and announcements. [Where to post](https://github.com/Elguajo/Extron-GUI-Studio/discussions/2). Decisions stay in issues. |
| [GitHub Actions](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml) | Running on pull requests and `main` | Checks on every pull request. Each successful `main` build keeps a Community package for seven days. |
| [GitHub Releases](https://github.com/Elguajo/Extron-GUI-Studio/releases) | No Studio release yet | Versioned builds, release notes, known limits and contributor credits. |
| [GitHub Pages + Astro](https://elguajo.github.io/Extron-GUI-Studio/) | First website | Render the roadmap, notes and articles directly from the repository. |
| Discord | Proposed | Live help and office hours. Record decisions on GitHub. |
| YouTube | Proposed | Short demos with the exact build, sample and steps in the description. |

## First board

After the repository changes land, verify a Community build from main. Then pilot a board with **Proposed → Ready → In progress → In review → Verified**. Use the existing issue as the card and link evidence before moving it to Verified.

Start with three [existing checks](ROADMAP.md#where-help-matters-now) — Hand and Space, inspector scaling, and Home A/B acceptance. Mark the first two as accessible without equipment. The third needs the full kit and GUI Designer. Review whether a newcomer can pick up one check and submit a useful report before adding more channels.

## Local drafting with Ollama

The [studio-community skill](.agents/skills/studio-community/SKILL.md) lets a reviewing agent delegate a draft to a local model. Codex reads it from `.agents/skills/`, Claude Code from an identical copy in `.claude/skills/`. [AGENTS.md](AGENTS.md#локальная-модель) makes it the first step for issues, articles, release notes, weekly notes and roadmap checks. It runs on demand. It has no publishing step or recurring schedule.

The standard setup is the Ollama desktop server on 127.0.0.1 port 11434 with Qwen3 8B installed. With Python 3.10+, run from the repository root. `tools/ollama_status.py` reports in one line whether the model is ready. Claude Code runs it at session start through the project hook in `.claude/settings.json`.

```powershell
python tools/ollama_status.py
python tools/community.py issue --plan
python tools/community.py issue --brief "Write a first issue for testing Space and Hand on Home."
```

Fallback only: if the desktop server still points to a previous model folder, start a separate server in PowerShell. This example reads your Windows user setting and leaves the desktop server alone.

```powershell
$env:OLLAMA_MODELS = [Environment]::GetEnvironmentVariable('OLLAMA_MODELS', 'User')
$env:OLLAMA_NO_CLOUD = '1'
$env:OLLAMA_HOST = '127.0.0.1:11435'
ollama serve
```

In a second terminal run `python tools/community.py issue --port 11435`. Stop the separate server with Ctrl+C after use.

Choose `issue`, `release`, `roadmap`, `blog` or `weekly`. The [helper](tools/community.py) sends only the brief, task instructions and the listed documents to the local API. Weekly also includes the last seven days of non-merge commit subjects and, when the GitHub CLI is signed in, merged pull requests, updated issues and Community builds on `main`. These are read-only `gh` queries. Check them before use. Post a reviewed weekly note in [Announcements](https://github.com/Elguajo/Extron-GUI-Studio/discussions/categories/announcements). To disable Ollama cloud features, set `OLLAMA_NO_CLOUD=1` in the server environment before starting it. [Ollama configuration](https://docs.ollama.com/faq)

The model receives no shell, file or GitHub tools. Its text goes to standard output. The reviewer verifies the draft against tests, the working tree and GitHub before applying it. Passing a draft into a hosted Codex or Claude Code session shares that text with the session. Keep customer information out of briefs and sources. Run `python tools/test_community.py` for offline checks.
