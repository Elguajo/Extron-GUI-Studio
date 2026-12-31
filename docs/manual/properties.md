# Control properties

What each control has, what you can change and what the export takes.

Select a control in Design. Its properties stand in the inspector on the right, and the most used ones also on the Control Panel above the canvas.

![The inspector for a button, a label, a shape and a slider side by side](../screenshots/studio-properties-light.png)

Some properties are shown but cannot be changed in Studio yet: the font, its weight and the form of a shape. The alignment of text and the direction of a slider change only when you [rotate or flip](arrange.md#rotation) the control.

## Every control

| Property | What it is |
| --- | --- |
| **Name** | Click it at the top of the inspector. It helps you find the control and is not shown on the panel |
| **X**, **Y** | The top left corner, in pixels of the panel |
| **W**, **H** | Width and height in pixels. All four fields [count for you](arrange.md#let-studio-count): `1280/4` gives 320 |
| **Rotation** | Three buttons: [rotate 90° right, flip horizontal, flip vertical](arrange.md#rotation). There is no angle to type |
| **Control ID** | For a button or slider: an unused number from 1 to 65535. The control system uses it to address the control. In GUI Designer this is the field **ID**. Labels and shapes have none |
| **Object ID** | The internal number in GDL. Studio gives it, and it cannot be changed. It stands in Logic. To see it in Design too, click **…** in the inspector and add **Object ID** |

A color is `RRGGBB`, or `AARRGGBB` to make it see-through: `00000000` is invisible, `80000000` is half-transparent black. Click a swatch to choose from the colors of the project.

## Button

| Property | You can set | A new one has |
| --- | --- | --- |
| **States** | Fill, text color and text for **Normal**, **Feedback** and **Pressed** | The same text in all three |
| **Size** | Font size | 24 |
| **Font**, **Weight**, **Align** | Shown only | Arial, Regular, middle-center |

A new button has square corners. Buttons in some sample projects also show **Radius**; it can be changed there, but the export refuses such a button.

Double-click the button to [change its text](design.md#edit-text-on-the-canvas) in all three states at once. In the inspector, change it in each state, or the button shows another text when it is pressed. Click the name of a state to [see it on the canvas](design.md#set-the-states-of-a-button). **Try** shows Normal and Pressed. Feedback comes from the control system, so Try does not show it.

A button can also have [links](logic-and-try.md). They run on one of two events:

| Event | When it happens |
| --- | --- |
| **Press** | The finger touches the button. A new link uses it |
| **Release** | The finger lifts off again |

## Label

| Property | You can set | A new one has |
| --- | --- | --- |
| **Text** | Any text | The word Label |
| **Size** | Font size | 24 |
| **Fill** | The color of the text | Light on a dark page, dark on a light one |
| **Font**, **Weight** | Shown only | Arial, Regular |
| **Align** | A flip moves text from the left to the right | middle-left |

## Shape

| Property | You can set | A new one has |
| --- | --- | --- |
| **Radius** | Rounded corners in pixels | 0 |
| **Fill** | The color inside | `284266` |
| **Stroke** | Color and **Weight** of the outline | No outline |
| **Shape** | Shown only | rectangle |

To add an outline, set its weight and color on the Control Panel. The inspector shows **Stroke** once the weight is above 0.

> [!WARNING]
> **An outline stops the export**
> Set the weight back to 0 and the color to `00000000` before you export.

## Slider

| Property | You can set | A new one has |
| --- | --- | --- |
| **Min**, **Max** | Whole numbers, Min below Max | 0 and 100 |
| **Level** | The color of the filled part | `49A6D8` |
| **Track** | The color of the empty part | `455872` |
| **Thumb** | The color of the handle | `F7FAFF` |
| **Direction** | A rotation or a flip changes it. The export takes only left-to-right | left-to-right |

## Page and popup

Click an empty place on the screen to see its own properties: **Background**, the panel, the start page and **Links here**, the buttons that open it. Without a background a page is white.
