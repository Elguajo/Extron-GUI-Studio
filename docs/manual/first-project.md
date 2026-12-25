# Your first project

Draw two pages, link them with buttons and try the result.

It takes about five minutes. If you would rather look at a finished project first, click the house at the top left, choose **Examples** and open **Home** or **Audio**.

> [!NOTE]
> **This project stays in Studio for now**
> Export to GDL takes one page without links, based on the Home example. To get a file for GUI Designer today, follow [Export to GDL](export.md) instead.

<!-- steps -->

### Choose a panel

Press **Ctrl+N** for a new canvas. Choose **TLP Pro 1025M** in the list on the right. Studio creates the first page in the size of that panel. The panel cannot be changed later.

![A new canvas: a frame of 480 × 300 pixels is being drawn, and the touch panels are listed on the right](../screenshots/studio-draw-canvas-light.png)

With nothing selected, the inspector on the right shows the page. Click its name and type **Home**, then set **Background**, for example to `111827`.

### Draw a button

Press **B**, then click the page or drag to set the size. Edges and centers snap to the page and to the controls around. To place it freely, start to drag, then hold **Alt**.

### Name it and set its colors

The inspector now shows the button. Under **States** give **Normal**, **Feedback** and **Pressed** the text **Audio** and a color each. Set **Size** under **Text**.

![A button named Audio button on a dark page; the inspector shows the colors and texts of its three states and the font size 32](../screenshots/studio-lesson-button-light.png)

### Add a second page

Click **+ New** above the list of screens and choose **New page**. Name it **Audio** and set the same background. Draw a label with **T**, a slider with **S** and a button **Back** with **B**. **Ctrl+0** shows both pages.

![Home with the Audio button and beside it the Audio page with a title, a slider and a Back button](../screenshots/studio-lesson-pages-light.png)

### Link the buttons to the pages

Press **2** for **Logic**, then **L** for the Link tool. Drag from **Audio** to the second page and from **Back** to the first one. Each arrow is a link.

![Logic: an arrow leads from the Audio button to the Audio page and another from Back to Home; the inspector shows Press to Audio](../screenshots/studio-lesson-link-light.png)

### Try it

Click **Home** in the list of screens and press **3** for **Try**. Click **Audio**, move the slider and click **Back**. **Esc** takes you back to Logic, and the project stays as it was.

![Try shows the Audio page with the slider moved to the right](../screenshots/studio-lesson-try-light.png)

### Save it

Press **Ctrl+S** and give the file a name. Studio saves it as `.sgdl`.

<!-- /steps -->

## Next steps

<!-- cards -->

- [Popups](popups.md): Ask before the meeting ends, step by step.
- [Design](design.md): Align, space and style many controls at once.
- [Control properties](properties.md): What each control has and what can be changed.
- [Export to GDL](export.md): What can go to GUI Designer today.
