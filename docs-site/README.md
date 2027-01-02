# Documentation site

The user manual and the developer guides as a site of their own, published at https://elguajo.github.io/Extron-GUI-Studio/docs/. The texts are plain Markdown in the repository, so they read well on GitHub too.

| What | Where |
| --- | --- |
| User manual | [`docs/manual`](../docs/manual) |
| Developer guides | [`docs/development`](../docs/development) |
| Order of the pages, their short names and leads | [`nav.json`](nav.json) |
| First page | [`src/pages/index.astro`](src/pages/index.astro), with the text of `docs/manual/README.md` |
| Changelog | [`src/lib/changelog.mjs`](src/lib/changelog.mjs), made from [`RELEASE_NOTES.md`](../RELEASE_NOTES.md) |
| Look | [`src/styles/docs.css`](src/styles/docs.css) |

## Run it

From the repository root, with Node.js 24:

```powershell
npm ci --prefix docs-site
npm run dev --prefix docs-site
```

Open the path `/Extron-GUI-Studio/docs/` on the local server.

## Add a page

1. Write `docs/manual/<name>.md`. The first line is the title, the first paragraph is the lead under it. The address becomes `docs/<name>/`.
2. Add the file to a group in `nav.json`.
3. Put new pictures in `docs/screenshots` with a name that starts with `studio-`.

A page is written against the current code. Take names of buttons from [`Loc.cs`](../desktop/Windows/Loc.cs) and keys from [`EditorWindow.Commands.cs`](../desktop/Windows/EditorWindow.Commands.cs). When a change in the editor makes a page wrong, change the page in the same pull request.

Four things look richer on the site and stay readable on GitHub:

| Write | Get |
| --- | --- |
| `<!-- steps -->` … `<!-- /steps -->` around `###` headings | Numbered steps |
| `<!-- cards -->` before a list of `[Page](page.md): text` | Cards |
| `<!-- pins: 12,8 30,10 -->` after a picture, then `1. **Name.** text` | Numbers on the picture, in percent of its width and height |
| `> [!NOTE]` with `> **Title**` | A callout. `[!WARNING]` is orange |

The build stops when a link leads to a missing file, a page has no lead or the numbers do not match their list.

## The Changelog

It writes itself from `RELEASE_NOTES.md` at every build, so there is no second text to keep up to date. A version appears once its heading has a date instead of `Unreleased`. The page takes the summary paragraph and the topics. It leaves out pictures, rows of links to details, **Checked for this release** and **Every change since**, and links to the full notes. The build stops when a dated version has no link to its GitHub release or no summary.

## Check the links

```powershell
npm run build --prefix docs-site
node docs-site/scripts/check-links.mjs
```

The [Website workflow](../.github/workflows/pages.yml) builds this site and the [main website](../website/README.md), puts this one under `docs/` and checks every link and heading of both. It does so in pull requests as well. Only main is published.

## An address of its own

The site can move to its own domain. Build it with `DOCS_SITE` and `DOCS_BASE`, for example `https://docs.example.com` and `/`. GitHub Pages gives a repository one site, so a separate domain needs a second repository or another host to publish to.

## Credits

The look follows [docs.orchestrator.inc](https://docs.orchestrator.inc/). The styles are adapted from [Agent Orchestrator](https://github.com/OrchestratorInc/agent-orchestrator), Copyright 2026 Untrivial, under the [Apache License 2.0](src/styles/docs.LICENSE.txt). The layout of the Changelog follows [Elaris](https://www.elarisbrowser.com/changelog), with styles of our own. The Geist fonts are under the [SIL Open Font License](src/assets/fonts/OFL.txt). Most icons are from [Lucide](https://lucide.dev), under the [ISC and MIT licenses](public/licenses/lucide.txt) that the site publishes as `licenses/lucide.txt`.
