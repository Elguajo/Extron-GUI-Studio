// Single-page subset of GUI-Studio crates/extron (see studio/extron/LICENSE-GUI-Studio.txt).
export const profiles = Object.freeze({
  'tlp-pro-1025m': Object.freeze({ width: 1280, height: 800 }),
  'tlp-pro-300m-portrait': Object.freeze({ width: 320, height: 480 }),
});
const roles = ['normal', 'feedback', 'pressed'];

function claim(index, value, layer, field) {
  const valid = field === 'key'
    ? typeof value === 'string' && value.length <= 100 && /^[a-z][a-z0-9]*([.-][a-z0-9]+)*$/.test(value)
    : Number.isInteger(value) && value >= 1 && value <= 65535;
  if (!valid) throw Error(layer.name + ': invalid ' + field);
  if (index.has(value)) throw Error(layer.name + ': duplicate ' + field + ' with ' + index.get(value));
  index.set(value, layer.name);
}

export function toExui({ profile, name, page, layers }) {
  if (!Object.hasOwn(profiles, profile)) throw Error('Unknown panel profile');
  const { width, height } = profiles[profile];
  if (!Array.isArray(layers) || !layers.length || layers.length > 64) throw Error('Expected 1–64 layers');
  const keys = new Map(), objects = new Map(), controls = new Map();
  for (const item of [page, ...layers]) {
    claim(keys, item.key, item, 'key');
    claim(objects, item.objectId, item, 'objectId');
    if (item !== page && ['button', 'slider'].includes(item.kind)) {
      claim(controls, item.controlId, item, 'controlId');
    } else if (item.controlId != null) throw Error(item.name + ': unexpected controlId');
  }
  const elements = structuredClone(layers);
  for (const layer of elements) {
    const { rect, kind, name } = layer;
    if (!Array.isArray(rect) || rect.length !== 4 || !rect.every(Number.isInteger)) throw Error(name + ': invalid rect');
    const [x, y, w, h] = rect;
    if (x < 0 || y < 0 || w <= 0 || h <= 0 || x + w > width || y + h > height) throw Error(name + ': outside panel');
    if (kind === 'button') {
      const states = layer.states;
      if (!states || Object.keys(states).length !== roles.length) throw Error(name + ': expected three states');
      layer.states = roles.map((role, stateId) => {
        if (!states[role]?.name) throw Error(name + ': missing ' + role);
        return { ...states[role], role, stateId };
      });
      const looks = layer.states.map(s => JSON.stringify([s.text, s.fill, s.textColor]));
      if (new Set(looks).size !== 3) throw Error(name + ': identical states');
      layer.press = states.pressed.name;
    } else if (kind === 'slider') {
      if (!Number.isInteger(layer.min) || !Number.isInteger(layer.max) || layer.min >= layer.max)
        throw Error(name + ': invalid range');
    } else if (!['label', 'shape'].includes(kind)) throw Error(name + ': unsupported kind');
  }
  return {
    manifest: { schema: 'exui/5', profile, screen: 'screen.json', resources: [] },
    screen: { schema: 'exui-screen/5', project: { name }, page: structuredClone(page), assets: [], elements },
  };
}
