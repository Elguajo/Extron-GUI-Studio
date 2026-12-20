import { defineConfig } from 'astro/config';

const base = '/Extron-GUI-Studio';

export default defineConfig({
  site: 'https://elguajo.github.io',
  base,
  trailingSlash: 'always',
  output: 'static',
  // Addresses published before Features, the per-version release notes and the shared Community page.
  redirects: {
    '/releases': base + '/download/release-notes/',
    '/releases/notes': base + '/download/release-notes/0.3/',
    '/releases/0.3': base + '/features/',
    '/contribute': base + '/community/',
  },
});
