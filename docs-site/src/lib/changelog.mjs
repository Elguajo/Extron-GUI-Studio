// The Changelog (05-090): every released version from RELEASE_NOTES.md, shortened. What a reader of the history does not
// need stays in the full notes: pictures, links to details, the checks and the table of commits.
import { marked } from 'marked';
import { render, words } from './docs.mjs';
import { plain, read, repo, slug, url, website } from './site.mjs';

const source = 'RELEASE_NOTES.md';
const links = String.raw`\[[^\]]+\]\([^)]+\)(?: · \[[^\]]+\]\([^)]+\))*`;
const onlyLinks = new RegExp('^' + links + '$'), linksAtTheEnd = new RegExp(String.raw`(?<=[.!?]\**) ` + links + '$', 'gm');
const left = /^(Checked for this release|(?:Every change|Changes) since .+)$/;
// The paragraphs before the first topic: the installer, its warnings and what was checked. The one that remains is the lead
const beforeLead = /^(\*\*|\[|!\[|The installer |The Windows editor was checked )/;

const blocks = (text) => text.split(/\n{2,}/).map((block) => block.trim()).filter(Boolean);
const shorten = (text) => blocks(text).filter((block) => !block.startsWith('![') && !onlyLinks.test(block))
  .map((block) => block.replace(linksAtTheEnd, '').replace(/ [^.]* pictures here [^.]*\./g, '')).join('\n\n');
const html = (text) => render(text, source).html;

export const versions = read(source).split(/^## /m).slice(1).flatMap((part) => {
  const [heading, ...rest] = part.split('\n');
  const [version, name, date] = heading.split(' · ').map((word) => word.trim());
  if (date === 'Unreleased') return [];
  const [intro, ...topics] = rest.join('\n').split(/^### /m);
  const tag = intro.match(/\/releases\/tag\/([^)\s]+)/)?.[1], lead = blocks(intro).find((block) => !beforeLead.test(block));
  if (!/^\d{4}-\d\d-\d\d$/.test(date) || !tag || !lead) throw new Error(source + ', ' + version + ': expected a date, a link to the release and a paragraph that sums it up');
  const id = 'v' + version;
  return [{
    id, version, name, date, lead: html(lead),
    day: new Date(date).toLocaleDateString('en-US', { dateStyle: 'long', timeZone: 'UTC' }),
    channel: intro.includes('**Dev ') ? 'Dev release' : 'Stable release',
    href: url('changelog/') + '#' + id, github: repo + '/releases/tag/' + tag, notes: website + 'download/release-notes/' + version + '/',
    topics: topics.flatMap((topic) => {
      const [, title, body] = topic.match(/^(.+)\n+([\s\S]*)$/), text = left.test(title) ? '' : shorten(body);
      return text ? [{ id: id + '-' + slug(title), title: plain(marked.parseInline(title)), html: html(text) }] : [];
    }),
  }];
});

export const changelog = { id: 'changelog', title: 'Changelog', href: url('changelog/') };

export const changelogIndex = () => ({
  title: changelog.title, href: changelog.href, path: [changelog.title],
  sections: versions.flatMap(({ version, name, id, lead, topics }) => [
    { id, title: version + ' · ' + name, text: words(lead) },
    ...topics.map((topic) => ({ id: topic.id, title: version + ' · ' + topic.title, text: words(topic.html) })),
  ]),
});
