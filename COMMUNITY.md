# Community & Open Development

[Choose a module](GOVERNANCE.md#modules) · [First contributions](CONTRIBUTING.md#first-contributions) · [Developer blog](docs/blog/README.md) · [Code of conduct](CODE_OF_CONDUCT.md)

This work runs alongside the [editor roadmap](ROADMAP.md). A designer with a laptop can help with screen scaling today. A developer can investigate the same problem in WPF. Both can share a single issue and agree on the example that proves the fix.

## Join a test

Open checks that need no panel are [labelled no hardware](https://github.com/Elguajo/Extron-GUI-Studio/labels/no%20hardware). [Choose by available time](CONTRIBUTING.md#first-contributions). Share even one tested step directly. Coordinate before starting a patch.

### Verify temporary Hand with Space in Design and Logic

1. [Run Studio](README.md#run-from-source). In Design on Home, press V for Move and select Mute.
2. Hold Space. Drag across Mute with the left mouse button. Release the mouse, then Space.
3. Check that the canvas panned, Mute stayed selected and the toolbar returned to Move. Click the Volume slider on the canvas. Volume should now be selected.
4. Switch to Logic, select Mute again and repeat steps 2 and 3. Report the outcome for each mode separately.

Take [issue #14](https://github.com/Elguajo/Extron-GUI-Studio/issues/14). Include the build commit, Windows scaling, input device and selection after each step. If behavior differs at 100% and 150%, attach two cropped screenshots at the same window size. Remove identifying details. A successful check on a new configuration is useful too.

## How work moves

Use one issue for the reproducible example. The owner chooses an available agent for each role across [all modules](GOVERNANCE.md#modules). One agent can triage an issue and draft a reply, another can implement a fix, and a separate reviewer can verify it. The review records the agent, reviewed commit, findings, and checks still needed. Link the PR, attach test evidence, then record user-visible changes in [Unreleased](RELEASE_NOTES.md). The owner approves changes and keeps milestone decisions in the [engineering roadmap](docs/DEVELOPMENT_ROADMAP.ru.md).

## Help someone make a second contribution

Thank the contributor for the specific result, explain which uncertainty it resolved, and offer one optional next check. Accept reports in English or Russian, including successes and partial results. Link the fix or documentation update back to the report. Ask before adding names to [Contributors](CONTRIBUTORS.md) or release notes.

Example for a clean build report: “Thanks for checking the Windows build. Your result confirms that publishing works without the kit on this revision. If you have time, could you open Home and check whether Mute stays selected after Try? A one-line result is enough.”

## Working with an agent

Give any authorized assistant the issue URL and this request.

> Read the issue, comments and module rules. Check its instructions against public main. Reproduce one step on a bundled sample. Explain the result in plain language, list anything you could not verify, and draft a reply with one optional next step. Keep the reply private until I approve it.

For a patch, ask the selected agent to identify shared files and propose a test before editing. To hand the work to a reviewer, include the issue and commit with this request.

> Review this revision against the original example. Check the diff and CI results, reproduce the relevant test where possible and flag any unverified behavior. Report your tool and model if known, the SHA, findings with file locations and one next step. Keep the review private for the owner.

The owner selects which agent to run and approves public replies and merges.

## Channels and rollout

| Channel | Status on 24 December 2026 | What belongs there |
| --- | --- | --- |
| [GitHub Issues](https://github.com/Elguajo/Extron-GUI-Studio/issues) | Enabled, tasks by module | Bugs, test results and proposals. [Forms](.github/ISSUE_TEMPLATE/), module and maintainer labels. |
| GitHub Projects | Postponed by the owner | Use Issues with module labels until the board is resumed. |
| [GitHub Discussions](https://github.com/Elguajo/Extron-GUI-Studio/discussions) | Enabled | Questions, early ideas and announcements. [Where to post](https://github.com/Elguajo/Extron-GUI-Studio/discussions/2). Decisions stay in issues. |
| [GitHub Actions](https://github.com/Elguajo/Extron-GUI-Studio/actions/workflows/community.yml) | Running on pull requests and `main` | Checks on every pull request. Each successful `main` build keeps a Studio package for seven days. |
| [GitHub Releases](https://github.com/Elguajo/Extron-GUI-Studio/releases) | Dev previews published, no Stable yet | Versioned builds, release notes, known limits and contributor credits. |
| [GitHub Pages + Astro](https://elguajo.github.io/Extron-GUI-Studio/) | Published | Render the roadmap, notes and articles directly from the repository. |
| Discord | Proposed | Live help and office hours. Record decisions on GitHub. |
| YouTube | Proposed | Short demos with the exact build, sample and steps in the description. |

## Tracking work with Issues

The Windows build from `main` has been verified. Until the owner resumes Projects, track the status and acceptance evidence in the existing GitHub issues. The board will require `project` access for the GitHub CLI when setup resumes.

Start with the [module task list](GOVERNANCE.md#modules). Each task identifies its scope, required environment and expected evidence. Hand and Space, display scaling and several developer tasks need no equipment. Home A/B acceptance needs the full kit and GUI Designer. Component and 1035M pilot research stay within their later-stage scope. Review whether a newcomer can pick up one task and submit a useful report before adding more channels.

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

Choose `issue`, `release`, `roadmap`, `blog` or `weekly`. The [helper](tools/community.py) sends only the brief, task instructions and the listed documents to the local API. Of the roadmap and the release notes it takes the sections the task needs, from the notes the newest version. Weekly also includes the last seven days of non-merge commit subjects, grouped by day and task. Commits that only change the development history are counted, and a list too long for the model ends with how many more there are. When the GitHub CLI is signed in, it adds releases, merged pull requests, updated issues and builds on `main`. These are read-only `gh` queries. Check them before use. Post a reviewed weekly note in [Announcements](https://github.com/Elguajo/Extron-GUI-Studio/discussions/categories/announcements). To disable Ollama cloud features, set `OLLAMA_NO_CLOUD=1` in the server environment before starting it. [Ollama configuration](https://docs.ollama.com/faq)

The model receives no shell, file or GitHub tools. Its text goes to standard output. The reviewer verifies the draft against tests, the working tree and GitHub before applying it. Passing a draft into a hosted Codex or Claude Code session shares that text with the session. Keep customer information out of briefs and sources. Run `python tools/test_community.py` for offline checks.
