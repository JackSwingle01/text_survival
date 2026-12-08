// Do two versions of a web file say the same thing, comments and layout aside?
//
//   node same_syntax.mjs <acorn dir> <before> <after>     exits 0 when they do, 1 when they don't
//
// JS and .mjs: both parse (acorn, as a module) to the same syntax tree once positions and comments are
// dropped. CSS: the same text once comments are removed and whitespace collapsed. HTML: the same text
// once <!-- --> comments are removed; whitespace in HTML can show on the page, so it must not change.
// cleanup_proof.py calls this for each web file a comments-only cleanup changed.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const [acornDir, before, after] = process.argv.slice(2);
if (!after) {
  console.error('usage: node same_syntax.mjs <acorn dir> <before> <after>');
  process.exit(2);
}
const acorn = createRequire(path.join(path.resolve(acornDir), 'x.js'))('acorn');

const POSITION = new Set(['start', 'end', 'loc', 'range', 'raw']);

/** The tree without positions or raw spellings, so `0x10` and `16` stay different only by value. */
function shape(node) {
  if (Array.isArray(node)) return node.map(shape);
  if (node && typeof node === 'object') {
    const out = {};
    for (const [k, v] of Object.entries(node)) if (!POSITION.has(k)) out[k] = shape(v);
    return out;
  }
  return typeof node === 'bigint' ? `${node}n` : node;
}

function js(text) {
  const parsed = acorn.parse(text, { ecmaVersion: 'latest', sourceType: 'module', allowHashBang: true });
  return JSON.stringify(shape(parsed));
}

const css = (text) =>
  text
    .replace(/\/\*[\s\S]*?\*\//g, ' ')
    .replace(/\s+/g, ' ')
    .replace(/\s*([{}:;,>])\s*/g, '$1')
    .trim();
const html = (text) => text.replace(/<!--[\s\S]*?-->/g, '');

const ext = path.extname(after).toLowerCase();
const read = (f) => fs.readFileSync(f, 'utf8');
const normal = { '.js': js, '.mjs': js, '.css': css, '.html': html }[ext];
if (!normal) {
  console.error(`not a web file this checks: ${after}`);
  process.exit(2);
}

let same;
try {
  same = normal(read(before)) === normal(read(after));
} catch (e) {
  console.error(`${after}: ${e.message}`);
  process.exit(1);
}
if (!same) console.error(`${after}: more than comments or layout changed`);
process.exit(same ? 0 : 1);
