// Every page as Markdown, for "Copy page" and for AI agents
import { markdown, markdownPath, tabs } from '../lib/docs.mjs';
import { url } from '../lib/site.mjs';
export const getStaticPaths = () => tabs.flatMap((tab) => tab.pages).map(({ source }) => ({
  params: { slug: markdownPath(source).slice(url().length).replace(/\.md$/, '') }, props: { source },
}));
export const GET = ({ props, site }) => new Response(markdown(props.source, site), { headers: { 'Content-Type': 'text/markdown; charset=utf-8' } });
