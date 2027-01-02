# Project website

The Astro project builds a static site for GitHub Pages at https://elguajo.github.io/Extron-GUI-Studio/.

The [website design system](DESIGN.md) documents the approved visual identity, existing CSS tokens, component patterns, illustrations, motion and verification criteria. Follow it when adding or updating pages.

From the repository root, with a Node.js version supported by the pinned Astro package:

```bash
npm ci --prefix website
npm run dev --prefix website
npm run build --prefix website
npm run preview --prefix website
```

Open the base path `/Extron-GUI-Studio/` on the local server. The Markdown pages use the repository's published roadmap, release notes, blog and contributing documents. Developer blog lists the articles and the developer guides, and `CONTRIBUTING.md` is its page `blog/contributing/`. `COMMUNITY.md` stays on GitHub. Features is `src/pages/features.astro`: six features in the order of work, then a short list. Its pictures are parts of the repository screenshots, cut by `src/components/Crop.astro`, so check the parts after replacing a screenshot. Release notes live under Download with one page per version, built from the `## <version> · <name> · <Unreleased or date>` sections of `RELEASE_NOTES.md`. The first lines of a Markdown document become the opening block of its page: the row of links, the date and topic of an article or the status in bold, and a first paragraph of up to 300 characters. The table in `docs/blog/README.md` becomes the article cards, so keep its `| [Article](file.md) | Question |` rows. The media step copies the files listed in `src/lib/media.mjs`. Add a new image there before linking to it from a page.

Every page has its own description for search results and link previews. Descriptions of the Markdown pages are in `src/lib/content.mjs`, and the build stops if one is missing. The preview picture is `docs/screenshots/studio-social-card.png`, drawn from `scripts/social-card.html`.

The manual and the developer guides are a [site of their own](../docs-site/README.md). The Website workflow builds both, puts the documentation under `docs/`, checks the links and deploys only `website/dist`. Pull requests run the same build without publishing. The local server of this project has no `docs/` pages. Files outside the generated site stay in the repository. GitHub Pages must use GitHub Actions as its publishing source.

## Credits

Most icons are from [Lucide](https://lucide.dev), under the [ISC and MIT licenses](public/licenses/lucide.txt) that the site publishes as `licenses/lucide.txt`. Keep that file when adding or replacing icons. The fonts are [Inter](public/licenses/inter.txt) and [Caveat](public/licenses/caveat.txt), both under the SIL Open Font License 1.1. Their texts are published in `licenses/` too.
