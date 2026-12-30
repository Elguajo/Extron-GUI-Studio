figma.showUI(__html__, { width: 340, height: 164, themeColors: true });
let x = 32;
figma.ui.onmessage = msg => {
  if (msg.type === "start") {
    x = x === 32 ? 48 : 32;
    figma.ui.postMessage({ type: "button", x, selected: figma.currentPage.selection.length });
  } else if (msg.type === "result") {
    const r = msg.rect;
    if (Array.isArray(r) && r.length === 4 && r[0] === x + 24 && r[1] === 40 &&
        r[2] === 160 && r[3] === 48 && /^[a-f0-9]{32}$/.test(msg.id)) {
      figma.ui.postMessage({ ack: msg.id, x: r[0] });
    } else figma.ui.postMessage({ error: true });
  }
};
