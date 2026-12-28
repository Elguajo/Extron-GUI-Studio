# Design

Draw the controls of one screen, then align, space and style them together.

Press **1** to work in Design. Your screens lie side by side on the canvas, and the current one has a frame. Click a screen in the list on the left to bring it to the middle.

## Draw controls

| Control | Key | Use it for |
| --- | --- | --- |
| Button | **B** | Anything the user presses |
| Label | **T** | Text that does not react |
| Shape | **R** | Backgrounds, frames and lines |
| Slider | **S** | Levels such as volume |

Press the key, then click the screen or drag to set the size. After one control Studio returns to the Move tool. [Control properties](properties.md) lists what each of them has.

## Edit text on the canvas

Double-click a label or a button and type. The words stay in their place, font and color at any zoom.

| To | Do this |
| --- | --- |
| Put the caret between two letters | Double-click there |
| Replace all the words | Select the control, press **Enter** and type |
| Select a word, or everything | While typing, double-click the word, or press **Ctrl+A** |
| Finish | Press **Esc** or **Enter**, or click elsewhere |
| Write a new label | Press **T**, click an empty place and type |

Both **Esc** and **Enter** keep what you typed. **Ctrl+Z** then takes back the whole edit in one step; while you type, it takes back your typing. The text is one line.

- **A button** gets the new text in all three states while they have the same one. If the texts differ, or you chose **Feedback** or **Pressed** in the inspector, only the state you see changes.
- **In a group** the first double-click selects one control, the next one opens its text.
- **With the Label tool** a click on a label edits it. Drag to draw a new label over it.
- **An empty label stays**, because the control system may fill it. Delete it if you do not need it.

**Edit text** is also in the **Layer** menu and in the menu of a row in the layer list.

> **Newer than 0.5.0**
> In 0.5.0 text is changed only in the inspector and on the Control Panel.

## Place them exactly

Controls snap to the edges and centers of the screen and of their neighbors. Equal gaps show their size in pixels.

![Stage mics snaps into line with the buttons beside it; guides mark the shared edges and two equal gaps of 12 pixels](../screenshots/studio-snapping-light.png)

- Start to drag, then hold **Alt** to switch snapping off. Held before the drag, **Alt** makes a copy.
- **Arrow keys** move the selection by 1 pixel, with **Shift** by 10.
- Type exact numbers under **Position** and **Layout** in the inspector.
- Let Studio count: type `1280/4` in **W** and press **Enter** to get 320. The signs are `+`, `-`, `*` and `/`, one in a field. Studio keeps two decimals: `100/3` gives 33.33. A GDL holds whole pixels, so [the export rounds](export.md#parts-of-a-pixel) such a control.
- Drag the letter **X**, **Y**, **W** or **H** to the right or left to change the value, one pixel for each step of the mouse. **Shift** goes by 10, **Esc** cancels. With several controls selected, all of them change by the same amount.

## Work with several controls

Select them with **Shift+click** or draw a frame around them. A value you change goes to all of them.

To take all buttons or labels of a screen, select nothing first. The Control Panel then counts the controls of each type, and a click on **Buttons** selects them all. To take only the controls that look the same, select one of them and click the first tool on the Control Panel, **Select similar**.

![Four sound sources selected on the Restaurant panel; the Control Panel shows the buttons that align and space them, and the inspector shows a gap of 12 pixels](../screenshots/studio-selection-light.png)

- **Align.** The Control Panel aligns controls to each other or to the screen.
- **Space.** Make gaps equal, larger, smaller or none. An exact number goes under **Gaps** in the inspector. In an even grid it changes the gaps between columns or between lines, and the grid stays a grid.
- **Size.** Give all of them the width, height or whole size of the one you selected first.
- **Tidy up.** Put them into a row, a column or a grid with even gaps.
- **Resize together.** Drag a corner or a side of the frame around them. **Shift** keeps the proportions, **Alt** resizes from the center.

### Even rows and grids

![Four sound sources in an even row: a pink ring in the middle of each button and a pink bar in each gap](../screenshots/studio-smart-row-light.png)

When the selected controls stand in a row, a column or a grid with even gaps, pink handles appear on them while the mouse is over the selection:

- **Drag a bar** between two controls to change all gaps in that direction. The first control stays. A number shows the gap in pixels, **Shift** goes by 10.
- **Drag a ring** in the middle of a control to put it in another place. A blue line shows where it goes, and the others make room. Hold **Ctrl** to swap it with the control under the mouse.
- **Click a ring** to mark one control, **Shift+click** to mark more. Then **Delete**, **Ctrl+D**, **Ctrl+X** and **Ctrl+C** take only the marked ones: the rest close up, and a copy goes right after them. **Esc** clears the marks.
- **Resize a marked control.** Drag its side or corner: the others make room and the gaps stay. Several marked controls grow or shrink together. **Shift** keeps the proportions, **Alt** resizes from the center. While something is marked, the frame around all of them cannot be dragged.

No handles? The gaps differ, or one of the controls is locked or hidden. **Tidy up** makes the gaps even. On very small controls zoom in to see them. A group counts as one control.

## Duplicate, move and delete

- **Alt+drag** pulls out a copy, and the original stays. The copy gets IDs of its own and keeps the links.
- **Ctrl+D** makes a copy a little aside. Right after a copy it repeats the same step: hold **Alt**, drag a button 100 pixels to the right, then press **Ctrl+D** for the third and the fourth.
- **To another screen.** Drag a control from one screen to the other. It keeps its name, IDs and links.
- **Delete** removes the selected controls.

## Cut, copy and paste

**Ctrl+C** copies the selected controls and **Ctrl+X** cuts them. They can go to another screen, another project tab or another Studio window. Click the screen first, then choose how to paste:

- **Ctrl+V** puts them in the middle of what you see of the screen.
- **Ctrl+Shift+V** puts them in the same place they came from.
- **Ctrl+Alt+Shift+V** puts them in the same place on every page. Popups are left out, and so is the page that already has the copied controls there.

A pasted control keeps its Object ID and Control ID while they are free, and gets the next free ones otherwise. So a control you cut and paste keeps its IDs, and a copy beside the original gets new ones. Links go with the controls inside one project. In another project a pasted control has none.

## Group controls

**Ctrl+G** makes the selected controls a group: a click on one selects and moves them all. **Ctrl+Shift+G** takes the group apart.

![The volume controls of the Hall audio screen selected as one group; a line marks their rows in the layer list](../screenshots/studio-grouped-light.png)

- **One control inside.** Hold **Ctrl** and click it, or double-click it. Another double-click [edits its text](#edit-text-on-the-canvas). The next click inside the group takes one control too. Click elsewhere to leave the group.
- **In the list.** A line marks the rows of grouped controls. A click on a row selects that control alone.
- **Copies** of a group are a new group.

A group cannot contain another group: together they become one. Groups exist only in Studio. They change neither the order of the layers nor the GDL file.

## Order, lock and hide layers

The **Layers** list shows the controls of the screen from front to back.

- **Order.** Drag a row up or down. A line shows where it will stand. Several selected rows go together. **Esc** cancels.
- **Lock.** Point at a row and click the lock, or press **Ctrl+2**. **Ctrl+Alt+2** unlocks everything on the screen. The canvas then passes over the control, so a background stays in place while you work on top of it. You can still select it in the list and change its name, look and order.
- **Hide.** Click the eye, or press **Ctrl+3**. **Ctrl+Alt+3** shows everything on the screen again. A hidden control is not drawn and cannot be pressed in Try.

Both are saved with the project.

> [!WARNING]
> **Hidden controls are exported**
> Hiding works only in Studio. In the GDL file and on the panel a hidden control is visible. The export dialog names the hidden ones; delete those the panel does not need. Locks are not written to GDL either.

## Outline view

A transparent button or one under a shape is hard to find on the canvas. Press **Ctrl+Y** once, and Design shows every control in lines without fills. Press it again to bring the colors back.

You see a control also where another one covers it or where it stands out of the screen. The same switch is under **View**, **Outlines**, **Outline view**, on **Ctrl+Shift+O** and beside the dot grid in the status line.

![Outline view in action: Ctrl+Y shows the Hall audio screen in lines, the Mute button under a shape is taken by its line and moved out, and Ctrl+Y brings the colors back](../screenshots/studio-demo-outline.gif)

- **Pick a covered control.** Click its line. Inside overlapping controls a click takes the smallest one.
- **Work as usual.** Select, move and resize.
- **See more.** In **View**, **Outlines**, turn on **Include hidden layers** to show and select them, dashed. **Include object bounds** shows the whole area of a label, a slider and an ellipse.

Small letters are filled so that you can read them. Logic, Try and the export do not change.

> **Redo is Ctrl+Shift+Z**
> **Ctrl+Y** repeated a step up to 0.4.2 and in the builds of 0.5.0 before December 28. While you type in a field, it still repeats your typing.

## Set the states of a button

A button has three states. Each has its own text, fill and text color under **States** in the inspector. Text typed [on the canvas](#edit-text-on-the-canvas) goes to all three while they are the same. In the inspector, change it in each.

| State | When the panel shows it |
| --- | --- |
| **Normal** | The button is at rest |
| **Feedback** | What the button controls is on |
| **Pressed** | A finger is on the button |

Click **Normal**, **Feedback** or **Pressed** in the inspector to see the button in that state on the canvas. The name of the state shown is highlighted. A click in a field of a state shows it too, so you see the color or text you are changing. With several buttons selected, all of them show it.

![The Mute button on the Restaurant panel in its gold Feedback colors; the name Feedback is highlighted in the inspector](../screenshots/studio-button-states-light.png)

This only changes the view, not the project. The button returns to Normal when you select something else, open Logic or start Try.

## Copy the look of a control

**Ctrl+Shift+C** copies the font, colors of every state, corners and lines. **Ctrl+Shift+B** gives them to other controls, also in another project tab. Text, positions and IDs stay.
