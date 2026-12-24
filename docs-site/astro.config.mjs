import { defineConfig } from 'astro/config';

// Where the site stands. It is published as a folder of the project's GitHub Pages. For an address of its own
// set DOCS_SITE and DOCS_BASE, for example https://docs.example.com and /.
export default defineConfig({
  site: process.env.DOCS_SITE ?? 'https://elguajo.github.io',
  base: process.env.DOCS_BASE ?? '/Extron-GUI-Studio/docs',
  trailingSlash: 'always',
  output: 'static',
});
