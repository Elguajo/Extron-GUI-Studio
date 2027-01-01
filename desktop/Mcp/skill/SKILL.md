---
name: extron-gui-studio
description: Build and edit Extron TouchLink panel interfaces in Extron GUI Studio projects (.sgdl or .studio.json) through the extron-gui-studio MCP server. Use when asked to lay out panel screens, add pages, move or align buttons, or wire a button to a page or popup.
---

# Extron GUI Studio

A Studio project describes a TouchLink panel: pages, popups, an Offline Page, layers (buttons, labels, shapes, sliders) with `rect` = `[x, y, width, height]` in panel pixels, and links (a button's press or release goes to a page, shows or hides a popup). Studio exports it to GDL for Extron GUI Designer, so the format rules are strict and the server enforces them.

## Workflow

1. `editor_overview` — read the project. Note `revision`, `size` (1025M is 1280 × 800), screen keys, layer keys and `issues`.
2. Plan the whole change as one batch of operations. Address everything by key. In a batch `"$N"` is the key returned by operation N: add a page, then link to `"$0"`.
3. `editor_edit` with `dryRun: true` — read `changes` and `issues`. Show the user what will change when the request is open-ended.
4. `editor_edit` with the same `revision` and `dryRun: false` — saved at once, one undo step. Keep the new `revision` for the next batch.
5. On a conflict the user or the editor saved the project: run `editor_overview` again, re-plan, repeat. Never retry with the old revision.
6. `editor_undo` reverts the last batch if the user dislikes it.

## Rules

- Never set Object ID or Control ID: Studio gives them. Report the ones `editor_overview` and `editor_layer` show under `integrations.extron.ids` (programmers bind Control IDs in Global Configurator).
- Keep layers inside the panel: an `issues` warning on `rect` means the layer crosses the edge.
- `navigate` targets a page; `showPopup` and `hidePopup` target a popup. Links start only at buttons. To lead an existing link elsewhere use `retargetLink`: its key, button and event stay, the action follows the target.
- `duplicateLayer` and the other copies keep the links of the original. An `issues` warning on `links` names a screen nothing leads to or with no way on: tell the user, a control program may do it.
- After adding several pages and links, `arrangeScreens` lays the editor's map out by the links. If the user has placed screens by hand, ask first. `placeScreen` puts one screen. The panel does not see either.
- `deleteScreen` deletes the layers of the page or popup, their links and every link that leads to it from other screens; `links` in the result says how many. Tell the user the number. The last page stays.
- Deleting a layer also deletes the links that start at it. Ask before deleting what the user did not name.
- Alignment: `alignLayers` lines layers up by their common frame (`left`, `horizontalCenter`, `right`, `top`, `verticalCenter`, `bottom`); a single layer lines up with its screen. To centre a button on the screen: `alignLayers` with that one layer, `horizontalCenter`, then `verticalCenter`. To move several layers to an edge or the centre of the screen as one group: `alignLayersToScreen`. For other places: centre x = `x + width / 2`.
- To make a group larger or smaller: `scaleLayers` with the new common frame (`x`, `y`, `width`, `height`). Font sizes stay.
- Scattered layers: `tidyLayers` (`shape` `row`, `column` or `grid`). A quarter turn or a mirror image of the layers as one piece: `turnLayers` (`turn` `right`, `flipHorizontal` or `flipVertical`); texts stay level, a turned slider is refused by the GDL export. The same look for several controls: `copyLook` with `from`, texts and IDs stay.
- Order: `stepLayers` moves layers one step, `stackLayers` all the way to the front (`front` true) or the back, `reorderLayers` next to the layer `target` (`above` true: in front of it).
- `lockLayers` and `hideLayers` set and clear a lock and a hidden mark. A locked layer refuses to be moved or resized: unlock it only if the user wants it moved. Hiding works only in the editor: the GDL has the layer and the panel shows it. To take it off the panel, delete it.
- Equal gaps: `distributeLayers` (three or more layers, `axis` `horizontal` or `vertical`) keeps the common frame and shares its free space; `spaceLayers` sets `gap` in pixels, the first layer stays and the others follow it; `stepGaps` changes every gap by `by` pixels. Align the layers on the other axis with `alignLayers`.
- To arrange layers by one that must not move: give its key as `keyObject` to `alignLayers`, `distributeLayers`, `spaceLayers`, `stepGaps` or `spaceEvenly`. It is one of `layers`. Leave the field out otherwise.
- An even row, column or grid: pass all its layers in `layers`. `spaceEvenly` sets one gap and keeps a grid a grid, where `spaceLayers` would pull it into one row. `moveInLayout` puts `moved` before or, with `after`, behind `target`; `swapInLayout` swaps `layer` and `target`; `resizeInLayout` gives `layer` the rect `x`, `y`, `width`, `height`, the others in `resized` change as many times and the rest make room; `duplicateInLayout` puts copies of `copied` right after them; `deleteFromLayout` removes `deleted` and the rest close up. Uneven layers are refused: use `tidyLayers` first.
- `addControl` adds a button, label, shape or slider. For its words and colours read it with `editor_layer`, then use `setProperty` with a path it has (`text`, `states.normal.text`, `states.pressed.fill`, `font.size`). A field it does not have is refused; do not write project JSON by hand.
- Several layers of one screen: prefer `moveLayers`, `duplicateLayers` and `deleteLayers` to repeating the single operation. In `layers`, `"$N"` stands for every key operation N returned.

## Example

"Add a Settings page and open it when Volume is released":

```json
[{"op":"addPage","name":"Settings"},
 {"op":"addLink","source":"open-volume","event":"release","action":"navigate","target":"$0"}]
```
