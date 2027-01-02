# The editor window

What stands where in Studio, and how to arrange it your way.

![The Studio window with the Restaurant sample: screens and layers on the left, the Hall audio screen on the canvas and the inspector on the right](../screenshots/studio-editor-light.png)

<!-- pins: 7.2,2.4 52,2.4 9.8,9.4 9.8,46.2 66.6,7.2 19.5,18.1 58.4,13.9 60.5,92.6 94.5,10.8 25,97.6 -->

1. **Main menu and Home.** Every command is behind the Studio icon. The house beside it opens the [Home page](projects.md#the-home-page) with your projects. Next come Undo, Redo and the switches for the panels.
2. **Project tabs.** Each open project has its own tab, undo history and view. The plus opens a new canvas.
3. **Screens.** Pages and popups of the project. Click **+** to add one. Click the heading to fold the list away: it then shows the name of the open screen. **Layers** folds the same way.
4. **Layers.** The controls of the current screen, from front to back. [Drag, lock and hide them](design.md#order-lock-and-hide-layers) here.
5. **Control Panel.** Quick settings for what you selected: colors, font size, alignment and size. With nothing selected it counts the controls of each type and selects them.
6. **Toolbar.** Same size, tidy up, copy appearance and layer order.
7. **Modes.** **Design** for one screen, **Logic** for all screens and links, **Try** to press the buttons.
8. **Canvas tools.** Move, Hand, Canvas, and the controls you can draw.
9. **Inspector.** Everything about the selection: position, size, states, text and ID.
10. **Status line.** The panel, problems, whether the file is saved, the selection, the [keyboard shortcuts](shortcuts.md), the dot grid, the [outline view](design.md#outline-view) and the zoom. Click **Not saved** to save.

## Find a command, a screen or a control

Press **Ctrl+K** and type a part of its name. The list also shows the keys of each command, so you learn them as you go. For a control you can type its Control ID, such as `8101`: **Enter** selects it and brings its screen into view. [Keyboard shortcuts](shortcuts.md) has them all. On the [Home page](projects.md#the-home-page) **Ctrl+K** searches your projects instead.

![The search with 8102 typed in: it found the Audio button on the Home page](../screenshots/studio-find-light.png)

To look through the project itself, press **Ctrl+F** or click the magnifier above the screens. The search takes the place of the two lists. It finds screens and controls by name, by the text on them and by Control ID.

![With All screens chosen, the word jazz in the search finds the Dinner jazz button on two screens, and a click opens the first one](../screenshots/studio-demo-find.gif)

- **Enter** goes to the next result, **Shift+Enter** to the previous one. A click on a result selects it and brings it into view.
- Click **This screen** to look on all screens.
- The button beside the field leaves one kind of control, matches case or finds whole words only.
- **Esc** brings the lists back. What you found stays selected.

## Move around the canvas

| To | Do this |
| --- | --- |
| Move the view | Hold **Space** and drag, or press **H**. On a touchpad slide two fingers |
| Zoom | Turn the wheel or pinch on a touchpad: the spot under the mouse stays in place. Or **Ctrl+=** and **Ctrl+-** |
| See everything | **Ctrl+0** |
| See real pixels | **Ctrl+1** |
| Show or hide the dot grid | **Ctrl+'** |
| See the edges of controls without their fills | **Ctrl+Y**, [in Design](design.md#outline-view) |

## Arrange the panels

- **Move a panel.** Drag it by the dots at its top. It docks at the left or right edge, or floats where you leave it.
- **Put a panel on a second monitor.** Drag it past the edge of the Studio window. A blue frame shows where it will stand. Let go, and the panel gets its own window. The same is under **Own window** when you right-click the dots.
- **Bring it back.** Click the arrow at the top of the panel, or drag it by the dots to the left or right edge of the Studio window.
- **Two panels in one place.** Drag **Pages and layers** onto the middle of the inspector. Each gets a tab, and the canvas gets the free side.
- **Change the width.** Drag the edge of a panel beside the canvas. Double-click it for the usual width.
- **Choose what stands on it.** Click **☰** on the Control Panel, or **…** on the toolbar and in the inspector. Drag items on, off or along the panel.
- **Leave only the canvas.** Press **Ctrl+\\**. Press it again to bring the panels back.
- **Start over.** **Ctrl+Alt+0** puts every panel back in its place in the current [workspace](#workspaces).

![The Studio window with the Hall audio screen, and beside it the inspector in a window of its own showing the Mute button](../screenshots/studio-panel-window-light.png)

A panel in its own window works as before: it follows the selection, and the keyboard shortcuts are the same. Studio opens it in the same place next time. If that monitor is gone, the window comes to the one you have. The windows are hidden in **Try** and on the Home page. A window that lies on the Studio window also steps aside while **Settings** is open.

## Workspaces

A workspace remembers where the panels stand and which of them are shown. Switch between them in the list of panels beside Undo and Redo, or in the main menu: **Window → Workspace**.

- **Essentials** is the usual one: screens and layers on the left, the inspector on the right.
- **Compact** puts both on the right as tabs, so the canvas gets the left side.
- **Your own.** Arrange the panels, choose **New workspace…** and give it a name. One with the inspector on a second monitor and one for the laptop alone are a good start.

Move panels as you like: each workspace keeps the changes when you switch to another one. **Ctrl+Alt+0** takes them back. To save the panels as they stand now, choose **New workspace…** again and type the same name.

The tools, fields and sections you chose for the panels are the same in every workspace.
