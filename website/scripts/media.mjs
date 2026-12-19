import { mkdirSync, copyFileSync } from 'node:fs';

const files = {
  'studio-design.png': '../../docs/screenshots/studio-design.png',
  'studio-logic.png': '../../docs/screenshots/studio-logic.png',
  'design.png': '../../docs/releases/0.3/design.png',
  'logic.png': '../../docs/releases/0.3/logic.png',
  'pan.mp4': '../../docs/releases/0.3/pan.mp4',
  'release.css': '../../docs/releases/0.3/release.css',
};
const destination = new URL('../public/media/', import.meta.url);
mkdirSync(destination, { recursive: true });
for (const [name, source] of Object.entries(files)) {
  copyFileSync(new URL(source, import.meta.url), new URL(name, destination));
}
