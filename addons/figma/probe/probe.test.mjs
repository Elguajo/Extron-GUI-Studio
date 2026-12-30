import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import vm from "node:vm";

const read = file => readFileSync(new URL(file, import.meta.url), "utf8");

test("development URL and Figma messages from a nested iframe", () => {
  const manifest = JSON.parse(read("manifest.json"));
  assert.deepEqual(manifest.networkAccess.devAllowedDomains, ["ws://localhost:38479"]);
  const sent = [];
  class Socket {
    static OPEN = 1;
    readyState = 1;
    constructor(url) { assert.equal(url, "ws://localhost:38479/probe"); }
    send(data) { sent.push(JSON.parse(data)); }
  }
  const run = { click() { this.onclick(); } };
  const window = {};
  vm.runInNewContext(read("ui.html").split("<script>")[1].split("</script>")[0], {
    window, parent: {}, WebSocket: Socket, setTimeout() {},
    document: { querySelector: selector => selector === "#run" ? run : {} }
  });
  const pluginMessage = { type: "button", x: 48, selected: 0 };
  const deliver = origin => window.onmessage({ origin, source: {}, data: { pluginMessage } });
  deliver("https://example.org");
  assert.equal(sent.length, 0);
  deliver("https://www.figma.com");
  assert.deepEqual(sent, [pluginMessage]);
});
