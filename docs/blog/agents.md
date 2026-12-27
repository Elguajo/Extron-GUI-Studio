# Building an AI-Ready GUI Editor

[Developer blog](README.md) · December 2026 · AI & MCP

An agent wants to add a Settings page and link a button to it. The page does not exist yet. Guessing its key could connect the button to the wrong screen. Saving the page first could leave an orphan if the second operation fails.

Studio lets the second operation refer to the result of the first. This is the operations array from the [agent tests](../../desktop/CoreTests/AgentTests.cs) for a copy of [Audio](../../editions/ExtronStudio/samples/Audio.json).

```json
[
  {"op":"addPage","name":"Settings"},
  {"op":"addLink","source":"open-volume","event":"release","action":"navigate","target":"$0"}
]
```

`$0` means “use the key returned by operation zero.” In this fixture the result is `page-1`. The editor allocates identities. The caller only needs the existing source key and the intended behavior.

## What happens if someone else saves?

1. The client calls `editor_overview` and reads the file revision and available layer keys.
2. It passes that revision and the operations to `editor_edit` with `dryRun` enabled. The expected changes are one screen and one link.
3. If the file still has the same revision, committing the batch saves the project and creates one undo step. An invalid second operation leaves the original file intact.
4. If another editor saved first, the old revision conflicts. Read the updated overview and reconsider the change before submitting again.

[EditorCommands](../../desktop/Core/Agent/EditorCommands.cs) defines the operations. [AgentWorkspace](../../desktop/Core/Agent/AgentWorkspace.cs) manages revisions, files and session history. The [MCP server](../../desktop/Mcp/README.ru.md) exposes these over stdio.

## One boundary worth testing

The server edits a file. An already open editor window does not automatically reload the result. Use a disposable copy and reopen it after a successful edit. Undo history belongs to that server session. Restarting it does not restore previous undo steps.

The server and command catalog are available now. An integrated AI assistant remains a [future proposal](../../ROADMAP.md).

[Recorded protocol checks](../history/04-004-agent-api.md) · [Back to the series](README.md)
