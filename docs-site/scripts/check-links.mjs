// Checks the links of the built site: every page, picture and #anchor has to exist, and so does every file
// on GitHub it points to. Usage: node docs-site/scripts/check-links.mjs <folder> <base>
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../../', import.meta.url));
const [folder = join(root, 'docs-site/dist'), base = '/Extron-GUI-Studio/docs/'] = process.argv.slice(2);
// Git Bash turns /path/ into C:/Program Files/Git/path/, and then nothing would be checked
if (!/^\/([\w.-]+\/)*$/.test(base)) throw new Error('The base has to look like /Extron-GUI-Studio/, not ' + base + '. In Git Bash set MSYS_NO_PATHCONV=1.');
const site = 'https://elguajo.github.io', github = 'https://github.com/Elguajo/Extron-GUI-Studio/';
const pages = readdirSync(folder, { recursive: true }).map(String).filter((name) => name.endsWith('.html')).map((name) => name.replaceAll('\\', '/'));
const text = (value) => value.replace(/&quot;/g, '"').replace(/&#(?:39|x27);/g, "'").replace(/&amp;/g, '&');
const anchors = new Map(), problems = [], outside = new Set();
let count = 0;

const idsOf = (file) => {
  if (!anchors.has(file)) anchors.set(file, new Set([...readFileSync(file, 'utf8').matchAll(/\sid="([^"]*)"/g)].map(([, id]) => text(id))));
  return anchors.get(file);
};
for (const page of pages) {
  const address = new URL(base + page.replace(/index\.html$/, ''), site);
  const html = readFileSync(join(folder, page), 'utf8').replace(/<script[\s\S]*?<\/script>/g, '');
  for (const [, target] of html.matchAll(/\s(?:href|src|data-copy-page|data-index)="([^"]*)"/g)) {
    count++;
    const to = new URL(text(target), address);
    const report = (why) => problems.push(page + ': ' + target + ' ' + why);
    if (to.href.startsWith(github)) {
      const [, path] = to.href.slice(github.length).match(/^(?:blob|tree|edit)\/main\/([^#?]*)/) ?? [];
      if (path && !existsSync(resolve(root, decodeURIComponent(path)))) report('is not in the repository');
      continue;
    }
    if (to.origin !== site) continue;
    if (!to.pathname.startsWith(base)) { outside.add(to.pathname); continue; }
    let file = join(folder, decodeURIComponent(to.pathname.slice(base.length)));
    if (existsSync(file) && statSync(file).isDirectory()) file = join(file, 'index.html');
    if (!existsSync(file)) report('leads nowhere');
    else if (to.hash.length > 1 && file.endsWith('.html') && !idsOf(file).has(decodeURIComponent(to.hash.slice(1)))) report('has no such heading');
  }
}
if (!pages.length) problems.push(folder + ' has no pages');
console.log(pages.length + ' pages, ' + count + ' links, ' + problems.length + ' problems');
if (outside.size) console.log('Not checked, outside this folder: ' + [...outside].join(' '));
for (const problem of problems) console.error(problem);
process.exitCode = problems.length ? 1 : 0;
