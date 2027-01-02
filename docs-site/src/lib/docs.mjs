// The documentation site (05-065): the user manual from docs/manual and the developer guides from docs/development.
// The pages stay plain Markdown that GitHub shows too. Four things look richer here:
//   <!-- steps --> … <!-- /steps -->   the ### headings between them become numbered steps
//   <!-- cards --> and a list          each "[Page](page.md): text" becomes a card
//   <!-- pins: 12,8 30,10 -->          numbers on the picture above, in percent, explained by the numbered list below
//   > [!NOTE] with a first **Title**   a callout
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { posix, resolve } from 'node:path';
import { marked } from 'marked';
import { createHighlighter } from 'shiki';
import nav from '../../nav.json';
import { link, pathOf, plain, read, repo, root, slug, url } from './site.mjs';

// Most icons are from Lucide (lucide.dev), ISC and MIT: public/licenses/lucide.txt
const icon = (body) => '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + body + '</svg>';
export const icons = {
  arrow: icon('<path d="M5 12h14"/><path d="m12 5 7 7-7 7"/>'),
  out: icon('<path d="M7 7h10v10"/><path d="M7 17 17 7"/>'),
  down: icon('<path d="m6 9 6 6 6-6"/>'),
  left: icon('<path d="m15 18-6-6 6-6"/>'),
  right: icon('<path d="m9 18 6-6-6-6"/>'),
  search: icon('<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>'),
  copy: icon('<rect width="14" height="14" x="8" y="8" rx="2"/><path d="M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2"/>'),
  file: icon('<path d="M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z"/><path d="M14 2v4a2 2 0 0 0 2 2h4"/><path d="M8 13h8"/><path d="M8 17h8"/>'),
  menu: icon('<path d="M4 6h16"/><path d="M4 12h16"/><path d="M4 18h16"/>'),
  close: icon('<path d="M18 6 6 18"/><path d="m6 6 12 12"/>'),
  moon: icon('<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/>'),
  sun: icon('<circle cx="12" cy="12" r="4"/><path d="M12 2v2"/><path d="M12 20v2"/><path d="m4.93 4.93 1.41 1.41"/><path d="m17.66 17.66 1.41 1.41"/><path d="M2 12h2"/><path d="M20 12h2"/><path d="m6.34 17.66-1.41 1.41"/><path d="m19.07 4.93-1.41 1.41"/>'),
  info: icon('<circle cx="12" cy="12" r="10"/><path d="M12 16v-4"/><path d="M12 8h.01"/>'),
  warning: icon('<path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"/><path d="M12 9v4"/><path d="M12 17h.01"/>'),
  download: icon('<path d="M12 15V3"/><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><path d="m7 10 5 5 5-5"/>'),
  play: icon('<path d="m6 3 14 9-14 9Z"/>'),
  window: icon('<rect width="18" height="18" x="3" y="3" rx="2"/><path d="M9 3v18"/>'),
  keyboard: icon('<rect width="20" height="16" x="2" y="4" rx="2"/><path d="M6 8h.01"/><path d="M10 8h.01"/><path d="M14 8h.01"/><path d="M18 8h.01"/><path d="M8 12h.01"/><path d="M12 12h.01"/><path d="M16 12h.01"/><path d="M7 16h10"/>'),
  windows: '<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M3 3h8.5v8.5H3zM12.5 3H21v8.5h-8.5zM3 12.5h8.5V21H3zM12.5 12.5H21V21h-8.5z"/></svg>',
  github: '<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M12 .5A11.5 11.5 0 0 0 .5 12a11.5 11.5 0 0 0 7.86 10.92c.58.1.79-.25.79-.56v-2c-3.2.7-3.88-1.37-3.88-1.37-.52-1.33-1.28-1.69-1.28-1.69-1.05-.71.08-.7.08-.7 1.16.08 1.77 1.19 1.77 1.19 1.03 1.77 2.7 1.26 3.36.96.1-.75.4-1.26.73-1.55-2.55-.29-5.24-1.28-5.24-5.68 0-1.26.45-2.28 1.19-3.09-.12-.29-.52-1.46.11-3.04 0 0 .97-.31 3.17 1.18a11 11 0 0 1 5.77 0c2.2-1.49 3.16-1.18 3.16-1.18.63 1.58.23 2.75.11 3.04.74.81 1.19 1.83 1.19 3.09 0 4.41-2.7 5.38-5.26 5.67.41.36.78 1.06.78 2.14v3.17c0 .31.21.67.8.56A11.5 11.5 0 0 0 23.5 12 11.5 11.5 0 0 0 12 .5Z"/></svg>',
};

const highlighter = await createHighlighter({ themes: ['github-light', 'github-dark'], langs: ['powershell', 'json', 'csharp'] });
const escape = (text) => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

// Width and height of a picture, so that the page does not jump while it loads
function size(path) {
  const head = readFileSync(resolve(root, path)).subarray(0, 24);
  if (path.endsWith('.gif')) return ' width="' + head.readUInt16LE(6) + '" height="' + head.readUInt16LE(8) + '"';
  if (!path.endsWith('.png')) throw new Error(path + ': only PNG and GIF have a known size');
  return ' width="' + head.readUInt32BE(16) + '" height="' + head.readUInt32BE(20) + '"';
}

const flat = (html) => html.trim().replace(/^<p>([\s\S]*)<\/p>$/, '$1');
const items = (list) => [...list.matchAll(/<li>([\s\S]*?)<\/li>/g)].map(([, item]) => flat(item));

export function card(href, title, text, picture = '') {
  return '<a class="docs-card not-prose" href="' + href + '">' + (picture ? '<span class="docs-card-icon">' + picture + '</span>' : '')
    + '<span class="docs-card-head">' + title + icons.arrow + '</span><p class="docs-card-text">' + text + '</p></a>';
}

// The title, the first paragraph as the lead and the rest of a document. A row of links under the title is for GitHub.
function parts(source) {
  const [, title, rest] = read(source).match(/^# (.+)\n+([\s\S]*)$/) ?? [];
  if (!title) throw new Error(source + ': expected "# Title" in the first line');
  const links = /^(?:\[[^\]]+\]\([^)]+\)(?: · )?)+\n+/;
  const body = rest.replace(links, '');
  if (nav.leads[source]) return { title, lead: nav.leads[source], body };
  const lead = body.match(/^(.+)\n+/);
  if (!lead || /^[#<>|!-]/.test(lead[1])) throw new Error(source + ': expected a short paragraph after the title');
  return { title, lead: plain(marked.parseInline(lead[1])), body: body.slice(lead[0].length).replace(links, '') };
}

export function render(body, source) {
  const toc = [], used = new Set(), renderer = new marked.Renderer();
  renderer.heading = function ({ tokens, depth, text }) {
    let id = slug(text);
    for (let n = 1; used.has(id); n++) id = slug(text) + '-' + n;
    used.add(id);
    const html = this.parser.parseInline(tokens);
    if (depth === 2 || depth === 3) toc.push({ id, depth, title: plain(html) });
    return '<h' + depth + ' id="' + id + '">' + html + '</h' + depth + '>\n';
  };
  renderer.code = ({ text, lang }) => {
    const known = highlighter.getLoadedLanguages().includes(lang);
    const html = known
      ? highlighter.codeToHtml(text, { lang, themes: { light: 'github-light', dark: 'github-dark' }, defaultColor: false })
      : '<pre tabindex="0"><code>' + text.split('\n').map((line) => '<span class="line">' + escape(line) + '</span>').join('\n') + '</code></pre>';
    return '<figure class="shiki not-prose"><div><button type="button" aria-label="Copy code" data-copy-code>' + icons.copy + '</button></div>' + html + '</figure>\n';
  };
  renderer.image = ({ href, text }) => '<img src="' + href + '" alt="' + escape(text) + '"' + size(posix.join(posix.dirname(source), href)) + ' loading="lazy" decoding="async">';
  renderer.blockquote = function ({ tokens }) {
    const html = this.parser.parse(tokens);
    const alert = html.match(/^<p>\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*(?:<strong>([\s\S]*?)<\/strong>\s*)?/);
    if (!alert) return '<blockquote>' + html + '</blockquote>\n';
    const type = /WARNING|CAUTION/.test(alert[1]) ? 'warning' : 'info';
    const title = alert[2] ? '<p class="docs-callout-title">' + alert[2] + '</p>' : '';
    return '<div class="docs-callout not-prose" data-type="' + type + '">' + icons[type] + '<div class="docs-callout-body">' + title + '<p>' + html.slice(alert[0].length) + '</div></div>\n';
  };
  const html = marked.parse(body, { renderer })
    .replace(/<table>[\s\S]*?<\/table>/g, '<div class="docs-table">$&</div>')
    .replace(/<p>(<img [^>]*>)<\/p>\s*<!-- pins: ([\d., ]+) -->\s*<ol>([\s\S]*?)<\/ol>/g, (_, image, places, list) => {
      const points = places.trim().split(/\s+/).map((point) => point.split(',')), texts = items(list);
      if (points.length !== texts.length) throw new Error(source + ': ' + points.length + ' pins and ' + texts.length + ' explanations');
      return '<figure class="docs-annotated not-prose"><div class="docs-annotated-frame">' + image
        + points.map(([x, y], i) => '<span class="docs-annotated-pin" data-n="' + (i + 1) + '" style="left:' + x + '%;top:' + y + '%" aria-hidden="true">' + (i + 1) + '</span>').join('')
        + '</div><ol class="docs-annotated-legend">' + texts.map((text, i) => {
          const [, title, rest] = text.match(/^<strong>([\s\S]*?)\.?<\/strong>\s*([\s\S]*)$/) ?? [];
          if (!title) throw new Error(source + ': a pin needs "**Name.** text"');
          return '<li data-n="' + (i + 1) + '"><span class="docs-annotated-number" aria-hidden="true">' + (i + 1) + '</span><span><span class="docs-annotated-title">' + title + '</span><span class="docs-annotated-text">' + rest + '</span></span></li>';
        }).join('') + '</ol></figure>';
    })
    .replace(/<p>(<img [^>]*>)<\/p>(?:\s*<p><em>(.*?)<\/em><\/p>)?/g, (_, image, caption) =>
      '<figure class="docs-picture">' + image + (caption ? '<figcaption>' + caption + '</figcaption>' : '') + '</figure>')
    .replace(/<!-- cards -->\s*<ul>([\s\S]*?)<\/ul>/g, (_, list) => '<div class="docs-card-grid not-prose">' + items(list).map((item) => {
      const [, href, title, text] = item.match(/^<a href="([^"]+)">([\s\S]*?)<\/a>:?\s*([\s\S]*)$/) ?? [];
      if (!href) throw new Error(source + ': a card needs "[Page](page.md): text"');
      return card(href, title, text);
    }).join('') + '</div>')
    .replace(/<!-- steps -->([\s\S]*?)<!-- \/steps -->/g, (_, steps) =>
      '<div class="docs-steps">' + steps.split(/(?=<h3 )/).filter((step) => step.trim()).map((step) => '<div class="docs-flow">' + step + '</div>').join('') + '</div>');
  const unknown = html.match(/<!-- .*? -->/);
  if (unknown) throw new Error(source + ': nothing uses ' + unknown[0]);
  return { html: html.replace(/\b(href|src)="([^"]+)"/g, (_, name, target) => name + '="' + link(target.replaceAll('&amp;', '&'), source) + '"'), toc };
}

export const tabs = nav.tabs.map((tab) => {
  const groups = tab.groups.map((group) => ({ title: group.title, pages: group.pages.map((source) => {
    const { title } = parts(source);
    return { source, name: nav.names[source] ?? title, href: url(pathOf(source)), group: group.title };
  }) }));
  return { id: tab.id, title: tab.title, href: groups[0].pages[0].href, groups, pages: groups.flatMap((group) => group.pages) };
});
const all = tabs.flatMap((tab) => tab.pages);

export const summary = (source) => ({ href: url(pathOf(source)), title: parts(source).title, text: parts(source).lead });

// When the page last changed, from git. Empty for a file that is not committed yet.
export function updated(source) {
  try {
    const date = execFileSync('git', ['log', '-1', '--format=%cI', '--', source], { cwd: root, encoding: 'utf8' }).trim();
    return date && new Date(date).toLocaleDateString('en-US', { dateStyle: 'long', timeZone: 'UTC' });
  } catch { return ''; }
}

export function docsPage(source) {
  const { title, lead, body } = parts(source), at = all.findIndex((page) => page.source === source);
  return {
    source, title, lead, ...render(body, source), eyebrow: all[at].group,
    tab: tabs.find((tab) => tab.pages.includes(all[at])), href: all[at].href, previous: all[at - 1], next: all[at + 1],
    updated: updated(source), markdown: markdownPath(source), github: repo + '/blob/main/' + source, edit: repo + '/edit/main/' + source,
  };
}

export const markdownPath = (source) => url(pathOf(source).replace(/\/$/, '') + (source.endsWith('/README.md') ? (pathOf(source) ? '/' : '') + 'index.md' : '.md'));

// The page as Markdown, with links that work away from the repository
export const markdown = (source, site) => read(source).replace(/\]\(([^)\s]+)\)/g, (_, target) => {
  const to = target.startsWith('#') ? url(pathOf(source)) + target : link(target, source);
  return '](' + new URL(to, site).href + ')';
}).replace(/<!-- .*? -->\n*/g, '');

// The words of a piece of HTML, for the search
export const words = (html) => plain(html.replace(/<svg[\s\S]*?<\/svg>/g, '').replace(/<\/(p|li|td|th|h\d|pre|span)>/g, ' ')).replace(/\s+/g, ' ').trim();

// What the search looks through: each page and each of its sections
export function searchIndex() {
  return tabs.flatMap((tab) => tab.pages.map(({ source, name, href, group }) => {
    const { lead, html } = docsPage(source);
    const [intro, ...rest] = html.split(/(?=<h[23] id=)/);
    return { title: name, href, path: [...new Set([tab.title, group])], sections: [{ text: lead + ' ' + words(intro) }, ...rest.map((part) => {
      const [heading, id, title] = part.match(/^<h[23] id="([^"]+)">([\s\S]*?)<\/h[23]>/);
      return { id, title: plain(title), text: words(part.slice(heading.length)) };
    })] };
  }));
}
