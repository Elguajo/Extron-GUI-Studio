# Logic and Try

Link buttons to pages and popups, then press them as you would on the panel.

## See the whole project

Press **2** for Logic. All pages and popups stand side by side, and every link is an arrow from a button to the screen it opens.

![Logic with Home, Hall audio, Terrace audio and Video wall; arrows show which button opens which screen, and the inspector shows Press to Hall audio for the selected button](../screenshots/studio-restaurant-logic-light.png)

## Link a button

1. Press **L** for the Link tool.
2. Drag from a button to a page or popup.
3. Draw the next link, or press **V** or **Esc** when you are done.

The screen that will get the arrow lights up while you drag, so you can go straight across other pages. If the screen you need is outside the window, hold the arrow at the edge and the canvas scrolls there.

To send a link somewhere else, drag the end of its arrow to another screen.

## Change or remove a link

Select the button and click its row under **Behavior** in the inspector.

| Choose | To |
| --- | --- |
| **Press** or **Release** | Run the link when the finger touches the button or when it lifts off |
| **Show popup** or **Hide popup** | Open the popup or close it. Links to pages do not have this choice |
| **Delete** | Remove the link |

Design shows the same row, and a click on it opens Logic with that button.

## Pages and popups

- **A page** fills the panel. One page is the start page, which the panel shows first.
- **A popup** opens over a page. [Popups](popups.md) shows how to open and close one.
- **Offline Page** is the page for a panel that has lost its connection. Switch it on under **Screen** in the main menu.

To choose the start page, open **Screen** in the main menu and click **Make start page**. To rename a screen, click its name in the inspector while nothing on it is selected.

> [!WARNING]
> **A page cannot be deleted yet**
> This is true for popups too. **Ctrl+Z** takes back one you have just added. Later, give it another name and use it for something else.

## Object ID and Control ID

The Control ID is the number by which the control system addresses a button or slider. In Design you can type another free number from 1 to 65535 under **ID**. The Object ID is an internal number in GDL that Studio gives. In Logic the inspector shows both, and a click copies one. Copies get new IDs, so two controls never share one.

## Try it

Press **3** in either mode. Try starts with the page you are on. Pages switch, popups open and close, sliders move.

![Try in action: Audio opens its page, the Program level goes up, Home returns, End meeting opens a confirmation popup and Cancel closes it](../screenshots/studio-try.gif)

*Recorded in Studio. The circle marks each touch.*

**Esc** returns you to the mode you came from. Nothing you press in Try changes the project. A button shows its Normal and Pressed states. Feedback comes from the control system, so Try does not show it; to see how it looks, [click its name in Design](design.md#set-the-states-of-a-button).

> [!NOTE]
> **Try does not start**
> A broken link blocks Try. The status line counts the problems. Click the number to see them.
