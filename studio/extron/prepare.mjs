// Development entry point. The editor can call toExui directly.
import { readFileSync } from 'node:fs';
import { toExui } from '../web/js/extron/model.mjs';

const input = JSON.parse(readFileSync(process.argv[2], 'utf8'));
process.stdout.write(JSON.stringify(toExui(input)));
