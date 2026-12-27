// Addresses: the pages of this site, the pages of the project website and files on GitHub
import { existsSync, readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import nav from '../../nav.json';

export const root = resolve(process.cwd(), '..');
export const read = (path) => readFileSync(resolve(root, path), 'utf8').replace(/\r\n/g, '\n');
export const repo = 'https://github.com/Elguajo/Extron-GUI-Studio';
export const website = 'https://elguajo.github.io/Extron-GUI-Studio/';
const base = import.meta.env.BASE_URL.replace(/\/$/, '');
export const url = (path = '') => base + '/' + path;

// docs/manual/window.md → window/, docs/development/ADDING_A_TOOL.md → guides/adding-a-tool/. README.md is the first page.
export const pathOf = (source) => (source.startsWith('docs/development/') ? 'guides/' : '')
  + (source.endsWith('/README.md') ? '' : posix.basename(source, '.md').toLowerCase().replaceAll('_', '-') + '/');
const own = new Set(nav.tabs.flatMap((tab) => tab.groups.flatMap((group) => group.pages)));

const onWebsite = {
  'README.md': '',
  'ROADMAP.md': 'roadmap/',
  'RELEASE_NOTES.md': 'download/release-notes/',
  'COMPATIBILITY.md': 'compatibility/',
  'COMMUNITY.md': 'community/',
  'CONTRIBUTING.md': 'community/',
  'CONTRIBUTORS.md': 'contributors/',
  'GOVERNANCE.md': 'governance/',
  'docs/blog/README.md': 'blog/',
};

// The latest version with a date in the release notes
export const version = read('RELEASE_NOTES.md').match(/^## (\S+) · .+ · \d{4}-\d\d-\d\d$/m)[1];

export function link(target, source) {
  if (/^(https?:|mailto:|#)/i.test(target) || target.startsWith(base + '/')) return target;
  const [file, fragment] = target.split('#');
  const path = posix.normalize(posix.join(posix.dirname(source), decodeURI(file))), anchor = fragment ? '#' + fragment : '';
  if (!existsSync(resolve(root, path))) throw new Error(source + ' links to a file that does not exist: ' + target);
  if (own.has(path)) return url(pathOf(path)) + anchor;
  if (path in onWebsite) return website + onWebsite[path] + anchor;
  if (/^docs\/screenshots\/studio-/.test(path)) return url('media/' + posix.basename(path));
  return repo + (file.endsWith('/') ? '/tree/main/' : '/blob/main/') + path + anchor;
}

export const plain = (html) => html.replace(/<[^>]+>/g, '').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&');
// The same anchors GitHub gives the headings, so one link works in both places
export const slug = (text) => text.toLowerCase().replace(/[^\p{L}\p{N}\s-]/gu, '').trim().replace(/\s/g, '-');
