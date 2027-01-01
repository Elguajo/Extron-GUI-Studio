# Logic and Try

Link buttons to pages and popups, then press them as you would on the panel.

## See the whole project

Press **2** for Logic. All pages and popups stand on one map, and every link is an arrow from a button to the screen it opens.

![Logic: with the Link tool an arrow is dragged from the Audio button to the Hall audio screen](../screenshots/studio-demo-logic.gif)

Select a button and only its arrows stay bright, the others turn pale. Click the name of a screen to see the arrows that start or end there. A click on the empty canvas brings all of them back.

To arrange the map, drag a screen by its name. It lines up with its neighbours, **Alt** lets it stand freely. **Arrange screens by links** under **Screen** in the main menu does it for you: the start page on the left, then the pages it leads to, popups under the page that opens them. The map is only for you, the panel does not see it.

## Link a button

1. Press **L** for the Link tool.
2. Drag from a button to a page or popup.
3. Draw the next link, or press **V** or **Esc** when you are done.

The screen that will get the arrow lights up while you drag, so you can go straight across other pages. If the screen you need is outside the window, hold the arrow at the edge and the canvas scrolls there.

Let go on the empty canvas to choose a new page, a new popup or one of the screens you have.

To link several buttons to one screen, press **V**, select them with **Shift** or a frame, then press **L** and drag from any of them.

To send a link somewhere else, drag the end of its arrow to another screen.

To give other buttons the same links, select a button, press **Ctrl+C**, select the others and press **Ctrl+V**. A copy of a button has its links from the start.

## Change or remove a link

Click an arrow and press **Delete** to remove it. For the rest, select the button and click its row under **Behavior** in the inspector.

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

To choose the start page, open **Screen** in the main menu and click **Make start page**. To [rename a screen](design.md#rename), double-click its name in the list.

## Copy, reorder and delete screens

In Design, right-click a page or popup in the **Screens** list or on the canvas. The same commands are under **Screen** in the main menu.

- **Duplicate** puts the copy right after the original. It gets new IDs, and its buttons keep their links. In a copied popup, the button that closes the original closes the copy. Links that lead to the original stay with it.
- **Order.** Drag a row in the list. Pages stay among the pages and popups among the popups. The pages have the same order in the GDL file.
- **Delete** removes the screen with its controls, their links and every link that leads to it. The line at the bottom says how many links went. **Ctrl+Z** brings everything back in one step.

If you delete the start page, the first page left becomes the start page. The last page cannot be deleted.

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
