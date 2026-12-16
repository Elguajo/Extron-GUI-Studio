import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { toExui } from '../../web/js/extron/model.mjs';

const home = () => JSON.parse(readFileSync(new URL('../home.json', import.meta.url)));

test('Home keeps stacking, IDs and role order without mutating the source', () => {
  const doc = home();
  const before = structuredClone(doc);
  const { screen } = toExui(doc);
  assert.deepEqual(screen.elements.map(e => [e.objectId, e.controlId]),
    [[101, null], [102, null], [103, 8101], [104, 8102]]);
  assert.deepEqual(screen.elements[2].states.map(s => [s.role, s.stateId]),
    [['normal', 0], ['feedback', 1], ['pressed', 2]]);
  screen.elements[2].rect[0]++;
  assert.deepEqual(doc, before);
});

for (const [reason, edit] of [
  ['duplicate controlId', d => d.layers[3].controlId = 8101],
  ['duplicate objectId', d => d.layers[0].objectId = 100],
  ['duplicate key', d => d.layers[0].key = 'home'],
  ['invalid controlId', d => d.layers[2].controlId = 0],
  ['outside panel', d => d.profile = 'tlp-pro-300m-portrait'],
  ['invalid range', d => d.layers[3].max = 0],
  ['expected three states', d => delete d.layers[2].states.feedback],
  ['identical states', d => d.layers[2].states.feedback = d.layers[2].states.normal],
  ['Unknown panel profile', d => d.profile = 'tlp-pro-1035m'],
]) {
  test(reason, () => {
    const doc = home();
    edit(doc);
    assert.throws(() => toExui(doc), new RegExp(reason));
  });
}
