# Troubleshooting

What to check when something does not work, and how to report it.

## Try does not start

A link is broken: it has lost its button or the screen it opened. The status line counts such problems. Click the number to see which control is meant, then draw the link again in Logic.

## The export is refused

Studio can export the pages of a TLP Pro 1025M project, without popups. The dialog names the control and the reason. [If the export stops](export.md#if-the-export-stops) explains the common ones.

## I cannot delete a page

Switch to Design and right-click the page in the **Screens** list. **Delete** is dimmed for the last page: a project needs one. Add another page first. [Copy, reorder and delete screens](logic-and-try.md#copy-reorder-and-delete-screens) explains what happens to the links.

## I cannot copy or paste a control

Copy and paste work in Design, not in Logic or Try. If the status line says that the clipboard is busy, another program is using it: press the keys again.

Controls copied in Studio 0.4.2 or earlier cannot be pasted into a newer version. Open the project itself in the new version and copy them there.

## A click selects several controls

They are a [group](design.md#group-controls). Hold **Ctrl** and click to select one of them, or press **Ctrl+Shift+G** to take the group apart.

## A field cannot be edited

Studio shows the font, its weight, the alignment of text, the form of a shape and the direction of a slider, but cannot change them yet. [Control properties](properties.md) says which fields you can set.

## The status line counts problems

Click the numbers to see the list. A click on a line shows the screen and selects the control.

| Problem | What it means |
| --- | --- |
| **A link is broken** | An error. Try does not start until you draw the link again |
| **Outside the panel** | A warning. A part of the control is beyond the edge, and the export refuses it |
| **No link leads here from the start page** | A warning. The page or popup cannot be reached on the panel by your links |
| **No button leaves it** | A warning. There is no way on from the page, or nothing closes the popup |
| **An ID is used more than once** | A warning. Two controls or pages have the same Control ID or Object ID, so the control program cannot tell them apart. The export refuses such a project |
| **An ID is not an allowed number** | A warning. GUI Designer does not take it: a Control ID goes from 1 to 65535 |

The two warnings about links appear only in a project that has links. Under them the list shows how many buttons on each screen have no link. This is not a problem: such buttons usually run the equipment from the control program.

### Correct an ID

Studio never changes an ID by itself, because the control program may rely on it.

- **Control ID.** Select the control and type a free number under **ID**.
- **Object ID of a control.** Duplicate the control with **Ctrl+D**, delete the original and type its Control ID into the copy. The copy keeps the links and gets a free Object ID.
- **Object ID of a page.** Studio cannot change it yet. [Send us the project's numbers](#report-a-problem) and tell us where the file comes from.

## The screens are out of view

Press **Ctrl+0** to see them all.

## A panel is gone

Press **Ctrl+Alt+0** to put every panel back. In a [workspace](window.md#workspaces) of your own they go to the places you saved. For the usual places choose **Window → Workspace → Essentials** and press **Ctrl+Alt+0** again. If only the canvas is left, press **Ctrl+\\**.

## A tool is dimmed

It needs another selection. Point at it, and it says what is missing, for example a second selected control.

## The file changed outside Studio

Another program saved the same file. Studio does not write over it. Save your version as a new file, then compare the two.

## The canvas is empty or drawn wrong

Studio draws with the graphics card and can use the processor instead. Start it like this from PowerShell to compare:

```powershell
$env:JILO_CANVAS = 'cpu'
& "$env:LOCALAPPDATA\Programs\Extron GUI Studio\Extron.Studio.exe"
```

If that helps, please report the model of your graphics card.

## Report a problem

Choose **Help**, then **Report a problem…** in the main menu. Say which version you use (**About Studio** in the same menu shows it), what you did, what you expected and what you saw. Leave out serial numbers, customer names and project files you are not allowed to share.
