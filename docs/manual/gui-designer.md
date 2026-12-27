# Coming from GUI Designer

What you know from GUI Designer, where it is in Studio and what is still missing.

Studio does not replace GUI Designer yet. It gives you a faster way to draw, link and try a panel. GUI Designer still checks and builds the file for it.

## What stays the same

- **Object ID and Control ID** keep their meaning. The control system still addresses a button by its Control ID.
- **Panel pixels.** Positions and sizes use the same pixels. Studio also keeps parts of a pixel, and [the export rounds them](export.md#parts-of-a-pixel).
- **Verify** and **Save and Build** stay in GUI Designer. Studio writes the `.gdl` that you open there.

## What works differently

| In GUI Designer | In Studio |
| --- | --- |
| The field **ID** is the Control ID | The field is called **Control ID**. The Object ID is an internal number, you find it in Logic |
| A wizard asks for the panel and a theme | **Ctrl+N**, then choose the panel on the right. There are no themes |
| A new button has two states | A button always has three: Normal, Feedback and Pressed |
| Cut and paste moves a control between a page and a popup | The same with **Ctrl+X** and **Ctrl+Shift+V**, or drag it to the other screen. It keeps its name, IDs and links |
| A copy with kept IDs can repeat a Control ID | A copy gets new IDs wherever the old ones are taken, so no number is used twice |
| Popups are placed on pages by reference | A button opens a [popup](popups.md) directly. It covers the whole panel for now |

## Copy a control to another page

1. Select the control and press **Ctrl+C**.
2. Click the other screen.
3. Press **Ctrl+Shift+V** for the same place, or **Ctrl+V** for the middle of the view.

To put it on every page, press **Ctrl+Alt+Shift+V** instead.

The copy has a new Control ID and the same links.

## Not in Studio yet

| Missing | What to do for now |
| --- | --- |
| Opening `.gdl` files | Draw the page again. Your GDL files stay untouched |
| Export of popups and the Offline Page | [Export the pages](export.md) and add the popups in GUI Designer |
| Images, borders and other fonts | Add them in GUI Designer after the export |
| Levels, lines, clock, video, popup groups | Add them in GUI Designer after the export |
| Deleting a page or popup | **Ctrl+Z** right after you add it. Later, use it for another screen |
| Changing the panel of a project | Start a new project. Only a canvas you drew yourself can still get a panel |
| One Control ID for several buttons | Set it in GUI Designer |

> [!WARNING]
> **Finish in Studio first**
> Studio cannot open the exported file again. What you add in GUI Designer stays in that `.gdl`, and a new export does not have it.

The [roadmap](../../ROADMAP.md) shows what comes next. If something you need every day is not in this list, please [tell us](https://github.com/Elguajo/Extron-GUI-Studio/issues/new/choose).
