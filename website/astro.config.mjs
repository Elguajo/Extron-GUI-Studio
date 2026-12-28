import { defineConfig } from 'astro/config';

const base = '/Extron-GUI-Studio';
const guides = ['getting-started', 'architecture', 'project-structure', 'adding-a-control', 'adding-a-tool', 'testing', 'debugging', 'coding-standards'];

export default defineConfig({
  site: 'https://elguajo.github.io',
  base,
  trailingSlash: 'always',
  output: 'static',
  // Addresses published before Features, the per-version release notes and the move of Community to the developer blog,
  // and the guides before the documentation became a site of its own.
  // The release notes also by the short address a person would type.
  redirects: {
    '/release-notes': base + '/download/release-notes/',
    '/releases': base + '/download/release-notes/',
    '/releases/notes': base + '/download/release-notes/0.3/',
    '/releases/0.3': base + '/features/',
    '/contribute': base + '/blog/contributing/',
    '/community': base + '/blog/contributing/',
    ...Object.fromEntries(guides.map((guide) => ['/guides/' + guide, base + '/docs/guides/' + guide + '/'])),
  },
});
