# Design

Draw the controls of one screen, edit their text, copy, group and style them.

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

**Edit text** is also in the **Layer** menu and in the right-click menu of the control, on the canvas and in the list.

## Right-click on the canvas

In Design the right button opens a menu for what is under the mouse.

![A right click on the Radio button, then Select layer: the list has Radio and the Panel behind it, and a click takes the Panel](../screenshots/studio-demo-canvas-menu.gif)

- **On a control** it selects the control and offers to copy, rename, lock or delete it. If several controls are selected, they all stay selected.
- **Select layer** lists everything at that point, from front to back. This is how you reach a control under another one, or a locked one.
- **Paste here** puts the top left corner of what you copied under the mouse.
- **On an empty place of a screen** the menu is for the screen. You can [copy or delete the screen](logic-and-try.md#copy-reorder-and-delete-screens) there. Between the screens the menu adds a page or a popup.

## Rename

Double-click a name in the **Layers** or **Screens** list, or press **F2**. With nothing selected, **F2** renames the screen. **Enter** or a click elsewhere keeps the new name, **Esc** brings the old one back. While the list is folded, the name opens in the inspector.

## Select several controls

**Shift+click** adds a control to the selection. Or press on an empty place and draw a frame: it selects every control it touches, even by a corner. A shape behind other controls, such as a card, is selected together with them only when the frame covers it whole. A value you change goes to all of them.

To take all buttons or labels of a screen, select nothing first. The Control Panel then counts the controls of each type, and a click on **Buttons** selects them all. To take only the controls that look the same, select one of them and click the first tool on the Control Panel, **Select similar**.

## Put them in place

Controls snap to the screen and to their neighbors while you drag. [Adjust alignment, rotation, position and size](arrange.md) shows how to line them up, make the gaps even, turn a row into a column and type exact numbers.

## Duplicate, move and delete

- **Alt+drag** pulls out a copy, and the original stays. Hold **Alt** over a control: a second arrow under the pointer says that a drag will copy it. The copy gets IDs of its own and keeps the links.
- **Ctrl+D** makes a copy a little aside. Right after a copy it repeats the same step: hold **Alt**, drag a button 100 pixels to the right, then press **Ctrl+D** for the third and the fourth.
- **To another screen.** Drag a control from one screen to the other. It keeps its name, IDs and links.
- **Delete** or **Backspace** removes the selected controls.

## Cut, copy and paste

**Ctrl+C** copies the selected controls and **Ctrl+X** cuts them. They can go to another screen, another project tab or another Studio window. Click the screen first, then choose how to paste:

- **Ctrl+V** puts them in the middle of what you see of the screen.
- **Ctrl+Shift+V** puts them in the same place they came from.
- **Ctrl+Alt+Shift+V** puts them in the same place on every page. Popups are left out, and so is the page that already has the copied controls there.

A pasted control keeps its Object ID and Control ID while they are free, and gets the next free ones otherwise. So a control you cut and paste keeps its IDs, and a copy beside the original gets new ones. Links go with the controls inside one project. In another project a pasted control has none.

## Group controls

**Ctrl+G** makes the selected controls a group: a click on one selects and moves them all. **Ctrl+Shift+G** takes the group apart.

![The volume controls become one group: one click selects them all and they move together](../screenshots/studio-demo-groups.gif)

- **One control inside.** Hold **Ctrl** and click it, or double-click it. Another double-click [edits its text](#edit-text-on-the-canvas). The next click inside the group takes one control too. Click elsewhere to leave the group.
- **In the list.** The group has a row of its own: **Group 1**, **Group 2** and so on. A click on it selects the whole group, and its lock and eye act on every control inside. A click on a row below it selects that control alone.
- **Collapse the group** with the arrow before its icon, and the list gets shorter. Drag the row to move the group forward or back. Selecting one control of a collapsed group on the canvas opens it again. Groups are open when you open a project.
- **Name the group.** Double-click its row, or select the group and press **F2**. The name also stands at the top of the inspector, where you can change it too. It is saved in the project.
- **Copies** of a group are a new group.

![A group of volume controls is named Volume and folds into one row, then one drag over the locks locks the five layers below it](../screenshots/studio-demo-layers.gif)

A group cannot contain another group: together they become one. Groups exist only in Studio. They change neither the order of the layers nor the GDL file.

## Order, lock and hide layers

The **Layers** list shows the controls of the screen from front to back. A control you select on the canvas comes into view in the list.

- **Order.** Drag a row up or down. A line shows where it will stand. Several selected rows go together. **Esc** cancels.
- **Lock.** Point at a row and click the lock, or press **Ctrl+2**. **Ctrl+Alt+2** unlocks everything on the screen. The canvas then passes over the control, so a background stays in place while you work on top of it. You can still select it in the list and change its name, look and order.
- **Hide.** Click the eye, or press **Ctrl+3**. **Ctrl+Alt+3** shows everything on the screen again. A hidden control is not drawn and cannot be pressed in Try.
- **Several rows at once.** Press a lock or an eye, hold the button and drag over other rows. Each of them gets what the first one got: starting on a locked row unlocks them. Release to finish, or press **Esc** to leave everything as it was. One **Ctrl+Z** undoes the whole move.
- **Control ID.** The list shows the Control ID of a button or a slider beside its name. Turn this off in **Settings** › **General** › **Control ID in the Layers list**.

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

![Clicking Feedback, Pressed and Normal in the inspector shows the Mute button in each state on the canvas](../screenshots/studio-demo-states.gif)

This only changes the view, not the project. The button returns to Normal when you select something else, open Logic or start Try.

## Copy the look of a control

**Ctrl+Shift+C** copies the font, colors of every state, corners and lines. **Ctrl+Shift+B** gives them to other controls, also in another project tab. Text, positions and IDs stay.
