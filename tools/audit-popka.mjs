// Diagnostic of the original PopkaStudio loader. Run standalone in Node, without a server.
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
const read = path => JSON.parse(readFileSync(new URL(path, import.meta.url)));
const home = read('../studio/extron/home.json');
const board = read('../boards/amoled175/board.json');
const writes = [];
const remote = { rev: 2, name: 'remote', screens: [{ id: 'face', layers: [] }] };
globalThis.document = { documentElement: { dataset: {}, style: { setProperty() {} } } };
globalThis.localStorage = { getItem: () => null, setItem() {} };
globalThis.fetch = async (url, options) => {
  if (url === '/api/boards') return Response.json({ boards: [board] });
  if (url === '/api/projects') return Response.json({ projects: [] });
  assert.equal(url, '/api/project?p=audit');
  if (options.method === 'PUT') {
    writes.push(JSON.parse(options.body));
    if (writes.length === 1) return Response.json({ rev: 1 });
    return Response.json({ project: remote }, { status: 409 });
  }
  // Only map container and type names. No ESP32-specific conversions.
  const layers = home.layers.map(layer => ({ ...layer, type: layer.kind }));
  return Response.json({ rev: 0, name: home.name, screens: [{ id: 'face', layers }] });
};
const { state, openProject, saveAndRemember, beginGesture, change, doUndo, doRedo } =
  await import('../studio/web/js/state.js');
await openProject('audit');
await saveAndRemember('audit');
assert.equal(writes.length, 1);
console.log('Home layers before load / in automatic PUT:', home.layers.length, writes[0].screens[0].layers.length);

// Isolate history from the watch loader. Retain the screen envelope for fixSelection.
state.project.screens[0].layers = structuredClone(home.layers);
const mute = () => state.project.screens[0].layers[2];
beginGesture();
for (const x of [114, 120, 128]) change(() => { mute().rect[0] = x; }, { history: false });
doUndo();
assert.deepEqual(state.project.screens[0].layers, home.layers);
doRedo();
assert.deepEqual([mute().rect[0], mute().objectId, mute().controlId], [128, 103, 8101]);
console.log('Drag, undo, redo: 112 -> 128 -> 112 -> 128, IDs 103/8101');
change(p => { p.name = 'local'; });
await saveAndRemember('audit');
assert.equal(writes.length, 2);
console.log('HTTP 409, submitted / active:', writes[1].name, state.project.name);
