# Understanding Native GDL Projects

[Developer blog](README.md) · December 2026 · GDL Compatibility

Imagine opening a room controller in GUI Designer. It matches the original screenshot. Now change the feedback color of Mute without touching the pressed state. Can you do it?

That question determined the contents of [Home](../../studio/extron/home.json). Its four layers exercise different native objects. A rectangle sits behind a label, a button has three states and a slider represents volume. A single flattened picture could reproduce the first frame and fail every edit.

## Follow one button

| Field | Home value | What to check |
| --- | --- | --- |
| Studio key | `mute` | The editor can still identify the layer after a rename. |
| Object ID | 103 | A visual change preserves the identity of the object. |
| Control ID | 8101 | The addressable button keeps its control number. |
| Feedback | Muted · `#9E223D` | Change this state and inspect Normal and Pressed separately. |

The background rectangle has an Object ID and no Control ID. Treating every layer as an addressable control would lose that distinction.

## Two routes through export

The [full test runner](../../desktop/Tests/Program.cs) exports A directly from Home. For B it changes the feedback caption to **Audio Muted** and its fill to `#B23952`, writes an EXUI package and converts that package to GDL. Each file is checked against its **own** reference. Both passed 71 checks and matched their respective SHA-256 values.

This catches unexpected changes to two known outputs. It leaves a separate question open. Can an integrator edit the objects, save them, reopen the projects and build them in GUI Designer?

## The check we still need

With access to the [full build](../../CONTRIBUTING.md#full-export-checks), open each variant in GUI Designer. Compare layer order and geometry, edit Mute and Volume, save a copy and reopen it. Record the IDs, Verify results and Save and Build messages separately for A and B. Include the profile and GUI Designer version. Share sanitized findings and keep donor projects private.

[Acceptance record](../history/01-001-home-ab.md) · [Next: commands for agents](agents.md)
