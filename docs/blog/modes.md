# Design, Logic and Try

[Developer blog](README.md) · December 2026 · UI & UX

Select Mute on Home. In Design the inspector shows three visual states. Switch to Logic and the same button has a Control ID, a JSON record and no actions. That last detail matters. A button can look finished before it has anything to do.

The Home sample tests layout and export. For behavior, open [Audio.studio.json](../../editions/ExtronStudio/samples/Audio.json) in the [editor](../../README.md#run-from-source). The button labels are Russian even with the English interface. They belong to the project.

![Logic shows the Boardroom sample: Home, Audio, Lighting and the End meeting popup joined by arrows](../screenshots/studio-boardroom-logic-light.png)

*Logic in Studio 0.3.6 with the Boardroom sample. Audio shows its links the same way.*

## A small experiment with a mouse

Select **Аудио** on Home, switch to Logic and start Try. Follow these steps slowly. The instant you release the mouse is part of the test.

| Gesture | Expected result |
| --- | --- |
| Press Аудио | The active page changes to Audio. |
| Press Громкость | Volume opens over Audio. |
| Press and hold Закрыть | The popup remains visible. |
| Release Закрыть | Volume closes. Audio stays visible. |
| Press Esc | Logic returns with the original button selected. |

Repeat from Design. Escape should now return to Design. Try needs a temporary active page, popup and pressed state of its own. Otherwise visiting Audio during the preview could quietly change the author’s working context.

## What the test protects

[EditorSession](../../desktop/Core/Editing/EditorSession.cs) connects the editor to the [behavior graph](../../desktop/Core/Model/BehaviorGraph.cs). The [editor tests](../../desktop/Tests/EditorTests.cs) check the popup before and after release and compare the serialized document with its original contents. A screenshot of the final frame would miss a popup that closed too early.

You can now draw a new link as well. In Logic, press **L**, drag from a button to a screen, then run the same experiment on your own link. Click the behavior row in the inspector to change Press to Release.

[Next: what counts as a native export](gdl.md)
