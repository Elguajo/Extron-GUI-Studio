# Export to GDL

Turn a layout into a project that GUI Designer opens, and see what cannot be exported yet.

> [!IMPORTANT]
> **Pages without popups for now**
> Export covers the pages of a TLP Pro 1025M project. A project with popups or with its Offline Page switched on is refused. Links are not part of a GDL, so Studio lists them for the program on the processor.

## Export a layout

<!-- steps -->

### Prepare the project

Use shapes, labels, buttons and sliders on as many pages as you need. The panel starts with the start page of the project. An empty page is exported too.

### Export

Press **Ctrl+Alt+E**, or choose **Export GDL…** in the main menu. The dialog says whether the project can be exported and how many pages, controls and links it has. Give the new file a name.

![The main menu of Studio with Export GDL near the top](../screenshots/studio-menu-light.png)

### Check it in GUI Designer

Open the file in GUI Designer and run **Verify**, then **Save and Build**.

### Pass the links on

In a finished system the program on the processor switches the pages. After the export the dialog lists every link: the page, the button, its Control ID, press or release, and the page to open. Select the list and copy it for the programmer. The links themselves stay in the Studio project.

![The export window after the export: two pages and four controls were written, and two links are listed with their page, button, Control ID and target page](../screenshots/studio-export-light.png)

<!-- /steps -->

Studio writes the GDL itself. It needs neither GUI Designer nor ExporterKit, and it never writes over an existing file.

### Parts of a pixel

A GDL holds whole pixels, while a control in Studio can stand at 589.5. The export rounds the sides of such a control, so controls that touch still touch and a whole width or height stays the same. A control with a fractional size may come out a pixel wider or narrower than its twin. The dialog names these controls before you save. The project keeps its own numbers.

## If the export stops

Studio writes no file rather than one with something missing. The dialog names the control and the reason.

| Reason | What to do |
| --- | --- |
| The canvas has its own size | Choose a touch panel first with **F** |
| The project has a popup | Not supported yet. The dialog names the popups |
| The Offline Page is switched on | Switch it off to export the other pages |
| A Control ID is not from 1 to 65535 | Select the control and type a free number under **ID** |
| No page has a control | Add at least one |
| Another panel than TLP Pro 1025M | Not supported yet |
| A shape has an outline | Set its weight to 0 and its color to `00000000` on the Control Panel |
| Bold text or another font than Arial | Studio cannot change these yet. Delete the control and draw a new one |
| A slider does not run from left to right | [Rotate or flip](arrange.md#rotation) it until **Direction** says left-to-right |
| The text of a label is not at the left | Flip the label back with **Shift+H** |
| Two controls share an ID | Give one of them another number under **ID** |
| A control goes beyond the page | Move it back inside 1280 × 800 |

## What has been checked

Five exported test layouts passed Verify with 0 errors and 0 warnings, then Save and Build, in GUI Designer 1.28.0.7. Those had one page each. A project with three pages opened there with its pages and controls in place, and its Verify and Save and Build are not checked yet. No exported file has been tested on a physical panel yet. [Compatibility](../../COMPATIBILITY.md) keeps the full list.
