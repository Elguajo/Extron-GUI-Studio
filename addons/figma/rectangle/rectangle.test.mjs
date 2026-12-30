import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const code = readFileSync(new URL("code.js", import.meta.url), "utf8");

async function fixture() {
  const page = {};
  const node = {
    parent: page, type: "RECTANGLE", id: "1:2",
    x: 380, y: 280, width: 240, height: 120,
    fills: [{type: "SOLID", color: {r: 36/255, g: 88/255, b: 206/255}}],
    resize(w,h) { this.width = w; this.height = h; }
  };
  page.selection = page.children = [node];
  const messages = [];
  const figma = {
    showUI() {}, currentPage: page, ui: { postMessage: m => messages.push(m) },
    getNodeByIdAsync: async id => page.children.find(n => n.id === id)
  };
  vm.runInNewContext(code, {figma, __html__: ""});
  await figma.ui.onmessage({type: "ready"});
  assert.equal(messages[0].fill, "#2458CE");
  const apply = (id = node.id) => figma.ui.onmessage({type:"update", id, rect:[500,280,320,120]});
  return { node, page, messages, apply };
}

test("return uses the original ID even after selection changes", async () => {
  const { node, page, messages, apply } = await fixture();
  page.selection = [];
  await apply();
  assert.equal(messages[1].type, "ack");
  assert.equal(messages[1].id, "1:2");
  assert.equal(page.children[0], node);
  assert.deepEqual([node.x, node.y, node.width, node.height], [500,280,320,120]);
});

for (const scenario of ["moved", "removed", "wrong ID", "locked"]) {
  test("no overwrite: " + scenario, async () => {
    const { node, page, messages, apply } = await fixture();
    if (scenario === "moved") node.x++;
    if (scenario === "removed") page.children = [];
    if (scenario === "locked") node.locked = true;
    await apply(scenario === "wrong ID" ? "1:3" : node.id);
    assert.equal(messages[1].type, "error");
    assert.equal(node.x, scenario === "moved" ? 381 : 380);
    assert.equal(node.width, 240);
  });
}
