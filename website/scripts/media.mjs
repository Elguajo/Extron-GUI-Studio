import { mkdirSync, copyFileSync } from 'node:fs';
import { basename } from 'node:path';
import { media } from '../src/lib/media.mjs';

const destination = new URL('../public/media/', import.meta.url);
mkdirSync(destination, { recursive: true });
for (const source of media) {
  copyFileSync(new URL('../../' + source, import.meta.url), new URL(basename(source), destination));
}
