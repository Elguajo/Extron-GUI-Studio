# Export to GDL

Turn a layout into a project that GUI Designer opens, and see what cannot be exported yet.

> [!IMPORTANT]
> **One page for now**
> Export covers one-page TLP Pro 1025M layouts based on the Home example. New projects and projects with several pages, popups or links are refused.

## Export a layout

<!-- steps -->

### Start from Home

Open **Home** under **Examples** and save your own copy. Change what is on the page and add shapes, labels, buttons and sliders of your own. Do not add a page, a popup or an Offline Page.

### Export

Press **Ctrl+Alt+E**, or choose **Export GDL…** in the main menu. The dialog says whether the project can be exported. Give the new file a name.

![The main menu of Studio with Export GDL near the top](../screenshots/studio-menu-light.png)

### Check it in GUI Designer

Open the file in GUI Designer and run **Verify**, then **Save and Build**.

<!-- /steps -->

Studio writes the GDL itself. It needs neither GUI Designer nor ExporterKit, and it never writes over an existing file.

## If the export stops

Studio writes no file rather than one with something missing. The dialog names the control and the reason.

| Reason | What to do |
| --- | --- |
| The canvas has its own size | Choose a touch panel first with **F** |
| The project has screens, popups or links | This includes every project you start with **Ctrl+N**, and Home once it has had a second page or an Offline Page. Press **Ctrl+Z** until the page is gone, or start again from Home |
| Another panel than TLP Pro 1025M | Not supported yet |
| A shape has an outline | Set its weight to 0 and its color to `00000000` on the Control Panel |
| Bold text or another font than Arial | Studio cannot change these yet. Delete the control and draw a new one |
| Two controls share an ID | Give one of them another number under **IDs** |
| A control goes beyond the page | Move it back inside 1280 × 800 |

## What has been checked

Five exported test layouts passed Verify with 0 errors and 0 warnings, then Save and Build, in GUI Designer 1.28.0.7. No exported file has been tested on a physical panel yet. [Compatibility](../../COMPATIBILITY.md) keeps the full list.
