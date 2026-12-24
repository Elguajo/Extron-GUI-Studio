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

## Place them exactly

Controls snap to the edges and centers of the screen and of their neighbors. Equal gaps show their size in pixels.

![Stage mics snaps into line with the buttons beside it; guides mark the shared edges and two equal gaps of 12 pixels](../screenshots/studio-snapping-light.png)

- Hold **Alt** while you drag to switch snapping off.
- **Arrow keys** move the selection by 1 pixel, with **Shift** by 10.
- Type exact numbers under **Position** and **Layout** in the inspector.

## Work with several controls

Select them with **Shift+click** or draw a frame around them. A value you change goes to all of them.

To take all buttons or labels of a screen, select nothing first. The Control Panel then counts the controls of each type, and a click on **Buttons** selects them all.

![Four sound sources selected on the Restaurant panel; the Control Panel shows the buttons that align and space them, and the inspector shows a gap of 12 pixels](../screenshots/studio-align-light.png)

- **Align.** The Control Panel aligns controls to each other or to the screen.
- **Space.** Make gaps equal, larger, smaller or none. An exact number goes under **Gaps** in the inspector.
- **Size.** Give all of them the width, height or whole size of the one you selected first.
- **Tidy up.** Put them into a row, a column or a grid with even gaps.
- **Resize together.** Drag a corner or a side of the frame around them. **Shift** keeps the proportions, **Alt** resizes from the center.

## Duplicate, move and delete

- **Ctrl+D** makes a copy with IDs of its own. The copy has no links.
- **To another screen.** Drag a control from one screen to the other. It keeps its name, IDs and links.
- **Delete** removes the selected controls.

> [!NOTE]
> **No copy and paste yet**
> **Ctrl+C** and **Ctrl+V** do nothing on the canvas. Press **Ctrl+D** and drag the copy to the other screen instead.

## Set the states of a button

A button has three states. Each has its own text, fill and text color under **States** in the inspector. When you change the text, change it in all three.

| State | When the panel shows it |
| --- | --- |
| **Normal** | The button is at rest |
| **Feedback** | What the button controls is on |
| **Pressed** | A finger is on the button |

## Copy the look of a control

**Ctrl+Shift+C** copies the font, colors of every state, corners and lines. **Ctrl+Shift+V** gives them to other controls, also in another project tab. Text, positions and IDs stay.
