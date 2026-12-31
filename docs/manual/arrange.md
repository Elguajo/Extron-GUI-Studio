# Adjust alignment, rotation, position and size

Place controls to the pixel, turn a row into a column and keep the gaps even.

Everything on this page works in **Design** on the controls you selected. Click one, **Shift+click** to add more, or draw a frame around them. There are three places to work, and they give the same result:

- **The inspector** on the right, for exact numbers.
- **The canvas**, for the mouse.
- **The Control Panel** and the **Layer** menu, for commands. Each command shows its key.

A locked control does not move, turn or change its size. [Unlock it](design.md#order-lock-and-hide-layers) first.

## Alignment

![Four sound sources selected on the Restaurant panel; the Control Panel shows the buttons that align and space them, and the inspector shows a gap of 12 pixels](../screenshots/studio-selection-light.png)

Several controls line up with each other: the frame around them stays, and each control goes to its edge or center.

| Align | Key |
| --- | --- |
| Left, horizontal centers, right | **Alt+A**, **Alt+H**, **Alt+D** |
| Top, vertical centers, bottom | **Alt+W**, **Alt+V**, **Alt+S** |

- **One control** lines up with the screen.
- **To the screen.** The commands under **Align to screen** move the whole selection as one piece to an edge or the center of the screen.
- **With the mouse.** Drag a control near another one. It snaps to edges and centers, and a guide shows what it lines up with.

## Gaps

| To | Do this |
| --- | --- |
| Share the gaps out equally | **Ctrl+Alt+H** across, **Ctrl+Alt+V** down. The first and the last control stay |
| Set an exact gap | Type it under **Gaps** in the inspector: **Across** or **Down** |
| Make them larger or smaller | **Increase** and **Decrease** under **Gaps** in the **Layer** menu: 1 pixel, with **Shift** 10 |
| Put scattered controls in order | **Tidy up**: into a row, a column or a grid |

A dash under **Gaps** means that the gaps differ or the controls overlap in that direction. In an even grid a new number changes the gaps between columns or between lines, and the grid stays a grid.

### Even rows and grids

![Four sound sources in an even row: a pink ring in the middle of each button and a pink bar in each gap](../screenshots/studio-smart-row-light.png)

When the selected controls stand in a row, a column or a grid with even gaps, pink handles appear on them while the mouse is over the selection:

- **Drag a bar** between two controls to change all gaps in that direction. The first control stays. A number shows the gap in pixels, **Shift** goes by 10.
- **Drag a ring** in the middle of a control to put it in another place. A blue line shows where it goes, and the others make room. Hold **Ctrl** to swap it with the control under the mouse.
- **Click a ring** to mark one control, **Shift+click** to mark more. Then **Delete**, **Ctrl+D**, **Ctrl+X** and **Ctrl+C** take only the marked ones: the rest close up, and a copy goes right after them. **Esc** clears the marks.
- **Resize a marked control.** Drag its side or corner: the others make room and the gaps stay. Several marked controls grow or shrink together. **Shift** keeps the proportions, **Alt** resizes from the center. While something is marked, the frame around all of them cannot be dragged.

No handles? The gaps differ, or one of the controls is locked or hidden. **Tidy up** makes the gaps even. On very small controls zoom in to see them. A group counts as one control.

## Position

**X** and **Y** give the top left corner of the control, in pixels from the top left corner of the screen. With several controls they give the corner of the frame around them.

![Stage mics snaps into line with the buttons beside it; guides mark the shared edges and two equal gaps of 12 pixels](../screenshots/studio-snapping-light.png)

| To | Do this |
| --- | --- |
| Put one control in an exact place | Type **X** and **Y** under **Position** in the inspector |
| Move with the mouse | Drag. Controls snap to the screen and to their neighbors, and equal gaps show their size |
| Move along one line | Hold **Shift** while you drag |
| Move without snapping | Start to drag, then hold **Alt**. Held before the drag, **Alt** makes a copy |
| Move by a pixel | **Arrow keys**, with **Shift** by 10 |

## Size

**W** and **H** stand under **Layout** in the inspector.

| To | Do this |
| --- | --- |
| Set an exact size | Type **W** and **H** |
| Resize with the mouse | Drag a side or a corner |
| Keep the proportions | Hold **Shift** while you drag |
| Resize from the center | Hold **Alt** while you drag |
| Make several the same | **Same width**, **Same height** or **Same size**. The control you selected first gives the size |

The font keeps its size when you resize a control.

## Rotation

Three buttons stand beside **Rotation** in the inspector. They turn the selection by 90° to the right or flip it.

![The inspector of the Volume slider: under X and Y stands Rotation with three buttons, the last one is dimmed](../screenshots/studio-rotation-light.png)

| To | Key |
| --- | --- |
| Rotate 90° right | None. Click four times to come back to the start |
| Flip horizontal: left and right change places | **Shift+H** |
| Flip vertical: top and bottom change places | **Shift+V** |

The same three stand in the **Layer** menu under **Rotate and flip**. You can also put them on the toolbar: click **…** there.

The selection turns around its own center as one piece. What happens to each control depends on its type:

| Control | Rotate | Flip |
| --- | --- | --- |
| Button, label | Width and height change places, the text stays level | It changes sides with the others. Text at the left goes to the right |
| Shape | Width and height change places | It changes sides with the others |
| Slider | It also runs in the new direction | Its start and end change places |

Texts are never turned or mirrored, so they stay easy to read. Studio has no field for an angle, because a control in a GDL file has none: only a quarter turn can be built from its place, size and direction.

A dimmed button would change nothing. A single shape, for example, looks the same after a flip.

### Example: turn a volume row into a fader

![Three steps side by side: minus, slider and plus in a row; the same turned into a column with minus on top; the column flipped, plus on top and the level rising from the bottom](../screenshots/studio-turn-light.png)

<!-- steps -->

### Select the row

Select the minus button, the slider and the plus button together.

### Rotate it

Click **Rotate 90° right**. The row becomes a column with minus on top, and the slider fills from the top down.

### Flip it

Press **Shift+V**. Now plus is on top and the level rises from the bottom. If the column stands beyond the screen, drag it back.

<!-- /steps -->

> [!WARNING]
> **A turned slider stops the export**
> Studio can write only sliders that run from left to right, labels with text at the left and buttons with text in the middle. A slider you turned or flipped, or a label you flipped, works in Studio and in Try, but the [export](export.md#if-the-export-stops) refuses it until you turn it back.

## Let Studio count

- **Type a sum.** `1280/4` in **W** and **Enter** give 320. The signs are `+`, `-`, `*` and `/`, one in a field. Studio keeps two decimals: `100/3` gives 33.33. A GDL holds whole pixels, so [the export rounds](export.md#parts-of-a-pixel) such a control.
- **Drag the letter** **X**, **Y**, **W** or **H** to the right or left to change the value, one pixel for each step of the mouse. **Shift** goes by 10, **Esc** cancels. With several controls selected, all of them change by the same amount.

Each change is one step: **Ctrl+Z** takes it back. The [keyboard shortcuts](shortcuts.md#arrange) list every key, and [control properties](properties.md) say what else each control has.
