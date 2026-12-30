figma.showUI(__html__, {width: 350, height: 255, themeColors: true});
let source;
const geometry = n => [n.x, n.y, n.width, n.height];
const send = message => figma.ui.postMessage(message);
figma.ui.onmessage = async msg => {
  try {
    if (msg.type === "create") {
      if (figma.currentPage.children.length) throw Error("Use an empty page");
      const n = figma.createRectangle();
      n.name = "Studio Rectangle";
      n.resize(240, 120);
      n.x = 380;
      n.y = 280;
      n.fills = [{type:"SOLID", color:{r:36/255, g:88/255, b:206/255}}];
      figma.currentPage.selection = [n];
      figma.viewport.scrollAndZoomIntoView([n]);
      figma.viewport.zoom = 1;
      send({type:"created", id:n.id, rect:geometry(n)});
    } else if (msg.type === "ready" && !source) {
      const selection = figma.currentPage.selection;
      const n = selection[0];
      if (selection.length !== 1 || n.type !== "RECTANGLE" || n.parent !== figma.currentPage ||
          n.locked || n.rotation || !Array.isArray(n.fills) || n.fills.length !== 1 ||
          n.fills[0].type !== "SOLID" || !geometry(n).every(Number.isInteger))
        throw Error("Select one unlocked, unrotated solid rectangle with integer geometry on the page");
      const c = n.fills[0].color;
      const hex = v => ("0" + Math.round(v*255).toString(16)).slice(-2);
      source = {id:n.id, rect:geometry(n), fill:("#"+hex(c.r)+hex(c.g)+hex(c.b)).toUpperCase()};
      send({type:"source", id:source.id, rect:source.rect, fill:source.fill});
    } else if (msg.type === "update" && source) {
      const n = await figma.getNodeByIdAsync(source.id);
      if (!n || n.type !== "RECTANGLE" || n.id !== msg.id || n.parent !== figma.currentPage ||
          n.locked || n.rotation || !source.rect.every((v,i) => v === geometry(n)[i]))
        throw Error("Layer changed or missing. Nothing written.");
      const r = msg.rect;
      if (!Array.isArray(r) || r.length !== 4 || !r.every(Number.isInteger) ||
          r[0]<0 || r[1]<0 || r[2]<1 || r[3]<1 || r[0]+r[2]>1280 || r[1]+r[3]>800)
        throw Error("Expected whole pixels inside 1280 × 800");
      if (n.width !== r[2] || n.height !== r[3]) n.resize(r[2], r[3]);
      n.x = r[0];
      n.y = r[1];
      const actual = await figma.getNodeByIdAsync(source.id);
      send({type:"ack", id:actual.id, rect:geometry(actual), count:figma.currentPage.children.length});
      source = undefined;
    }
  } catch (err) { send({type:"error", text:String(err)}); }
};
