// The page's icon font: Google's Material Symbols Outlined cut down to the glyphs the page names, in the one style
// the page draws, the default axes at optical size 24, served from wwwroot so the icons never wait on Google.
//
//   node rebuild/Web/tools/icon-font.mjs     refetch the full name list, then the subset, after the page names a new glyph
//
// A glyph is named as a string literal in any quotes or an icon span's text in the page's JS and HTML, whether it
// reaches sym() directly or through a helper's argument or a table. Every such literal that Google's full list knows
// goes in the subset, so a word that is also a glyph's name rides along at a few hundred bytes.
// page.test.mjs fails when the code names a glyph the subset lacks; shots.mjs fails when an icon shows its name.
import { createHash } from 'node:crypto';
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { FRONT_SYMBOL, SKY_SYMBOL, SYMBOL } from '../App/wwwroot/util.js';

const PAGE = new URL('../App/wwwroot/', import.meta.url);
const FONT_PATH = 'fonts/material-symbols.woff2';
export const FONT = new URL(FONT_PATH, PAGE);
/** The names the subset was asked for, sorted: what the font holds. */
export const SUBSET = new URL('fixtures/material-symbols-subset.txt', import.meta.url);
/** Every Material Symbols name, from google/material-design-icons' codepoints file. */
export const ALL_NAMES = new URL('fixtures/material-symbols-names.txt', import.meta.url);
const ALL_SOURCE =
  'https://raw.githubusercontent.com/google/material-design-icons/master/variablefont/MaterialSymbolsOutlined%5BFILL%2CGRAD%2Copsz%2Cwght%5D.codepoints';
/** The pages and the stylesheet that name the font's URL, whose ?v= is the font's hash so no browser keeps a stale cut. */
export const FONT_URL_FILES = ['index.html', 'band.html', 'style.css'].map((f) => new URL(f, PAGE));
export const FONT_URL = new RegExp(`${FONT_PATH.replaceAll('.', '\\.')}\\?v=([0-9a-f]*)`, 'g');

export const readNames = (url) => readFileSync(url, 'utf8').split('\n').filter(Boolean);
const pageFiles = () =>
  readdirSync(PAGE)
    .filter((f) => /\.(js|html)$/.test(f))
    .map((f) => ({ file: f, text: readFileSync(new URL(f, PAGE), 'utf8') }));

/** Every glyph-shaped string literal and icon span text in one file. */
export function literals(text) {
  const out = new Set();
  for (const [, , name] of text.matchAll(/(['"`])([a-z][a-z0-9_]*)\1/g)) out.add(name);
  for (const [, name] of text.matchAll(/>([a-z][a-z0-9_]*)<\/span>/g)) out.add(name);
  return out;
}

/** The arguments of each sym(...) call, the parentheses balanced, so a ternary with a call inside stays whole. */
function symArgs(text) {
  const out = [];
  for (const m of text.matchAll(/\bsym\(/g)) {
    let depth = 1,
      i = m.index + m[0].length;
    const start = i;
    for (; i < text.length && depth; i++) depth += text[i] === '(' ? 1 : text[i] === ')' ? -1 : 0;
    out.push(text.slice(start, i - 1));
  }
  return out;
}

/** The names the code certainly means as glyphs, whether or not the full list knows them: a literal inside a sym(...)
 *  call, an icon span's text, and the values of util.js's glyph tables. */
export function certainGlyphs() {
  const out = new Set();
  for (const { text } of pageFiles()) {
    for (const a of symArgs(text)) for (const n of literals(a)) out.add(n);
    for (const [, name] of text.matchAll(/material-symbols-outlined[^"]*"[^>]*>([a-z][a-z0-9_]*)</g)) out.add(name);
  }
  for (const n of [SYMBOL, SKY_SYMBOL, FRONT_SYMBOL].flatMap(Object.values)) out.add(n);
  return out;
}

/** Every literal in the page's JS and HTML that names a Material Symbol. */
export function pageGlyphs(all = new Set(readNames(ALL_NAMES))) {
  const out = new Set();
  for (const { text } of pageFiles()) for (const n of literals(text)) if (all.has(n)) out.add(n);
  return out;
}

/** Every glyph the page names: what the subset must hold. */
export const namedGlyphs = (all) => new Set([...pageGlyphs(all), ...certainGlyphs()]);

export const fontHash = () => createHash('sha256').update(readFileSync(FONT)).digest('hex').slice(0, 10);

async function fetchOk(url, init) {
  const r = await fetch(url, init);
  if (!r.ok) throw new Error(`${r.status} from ${url}`);
  return r;
}

async function main() {
  const codepoints = await (await fetchOk(ALL_SOURCE)).text();
  const all = [...new Set(codepoints.split('\n').map((l) => l.split(' ')[0]))].filter(Boolean).sort();
  writeFileSync(ALL_NAMES, `${all.join('\n')}\n`);
  const names = [...namedGlyphs(new Set(all))].sort();
  // Google serves a woff2 only to a browser it knows; the font comes back as one static instance of the axes asked for.
  const css = await (
    await fetchOk(
      `https://fonts.googleapis.com/css2?family=Material+Symbols+Outlined:opsz,wght,FILL,GRAD@24,400,0,0&icon_names=${names.join(',')}&display=block`,
      { headers: { 'User-Agent': 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 Chrome/120 Safari/537.36' } },
    )
  ).text();
  const src = css.match(/url\((https:[^)]+)\) format\('woff2'\)/)?.[1];
  if (!src) throw new Error(`no woff2 in Google's answer:\n${css}`);
  writeFileSync(FONT, Buffer.from(await (await fetchOk(src)).arrayBuffer()));
  writeFileSync(SUBSET, `${names.join('\n')}\n`);
  const v = fontHash();
  for (const f of FONT_URL_FILES) writeFileSync(f, readFileSync(f, 'utf8').replace(FONT_URL, `${FONT_PATH}?v=${v}`));
  console.log(`${names.length} glyphs, ${readFileSync(FONT).length} bytes, v=${v}`);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) await main();
