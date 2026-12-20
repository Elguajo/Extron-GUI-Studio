import { readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import { marked } from 'marked';

const root = resolve(process.cwd(), '..');
const base = import.meta.env.BASE_URL.replace(/\/$/, '');
export const url = (path = '') => base + '/' + path.replace(/^\//, '');
export const repo = 'https://github.com/Elguajo/Extron-GUI-Studio';

export const pages = {
  'ROADMAP.md': 'roadmap/',
  'RELEASE_NOTES.md': 'releases/notes/',
  'COMMUNITY.md': 'community/',
  'CONTRIBUTING.md': 'contribute/',
  'CONTRIBUTORS.md': 'contributors/',
  'docs/development/GETTING_STARTED.md': 'guides/getting-started/',
  'docs/development/ARCHITECTURE.md': 'guides/architecture/',
  'docs/development/PROJECT_STRUCTURE.md': 'guides/project-structure/',
  'docs/development/ADDING_A_CONTROL.md': 'guides/adding-a-control/',
  'docs/development/ADDING_A_TOOL.md': 'guides/adding-a-tool/',
  'docs/development/TESTING.md': 'guides/testing/',
  'docs/development/DEBUGGING.md': 'guides/debugging/',
  'docs/development/CODING_STANDARDS.md': 'guides/coding-standards/',
  'GOVERNANCE.md': 'governance/',
  'CODE_OF_CONDUCT.md': 'conduct/',
  'COMPATIBILITY.md': 'compatibility/',
  'docs/blog/README.md': 'blog/',
  'docs/blog/origins.md': 'blog/origins/',
  'docs/blog/canvas.md': 'blog/canvas/',
  'docs/blog/modes.md': 'blog/modes/',
  'docs/blog/gdl.md': 'blog/gdl/',
  'docs/blog/agents.md': 'blog/agents/',
};

export const read = (path) => readFileSync(resolve(root, path), 'utf8');

const localMedia = new Set(['studio-design.png', 'studio-logic.png', 'design.png', 'logic.png', 'pan.mp4', 'release.css']);

// The site uses the canonical repository documents. Links to source and evidence
// stay on GitHub. Site pages, images and video work under the project base URL.
export function link(target, source) {
  if (/^(https?:|mailto:|#)/i.test(target)) return target;
  const [file, fragment] = target.split('#');
  const anchor = fragment ? '#' + fragment : '';
  const path = posix.normalize(posix.join(posix.dirname(source), decodeURI(file)));
  if (path === 'README.md') return url(fragment === 'run-from-source' || fragment === 'run-the-editor' ? 'download/' : '');
  if (path === 'docs/releases/0.3/index.html') return url('releases/0.3/') + anchor;
  if (pages[path]) return url(pages[path]) + anchor;
  if (localMedia.has(posix.basename(path))) return url('media/' + posix.basename(path));
  if (path === '.github/workflows/community.yml') return repo + '/actions/workflows/community.yml';
  return repo + (file.endsWith('/') ? '/tree/main/' : '/blob/main/') + path + anchor;
}

export function rewrite(html, source) {
  return html.replace(/\b(href|src)="([^"]+)"/g, (_, name, target) => name + '="' + link(target.replaceAll('&amp;', '&'), source) + '"');
}

export function article(source) {
  const raw = read(source);
  const title = raw.match(/^# (.+)$/m)?.[1].trim() ?? source;
  const markdown = raw.replace(/^# .+\r?\n/, '');
  const renderer = new marked.Renderer();
  renderer.heading = function ({ tokens, depth, text }) {
    const id = text.toLowerCase().replace(/[^\p{L}\p{N}\s-]/gu, '').trim().replace(/\s/g, '-');
    return '<h' + depth + ' id="' + id + '">' + this.parser.parseInline(tokens) + '</h' + depth + '>';
  };
  return { title, html: rewrite(marked.parse(markdown, { renderer }), source) };
}
