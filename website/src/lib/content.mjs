import { readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import { marked } from 'marked';
import { media } from './media.mjs';

const root = resolve(process.cwd(), '..');
const base = import.meta.env.BASE_URL.replace(/\/$/, '');
export const url = (path = '') => base + '/' + path.replace(/^\//, '');
export const repo = 'https://github.com/Elguajo/Extron-GUI-Studio';
// The published Dev build the site offers for download. Change it with each release.
export const devVersion = '0.3.3-preview';

export const pages = {
  'ROADMAP.md': 'roadmap/',
  'RELEASE_NOTES.md': 'download/release-notes/',
  'COMMUNITY.md': 'community/',
  'CONTRIBUTING.md': 'community/',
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

const localMedia = new Set(media);

// The site uses the canonical repository documents. Links to source and evidence
// stay on GitHub. Site pages, images and video work under the project base URL.
export function link(target, source) {
  // Each version has its own page, so an anchor within the release notes may lead to another page.
  if (source === 'RELEASE_NOTES.md' && target.startsWith('#')) return releaseLink(target.slice(1));
  if (/^(https?:|mailto:|#)/i.test(target)) return target;
  const [file, fragment] = target.split('#');
  const anchor = fragment ? '#' + fragment : '';
  const path = posix.normalize(posix.join(posix.dirname(source), decodeURI(file)));
  if (path === 'README.md') return url(fragment === 'run-from-source' || fragment === 'run-the-editor' ? 'download/' : '');
  if (path === 'docs/releases/0.3/index.html') return url('features/') + anchor;
  if (path === 'RELEASE_NOTES.md' && fragment) return releaseLink(fragment);
  if (pages[path]) return url(pages[path]) + anchor;
  if (localMedia.has(path)) return url('media/' + posix.basename(path));
  if (path === '.github/workflows/community.yml') return repo + '/actions/workflows/community.yml';
  return repo + (file.endsWith('/') ? '/tree/main/' : '/blob/main/') + path + anchor;
}

export function rewrite(html, source) {
  return html.replace(/\b(href|src)="([^"]+)"/g, (_, name, target) => name + '="' + link(target.replaceAll('&amp;', '&'), source) + '"');
}

// The same anchors GitHub gives the headings, so one link works in both places.
const slug = (text) => text.toLowerCase().replace(/[^\p{L}\p{N}\s-]/gu, '').trim().replace(/\s/g, '-');

function render(markdown, source) {
  const renderer = new marked.Renderer();
  renderer.heading = function ({ tokens, depth, text }) {
    return '<h' + depth + ' id="' + slug(text) + '">' + this.parser.parseInline(tokens) + '</h' + depth + '>';
  };
  const html = marked
    .parse(markdown, { renderer })
    .replace(/<table>/g, '<div class="table-wrap"><table>')
    .replace(/<\/table>/g, '</table></div>');
  return rewrite(html, source);
}

export function article(source) {
  const raw = read(source);
  const title = raw.match(/^# (.+)$/m)?.[1].trim() ?? source;
  return { title, html: render(raw.replace(/^# .+\r?\n/, ''), source) };
}

// A document as one part of a longer page: without its title and the row of links under it,
// with every heading one level lower.
export function part(source) {
  const html = article(source).html
    .replace(/^\s*<p>(?:<a [^>]*>[^<]*<\/a>(?: · )?)+<\/p>\s*/, '')
    .replace(/<(\/?)h([2-5])\b/g, (_, close, level) => '<' + close + 'h' + (Number(level) + 1));
  const topics = [...html.matchAll(/<h3 id="([^"]+)">(.*?)<\/h3>/g)].map(([, id, title]) => ({ id, title: title.replace(/<[^>]+>/g, '') }));
  return { html, topics };
}

// Each "## 0.3 · Visual editor · Unreleased" section of RELEASE_NOTES.md is one version,
// newest first. The last part becomes the release date once the version ships.
export function releases() {
  return read('RELEASE_NOTES.md').replace(/\r\n/g, '\n').split(/^## /m).slice(1).map((section) => {
    const [heading, ...rest] = section.split('\n');
    const [version, name, status] = heading.split(' · ').map((part) => part.trim());
    if (!/^\d+(\.\d+)+$/.test(version) || !name || !status) {
      throw new Error('RELEASE_NOTES.md: expected "## <version> · <name> · <Unreleased or date>", found "## ' + heading + '"');
    }
    // On its own page the version is the h1, so its topics move up one level.
    const markdown = rest.join('\n').replace(/^#(?=##)/gm, '');
    const topics = [...markdown.matchAll(/^## (.+)$/gm)].map(([, title]) => ({ title, id: slug(title) }));
    return { version, name, status, released: status !== 'Unreleased', anchor: slug(heading), markdown, topics, path: 'download/release-notes/' + version + '/' };
  });
}

export const releaseHtml = (release) => render(release.markdown, 'RELEASE_NOTES.md');

// Sends a RELEASE_NOTES.md anchor to the page of the version that holds it.
function releaseLink(fragment) {
  for (const { anchor, topics, path } of releases()) {
    if (anchor === fragment) return url(path);
    if (topics.some(({ id }) => id === fragment)) return url(path) + '#' + fragment;
  }
  throw new Error('RELEASE_NOTES.md has no heading for #' + fragment);
}
