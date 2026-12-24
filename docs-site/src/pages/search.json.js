import { searchIndex } from '../lib/docs.mjs';
export const GET = () => new Response(JSON.stringify(searchIndex()), { headers: { 'Content-Type': 'application/json' } });
