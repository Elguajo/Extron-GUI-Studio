// Copies the pictures the pages use from docs/screenshots to public/media
import { copyFileSync, mkdirSync, readdirSync, readFileSync, rmSync } from 'node:fs';
const root = new URL('../../', import.meta.url), to = new URL('../public/media/', import.meta.url);
const manual = new URL('docs/manual/', root);
const texts = [...readdirSync(manual).filter((name) => name.endsWith('.md')).map((name) => new URL(name, manual)),
  new URL('../src/pages/index.astro', import.meta.url), new URL('../src/layouts/Docs.astro', import.meta.url)];
const names = new Set(texts.flatMap((file) => readFileSync(file, 'utf8').match(/studio-[\w-]+\.(?:png|gif)/g) ?? []));
rmSync(to, { recursive: true, force: true });
mkdirSync(to, { recursive: true });
for (const name of names) copyFileSync(new URL('docs/screenshots/' + name, root), new URL(name, to));
