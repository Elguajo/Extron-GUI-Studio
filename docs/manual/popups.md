# Popups

Open a window over a page, ask a question and close it again.

This example adds a question to a page: **End meeting** opens a popup, **Cancel** closes it and **End** goes to the start page. The steps continue [your first project](first-project.md).

## Build a popup

<!-- steps -->

### Add the button that opens it

In Design, draw a button on **Home** and give its states the text **End meeting**.

### Add the popup

Click **+ New** above the list of screens and choose **New popup**. Click its name in the inspector and type **Confirm**.

### Draw the window

A popup covers the whole panel and has no size of its own yet, so draw the window yourself. Press **R** for a shape in the middle. Put a label with the question and the buttons **Cancel** and **End** on it.

![The Confirm popup in Design: a dark card with the question End the meeting and the buttons Cancel and End](../screenshots/studio-popup-design-light.png)

### Draw the links

Press **2** for Logic and **L** for the Link tool. Drag three arrows:

- from **End meeting** to the popup
- from **Cancel** to an empty part of its own popup
- from **End** to **Home**

### Make Cancel close it

An arrow to a popup shows it. Select **Cancel**, click **Press → show Confirm** under **Behavior** in the inspector and choose **Hide popup**. The row now reads **Press → hide Confirm**.

![Logic with Home, Audio and the Confirm popup; Cancel is selected and its behavior reads Press, hide Confirm](../screenshots/studio-popup-logic-light.png)

### Try it

Click **Home** in the list of screens and press **3**. **End meeting** opens the popup over the page and **Cancel** closes it.

![Try: the Confirm card stands over the Home page](../screenshots/studio-popup-try-light.png)

<!-- /steps -->

## How popups behave in Try

- One popup is open at a time. Another one takes its place.
- While it is open, the buttons of the page below do nothing.
- A link to a page closes the popup.
- The page stays visible around the controls of the popup. The **Background** of a popup shows only in Design and Logic, so give the window a shape of its own.

> [!NOTE]
> **Studio's rules, not yet the panel's**
> Try has not been compared with a physical panel, and popups cannot be exported yet. Windows with their own size and place are [planned](../../ROADMAP.md).
