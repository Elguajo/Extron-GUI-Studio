import { changelogIndex } from '../lib/changelog.mjs';
import { searchIndex } from '../lib/docs.mjs';
export const GET = () => new Response(JSON.stringify([...searchIndex(), changelogIndex()]), { headers: { 'Content-Type': 'application/json' } });
