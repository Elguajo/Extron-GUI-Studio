import { readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import { marked } from 'marked';
import { media } from './media.mjs';

const root = resolve(process.cwd(), '..');
const base = import.meta.env.BASE_URL.replace(/\/$/, '');
export const url = (path = '') => base + '/' + path.replace(/^\//, '');
export const repo = 'https://github.com/Elguajo/Extron-GUI-Studio';
// The published Dev build the site offers for download. Change it with each release.
export const devVersion = '0.3.7-preview';
export const studioVersion = devVersion.split('-')[0];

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

// The guides in the order Community lists them. The description also marks the page of the guide.
export const guides = [
  { title: 'Getting started', description: 'First build and report', slug: 'getting-started' },
  { title: 'Project structure', description: 'Find files by task', slug: 'project-structure' },
  { title: 'Architecture', description: 'Follow an edit through the app', slug: 'architecture' },
  { title: 'Testing', description: 'Choose the relevant checks', slug: 'testing' },
  { title: 'Debugging', description: 'Resolve common setup problems', slug: 'debugging' },
  { title: 'Coding standards', description: 'Prepare a reviewable patch', slug: 'coding-standards' },
  { title: 'Adding a canvas tool', description: 'Follow the gesture lifecycle', slug: 'adding-a-tool' },
  { title: 'Adding a control', description: 'Trace native properties and export', slug: 'adding-a-control' },
];

// The tag above the title of the other documents, and a lead where the text has no short opening paragraph.
const heroes = {
  'docs/blog/README.md': { chip: 'Developer blog', text: 'Behind the editor' },
  'ROADMAP.md': { chip: 'Roadmap', lead: 'What works in the editor today, what comes next and where help matters.' },
  'COMPATIBILITY.md': { chip: 'Status', text: 'Panels & software' },
  'GOVERNANCE.md': { chip: 'Community', text: 'Governance', lead: 'Modules, reviews, decisions and releases.' },
  'CODE_OF_CONDUCT.md': { chip: 'Community', text: 'Working together' },
  'CONTRIBUTORS.md': { chip: 'Community', text: 'Built in the open' },
};

// What search results and link previews say about each document. Every page of its own needs one.
const descriptions = {
  'ROADMAP.md': 'What works in Extron GUI Studio today, what comes next and which open issues need help.',
  'COMPATIBILITY.md': 'Which Extron TouchLink Pro panels and GUI Designer versions have been checked with Studio, with evidence for each result.',
  'GOVERNANCE.md': 'How Extron GUI Studio is developed: modules, reviews, decisions and Dev and Stable releases.',
  'CODE_OF_CONDUCT.md': 'How people work together in the issues, reviews and discussions of Extron GUI Studio.',
  'CONTRIBUTORS.md': 'People who help Extron GUI Studio, what their checks changed and how contributions are credited.',
  'docs/development/GETTING_STARTED.md': 'Build Extron GUI Studio on Windows, try one sample and send your first report.',
  'docs/development/ARCHITECTURE.md': 'Follow one edit through Extron GUI Studio, from the mouse gesture to the saved file.',
  'docs/development/PROJECT_STRUCTURE.md': 'Find the right folder of the Extron GUI Studio repository for the task you picked.',
  'docs/development/ADDING_A_CONTROL.md': 'What a new control type needs in Extron GUI Studio: native properties, drawing, the inspector and export.',
  'docs/development/ADDING_A_TOOL.md': 'Add a canvas tool to Extron GUI Studio: the life of a gesture, cancelling it and the tests to write.',
  'docs/development/TESTING.md': 'Which Extron GUI Studio tests to run for your change, and how to read the result.',
  'docs/development/DEBUGGING.md': 'Solve common problems when you build and first run Extron GUI Studio.',
  'docs/development/CODING_STANDARDS.md': 'How to prepare a focused Extron GUI Studio patch that another person can review.',
  'docs/blog/origins.md': 'What Extron GUI Studio kept from PopkaStudio, an editor for ESP32 screens, and what it left behind.',
  'docs/blog/canvas.md': 'Why a faster drawing path still left the Studio canvas at 30 fps, and what brought it to 60.',
  'docs/blog/modes.md': 'What happens to the selection and the project when a preview in Try ends.',
  'docs/blog/gdl.md': 'What two matching exports can and cannot prove about an editable GDL project.',
  'docs/blog/agents.md': 'How an AI agent edits a Studio project and links a page before it knows the new ID.',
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
    .replace(/<\/table>/g, '</table></div>')
    // A picture on its own line gets the frame of the Features page, a line in italics under it becomes the caption.
    .replace(/<p>(<img [^>]*>)<\/p>(?:\s*<p><em>(.*?)<\/em><\/p>)?/g, (_, image, caption) =>
      '<figure>' + image + (caption ? '<figcaption>' + caption + '</figcaption>' : '') + '</figure>');
  return rewrite(html, source);
}

export function article(source) {
  const raw = read(source);
  const title = raw.match(/^# (.+)$/m)?.[1].trim() ?? source;
  return { title, html: render(raw.replace(/^# .+\r?\n/, ''), source) };
}

// A document as a page of its own. Its first lines move to the opening block: the row of links,
// the date and topic of an article or the status in bold, and a short first paragraph as the lead.
export function document(source) {
  const { title, html } = article(source);
  let rest = html.trim();
  const take = (pattern) => {
    const match = rest.match(pattern);
    if (match) rest = rest.slice(match[0].length).trim();
    return match?.[1] ?? '';
  };
  const guide = guides.find(({ slug }) => pages[source] === 'guides/' + slug + '/');
  const hero = guide ? { chip: 'Developer guide', text: guide.description } : heroes[source] ?? { chip: 'Developer blog' };
  let links = take(/^<p>((?:<a [^>]*>[^<]*<\/a>(?: · )?)+)<\/p>/);
  if (guide) links = ['<a href="' + url('community/#developer-guides') + '">← All developer guides</a>', links].filter(Boolean).join(' · ');
  const byline = take(/^<p>(<a [^>]*>[^<]*<\/a> · [^<]+)<\/p>/);
  if (byline) links = byline.slice(0, byline.indexOf(' · ')).replace('>', '>← ');
  const status = take(/^<p><strong>([^<]+)<\/strong><\/p>/);
  const text = hero.text ?? (status || byline.slice(byline.indexOf(' · ') + 3));
  const opening = rest.match(/^<p>([\s\S]*?)<\/p>/)?.[1] ?? '';
  const short = opening && opening.replace(/<[^>]+>/g, '').length <= 300;
  return { title, description: descriptions[source], chip: hero.chip, text: plain(text), links, lead: hero.lead ?? (short ? take(/^<p>([\s\S]*?)<\/p>/) : ''), html: rest };
}

// The blog index: the table of docs/blog/README.md as a list, with the text before and after it.
export function blog() {
  const { title, html, text } = document('docs/blog/README.md');
  const table = html.match(/<div class="table-wrap">[\s\S]*?<\/table><\/div>/);
  const rows = [...(table?.[0] ?? '').matchAll(/<td><a href="([^"]+)">(.*?)<\/a><\/td>\s*<td>(.*?)<\/td>/g)];
  if (!rows.length) throw new Error('docs/blog/README.md: expected a table with the rows "| [Article](file.md) | Question |"');
  const articles = rows.map(([, href, name, question]) => {
    const source = Object.keys(pages).find((path) => url(pages[path]) === href);
    if (!source) throw new Error('docs/blog/README.md links to an article the site does not have: ' + href);
    return { href, title: plain(name), question, topic: document(source).text.split(' · ').pop() };
  });
  // The heading "Topic · December 2026" gives the section its title and its tag.
  let before = html.slice(0, table.index);
  const heading = before.match(/^<h2 id="([^"]+)">(.*?)(?: · (.*?))?<\/h2>/);
  if (!heading) throw new Error('docs/blog/README.md: expected a "## <topic> · <month>" heading before the table');
  before = before.slice(heading[0].length);
  const section = { id: heading[1], title: plain(heading[2]), date: plain(heading[3] ?? '') };
  return { title, text, section, articles, before, after: html.slice(table.index + table[0].length) };
}

// Text of a piece of rendered HTML, for the places that escape it again.
const plain = (html) => html.replace(/<[^>]+>/g, '').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&');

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
