// Headless checks of the web UI: drives the published page in Chrome over the DevTools protocol,
// screenshots each step into rebuild/Web/shots/, and fails on any console error, uncaught exception, or icon showing its name.
//
//   node shots.mjs <wwwroot> --run                 the scripted run: walk, fire, forage, make a staff, save, load, die
//   node shots.mjs <wwwroot> --shot fire [--shot make ...] [--phone]   one state each, named in STATES
//   node shots.mjs <wwwroot> --all [--phone]        every state
//   node shots.mjs <wwwroot> --all --shard 2/4      every fourth state from the second: the nightly run splits --all --phone
//                                                   four ways, as one run of it takes over an hour
//   node shots.mjs <wwwroot> --run --replay         the scripted run with the playtest log on, then
//                                                   its log replayed on a fresh page: the same world, or fail
//   node shots.mjs <wwwroot> --steady [--twice] [--report <dir>]   the everyday moves by real input, on the desktop and
//                                                   every other screen, each step measured for layout shift, the main boxes, the
//                                                   camera and, with --twice, what a double press does
//   node shots.mjs <wwwroot> --idle                 the idle clock: a minute a second, still under the Save drawer
//                                                   only, a press starts at once and once, no layout shift, a predator stops it
//   node shots.mjs <wwwroot> --walk-keys            W, A, S and D: one pressed during a step walks when it lands, a quick
//                                                   second tap walks again, steps in a row autosave once, after the last, and
//                                                   walking on, or a tab hidden during a step, still saves; a held arrow pans
//                                                   the map and nothing else, a field and a panel keep their keys, Ctrl+S saves
//   node shots.mjs <wwwroot> --band-follow [--phone]   the band page: someone followed across tiles, the column's boxes still
//   node shots.mjs <wwwroot> --band-menu [--phone]     the band page's tile menu: three people's panels; at dusk a pile shut,
//                                                   pressed open, and still open once the night has run on
//   node shots.mjs <wwwroot> --drawer-held [--phone]   a tile's drawer open while the clock runs: fails if it moves or
//                                                   resizes, loses its scroll on a redraw, or opens another tile scrolled
// Every mode but --idle and --drawer-held loads the page with ?idle=off: they compare minutes across runs, and the idle clock
// is wall time.
// --phone also shoots each state on every other screen in SCREENS and fails when the layout does not fit the screen there.
// Options: --out <dir>, --seed <n>, --chrome <path>, --still.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { DOUBLE_MS } from '../App/wwwroot/util.js';
import { serve } from './serve.mjs';
import { RECORDER, SNAPSHOT, keyName, measure, unpressed, reportHtml, twiceDiff, layoutShiftScore } from './steady.mjs';

const args = process.argv.slice(2);
const opt = (name, dflt) => {
  const i = args.indexOf(name);
  return i >= 0 ? args[i + 1] : dflt;
};
const root = args[0];
if (!root || root.startsWith('--')) {
  console.error('usage: node shots.mjs <wwwroot> --run | --shot <state>... | --all [--phone]');
  process.exit(2);
}
const here = path.dirname(fileURLToPath(import.meta.url));
const out = path.resolve(opt('--out', path.join(here, '..', 'shots')));
const seed = +opt('--seed', 1);
const chrome = opt('--chrome', '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
const phone = args.includes('--phone');
// --still: reduced motion, so the page's animations settle sooner. Shots still differ run to run, as the snow
// falls from random places, so .github/scripts/cleanup_proof.py compares complaints, not pixels.
const still = args.includes('--still');
const replaying = args.includes('--replay');
fs.mkdirSync(out, { recursive: true });

// ---- the page, from outside ----

/** The general forage, as a predicate over VerbDto: its label gains the ground's word once searched. */
const FORAGE = `/^Forage( \\(|$)/.test(v.label) && !v.refused`;

const page = {
  ready: `window.ui.ready.then(() => true)`,
  idle: `(async () => { const S = window.ui.S; for (let i = 0; i < 600 && (S.busy || S.pressing); i++) await new Promise(r => setTimeout(r, 50)); await new Promise(r => setTimeout(r, 250)); return !S.busy; })()`,
  /** Runs the first verb matching a predicate over VerbDto, a JS expression of v. */
  run: (pred) =>
    `(() => { const v = window.ui.allVerbs().find(v => ${pred}) ?? window.ui.S.view.combat?.actions.find(v => ${pred}); if (!v) throw new Error('no verb: ${pred.replace(/'/g, '"')}'); window.ui.run(v.id); return v.label; })()`,
  open: (kind, extra = '') => `(window.ui.openDrawer({ kind: '${kind}'${extra} }), true)`,
  /** The dock button's menu of the first location feature of this kind; a person's kind is 'agent'. */
  feature: (kind) =>
    `(() => { const i = window.ui.S.view.locationFeatures.findIndex(t => t.kind === '${kind}'); document.querySelector('[data-open="feature:' + i + '"]').click(); return true; })()`,
  key: (k) => `(document.dispatchEvent(new KeyboardEvent('keydown', { key: '${k}', bubbles: true })), true)`,
  view: `window.ui.S.view`,
  drawer: `window.ui.S.drawer?.kind ?? null`,
  centreOf: (sel) =>
    `(() => { const r = document.querySelector('${sel}').getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 2]; })()`,
  tip: `(() => { const t = document.getElementById('ftip'); return t.hidden ? null : t.textContent; })()`,
};

/** Two seconds into a sleep: fails unless the player is still asleep and the map's middle is nearly black. */
const ASLEEP_DARK = `(async () => {
  await new Promise(r => setTimeout(r, 2000));
  const v = window.ui.S.view;
  if (v.underway?.kind !== 'sleep' || v.underway.finished) throw new Error('the sleep was over before the map could be read asleep');
  const c = document.getElementById('world'), d = c.getContext('2d').getImageData(c.width / 2 - 50, c.height / 2 - 50, 100, 100).data;
  let sum = 0; for (let i = 0; i < d.length; i += 4) sum += (d[i] + d[i + 1] + d[i + 2]) / 3;
  const mean = sum / (d.length / 4);
  if (mean > 20) throw new Error('asleep, the map is not dark: mean ' + mean.toFixed(1) + ' of 255');
  return true;
})()`;

/** At night, bare ground in sight is over twice as bright as the same terrain only remembered, each averaged over its
 *  tiles with nothing drawn on them. The page logs both. */
const NIGHT_SPARES_SIGHT = `(() => {
  const { S, map } = window.ui, m = S.view.map, c = document.getElementById('world'), k = c.width / c.getBoundingClientRect().width;
  const taken = new Set([S.view.place, ...m.places, ...m.sightings, ...m.named].flatMap(p => [p.x + ',' + p.y, p.x + ',' + (p.y + 1), p.x + ',' + (p.y - 1)]));
  const sums = { seen: [0, 0, 0, 0], remembered: [0, 0, 0, 0] };
  for (let y = 0; y < m.height; y++) for (let x = 0; x < m.width; x++) {
    if (m.known[y * m.width + x] !== 'F' || taken.has(x + ',' + y)) continue;
    const at = map.screenOf(x, y), sum = sums[map.inSight(x, y) ? 'seen' : 'remembered'];
    if (at.x < 0 || at.y < 0 || (at.x + at.size) * k > c.width || (at.y + at.size) * k > c.height) continue;
    const d = c.getContext('2d').getImageData(at.x * k, at.y * k, at.size * k, at.size * k).data;
    for (let i = 0; i < d.length; i += 4) { for (let j = 0; j < 3; j++) sum[j] += d[i + j]; sum[3]++; }
  }
  const [seen, remembered] = Object.values(sums).map(([r, g, b, n]) => { if (!n) throw new Error('no bare forest tile to read'); return [r / n, g / n, b / n]; });
  const luma = ([r, g, b]) => 0.2126 * r + 0.7152 * g + 0.0722 * b, words = rgb => 'rgb(' + rgb.map(Math.round) + '), luma ' + luma(rgb).toFixed(1);
  console.log('forest in sight ' + words(seen) + '; remembered ' + words(remembered));
  if (luma(seen) < 2 * luma(remembered)) throw new Error('at night a tile in sight is hardly brighter than a remembered one: ' + words(seen) + ' to ' + words(remembered));
  return true;
})()`;

/** On a phone, the page fits the screen: it never scrolls; every verb is in the window or in a
 *  scroller of its own that brings it there; the sheet buttons are in the window with no scrolling; and an
 *  open drawer leaves a third of the map uncovered by it and the status strip. Returns the problems. */
const PHONE_LAYOUT = `(() => {
  const W = innerWidth, H = innerHeight, out = [];
  const shown = e => e.getClientRects().length > 0;
  const inside = r => r.left >= -1 && r.top >= -1 && r.right <= W + 1 && r.bottom <= H + 1;
  const name = b => b.querySelector('.vn')?.textContent.trim() || b.dataset.open || b.textContent.trim().slice(0, 20);
  const scroller = e => { for (let p = e.parentElement; p && p !== document.body; p = p.parentElement) { const s = getComputedStyle(p); if (/auto|scroll/.test(s.overflowX + s.overflowY)) return p; } return null; };
  // An open panel holds the page: the drawer, its backdrop, a dialog or the fire popup covers the dock until
  // it is put away, so a button under one is not covered by mistake.
  const reached = b => { const r = b.getBoundingClientRect(); if (!inside(r)) return 'out of reach'; const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); return hit && (b.contains(hit) || hit.id === 'app' || hit.closest('#drawer, #veil, #firepop')) ? null : 'covered'; };
  const doc = document.scrollingElement;
  if (doc.scrollHeight > H || doc.scrollWidth > W) out.push('the page is ' + doc.scrollWidth + '×' + doc.scrollHeight + ' in a ' + W + '×' + H + ' window');
  for (const sel of ['.app', '.top', '.map', '.dock']) { const e = document.querySelector(sel); if (e && shown(e) && !inside(e.getBoundingClientRect())) out.push(sel + ' runs past the window'); }
  const top = document.querySelector('.top'); if (top && top.scrollWidth > top.clientWidth) out.push('the top strip is ' + top.scrollWidth + ' px wide in ' + top.clientWidth + ': it scrolls sideways');
  for (const b of document.querySelectorAll('.sheets button')) { if (!shown(b)) continue; const p = reached(b); if (p) out.push('sheet ' + name(b) + ': ' + p); }
  for (const b of document.querySelectorAll('.dock button')) {
    if (!shown(b) || b.closest('.sheets')) continue;
    const sc = scroller(b); if (sc) { const r = b.getBoundingClientRect(), c = sc.getBoundingClientRect(); sc.scrollLeft += r.left - c.left; sc.scrollTop += r.top - c.top; }
    const p = reached(b); if (p) out.push('verb ' + name(b) + ': ' + p);
  }
  if (doc.scrollTop || doc.scrollLeft) out.push('reaching the verbs scrolled the page');
  const card = document.getElementById('tcard');
  if (card && shown(card)) {
    const r = card.getBoundingClientRect(), m = document.querySelector('.map').getBoundingClientRect();
    if (r.left < m.left - 1 || r.right > m.right + 1 || r.top < m.top - 1 || r.bottom > m.bottom + 1) out.push('the trip card runs off the map');
    const v = document.querySelector('.vitals')?.getBoundingClientRect();
    if (v && r.left < v.right && r.right > v.left && r.top < v.bottom && r.bottom > v.top) out.push('the trip card covers the vitals');
    const me = window.ui.map.screenOf(window.ui.S.view.place.x, window.ui.S.view.place.y);
    if (me) { const px = m.left + me.x, py = m.top + me.y;
      if (px < r.right && px + me.size > r.left && py < r.bottom && py + me.size > r.top) out.push('the trip card covers the player'); }
  }
  const d = document.getElementById('drawer');
  if (d && shown(d)) {
    const m = document.querySelector('.map').getBoundingClientRect(), r = d.getBoundingClientRect();
    const st = document.querySelector('.status'), top = Math.max(m.top, st && shown(st) ? st.getBoundingClientRect().bottom : m.top);
    const above = Math.max(0, r.top - top) * m.width, beside = Math.max(0, r.left - m.left) * (m.bottom - top);
    const left = Math.max(above, beside) / (m.width * m.height);
    if (left < 1 / 3) out.push('an open drawer leaves ' + Math.round(left * 100) + '% of the map');
  }
  return out;
})()`;

// The screens besides the desktop's 1280 × 860, as [width, height, suffix, touch]: an iPhone 13 and an iPhone 18
// upright, phones on their side, an iPad Air upright and on its side, and the desktop at 200% zoom with a mouse.
// A phone's height is Safari's page between its bars. The page behaves alike on each.
const DESKTOP = [1280, 860, '', false];
const SCREENS = [
  [390, 664, '-phone', true],
  [402, 714, '-iphone18', true],
  [844, 390, '-land', true],
  [932, 430, '-land-max', true],
  [820, 1180, '-tablet', true],
  [1180, 820, '-tablet-land', true],
  [640, 430, '-zoom200', false],
];

/** Waits for death.js to play a death out to its facts, their buttons awake. */
const ENDED = `new Promise(r => { const t = setInterval(() => { if (document.querySelector('#veil .plate.end.died button:not([disabled])')) { clearInterval(t); r(true); } }, 100); })`;
/** Each state: a URL scenario from Host's Scenarios or more of the URL, and the steps that drive the page there. */
/** A minute then this many waited at once, as the idle clock's minutes would: the first view is not sampled, so this gives the
 *  trends their two samples. */
const WAITED = (minutes = 20) =>
  `window.ui.client.act({ wait: 1 }).then(v => (window.ui.apply(v), window.ui.client.act({ wait: ${minutes} }))).then(v => (window.ui.apply(v), true))`;
const MEAT_OPEN = `(window.ui.S.openItem = 'r:RawMeat', window.ui.openDrawer({ kind: 'pack' }), true)`;
const placeSheet = (which) =>
  `(() => { const q = window.ui.S.view.map.places.find(q => ${which}); return window.ui.openSheet(q.x, q.y).then(() => true); })()`;
const SHEET_CAMP = placeSheet("q.shelter === 'Lean-to'");
/** The map at its closest zoom: two wheel steps in, then a moment for the redraw. */
const ZOOM_IN = `(() => { const c = document.getElementById('world'); for (let i = 0; i < 2; i++) c.dispatchEvent(new WheelEvent('wheel', { deltaY: -100, cancelable: true }));
  return new Promise(r => setTimeout(() => r(true), 1500)); })()`;
/** Walks to a neighbour, reading S.drawPos, where the walker is drawn, every frame. Mid: returns once it is between
 *  a third and two thirds of the way. Otherwise: walks the whole tile and fails on a frame that moves it more than
 *  0.15 of a tile, less than a short walk's 0.2 chunk so a walker that hops chunk to chunk fails, or a walk that never
 *  shows it between the tiles. */
const WALK_FRAMES = (mid) => `(async () => {
  const S = window.ui.S, go = S.view.walk.find(w => !w.refused);
  if (!go) throw new Error('nowhere to walk');
  const from = { ...S.drawPos }, way = p => Math.hypot(p.x - from.x, p.y - from.y), seen = [0];
  const walking = window.ui.run(go.id);
  for (;;) {
    await new Promise(r => requestAnimationFrame(r));
    const f = way(S.drawPos);
    seen.push(f);
    if (${mid} && f > 0.33 && f < 0.67) return true;
    if (!S.busy) break;
  }
  await walking;
  if (${mid}) throw new Error('the walker never showed between the tiles: ' + seen.map(f => f.toFixed(2)).join(' '));
  const jump = Math.max(...seen.slice(1).map((f, i) => Math.abs(f - seen[i])));
  if (!seen.some(f => f > 0.1 && f < 0.9)) throw new Error('the walker was never drawn between the tiles: ' + seen.map(f => f.toFixed(2)).join(' '));
  if (jump > 0.15) throw new Error('the walker jumped ' + jump.toFixed(2) + ' of a tile in a frame: ' + seen.map(f => f.toFixed(2)).join(' '));
  return true;
})()`;

/** Puts the first fuel on the lit fire from its popup, a frame at a time: fails unless the fire shows it while the clock
 *  is still playing its minute, the button shows the press, and the popup's box is the same in every frame and after.
 *  The 1 s pace is the minute's animation, not a wait before it, and the worker's calls come first however slow. */
const FUEL_STEADY = `(async () => {
  const S = window.ui.S, frame = () => new Promise(r => requestAnimationFrame(r));
  window.ui.openDrawer({ kind: 'fire' });
  await new Promise(r => setTimeout(r, 300));
  const box = () => { const r = document.querySelector('#firepop .fp-modal').getBoundingClientRect(); return [r.left, r.top, r.width, r.height].map(Math.round).join(','); };
  const shown = () => document.getElementById('fpRight').textContent;
  const fuel = S.view.locationFeatures.find(t => t.kind === 'fire').menu.find(x => x.kind === 'fuel' && !x.refused);
  if (!fuel) throw new Error('no fuel to put on');
  const before = box(), text = shown(), boxes = new Set([before]), t0 = performance.now();
  let answered = null, playing = false, pressed = false;
  const fed = window.ui.run(fuel.id);
  while (S.busy) {
    if (answered == null && shown() !== text) { answered = performance.now() - t0; playing = S.displayMinute != null && S.displayMinute < S.view.minute; }
    // by its label: each view gives the verb a new id
    pressed ||= [...document.querySelectorAll('#fpLeft [aria-busy="true"]')].some(b => b.textContent.includes(fuel.label));
    boxes.add(box());
    await frame();
  }
  await fed;
  await new Promise(r => setTimeout(r, 300));
  boxes.add(box());
  const problems = [];
  if (!playing) problems.push('the fire showed the fuel ' + (answered == null ? 'only after the activity' : 'only once its minute had played, ' + Math.round(answered) + ' ms after the press'));
  if (!pressed) problems.push('the fuel button never showed the press');
  if (boxes.size > 1) problems.push('the popup moved: ' + [...boxes].join(' | '));
  if (problems.length) throw new Error(problems.join('; '));
  return true;
})()`;

/** Three waits, each to its end and its result put away, so the clothing's heat store has moved; then the clothing bar's tooltip, as a mouse shows it. */
const CLOTHING_WAITS = [1, 2, 3].flatMap(() => [page.run(`v.kind === 'wait'`), page.idle, page.key('Escape')]);
/** The menu of the tile the working scenario's companion stands on, her panels open. */
const OPEN_PERSON = `(() => { const h = window.ui.S.view.map.sightings.find(s => s.name); return window.ui.openSheet(h.x, h.y).then(() => true); })()`;
const CLOTHING_TIP = `(document.querySelector('.bar--warmth').closest('[data-tip]').dispatchEvent(new PointerEvent('pointerover', { bubbles: true, pointerType: 'mouse' })), true)`;

/** The new-game screen's Advanced section and a short settle: open it, choose 3 days with a band of 5, begin, wait for
 *  the estimate of the time left, then for the second day, stop. Each waits for what it acts on, up to a few minutes on
 *  the interpreter build. */
const until = (cond, what, ms = 300000) =>
  `(async () => { for (const end = Date.now() + ${ms}; Date.now() < end; await new Promise(r => setTimeout(r, 100))) if (${cond}) return true; throw new Error('waited for ${what}'); })()`;
/** A click at the middle of the element, as a player's: the page's double-press gate drops two clicks at one point. */
const clickOn = (sel) =>
  `(() => { const e = document.querySelector('${sel}'), r = e.getBoundingClientRect();
    e.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, clientX: r.left + r.width / 2, clientY: r.top + r.height / 2 })); return true; })()`;
const SETTLE = {
  open: `${until(`document.querySelector('[data-act="advanced"]')`, 'the start screen')}.then(() => ${clickOn('[data-act="advanced"]')})`,
  choose: `(() => { for (const [k, v] of [['settle', true], ['days', 3], ['people', 5]]) { const i = document.querySelector('[data-gen="' + k + '"]');
    if (k === 'settle') i.checked = v; else i.value = v; i.dispatchEvent(new Event('change', { bubbles: true })); } return true; })()`,
  people: `(() => { const camp = document.querySelector('[data-gen="camp"]'), season = document.querySelector('[data-gen="season"]');
    camp.value = 10; season.value = 'Winter';
    for (const i of [camp, season]) i.dispatchEvent(new Event('change', { bubbles: true })); return true; })()`,
  begin: clickOn('[data-act="new"]'),
  measured: until(
    `/^(About|Under) /.test(document.getElementById('genLeft').textContent) && !document.getElementById('genStop').disabled`,
    'the time left',
  ),
  dayTwo: until(`document.getElementById('loadingNote').textContent === 'Day 2 of 3'`, 'the second day'),
  stop: `(${clickOn('#genStop')}, window.ui.ready.then(() => true))`,
};

const STATES = {
  start: { steps: [] },
  // The new-game screen with Advanced open and the settle chosen; then the generation screen part way, with its
  // counts and the time left; then stopped on its second day, the game entered on that day. The settle takes a
  // while, so these two are shot on the desktop only.
  'start-advanced': { start: true, steps: [SETTLE.open, SETTLE.choose] },
  // Advanced open with ten people at the camp and a winter start chosen; then such a game, begun from the URL, and its log.
  'start-people-season': { start: true, steps: [SETTLE.open, SETTLE.people] },
  'camp-winter': { query: 'camp=10&season=winter', steps: [] },
  'camp-winter-log': { query: 'camp=10&season=winter', steps: [page.open('log')] },
  settling: { start: true, desktop: true, steps: [SETTLE.open, SETTLE.choose, SETTLE.begin, SETTLE.measured] },
  settle: {
    start: true,
    desktop: true,
    steps: [SETTLE.open, SETTLE.choose, SETTLE.begin, SETTLE.measured, SETTLE.dayTwo, SETTLE.stop, page.idle],
  },
  // The Here drawer, facts only: on the camp tile, the pile's items and the shelter named; with the fire lit, its state; one tile into the wild.
  here: { steps: [page.open('here')] },
  'here-fire': { scenario: 'nightfire', steps: [page.open('here')] },
  // The Temperature panel's orange clothing bar, its tooltip open: by the fire it fills, out in the cold it drains.
  'clothing-fire': { scenario: 'nightfire', steps: [...CLOTHING_WAITS, CLOTHING_TIP] },
  'clothing-cold': { scenario: 'winter', steps: [...CLOTHING_WAITS, CLOTHING_TIP] },
  'here-wild': { steps: [page.run(`v.kind === 'walk' && !v.refused`), page.idle, page.open('here')] },
  trip: { steps: [`(window.ui.openTrip(window.ui.S.view.walk.find(w => !w.refused).dir), true)`] },
  'trip-north': { steps: [`(window.ui.openTrip('north'), true)`] },
  'trip-south': { steps: [`(window.ui.openTrip('south'), true)`] },
  'trip-west': { steps: [`(window.ui.openTrip('west'), true)`] },
  'trip-east': { steps: [`(window.ui.openTrip('east'), true)`] },
  walk: { steps: [page.run(`v.kind === 'walk' && !v.refused`), page.idle] },
  // A walk caught halfway: the walker between the tiles; then a whole walk, frame by frame, with no jump.
  'walk-mid': { steps: [WALK_FRAMES(true)] },
  'walk-smooth': { steps: [WALK_FRAMES(false)] },
  fire: { scenario: 'supplied', steps: [page.open('fire')] },
  // Fuel put on a lit fire: it shows at once, the press shows on its button, and the popup keeps its box.
  'fuel-steady': { scenario: 'supplied', steps: ['strike', FUEL_STEADY] },
  lit: { scenario: 'supplied', steps: ['strike'] },
  // The fire popup mid-strike: the bar part way, the icon smouldering.
  striking: {
    scenario: 'supplied',
    steps: [
      page.open('fire'),
      `(() => { const v = window.ui.S.view; const l = v.tile.find(x => x.kind === 'fire') ?? v.locationFeatures.find(t => t.kind === 'fire')?.menu.find(x => x.kind === 'fire');
    window.ui.S.strikeMs = 30000; window.ui.run(l.id); return new Promise(r => setTimeout(() => r(true), 15000)); })()`,
    ],
  },
  // A lit fire fed a stick: the popup's fuel and how it burns.
  'fire-fed': { scenario: 'supplied', steps: ['strike', page.run(`v.kind === 'fuel' && !v.refused`), page.idle] },
  camp: { scenario: 'supplied', steps: [page.open('camp')] },
  forage: { steps: [page.run(FORAGE), page.idle] },
  // The forage drawer's two screens: the choice; a search under way; its results; the choice again after Done.
  'forage-open': { steps: [page.open('forage')] },
  'forage-running': {
    steps: [
      page.open('forage'),
      `(window.ui.S.forage.mins = 60, true)`,
      page.key('g'),
      `new Promise(r => setTimeout(() => r(window.ui.S.busy && !!document.querySelector('#sideBody [data-act="stop"]')), 1500))`,
    ],
  },
  'forage-done': { steps: [page.open('forage'), page.key('g'), page.idle] },
  'forage-after': {
    steps: [
      page.open('forage'),
      page.key('g'),
      page.idle,
      `(document.querySelector('#sideBody [data-act="foragedone"]').click(), true)`,
    ],
  },
  'forage-walked': { steps: [page.open('forage'), page.key('k'), page.idle] },
  // Berries and water carried: Drink says where the water comes from, and the pack's Eat what a portion gives.
  fed: { scenario: 'fed', steps: [] },
  // body-fx.js, the body felt on the map: cold closing in blue, a spent body's dark edges
  cold: { scenario: 'cold', steps: [] },
  spent: { scenario: 'spent', steps: [] },
  deprived: { scenario: 'deprived', steps: [] },
  'fed-pack': { scenario: 'fed', steps: [page.open('pack')] },
  'fed-pack-use': {
    scenario: 'fed',
    steps: [
      page.open('pack'),
      `(document.querySelectorAll('.side-body').forEach(e => e.scrollTop = e.scrollHeight), true)`,
    ],
  },
  'fed-berries': {
    scenario: 'fed',
    steps: [`(window.ui.S.openItem = 'r:Berries', window.ui.openDrawer({ kind: 'pack' }), true)`],
  },
  // The water row: Drink, Put down and Pour out.
  'fed-water': {
    scenario: 'fed',
    steps: [`(window.ui.S.openItem = 'r:Water', window.ui.openDrawer({ kind: 'pack' }), true)`],
  },
  make: {
    scenario: 'supplied',
    steps: [`(window.ui.S.makeSel = 'staff', window.ui.openDrawer({ kind: 'make' }), true)`],
  },
  'camp-made': {
    steps: [
      page.run(`v.kind === 'walk' && v.dir === 'east'`),
      page.idle,
      `(() => { const b = [...document.querySelectorAll('.dock .verb[data-verb]')].find(b => b.textContent.includes('Make camp'));
    if (!b) throw new Error('no Make camp in the dock'); b.click(); return true; })()`,
      page.idle,
      `(() => { if (!window.ui.S.view.place.camp) throw new Error('the dock made no camp'); return true; })()`,
    ],
  },
  made: {
    scenario: 'supplied',
    steps: [
      `(window.ui.S.makeSel = 'staff', window.ui.openDrawer({ kind: 'make' }), true)`,
      page.run(`v.make?.recipe === 'staff'`),
      page.idle,
    ],
  },
  body: { steps: [page.open('body')] },
  feels: { steps: [`(document.querySelector('[data-open="feels"]').click(), true)`] },
  frostbite: { scenario: 'frostbite', steps: [page.open('body')] },
  // A fall on the way east: the screen's edge flashes red as it lands; then the Body tab's button marked, and the
  // tab itself with the new injury marked and its cause under it.
  hurt: {
    scenario: 'fall',
    steps: [
      page.run(`v.kind === 'walk' && v.dir === 'east'`),
      `(async () => {
    for (let i = 0; i < 400 && !document.getElementById('hurt').classList.contains('on'); i++) await new Promise(r => setTimeout(r, 10));
    if (!document.getElementById('hurt').classList.contains('on')) throw new Error('no flash');
    await new Promise(r => setTimeout(r, 100)); return true; })()`,
    ],
  },
  // Frostbite landing flashes white-blue: the scenario's frostbite, its marks forgotten, lands with the next view.
  'hurt-cold': {
    scenario: 'frostbite',
    steps: [
      `(window.ui.S.hurt = { seen: -1, flashed: -1 }, true)`,
      page.run(`v.kind === 'wait'`),
      `(async () => {
    const f = document.getElementById('hurt');
    for (let i = 0; i < 400 && !f.classList.contains('on'); i++) await new Promise(r => setTimeout(r, 10));
    if (!f.classList.contains('on') || !f.classList.contains('cold')) throw new Error('no cold flash');
    await new Promise(r => setTimeout(r, 100)); return true; })()`,
    ],
  },
  'hurt-marked': {
    scenario: 'fall',
    steps: [
      page.run(`v.kind === 'walk' && v.dir === 'east'`),
      page.idle,
      `new Promise(r => setTimeout(() => r(true), 1300))`,
    ],
  },
  'hurt-body': {
    scenario: 'fall',
    steps: [
      page.run(`v.kind === 'walk' && v.dir === 'east'`),
      page.idle,
      page.open('body'),
      `(async () => { const row = document.querySelector('#sideBody .kv.fresh .sub'); if (!row) throw new Error('no marked injury with its cause');
      row.scrollIntoView({ block: 'center' }); await new Promise(r => setTimeout(r, 1300)); return true; })()`,
    ],
  },
  pack: { scenario: 'supplied', steps: [page.open('pack')] },
  log: { steps: [page.run(`v.kind === 'wait'`), page.idle, page.open('log')] },
  save: { steps: [page.open('save'), `new Promise(r => setTimeout(() => r(true), 300))`] },
  // New game tapped over a run still going: the question, its New game asleep for a moment against a double tap.
  'confirm-new': {
    steps: [
      page.open('save'),
      `new Promise(r => setTimeout(() => r(true), 300))`,
      `(document.querySelector('#drawer [data-act="new"]').click(), true)`,
      `new Promise(r => setTimeout(() => r(true), 800))`,
    ],
  },
  // asleep: fails if the sleep has ended or the map is not nearly black. Spent, so the sleep lasts: the rested
  // start wakes within minutes, which the AOT page plays in under the two seconds the check waits.
  asleep: { scenario: 'spent', steps: [page.run(`v.kind === 'sleep'`), ASLEEP_DARK] },
  // waking eases out of the sleep's dark: the shot waits it out, to read the body as it is
  sleep: { steps: [page.run(`v.kind === 'sleep'`), page.idle, `new Promise(r => setTimeout(() => r(true), 1500))`] },
  // The sleep picker in winter: the core forecast after the length chosen, with no fire and then by one.
  'sleep-picker': { scenario: 'winter', steps: [page.open('time', ", verbKind: 'sleep'")] },
  'sleep-picker-fire': { scenario: 'nightfire', steps: [page.open('time', ", verbKind: 'sleep'")] },
  fight: { scenario: 'fight', steps: [] },
  'fight-round': {
    scenario: 'fight',
    steps: [page.run(`v.label === 'Advance'`), page.idle, page.run(`v.label === 'Advance'`), page.idle],
  },
  // The death played out: the map washed in the cause's colour, then the facts over it.
  dead: { scenario: 'dead', steps: [ENDED] },
  // The other washes, the cause swapped on the page before the wash comes: white-blue for the cold, grey for hunger.
  'dead-cold': { scenario: 'dead', steps: [`(window.ui.S.view.death.cause = 'The cold', true)`, ENDED] },
  'dead-starved': { scenario: 'dead', steps: [`(window.ui.S.view.death.cause = 'Starvation', true)`, ENDED] },
  'nauseous-pack': { scenario: 'nauseous', steps: [page.open('pack')] },
  // The same pack scrolled to what it carries: the meat's line says how spoiled it is.
  'nauseous-carried': {
    scenario: 'nauseous',
    steps: [
      page.open('pack'),
      `(document.querySelectorAll('.side-body').forEach(e => e.scrollTop = e.scrollHeight), true)`,
    ],
  },
  'nauseous-body': { scenario: 'nauseous', steps: [page.open('body')] },
  // Wet tinder, sticks and a hide carried: each line says how wet.
  'wet-pack': {
    scenario: 'wet',
    steps: [
      page.open('pack'),
      `(document.querySelectorAll('.side-body').forEach(e => e.scrollTop = e.scrollHeight), true)`,
    ],
  },
  // Three cuts of meat, the meat's row opened: Eat and each move offer each cut by how spoiled it is, then the 60% cut eaten.
  'cuts-pack': { scenario: 'cuts', steps: [MEAT_OPEN] },
  'cuts-eaten': {
    scenario: 'cuts',
    steps: [
      MEAT_OPEN,
      `([...document.querySelectorAll('.vchips .chip')].find(b => b.textContent.includes('60% spoiled')).click(), true)`,
      page.idle,
      MEAT_OPEN,
    ],
  },
  // In pain and feverish with teas and willow bark carried: what each would do, then the body eased by a tea.
  'teas-pack': { scenario: 'teas', steps: [page.open('pack')] },
  'teas-body': {
    scenario: 'teas',
    steps: [
      page.run(`v.kind === 'remedy' && v.label.startsWith('Drink a cup of willow')`),
      page.idle,
      page.open('body'),
    ],
  },
  // Two bleeding cuts, a moss bandage and sphagnum carried: the alert chip and ", bleeding inside" on the body,
  // the dressings on offer in the pack, then a cut dressed with the bandage.
  'bleeding-body': {
    scenario: 'bleeding',
    steps: [
      page.open('body'),
      `(document.querySelectorAll('.side-body').forEach(e => e.scrollTop = e.scrollHeight), true)`,
    ],
  },
  'bleeding-pack': {
    scenario: 'bleeding',
    steps: [`(window.ui.S.openItem = 'r:MossBandage', window.ui.openDrawer({ kind: 'pack' }), true)`],
  },
  'dressed-body': {
    scenario: 'bleeding',
    steps: [
      page.run(`v.kind === 'remedy' && v.label.startsWith('Put a moss bandage')`),
      page.idle,
      page.open('body'),
      `(document.querySelectorAll('.side-body').forEach(e => e.scrollTop = e.scrollHeight), true)`,
    ],
  },
  'sore-body': { scenario: 'sore', steps: [page.open('body')] },
  // Company under its Want line: the Lonely chip, and the Body drawer's company bar.
  lonely: { scenario: 'lonely', steps: [] },
  'lonely-body': { scenario: 'lonely', steps: [page.open('body')] },
  // Coughing after a long chill, with pine needle tea and pine needles carried, then the body soothed by the tea.
  'cough-pack': { scenario: 'cough', steps: [page.open('pack')] },
  'cough-body': {
    scenario: 'cough',
    steps: [page.run(`v.kind === 'remedy' && v.label.startsWith('Drink a cup of pine')`), page.idle, page.open('body')],
  },
  // The tile sheet: the old camp two tiles off, in sight; then with Ground and Shelter opened; then a tile out of sight.
  sheet: { scenario: 'sheet', steps: [SHEET_CAMP] },
  // The old camp's snare on the map, as last checked.
  'sheet-map': { scenario: 'sheet', steps: [] },
  // The fire's sheet with melted water waiting: water, with its icon, on the sheet and the map.
  'sheet-melted': {
    scenario: 'melted',
    steps: [`window.ui.openSheet(window.ui.S.view.place.x, window.ui.S.view.place.y).then(() => true)`],
  },
  // A snare a bear broke, checked: "Broken by a bear" on the camp's sheet.
  'snare-broken': {
    scenario: 'snare-broken',
    steps: [`window.ui.openSheet(window.ui.S.view.place.x, window.ui.S.view.place.y).then(() => true)`],
  },
  // The companion's opinion of you, opened under her row in the camp's menu: the number, the bar and the two things she saw you do.
  'sheet-opinion': {
    scenario: 'opinion',
    steps: [
      `window.ui.openSheet(window.ui.S.view.place.x, window.ui.S.view.place.y).then(() => true)`,
      `(document.querySelector('#drawer .opbar').scrollIntoView({ block: 'center' }), true)`,
    ],
  },
  // The companion asks for water: its line in the log and "Give Sura water" heading its menu.
  asked: { scenario: 'asked', steps: [] },
  'asked-menu': { scenario: 'asked', steps: [page.feature('agent')] },
  'sheet-open': {
    scenario: 'sheet',
    steps: [SHEET_CAMP, `(document.querySelectorAll('#drawer details').forEach(d => d.open = true), true)`],
  },
  'sheet-away': {
    scenario: 'trails',
    steps: [
      `(() => { const m = window.ui.S.view.map, vis = new Set(m.visible);
    const i = [...m.known].findIndex((c, i) => c !== '.' && !vis.has(i) && 'FCPHM'.includes(c)); return window.ui.openSheet(i % m.width, Math.floor(i / m.width)).then(() => true); })()`,
    ],
  },
  // Four wolves' prints in sight: their sheet gives the count as a number, the heading and when made, as noticed.
  'sheet-prints': {
    scenario: 'sheet',
    steps: [
      `(() => { const t = window.ui.S.view.map.tracks.find(t => t.maker === 'wolf'); return window.ui.openSheet(t.x, t.y).then(() => true); })()`,
    ],
  },
  // A caribou herd in sight: its menu lists each animal, one of the herd, doing what the map's hover names.
  'sheet-herd': {
    scenario: 'sheet',
    steps: [
      `(() => { const h = window.ui.S.view.map.sightings.find(s => !s.name); return window.ui.openSheet(h.x, h.y).then(() => true); })()`,
    ],
  },
  'hover-herd': {
    scenario: 'sheet',
    steps: [
      `(() => { const h = window.ui.S.view.map.sightings.find(s => !s.name), r = document.getElementById('mapArea').getBoundingClientRect();
    window.ui.hoverTile(h, { clientX: r.left + r.width / 2, clientY: r.top + r.height / 2 }); return true; })()`,
    ],
  },
  // The companion walking back to camp with firewood: the map's hover over her, and her tile's menu, say what she is doing.
  'hover-person': {
    scenario: 'working',
    steps: [
      `(() => { const h = window.ui.S.view.map.sightings.find(s => s.name), r = document.getElementById('mapArea').getBoundingClientRect();
    window.ui.hoverTile(h, { clientX: r.left + r.width / 2, clientY: r.top + r.height / 2 }); return true; })()`,
    ],
  },
  'sheet-person': { scenario: 'working', steps: [OPEN_PERSON] },
  // The same menu scrolled to her Survival panel: the one clothing bar, and no clo row beneath it.
  'sheet-person-clothing': {
    scenario: 'working',
    steps: [
      OPEN_PERSON,
      `(document.querySelector('.tile-detail .bar--warmth').scrollIntoView({ block: 'center' }), true)`,
    ],
  },
  // A person dead beside the player: "A body" in Here, with Bury.
  'dead-body': { scenario: 'dead-body', steps: [page.open('here')] },
  // The same, buried: an hour on, Here holds no body and nothing it had on it.
  'dead-body-buried': { scenario: 'dead-body', steps: [page.run(`v.label === 'Bury'`), page.idle, page.open('here')] },
  // A hare dead eight hours beside the player: the carcass's line reads "35% spoiled".
  carcass: { scenario: 'carcass', steps: [page.open('here')] },
  // A person dead on the player's tile: "Search the body" and no "Eat".
  'here-body': { scenario: 'body', steps: [page.open('here')] },
  // A person dead with only a half-made club, searched: Items in Here reads "unfinished: stone club", with no button in the dock.
  'here-unfinished': {
    scenario: 'unfinished',
    steps: [page.run(`v.label === 'Search the body'`), page.idle, page.open('here')],
  },
  // The same pile on the sheet of the player's own tile.
  'sheet-unfinished': {
    scenario: 'unfinished',
    steps: [
      page.run(`v.label === 'Search the body'`),
      page.idle,
      `(() => { const { x, y } = window.ui.S.view.place; return window.ui.openSheet(x, y).then(() => true); })()`,
    ],
  },
  // Mid-January: the hare's line reads "60% frozen", and the pack's meat "30–100% frozen", with Eat taking longer.
  'frozen-here': { scenario: 'frozen', steps: [page.open('here')] },
  'frozen-pack': { scenario: 'frozen', steps: [MEAT_OPEN] },
  // A found stock under the January snow: "buried" in Here; Dig it out, refused for want of a digging tool, is the dock's.
  buried: { scenario: 'buried', steps: [page.open('here')] },
  // A caribou frozen to the January ground: "frozen in" in Here; Break it free, refused for want of a stone or a blade, is the dock's.
  frozenin: { scenario: 'frozenin', steps: [page.open('here')] },
  // A wolf pack on a caribou carcass: "occupied" in Here; the dock's verb refused with "a pack of wolves occupies it".
  occupied: { scenario: 'occupied', steps: [page.open('here')] },
  won: { scenario: 'won', steps: [] },
  winter: { scenario: 'winter', steps: [] },
  dusk: { scenario: 'dusk', steps: [] },
  nightfire: { scenario: 'nightfire', steps: [] },
  night: { scenario: 'freezing', steps: [NIGHT_SPARES_SIGHT] },
  torchlight: { scenario: 'torchlight', steps: [] },
  // The desktop's left panels after a wait, so the trend arrows have two samples to read, #1054: warming by
  // a fire, cooling on a winter night with no fire, waited long enough for the clothing's store to give out, a fire with minutes left, and a shallow and a deep cut.
  'panels-warming': { scenario: 'warming', steps: [WAITED()] },
  'panels-cooling': { scenario: 'freezing', steps: [WAITED(90)] },
  'panels-lowfire': { scenario: 'lowfire', steps: [] },
  // The body bar's tip in the cold: its percentage coloured by its level, the core and its fall an hour.
  'panels-cooling-tip': {
    scenario: 'freezing',
    steps: [
      WAITED(90),
      `(document.querySelector('.panels [data-stat="temp"]').dispatchEvent(new PointerEvent('pointerover', { pointerType: 'mouse', bubbles: true })), true)`,
    ],
  },
  'panels-hurt': {
    scenario: 'wounds',
    steps: [WAITED(), `(document.querySelector('.panels .injuries-list').scrollIntoView({ block: 'center' }), true)`],
  },
  'nightfire-open': { scenario: 'nightfire', steps: [page.open('fire')] },
  // Winter beside routes worn out of camp and grazing ground, with fresh prints around the player.
  trails: { scenario: 'trails', steps: [] },
  // One of each mark around camp: a cold pit and a rack, meat and bones, a body, a grave, a cache and a pile, a find, far bones dimmed.
  remains: { scenario: 'remains', steps: [] },
  'remains-close': { scenario: 'remains', steps: [ZOOM_IN] },
  // Found remains read: the wolf's kill a fox has been at, beside old bones; the person dead of the cold; bones far off.
  'remains-kill': { scenario: 'remains', steps: [placeSheet('q.carcass')] },
  'remains-body': { scenario: 'remains', steps: [placeSheet('q.body')] },
  'remains-bones': { scenario: 'remains', steps: [placeSheet('q.bones && !q.carcass')] },
  // The cache's pile in the place drawer: shut to its weight and four totals, then pressed open to its goods.
  'remains-pile': { scenario: 'remains', steps: [placeSheet('q.cache')] },
  'remains-pile-open': {
    scenario: 'remains',
    steps: [placeSheet('q.cache'), `(document.querySelector('#drawer [data-pile]').click(), true)`],
  },
  'remains-grave': { scenario: 'remains', steps: [placeSheet('q.grave')] },
  // The Deadfall Maze's den found, a lit torch in hand: Smoke it out and Reach in, with their odds.
  den: { scenario: 'den', steps: [page.open('here')] },
  'den-verbs': {
    scenario: 'den',
    steps: [
      `(() => { const i = window.ui.S.view.locationFeatures.findIndex(t => JSON.stringify(t).includes('Den in the Deadfall')); document.querySelector('[data-open="feature:' + i + '"]').click(); return true; })()`,
    ],
  },
  // Off camp: the dock's button for a rack, a cache and the pile beside each, by its row in Here, one icon for each thing.
  rack: { scenario: 'rack', steps: [page.open('here')] },
  cache: { scenario: 'cache', steps: [page.open('here')] },
  // A discovery's carcass dead of something: a frozen hare a wolf killed and ate from, on the tile sheet.
  'found-kill': { scenario: 'found', steps: [placeSheet('q.carcass')] },
  // Used ground: worked, grazed, felled and picked ground, alone and together, on forest, plain, marsh and hills,
  // in July and under January's snow.
  used: { scenario: 'used', steps: [] },
  'used-winter': { scenario: 'used-winter', steps: [] },
  'used-close': { scenario: 'used', steps: [ZOOM_IN] },
  'used-winter-close': { scenario: 'used-winter', steps: [ZOOM_IN] },
  // Mid-January, walked away from camp and the game saved and loaded: the ground behind, out of
  // sight, is the Sim's memory of it.
  remembered: {
    scenario: 'winter',
    steps: [
      'away',
      `window.ui.doSave().then(() => true)`,
      `window.ui.doLoad().then(() => true)`,
      page.idle,
      'remembered',
      page.key('Escape'),
    ],
  },
};

// Up to eight tiles away from camp: on in one direction while it is open, never straight back.
const AWAY = `(async () => {
  const back = { north: 'south', south: 'north', east: 'west', west: 'east' };
  let dir = null;
  for (let i = 0; i < 8; i++) {
    const open = window.ui.S.view.walk.filter(w => !w.refused);
    const go = open.find(w => w.dir === dir) ?? open.find(w => w.dir !== back[dir]);
    if (!go && i >= 3) break; // deep snow wears a person out: three tiles is far enough
    if (!go) throw new Error('nowhere to walk after ' + i + ' tiles');
    dir = go.dir;
    await window.ui.run(go.id);
    await ${page.idle};
  }
  return true;
})()`;

// Snow out of sight in the view: what the Sim remembers, since the page keeps nothing across a load.
const REMEMBERED = `(() => {
  const m = window.ui.S.view.map, inSight = new Set(m.visible);
  const n = m.surface.filter(s => !inSight.has(s.i) && s.snowCm > 0).length;
  if (!n) throw new Error('no remembered snow out of sight');
  return n;
})()`;

// Strike until the fire catches; each failed strike is a minute. The page's
// 20-second strike bar is skipped: the sim's answer is the same either way.
const STRIKE = `(async () => {
  window.ui.S.strikeMs = 0;
  for (let i = 0; i < 25; i++) {
    const v = window.ui.S.view;
    if (v.fire?.burning) break;
    const light = v.tile.find(x => x.kind === 'fire') ?? v.locationFeatures.find(t => t.kind === 'fire')?.menu.find(x => x.kind === 'fire');
    if (!light || light.refused) throw new Error('cannot light: ' + (light?.refused ?? 'no verb'));
    window.ui.openDrawer({ kind: 'fire' });
    await window.ui.run(light.id);
  }
  return window.ui.S.view.fire?.burning ?? false;
})()`;

// ---- Chrome over CDP ----

async function launch() {
  const port = 9400 + Math.floor(Math.random() * 400);
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'ts-shots-'));
  const proc = spawn(
    chrome,
    [
      '--headless=new',
      `--remote-debugging-port=${port}`,
      `--user-data-dir=${profile}`,
      '--no-first-run',
      '--window-size=1280,860',
      '--hide-scrollbars',
      ...(still ? ['--force-prefers-reduced-motion'] : []),
      ...(process.getuid?.() === 0 ? ['--no-sandbox'] : []),
      'about:blank',
    ],
    { stdio: 'ignore' },
  );
  let target;
  for (let i = 0; i < 300 && !target; i++) {
    // up to a minute: a fresh CI runner's first Chrome has taken more than 12 s
    await new Promise((r) => setTimeout(r, 200));
    try {
      target = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find((t) => t.type === 'page');
    } catch {}
  }
  if (!target) throw new Error('Chrome did not start in a minute');
  const ws = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((r) => ws.addEventListener('open', r));
  let id = 0;
  const pending = new Map();
  const problems = [];
  const notes = [];
  ws.addEventListener('message', (ev) => {
    const m = JSON.parse(ev.data);
    if (m.id && pending.has(m.id)) {
      pending.get(m.id)(m);
      pending.delete(m.id);
    }
    if (m.method === 'Runtime.consoleAPICalled') {
      const text = m.params.args.map((a) => a.value ?? a.description).join(' ');
      (m.params.type === 'error' || m.params.type === 'assert' ? problems : notes).push(
        `console.${m.params.type}: ${text}`,
      );
    }
    if (m.method === 'Runtime.exceptionThrown')
      problems.push(`exception: ${m.params.exceptionDetails.exception?.description ?? m.params.exceptionDetails.text}`);
    if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error' && !/fonts\.g/.test(m.params.entry.url ?? ''))
      problems.push(`log: ${m.params.entry.text} ${m.params.entry.url ?? ''}`);
  });
  const send = (method, params = {}) =>
    new Promise((r) => {
      const i = ++id;
      pending.set(i, r);
      ws.send(JSON.stringify({ id: i, method, params }));
    });
  const evaluate = async (expr) => {
    const r = await send('Runtime.evaluate', { expression: expr, returnByValue: true, awaitPromise: true });
    if (r.result?.exceptionDetails)
      throw new Error(`in page: ${r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text}`);
    return r.result?.result?.value;
  };
  await send('Runtime.enable');
  await send('Log.enable');
  await send('Page.enable');
  return {
    send,
    evaluate,
    problems,
    notes,
    close: () => {
      ws.close();
      proc.kill();
    },
  };
}

async function size(cdp, w, h, mobile = false) {
  await cdp.send('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile });
  await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: mobile, maxTouchPoints: mobile ? 5 : 1 });
}

/** ready: false for the start screen, where window.ui.ready waits on a game the player has yet to start. */
async function goto(cdp, url, { idle = false, ready = true } = {}) {
  if (!idle) url += `${url.includes('?') ? '&' : '?'}idle=off`;
  await cdp.send('Page.navigate', { url });
  for (let i = 0; i < 300; i++) {
    await new Promise((r) => setTimeout(r, 100));
    try {
      if (await cdp.evaluate(`!!(window.ui && window.ui.ready)`)) break;
    } catch {}
  }
  if (ready) await cdp.evaluate(page.ready);
  await new Promise((r) => setTimeout(r, 600)); // icons decode, the camera settles
}

/** The icons on screen that show their name, or nothing, rather than a glyph: one the icon font's subset lacks draws its
 *  name's letters in another face, wider than the 1em a glyph takes. tools/icon-font.mjs cuts the subset. */
const NAMED_ICONS = `document.fonts.ready.then(() => [...document.querySelectorAll('.material-symbols-outlined')]
  .filter((e) => e.getClientRects().length)
  .filter((e) => {
    const r = document.createRange();
    r.selectNodeContents(e);
    const w = r.getBoundingClientRect().width, em = parseFloat(getComputedStyle(e).fontSize);
    return !w || w > em * 1.25;
  })
  .map((e) => e.textContent.trim()))`;

async function shot(cdp, name) {
  await new Promise((r) => setTimeout(r, 350));
  for (const n of new Set(await cdp.evaluate(NAMED_ICONS))) cdp.problems.push(`${name}: the icon "${n}" shows as text`);
  const r = await cdp.send('Page.captureScreenshot', { format: 'png' });
  const file = path.join(out, `${name}.png`);
  fs.writeFileSync(file, Buffer.from(r.result.data, 'base64'));
  console.log(`  ${file}`);
}

/** A finger's tap at a point in the window. */
async function tap(cdp, x, y) {
  const at = [{ x, y, radiusX: 4, radiusY: 4, force: 1, id: 1 }];
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await new Promise((r) => setTimeout(r, 400)); // the click after the touch, and the page's answer to it
}

/** A finger's swipe from one point to another, slow enough that the browser pans what is under it. */
async function swipe(cdp, [x0, y0], [x1, y1]) {
  const at = (x, y) => [{ x, y, radiusX: 4, radiusY: 4, force: 1, id: 1 }];
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(x0, y0) });
  for (let i = 1; i <= 8; i++) {
    await cdp.send('Input.dispatchTouchEvent', {
      type: 'touchMove',
      touchPoints: at(x0 + ((x1 - x0) * i) / 8, y0 + ((y1 - y0) * i) / 8),
    });
    await new Promise((r) => setTimeout(r, 16));
  }
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  await new Promise((r) => setTimeout(r, 400));
}

/** On a phone, a tap shows what a mouse would hover: the clock's tap shows the day and the weather;
 *  the next tap only puts it away, so a tap on the map walks nowhere; a tap on a verb leaves no tip up. */
async function phoneTaps(cdp) {
  await size(cdp, 390, 664, true);
  await goto(cdp, `${url}?seed=${seed}`);
  const problems = [];
  await tap(cdp, ...(await cdp.evaluate(page.centreOf('.t-clock'))));
  const shown = await cdp.evaluate(page.tip);
  if (!/Day \d.*Air .*Wind /.test(shown ?? ''))
    problems.push(`a tap on the clock showed ${JSON.stringify(shown)}, not the day and weather`);
  const [mx, my] = await cdp.evaluate(
    `(() => { const r = document.getElementById('world').getBoundingClientRect(); return [r.left + 30, r.bottom - 30]; })()`,
  );
  await tap(cdp, mx, my);
  if (await cdp.evaluate(page.tip)) problems.push('a second tap left the tip up');
  if (await cdp.evaluate(page.drawer)) problems.push('the tap that put the tip away also acted on the map');
  // A swipe that puts a tip away pans instead of clicking: the tap after it still acts.
  await tap(cdp, ...(await cdp.evaluate(page.centreOf('.t-clock'))));
  const [vx, vy] = await cdp.evaluate(page.centreOf('.dock .verbs'));
  await swipe(cdp, [vx + 60, vy], [vx - 60, vy]);
  if (await cdp.evaluate(page.tip)) problems.push('a swipe left the tip up');
  await cdp.evaluate(
    `(document.querySelector('.dock .verb[data-open="make"]').scrollIntoView({ block: 'nearest', inline: 'nearest' }), true)`,
  );
  await tap(cdp, ...(await cdp.evaluate(page.centreOf('.dock .verb[data-open="make"]'))));
  if (await cdp.evaluate(page.tip)) problems.push('a tap on a verb left its tip up');
  if ((await cdp.evaluate(page.drawer)) !== 'make') problems.push('a tap on Make did not open it');
  return problems;
}

async function step(cdp, s) {
  return cdp.evaluate(s === 'strike' ? STRIKE : s === 'remembered' ? REMEMBERED : s === 'away' ? AWAY : s);
}

// ---- the band's follow ----

/** The band page's left column as boxes to hold still while the menu follows someone, and the tile they are on. */
const BAND_BOXES = `(() => {
  const at = (sel) => { const e = document.querySelector(sel); if (!e || e.hidden) return null; const r = e.getBoundingClientRect(); return { top: Math.round(r.top), h: Math.round(r.height) }; };
  const boxes = { inspect: at('#inspect'), menu: at('#inspect .tile-menu'), day: at('#day'), doing: at('#doing'), heard: at('#log'), report: at('#report') };
  document.querySelectorAll('#inspect .tile-menu .sec').forEach((e, i) => { const r = e.getBoundingClientRect(); boxes['section ' + (i + 1)] = { top: Math.round(r.top), h: Math.round(r.height) }; });
  return { tile: document.querySelector('#inspect .side-head .num')?.textContent ?? null, following: !!document.querySelector('#inspect .follow-bar:not(.lost)'), boxes };
})()`;
/** The boxes outside the menu's own scroll, which must not move or resize while it follows; what is inside it may. */
const BAND_HELD = ['inspect', 'day', 'doing', 'heard', 'report'];

/** The band page: a day sent out, the first person followed from their line, and each tile they move to measured. Fails when a
 *  box of the column moves or resizes as they go, as ui-rules.md's "Nothing moves on its own" forbids. Returns what failed, in
 *  words. */
async function bandFollow(cdp) {
  const problems = [];
  for (const [w, h, suffix, touch] of phone ? [DESKTOP, SCREENS[0]] : [DESKTOP]) {
    await size(cdp, w, h, touch);
    await cdp.send('Page.navigate', { url: `${url}band.html?seed=${seed}` });
    const ready = (expr) =>
      cdp.evaluate(
        `(async () => { for (let i = 0; i < 1200; i++) { if (${expr}) return true; await new Promise(r => setTimeout(r, 100)); } return false; })()`,
      );
    await sleep(500);
    if (!(await ready(`document.getElementById('busy')?.hidden && document.querySelector('.band-person')`)))
      throw new Error('the band page never got ready');
    await cdp.evaluate(`(document.getElementById('go').click(), true)`);
    if (!(await ready(`document.querySelector('.band-doing')`))) throw new Error('the day never started');
    await cdp.evaluate(`(document.querySelector('.band-doing').click(), true)`);
    if (!(await ready(`document.querySelector('#inspect .follow-bar')`))) throw new Error('following never started');
    await sleep(1500); // the scroll that brings the menu into view, and the first refresh
    let last = await cdp.evaluate(BAND_BOXES);
    const first = last;
    const name = `band-follow${suffix}`;
    await shot(cdp, `${name}-0`);
    console.log(`  ${name}: tile ${last.tile}: ${fmtBoxes(last.boxes)}`);
    let moves = 0;
    const moved = new Set();
    for (let t = 0; t < 600 && moves < 6 && last.following; t++) {
      await sleep(100);
      const now = await cdp.evaluate(BAND_BOXES);
      for (const k of BAND_HELD) {
        const a = first.boxes[k],
          b = now.boxes[k];
        if (a && b && (a.top !== b.top || a.h !== b.h) && !moved.has(k)) {
          moved.add(k);
          problems.push(`${name}: ${k} went from top ${a.top} h ${a.h} to top ${b.top} h ${b.h} on tile ${now.tile}`);
        }
      }
      if (now.tile !== last.tile) {
        moves++;
        console.log(`  ${name}: tile ${now.tile}: ${fmtBoxes(now.boxes)}`);
        await shot(cdp, `${name}-${moves}`);
      }
      last = now;
    }
    if (moves < 3) problems.push(`${name}: the one followed moved only ${moves} tiles in a minute`);
  }
  return problems;
}
/** The band page's tile menu as a player reads it: three people's panels opened from their lines under the day early on; then,
 *  the day run to dusk, the one back at camp followed, their tile's pile shut as it shows, open once pressed, and still open
 *  after the night has run on and the menu has been drawn again each second. Fails when the pile shows open, or a press or the
 *  redraws leave it otherwise than the player last set it. */
async function bandMenu(cdp) {
  const problems = [];
  for (const [w, h, suffix, touch] of phone ? [DESKTOP, SCREENS[0]] : [DESKTOP]) {
    await size(cdp, w, h, touch);
    await cdp.send('Page.navigate', { url: `${url}band.html?seed=${seed}` });
    const ready = (expr, tries = 1200) =>
      cdp.evaluate(
        `(async () => { for (let i = 0; i < ${tries}; i++) { if (${expr}) return true; await new Promise(r => setTimeout(r, 100)); } return false; })()`,
      );
    const into = (sel) =>
      cdp.evaluate(`(document.querySelector(${JSON.stringify(sel)})?.scrollIntoView({ block: 'start' }), true)`);
    const play = (on) =>
      cdp.evaluate(
        `((b) => ((b.textContent === 'Pause') !== ${on} && b.click(), true))(document.getElementById('play'))`,
      );
    const open = () =>
      cdp.evaluate(`document.querySelector('#inspect .pile [aria-expanded]')?.getAttribute('aria-expanded') ?? null`);
    const name = `band-menu${suffix}`;
    const look = async (shotName) => {
      await cdp.evaluate(`document.fonts.ready.then(() => true)`); // the icons' font, loaded once an icon first shows
      await shot(cdp, shotName);
    };
    await sleep(500);
    if (!(await ready(`document.getElementById('busy')?.hidden && document.querySelector('.band-person')`)))
      throw new Error('the band page never got ready');
    await cdp.evaluate(`(document.getElementById('go').click(), true)`);
    if (!(await ready(`document.querySelector('.band-doing')`))) throw new Error('the day never started');
    await sleep(3000); // the day under way: plans made, steps taken
    await play(false);
    const people = await cdp.evaluate(`document.querySelectorAll('.band-doing').length`);
    for (let i = 0; i < Math.min(3, people); i++) {
      await cdp.evaluate(`(document.querySelectorAll('.band-doing')[${i}].click(), true)`);
      if (!(await ready(`document.querySelector('#inspect .tile-detail')`)))
        throw new Error('no one opened in the menu');
      await sleep(800);
      await into('#inspect .tile-detail');
      await look(`band-mind-${i + 1}${suffix}`);
    }
    await cdp.evaluate(`(document.getElementById('skip').click(), true)`);
    await sleep(500);
    if (!(await ready(`document.getElementById('busy').hidden`, 6000))) throw new Error('the day never reached dusk');
    console.log(
      `  ${name}: ${await cdp.evaluate(`document.getElementById('dayTitle').textContent + ', ' + document.getElementById('clock').textContent`)}`,
    );
    let found = false;
    for (let i = 0; i < people && !found; i++) {
      await cdp.evaluate(`(document.querySelectorAll('.band-doing')[${i}].click(), true)`);
      found = await ready(
        `document.querySelector('#inspect .follow-bar') && document.querySelector('#inspect .pile')`,
        50,
      );
    }
    if (!found) {
      problems.push(`${name}: no one is on a tile with a pile at dusk`);
      continue;
    }
    await sleep(800);
    await into('#inspect .pile');
    await look(`band-pile-shut${suffix}`);
    if ((await open()) !== 'false') problems.push(`${name}: the pile shows ${await open()}, not shut`);
    await cdp.evaluate(`(document.querySelector('#inspect .pile [aria-expanded]')?.click(), true)`);
    await sleep(300);
    await into('#inspect .pile');
    await look(`band-pile-open${suffix}`);
    if ((await open()) !== 'true') problems.push(`${name}: the pile pressed is ${await open()}, not open`);
    await play(true);
    await sleep(3000); // the night runs on; the followed menu is drawn again each second
    await play(false);
    if ((await open()) !== 'true') problems.push(`${name}: the pile shut on its own as the night ran`);
    await into('#inspect .pile');
    await look(`band-pile-later${suffix}`);
  }
  return problems;
}
const fmtBoxes = (boxes) =>
  Object.entries(boxes)
    .filter(([, b]) => b)
    .map(([k, b]) => `${k} ${b.top}+${b.h}`)
    .join(', ');
// ---- the drawer held still ----

/** The drawer's box and its body's scroll. */
const DRAWER_BOX = `(() => { const r = document.getElementById('drawer').getBoundingClientRect(), b = document.getElementById('sideBody');
  return { top: Math.round(r.top), h: Math.round(r.height), scroll: Math.round(b.scrollTop), room: b.scrollHeight - b.clientHeight,
    minute: window.ui.S.view.minute }; })()`;
const OPEN_HERE = `window.ui.openSheet(window.ui.S.view.place.x, window.ui.S.view.place.y).then(() => true)`;

/** The player's own tile's drawer open on the idle clock for 25 s, its body scrolled part way: fails when the drawer moves or
 *  resizes as the minutes pass, as ui-rules.md's "Nothing moves on its own" forbids, when a redraw loses the body's scroll, and
 *  when the next tile opened is not at its top. Returns what failed, in words. */
async function drawerHeld(cdp) {
  const problems = [];
  for (const [w, h, suffix, touch] of phone ? [DESKTOP, SCREENS[0]] : [DESKTOP]) {
    const name = `drawer-held${suffix}`;
    await size(cdp, w, h, touch);
    await goto(cdp, `${url}?seed=${seed}`, { idle: true });
    await cdp.evaluate(OPEN_HERE);
    await sleep(1500);
    const first = await cdp.evaluate(DRAWER_BOX);
    const scrolled = Math.min(40, first.room);
    await cdp.evaluate(`(document.getElementById('sideBody').scrollTop = ${scrolled}, true)`);
    await shot(cdp, `${name}-0`);
    console.log(`  ${name}: minute ${first.minute}: top ${first.top}, height ${first.h}, ${first.room} px to scroll`);
    let last = first,
      lost = false;
    for (let t = 0; t < 100; t++) {
      await sleep(250);
      const now = await cdp.evaluate(DRAWER_BOX);
      if (now.top !== last.top || now.h !== last.h) {
        console.log(`  ${name}: minute ${now.minute}: top ${now.top}, height ${now.h}`);
        problems.push(
          `${name}: the drawer went from top ${last.top} h ${last.h} to top ${now.top} h ${now.h} at minute ${now.minute}`,
        );
      }
      if (!lost && now.room >= scrolled && now.scroll !== scrolled) {
        lost = true;
        problems.push(
          `${name}: a redraw at minute ${now.minute} moved the body's scroll from ${scrolled} to ${now.scroll}`,
        );
      }
      last = now;
    }
    console.log(`  ${name}: minute ${last.minute}: top ${last.top}, height ${last.h}`);
    if (last.minute - first.minute < 10)
      problems.push(`${name}: the clock ran only ${last.minute - first.minute} minutes with the drawer open`);
    await shot(cdp, `${name}-1`);
    await cdp.evaluate(
      `window.ui.openSheet(window.ui.S.view.place.x + 1, window.ui.S.view.place.y).then(() => new Promise(r => setTimeout(() => r(true), 500)))`,
    );
    const next = await cdp.evaluate(DRAWER_BOX);
    if (next.scroll !== 0) problems.push(`${name}: the next tile opened scrolled to ${next.scroll}, not its top`);
  }
  return problems;
}

// ---- the idle clock ----

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
/** Installed once the page is ready: each act the page sends, when it was sent and answered, and each layout shift. */
const IDLE_WATCH = `(() => {
  const w = window.__idle = { acts: [], shifts: [], keyAt: null, slowMs: 0 };
  const c = window.ui.client, act = c.act.bind(c);
  c.act = a => { const e = { a, t: performance.now(), done: null }; w.acts.push(e);
    const slow = a.wait && w.slowMs, p = slow ? act(a).then(v => new Promise(r => setTimeout(() => r(v), slow))) : act(a); p.then(() => { e.done = performance.now(); }, () => { e.done = performance.now(); }); return p; };
  addEventListener('keydown', () => { w.keyAt = performance.now(); }, true);
  new PerformanceObserver(l => { for (const e of l.getEntries()) w.shifts.push({ t: e.startTime, value: e.value, recent: e.hadRecentInput }); })
    .observe({ type: 'layout-shift' });
  return true;
})()`;
const minuteNow = `window.ui.S.view.minute`;
/** How many game minutes the page's clock ran over `ms` of real time. */
async function minutesOver(cdp, ms) {
  const m0 = await cdp.evaluate(minuteNow);
  await sleep(ms);
  return (await cdp.evaluate(minuteNow)) - m0;
}
/** What Chrome needs beside the name to move the focus on Tab and press a button on Enter. */
const NATIVE_KEYS = { Tab: { windowsVirtualKeyCode: 9 }, Enter: { windowsVirtualKeyCode: 13, text: '\r' } };
/** A real key press, as a player's. */
async function keyPress(cdp, key, code) {
  const text = key.length === 1 ? key : undefined;
  await cdp.send('Input.dispatchKeyEvent', { type: 'keyDown', key, code, text, ...NATIVE_KEYS[key] });
  await cdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key, code });
}

/** What has the focus: null for nothing, a veil button's words, or the start of anything else. */
const FOCUSED = `(() => { const e = document.activeElement;
  return e === document.body ? null : e.closest('#veil') ? e.textContent.trim() : e.outerHTML.slice(0, 80); })()`;
/** Tab, late enough after the last one that the page does not take the two for one press doubled. */
async function tab(cdp) {
  await sleep(DOUBLE_MS + 50);
  await keyPress(cdp, 'Tab', 'Tab');
}
/** Everything Tab reaches in a few presses, enough to go round the end plate. */
async function tabbed(cdp) {
  const reached = new Set();
  for (let i = 0; i < 6; i++) {
    await tab(cdp);
    const at = await cdp.evaluate(FOCUSED);
    if (at) reached.add(at);
  }
  return [...reached];
}

/** A death's veil holds the keyboard as it holds the pointer: Tab reaches nothing during the hold and only the end
 *  plate's buttons after it, and the game started from there takes Tab again. */
async function deadKeysCheck(cdp) {
  await goto(cdp, `${url}?seed=${seed}&scenario=dead`);
  const held = [];
  for (let i = 0; i < 12; i++) {
    await keyPress(cdp, 'Tab', 'Tab');
    held.push(await cdp.evaluate(FOCUSED));
    await keyPress(cdp, 'Enter', 'Enter');
  }
  const [plate, drawer] = await cdp.evaluate(
    `[!!document.querySelector('#veil .plate'), window.ui.S.drawer?.kind ?? null]`,
  );
  if (plate) throw new Error('the hold was over before Tab had been tried through it');
  const reached = held.filter(Boolean);
  if (reached.length || drawer)
    throw new Error(`during the hold Tab reached ${JSON.stringify(reached)}, drawer ${drawer}`);
  await cdp.evaluate(ENDED);
  const buttons = await tabbed(cdp);
  if (buttons.join() !== 'New game,Continue from your last save')
    throw new Error(`on the end plate Tab reached ${JSON.stringify(buttons)}`);
  for (let i = 0; i < 6 && (await cdp.evaluate(FOCUSED)) !== 'New game'; i++) await tab(cdp);
  await keyPress(cdp, 'Enter', 'Enter');
  await cdp.evaluate(`new Promise(r => { const t = setInterval(() => {
    if (window.ui.S.view.outcome === 'surviving' && document.getElementById('veil').hidden) { clearInterval(t); r(true); } }, 100); })`);
  if (!(await tabbed(cdp)).length) throw new Error('in the game started from the end plate Tab reached nothing');
  console.log('  a death: Tab and Enter reached nothing in the hold, then only the end plate');
}

/** Installed once the page is ready: each walk the page starts and lands, and each save it asks for, when. */
const WALK_WATCH = `(() => {
  const w = window.__walks = { starts: [], lands: [], saves: [] };
  const c = window.ui.client, act = c.act.bind(c), save = c.save.bind(c);
  c.act = (a) => {
    const vb = a.verb != null && window.ui.allVerbs().find((x) => x.id === a.verb);
    if (vb?.kind === 'walk') w.starts.push({ t: performance.now(), dir: vb.dir });
    return act(a).then((v) => {
      if (v.underway?.kind === 'walk' && v.underway.finished) w.lands.push(performance.now());
      return v;
    });
  };
  c.save = () => (w.saves.push(performance.now()), save());
  return true;
})()`;
const WALK_KEY = { east: ['d', 'KeyD'], west: ['a', 'KeyA'] };
/** A key held down for so long by real events, repeating as a keyboard repeats it. */
async function holdKey(cdp, key, ms) {
  const send = (type, more = {}) => cdp.send('Input.dispatchKeyEvent', { type, key, code: key, ...more });
  await send('rawKeyDown');
  for (const end = Date.now() + ms; Date.now() < end; ) {
    await sleep(Math.min(40, Math.max(0, end - Date.now())));
    if (Date.now() < end) await send('rawKeyDown', { autoRepeat: true });
  }
  await send('keyUp');
}
/** Waits until the page has started `n` walks and the last is under way. */
async function walking(cdp, n) {
  for (let i = 0; i < 200; i++) {
    if (await cdp.evaluate(`window.__walks.starts.length >= ${n} && window.ui.S.busy`)) return;
    await sleep(25);
  }
  throw new Error(`walk ${n} never started`);
}

/** The walk letters and the arrows, played by real key events on ?idle=off: a press during a step walks when it lands, a
 *  second tap within the double-press window walks again, five steps in a row write one autosave, after the last, and a
 *  held arrow pans the map alone. */
async function walkKeysCheck(cdp) {
  const problems = [],
    fresh = async () => {
      await goto(cdp, `${url}?seed=${seed}`);
      await cdp.evaluate(WALK_WATCH);
    },
    walks = () => cdp.evaluate(`window.__walks`);
  await size(cdp, 1280, 860);
  // 1. Two presses during one step: the second walks once the first lands, and the third, pressed with it, is the one kept.
  await fresh();
  await keyPress(cdp, ...WALK_KEY.east);
  await walking(cdp, 1);
  await keyPress(cdp, ...WALK_KEY.east);
  await keyPress(cdp, ...WALK_KEY.west);
  await cdp.evaluate(page.idle);
  let w = await walks();
  console.log(`  two presses during a step: walked ${w.starts.map((s) => s.dir).join(', ')}`);
  if (w.starts.map((s) => s.dir).join() !== 'east,west')
    problems.push(
      `two presses during a step walked ${w.starts.map((s) => s.dir).join(', ') || 'nothing'}, not east then west`,
    );
  else if (w.starts[1].t < w.lands[0]) problems.push('the second walk started before the first landed');
  // 2. A tap, release and tap of the same letter, 150 ms apart, inside the double-press window: two steps.
  await fresh();
  await keyPress(cdp, ...WALK_KEY.east);
  await sleep(150);
  await keyPress(cdp, ...WALK_KEY.east);
  await cdp.evaluate(page.idle);
  w = await walks();
  console.log(`  a double tap: walked ${w.starts.map((s) => s.dir).join(', ')}`);
  if (w.starts.length !== 2)
    problems.push(`a tap, release and tap within 400 ms walked ${w.starts.length} steps, not 2`);
  // 3. Escape after the press drops it: one step.
  await fresh();
  await keyPress(cdp, ...WALK_KEY.east);
  await walking(cdp, 1);
  await keyPress(cdp, ...WALK_KEY.west);
  await keyPress(cdp, 'Escape', 'Escape');
  await cdp.evaluate(page.idle);
  w = await walks();
  console.log(`  a press, then Escape, during a step: walked ${w.starts.map((s) => s.dir).join(', ')}`);
  if (w.starts.length !== 1) problems.push(`Escape after a press during a step still walked ${w.starts.length} steps`);
  // 4. Five steps in a row, each pressed during the last: one autosave, once the player has stood still.
  await fresh();
  const dirs = ['east', 'west', 'east', 'west', 'east'];
  for (const [i, d] of dirs.entries()) {
    if (i) await walking(cdp, i);
    await keyPress(cdp, ...WALK_KEY[d]);
  }
  await cdp.evaluate(page.idle);
  await sleep(2500);
  w = await walks();
  const last = w.lands.at(-1);
  console.log(
    `  five steps in a row: ${w.starts.length} walks, ${w.saves.length} saves, the save ${w.saves.length ? Math.round(w.saves[0] - last) : '-'} ms after the last landed`,
  );
  if (w.starts.length !== 5) problems.push(`five chained presses walked ${w.starts.length} steps`);
  if (w.saves.length !== 1 || !(w.saves[0] > last))
    problems.push(`five steps in a row wrote ${w.saves.length} autosaves, not one after the last`);
  // 5. Walking on without a pause: saved while still walking, not only once it stops.
  await fresh();
  for (let i = 0; i < 40 && !(await walks()).saves.length; i++) {
    const d = i % 2 ? 'west' : 'east';
    if (i) await walking(cdp, i);
    await keyPress(cdp, ...WALK_KEY[d]);
  }
  w = await walks();
  console.log(`  walking on: ${w.lands.length} steps landed before the first save`);
  if (!w.saves.length) problems.push('walking on without a pause never autosaved');
  await cdp.evaluate(page.idle);
  // 6. The tab put away during a step, when no frame is drawn: the step lands and is saved.
  await fresh();
  await keyPress(cdp, ...WALK_KEY.east);
  await walking(cdp, 1);
  await cdp.evaluate(`(() => {
    window.requestAnimationFrame = () => 0;
    Object.defineProperty(document, 'hidden', { configurable: true, get: () => true });
    document.dispatchEvent(new Event('visibilitychange'));
    return true;
  })()`);
  await sleep(4000);
  w = await walks();
  console.log(`  hidden during a step: ${w.lands.length} landed, ${w.saves.length} saves`);
  if (w.lands.length !== 1 || w.saves.length !== 1)
    problems.push(
      `a tab hidden during a step landed ${w.lands.length} walks and wrote ${w.saves.length} autosaves, not one of each`,
    );
  // 7. An arrow held a second: the map moves, and neither the clock nor the game hears of it.
  await fresh();
  const DRAWN = `(() => { const o = window.ui.map.screenOf(0, 0); return [o.x, o.y, window.ui.S.view.minute, window.__acts]; })()`;
  await cdp.evaluate(`(() => { const c = window.ui.client, act = c.act; window.__acts = 0;
    c.act = (a) => (window.__acts++, act(a)); return true; })()`);
  /** How far the map moved, the minutes and the acts while an arrow is held: what is under it moves the other way. */
  const held = async (key, ms) => {
    const a = await cdp.evaluate(DRAWN);
    await holdKey(cdp, key, ms);
    await sleep(100);
    const b = await cdp.evaluate(DRAWN);
    return { x: Math.round(a[0] - b[0]), y: Math.round(a[1] - b[1]), minutes: b[2] - a[2], acts: b[3] - a[3] };
  };
  let h = await held('ArrowRight', 1000);
  console.log(`  an arrow held 1 s: the map moved ${h.x},${h.y} px, ${h.minutes} minutes, ${h.acts} acts`);
  if (h.x < 300 || h.y || h.minutes || h.acts)
    problems.push(`an arrow held 1 s moved the map ${h.x},${h.y} px, ran ${h.minutes} minutes, sent ${h.acts} acts`);
  // 8. A panel holds the page: an arrow pans nothing, nor in a field, where no letter walks.
  await cdp.evaluate(page.open('pack'));
  h = await held('ArrowRight', 400);
  console.log(`  behind Pack: the map moved ${h.x},${h.y} px`);
  if (h.x || h.y) problems.push(`an arrow panned the map ${h.x},${h.y} px behind the Pack drawer`);
  await keyPress(cdp, 'Escape', 'Escape');
  await cdp.evaluate(`(() => { const f = document.createElement('input'); f.id = 'typing';
    f.style.cssText = 'position:fixed;left:0;top:0;z-index:99'; document.body.append(f); f.focus(); return true; })()`);
  h = await held('ArrowRight', 400);
  for (const k of ['w', 'a', 's', 'd', 'd']) await keyPress(cdp, k, `Key${k.toUpperCase()}`);
  await cdp.evaluate(page.idle);
  const typed = await cdp.evaluate(`document.getElementById('typing').value`),
    walked = (await walks()).starts.length;
  console.log(`  in a field: the map moved ${h.x},${h.y} px, "wasdd" typed "${typed}" and walked ${walked} steps`);
  if (h.x || h.y || typed !== 'wasdd' || walked)
    problems.push(`a field: the map moved ${h.x},${h.y} px, "wasdd" typed "${typed}" and walked ${walked} steps`);
  await cdp.evaluate(`(document.getElementById('typing').remove(), true)`);
  // 9. Caps Lock on: the letter still walks.
  await keyPress(cdp, 'D', 'KeyD');
  await cdp.evaluate(page.idle);
  w = await walks();
  console.log(`  with Caps Lock on: walked ${w.starts.map((s) => s.dir).join(', ')}`);
  if (w.starts.map((s) => s.dir).join() !== 'east') problems.push('D did not walk east with Caps Lock on');
  // 10. While a hunt runs, behind its drawer.
  await cdp.evaluate(
    `(window.ui.run(window.ui.allVerbs().find((v) => v.label.startsWith('Hunt small game')).id, { minutes: 60 }), true)`,
  );
  await sleep(1000);
  h = await held('ArrowDown', 500);
  const hunting = await cdp.evaluate(`window.ui.S.busy && window.ui.S.drawer?.kind === 'underway'`);
  console.log(`  while a hunt runs: the map moved ${h.x},${h.y} px, the hunt ${hunting ? 'going on' : 'over'}`);
  if (!hunting || h.y < 150) problems.push(`during a hunt an arrow moved the map ${h.x},${h.y} px, hunting ${hunting}`);
  await shot(cdp, 'pan-while-hunting');
  await keyPress(cdp, 'Escape', 'Escape');
  await cdp.evaluate(page.idle);
  // 11. Ctrl+S opens Save in place of the browser's own dialog, Caps Lock or not, and S alone walks.
  for (const key of ['s', 'S']) {
    await keyPress(cdp, 'Escape', 'Escape');
    await cdp.evaluate(
      `(addEventListener('keydown', (e) => { window.__kept = e.defaultPrevented; }, { once: true }), true)`,
    );
    await cdp.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key, code: 'KeyS', modifiers: 2 });
    await cdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key, code: 'KeyS', modifiers: 2 });
    const [drawer, kept] = await cdp.evaluate(`[window.ui.S.drawer?.kind, window.__kept]`);
    console.log(`  Ctrl+${key}: ${drawer} open, the browser's dialog ${kept ? 'kept out' : 'let through'}`);
    if (drawer !== 'save' || !kept) problems.push(`Ctrl+${key} left ${drawer} open, default prevented: ${kept}`);
  }
  // 12. An arrow held on as a receipt comes up does not close it; a fresh press does.
  await keyPress(cdp, 'Escape', 'Escape');
  const arrowDown = (more) =>
    cdp.send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'ArrowUp', code: 'ArrowUp', ...more });
  const receiptUp = () => cdp.evaluate(`!document.getElementById('veil').hidden`);
  await arrowDown();
  await cdp.evaluate(
    `(() => { const veil = document.getElementById('veil'); veil.dataset.kind = 'receipt'; veil.hidden = false; return true; })()`,
  );
  await arrowDown({ autoRepeat: true });
  const afterRepeat = await receiptUp();
  await arrowDown();
  const afterPress = await receiptUp();
  await cdp.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'ArrowUp', code: 'ArrowUp' });
  console.log(
    `  a receipt: ${afterRepeat ? 'open' : 'closed'} after a repeat, ${afterPress ? 'open' : 'closed'} after a press`,
  );
  if (!afterRepeat || afterPress)
    problems.push(`a receipt was open ${afterRepeat} after a repeat, ${afterPress} after a press`);
  // 13. No tip names a letter that now walks.
  const tips = await cdp.evaluate(
    `[...document.querySelectorAll('[data-tip]')].map((e) => e.outerHTML).filter((h) => /Press [WASD]\\b/.test(h))`,
  );
  if (tips.length) problems.push(`a tip names a walk letter: ${tips.join(' ')}`);
  for (const p of problems) console.error(`  ${p}`);
  return problems;
}

/** The issue's acceptance, played on the page with idling on. Returns what failed, in words. */
async function idleCheck(cdp) {
  const problems = [];
  await size(cdp, 1280, 860);
  await goto(cdp, `${url}?seed=${seed}`, { idle: true });
  await cdp.evaluate(IDLE_WATCH);
  // 1. No input: about a minute a second, and nothing on the page shifts as it passes.
  let ran = await minutesOver(cdp, 8000);
  console.log(`  8 s with no input: ${ran} minutes`);
  if (ran < 6 || ran > 10) problems.push(`8 s with no input ran ${ran} game minutes, not about 8`);
  const score = layoutShiftScore(await cdp.evaluate(`window.__idle.shifts`));
  if (score.score > 0.1) problems.push(`the page shifted while idling: layout shift ${score.score.toFixed(3)}`);
  // 2. The Save drawer holds the clock; the pack drawer does not.
  await cdp.evaluate(page.open('save'));
  await sleep(1200); // a minute already in flight lands
  ran = await minutesOver(cdp, 4000);
  console.log(`  4 s with the Save drawer open: ${ran} minutes`);
  if (ran !== 0) problems.push(`the clock ran ${ran} minutes with the Save drawer open`);
  await cdp.evaluate(page.open('pack'));
  ran = await minutesOver(cdp, 4000);
  console.log(`  4 s with the pack drawer open: ${ran} minutes`);
  if (ran < 3 || ran > 5) problems.push(`the clock ran ${ran} minutes in 4 s with the pack drawer open`);
  await keyPress(cdp, 'Escape', 'Escape');
  await sleep(300);
  // 3. A press while idling starts its verb at once, waiting at most for the minute in flight to answer, and once.
  for (let i = 0; i < 6; i++) {
    await sleep(150 + Math.random() * 1000); // somewhere in the idle second, sometimes while a minute is in flight
    const from = await cdp.evaluate(`window.__idle.acts.length`);
    await keyPress(cdp, ' ', 'Space');
    await cdp.evaluate(page.idle);
    const r = await cdp.evaluate(`(() => { const w = window.__idle, after = w.acts.slice(${from});
      const verbs = after.filter(e => e.a.verb), first = verbs[0];
      const inFlight = after.concat(w.acts.slice(${from} - 1, ${from})).filter(e => e.a.wait && e.t < w.keyAt);
      const waitedFor = Math.max(0, ...inFlight.map(e => (e.done ?? performance.now()) - w.keyAt));
      return { verbs: verbs.length, lag: first ? first.t - w.keyAt : null, waitedFor, underway: window.ui.S.drawer?.done?.outcome ?? null }; })()`);
    console.log(
      `  press ${i + 1}: verb sent ${r.lag?.toFixed(0)} ms after the key (a minute in flight for ${r.waitedFor.toFixed(0)} ms), ${r.verbs} sent, ${r.underway}`,
    );
    if (r.verbs !== 1) problems.push(`press ${i + 1} sent ${r.verbs} verbs, not one`);
    else if (r.lag > r.waitedFor + 150)
      problems.push(
        `press ${i + 1} started ${r.lag.toFixed(0)} ms after the key, past the ${r.waitedFor.toFixed(0)} ms its minute in flight took`,
      );
    await keyPress(cdp, 'Escape', 'Escape'); // put the Wait's result away
    await sleep(200);
  }
  // 3b. A press landing while a minute is in flight, held 400 ms here: it waits for that answer, then starts the verb
  // as found in the view the minute left, whose ids are new, once.
  await cdp.evaluate(`(window.__idle.slowMs = 400, true)`);
  const from = await cdp.evaluate(`window.__idle.acts.length`);
  await cdp.evaluate(
    `(async () => { for (let i = 0; i < 100; i++) { const a = window.__idle.acts.at(-1); if (a?.a.wait && a.done == null && a.t > performance.now() - 100) return true; await new Promise(r => setTimeout(r, 20)); } return false; })()`,
  );
  await keyPress(cdp, ' ', 'Space');
  await cdp.evaluate(`(window.__idle.slowMs = 0, true)`);
  await cdp.evaluate(page.idle);
  const slow =
    await cdp.evaluate(`(() => { const w = window.__idle, verbs = w.acts.slice(${from}).filter(e => e.a.verb);
    return { verbs: verbs.length, lag: verbs[0] ? verbs[0].t - w.keyAt : null, underway: window.ui.S.drawer?.done?.outcome ?? null }; })()`);
  console.log(
    `  press in flight: verb sent ${slow.lag?.toFixed(0)} ms after the key, ${slow.verbs} sent, ${slow.underway}`,
  );
  if (slow.verbs !== 1 || slow.underway !== 'finished' || slow.lag > 400 + 300)
    problems.push(
      `a press during a minute in flight sent ${slow.verbs} verbs after ${slow.lag?.toFixed(0)} ms, ending ${slow.underway}`,
    );
  await keyPress(cdp, 'Escape', 'Escape');
  // 4. A predator coming into sight while idling stops it as it stops a Wait: the reason told, the clock held.
  await goto(cdp, `${url}?seed=${seed}&scenario=prowler`, { idle: true });
  let held = false;
  for (let i = 0; i < 60 && !held; i++) {
    await sleep(500);
    held = await cdp.evaluate(`window.ui.S.idleHeld`);
  }
  const told = await cdp.evaluate(`window.ui.S.notes.map(n => n.text)`);
  console.log(`  prowler: held ${held}, told ${JSON.stringify(told)}`);
  if (!held || !told.some((t) => /predator in sight/i.test(t)))
    problems.push(
      `a predator coming into sight did not stop the idle clock (held ${held}, told ${JSON.stringify(told)})`,
    );
  if ((await minutesOver(cdp, 3000)) !== 0) problems.push('the clock ran on after the predator stopped it');
  await shot(cdp, 'idle-prowler');
  for (const p of problems) console.error(`  idle: ${p}`);
  return problems;
}

// ---- steadiness, as documentation/ui-rules.md defines it ----
// --steady plays SCENES by real input, so Chrome's 500 ms grace for layout shift applies as it would to a
// player, on the desktop and each phone; tools/steady.mjs measures every step by every check. It fails on a red step,
// and on an action the page offered that no step pressed: a new verb or drawer needs a step. --report <dir> also writes
// each step's screenshot, settled, and index.html beside them. --twice plays each scene again with every press doubled,
// and fails a step that then leaves the page otherwise than once. --viewport 390x664 and
// --scene start run one of each.

const X = '#sideHead .xbtn';
/** The everyday moves, by scenario. A step is [label, ...moves]. A move: ['tile', n] taps the tile n east of the player
 *  or west where east is shut, never north, whose tile lies under its own trip card; n = 0 the player's own; ['press', sel, text?]
 *  the first shown element `sel` finds whose text matches `text`; 'press?' the same, skipped where there is none;
 *  ['spot', n] taps the tile n east of the one at the map's middle; ['grid'] taps the fight grid; ['tip', sel] hovers it and ['untip'] puts the tip away; ['key', k], or 'Ctrl+k'; ['hold', k, ms] holds it down; ['drag', dx, dy] drags
 *  the map; ['zoom', ±1] steps its zoom; ['pause', ms]; ['set', js] a page setting that is
 *  not play; ['until', js] waits until it holds; ['timed'] marks a step ended by a stop the wall clock times. Step names
 *  differ within a scene. A scene's `scenario` is the one it loads, if not its name, null for none; `desktop: true` scenes need a keyboard. */
const SCENES = [
  {
    scene: 'start',
    steps: [
      ['tap the tile beside', ['tile', 1]],
      ['put its trip card away', ['press', '#tcard [data-act="closetrip"]']],
      ['tap it again', ['tile', 1]],
      ['look at that tile', ['press', '#tcard [data-act="tileinfo"]']],
      ['close its sheet', ['press', X]],
      ['tap the tile beside once more', ['tile', 1]],
      ['tap the tile beyond it', ['tile', 2]],
      ['close the tile sheet', ['press', X]],
      ['open Here', ['press?', '[data-open="here"]']],
      ['close it', ['press?', X]],
      ['tap the vitals', ['press?', '[data-sheet]']],
      ['close what they opened', ['press?', X]],
      ['tap your own tile', ['tile', 0]],
      ['close Here', ['press', X]],
      ['open the companion', ['press', '.dock .verb[data-open^="feature:"]', 'things to do']],
      ['give the companion something', ['press', '#sideBody [data-verb]', 'Give']],
      ['ask for water', ['press', '#sideBody [data-verb]', 'Ask for water']],
      ['ask them along', ['press', '#sideBody [data-verb]', 'Come with me']],
      ['go separate ways', ['press', '#sideBody [data-verb]', 'Go your own way']],
      ['close the companion', ['press?', X]],
      ['open Body', ['press', '[data-open="body"]']],
      ['close Body', ['press', X]],
      ['open how you feel', ['press', '[data-open="feels"]']],
      ['close how you feel', ['press', X]],
      ['open Pack', ['press', '[data-open="pack"]']],
      ['open an item', ['press', '#sideBody [data-act="item"]']],
      ['open the boots', ['press', '#sideBody [data-act="item"]', '[Bb]oots']],
      ['take them off', ['press', '#sideBody .item-open [data-verb]', 'Take off']],
      ['open the boots again', ['press', '#sideBody [data-act="item"]', '[Bb]oots']],
      ['put them back on', ['press', '#sideBody .item-open [data-verb]', 'Wear|Put on']],
      ['close Pack', ['press?', X]],
      ['open Journal', ['press', '[data-open="log"]']],
      ['close Journal', ['press', X]],
      ['open Save', ['press', '[data-open="save"]']],
      ['save the game', ['press', '#sideBody [data-act="save"]']],
      ['load it', ['press?', '#sideBody [data-act="load"]']],
      ['download the save', ['press?', '#sideBody [data-act="downloadsave"]']],
      ['download the log', ['press?', '#sideBody [data-act="download"]']],
      ['choose a save to upload', ['press?', '#sideBody [data-act="upload"]']],
      ['mute', ['press?', '#sideBody [data-act="sound"]']],
      ['unmute', ['press?', '#sideBody [data-act="sound"]']],
      ['ask for a new game', ['press', '#sideBody [data-act="new"]']],
      ['keep playing', ['press', '#veil [data-act="continue"]']],
      ['close Save', ['press', X]],
      ['mute from the top strip', ['press?', '.top [data-act="sound"]']],
      ['unmute from the top strip', ['press?', '.top [data-act="sound"]']],
      ['open Make', ['press', '[data-open="make"]']],
      ['close Make', ['press', X]],
      ['open Forage', ['press', '[data-open="forage"]']],
      ['choose what to look for', ['press?', '#sideBody [data-focus]']],
      ['choose how long', ['press?', '#sideBody [data-mins]']],
      ['search', ['press', '#sideBody [data-forage]']],
      ['back to the choice', ['press?', '#sideBody [data-act="foragedone"]']],
      ['keep walking', ['press', '#sideBody .act', 'Keep walking']],
      ['done walking', ['press', '#sideBody [data-act="foragedone"]']],
      ['close Forage', ['press', X]],
      ['wait', ['press', '.dock .verb', 'Wait']],
      ['close the drawer', ['press?', X]],
      [
        'open Sleep from the dock',
        ['press', '.dock .verb[data-open="time:sleep"]', 'Sleep'],
        ['until', `document.querySelector('#sideBody [data-run-mins]')`],
      ],
      ['close Sleep', ['press', X]],
      ['choose how long to hunt', ['press', '.dock .verb', 'Hunt small game']],
      ['choose a length', ['press?', '#sideBody [data-mins]']],
      ['hunt', ['press', '#sideBody [data-run-mins]']],
      ['close the hunt', ['press?', X]],
      [
        'hunt and stop it',
        ['press', '.dock .verb', 'Hunt small game'],
        ['press', '#sideBody [data-run-mins]'],
        ['press', '#sideBody [data-act="stop"]'],
        ['timed'],
      ],
      ['close the stopped hunt', ['press?', X]],
      ['look at the clock', ['tip', '.t-clock']],
      ['put the tip away', ['untip']],
      ['see what you know of the tile beside', ['tile', 1], ['press', '#tcard [data-act="tileinfo"]']],
      ['close what you know', ['press', X]],
      ['walk to the tile beside', ['tile', 1], ['press', '#tcard .act', 'Go']],
      ['make camp from the dock', ['press', '.dock .verb', 'Make camp']],
      ['close the camp made', ['press', X]],
      ['open Make to build', ['press', '[data-open="make"]']],
      ['build', ['press?', '#sideBody [data-verb]:not([disabled])', 'Build a|Pitch the']],
      ['close the build', ['press?', X]],
      ['drag the map', ['drag', -150, 60]],
      ['zoom in', ['zoom', 1]],
      ['zoom out', ['zoom', -1]],
      ['sit still', ['pause', 5000]],
    ],
  },
  {
    // A tile picked on a panned map leaves the camera where it is, and putting it away does too; one under the drawer
    // moves it only enough to clear it. On the desktop the middle of the map lies under the tile sheet, so only the
    // first tap, beside the player, is in the clear there.
    scene: 'pan',
    scenario: null,
    steps: [
      ['drag the player toward the edge', ['drag', -150, 60]],
      ['tap a tile left of the middle', ['spot', -3]],
      ['put its card away', ['press?', '#tcard [data-act="closetrip"]'], ['press?', X]],
      ['tap a tile right of the middle', ['spot', 1]],
      ['close its sheet', ['press', X]],
      ['tap a tile further right', ['spot', 3]],
      ['close that sheet', ['press', X]],
    ],
  },
  {
    // A walk by key puts the picked tile and its sheet away, so the camera only follows the walker.
    scene: 'walkaway',
    scenario: null,
    desktop: true,
    steps: [
      ['pick a tile and open its sheet', ['tile', 3]],
      ['walk a step away', ['key', 's']],
      ['and another', ['key', 's']],
      ['and a third', ['key', 's'], ['until', '!window.ui.S.busy && !window.ui.S.selected && !window.ui.S.drawer']],
    ],
  },
  {
    // A refused walk changes nothing: west of the camp, a step on, the mountains are in the way.
    scene: 'walkrefused',
    scenario: null,
    desktop: true,
    steps: [
      ['walk up to the mountains', ['key', 'a']],
      ['pick a tile beyond and open its sheet', ['tile', 3]],
      ['walk into them', ['key', 'a'], ['until', `window.ui.S.selected && window.ui.S.drawer?.kind === 'place'`]],
    ],
  },
  {
    // Every walk letter and every arrow, then the way back to the player: once walking the way the map was panned, once
    // walking away from it.
    scene: 'walkpan',
    scenario: null,
    desktop: true,
    steps: [
      ['S walks south', ['key', 's']],
      ['W walks back north', ['key', 'w']],
      ['D walks east', ['key', 'd']],
      ['A walks back west', ['key', 'a']],
      ['the left arrow pans', ['hold', 'ArrowLeft', 300]],
      ['the up arrow pans', ['hold', 'ArrowUp', 300]],
      ['the down arrow pans', ['hold', 'ArrowDown', 700]],
      ['the right arrow pans', ['hold', 'ArrowRight', 900]],
      ['a walk the way the map was panned', ['key', 'd'], ['until', '!window.ui.S.busy && !window.ui.map.panned()']],
      ['the right arrow pans away', ['hold', 'ArrowRight', 900]],
      ['a walk the other way', ['key', 'a'], ['until', '!window.ui.S.busy && !window.ui.map.panned()']],
    ],
  },
  {
    scene: 'keys',
    desktop: true,
    steps: [
      ['B opens Body', ['key', 'b']],
      ['Escape closes it', ['key', 'Escape']],
      ['I opens Pack', ['key', 'i']],
      ['I closes it', ['key', 'i']],
      ['M opens Make', ['key', 'm']],
      ['M closes it', ['key', 'm']],
      ['J opens the Journal', ['key', 'j']],
      ['J closes it', ['key', 'j']],
      ['Ctrl+S opens Save', ['key', 'Ctrl+s']],
      ['Escape closes it again', ['key', 'Escape']],
      ['X opens Here', ['key', 'x']],
      ['X closes it', ['key', 'x']],
      ['F opens the fire', ['key', 'f']],
      ['Escape closes the fire', ['key', 'Escape']],
      ['Sleep in the dock names Z in its tip', ['tip', '.dock .verb[data-open="time:sleep"]']],
      ['put the tip away', ['untip']],
      ['Z chooses a sleep', ['key', 'z']],
      ['Escape closes that', ['key', 'Escape']],
      ['G opens Forage', ['key', 'g']],
      ['K keeps walking', ['key', 'k']],
      ['Escape goes back to the choice', ['key', 'Escape']],
      ['Escape closes Forage', ['key', 'Escape']],
      ['Wait names Space in its tip', ['tip', '.dock .verb.small[data-verb]']],
      ['Save names its chord in its tip', ['tip', '[data-open="save"]']],
      ['put that tip away', ['untip']],
      ['Space waits', ['key', ' ']],
      ['Escape closes that wait', ['key', 'Escape']],
      [
        'Escape stops a hunt',
        ['press', '.dock .verb', 'Hunt small game'],
        ['press', '#sideBody [data-run-mins]'],
        ['key', 'Escape'],
        ['timed'],
      ],
      ['Escape closes the hunt', ['key', 'Escape']],
      ['D walks', ['key', 'd']],
      ['Enter walks the trip shown', ['tile', 1], ['key', 'Enter']],
    ],
  },
  {
    scene: 'firekeys',
    scenario: 'nightfire',
    desktop: true,
    steps: [
      ['F opens the fire', ['key', 'f']],
      ['1 adds the first fuel', ['key', '1']],
      ['Escape closes the fire', ['key', 'Escape']],
    ],
  },
  {
    scene: 'supplied',
    steps: [
      ['open Items', ['press', '.dock .verb', 'Items']],
      ['take firewood', ['press', '#sideBody [data-verb]', 'Take']],
      ['close Items', ['press?', X]],
      ['open Camp', ['press', '[data-open="camp"]']],
      ['choose what to improve with', ['press?', '#sideBody [data-act="improvewith"]']],
      ['improve the shelter', ['press', '#sideBody [data-verb]', 'Improve']],
      ['close Camp', ['press?', X]],
      ['open the fire', ['press', '[data-open="fire"]']],
      ['strike', ['set', 'window.ui.S.strikeMs = 0'], ['press', '#fpActs .fp-strike']],
      ['close the fire', ['press', '#firepop [data-act="close"]']],
      ['open Make', ['press', '[data-open="make"]']],
      ['pick the staff', ['press', '[data-open="recipe:staff"]']],
      ['make it', ['press', '#sideBody .row .act[data-verb]']],
      ['back to making', ['press?', '#sideBody [data-act="back"]']],
      ['close the work', ['press?', X]],
      ['close Make', ['press?', X]],
    ],
  },
  {
    scene: 'fed',
    steps: [
      ['open Pack', ['press', '[data-open="pack"]']],
      ['open the berries', ['press', '#sideBody [data-key="r:Berries"]']],
      ['eat', ['press', '#sideBody .item-open [data-verb]']],
      ['close the meal', ['press?', X]],
      ['open Pack again', ['press', '[data-open="pack"]']],
      ['open the tinder', ['press', '#sideBody [data-act="item"]', '[Tt]inder']],
      ['put it down', ['press', '#sideBody .item-open [data-verb]', 'Put down']],
      ['close Pack', ['press?', X]],
      ['drink', ['press', '.dock .verb', 'Drink']],
      // Last, as it ends the run: a new game, its confirm awake only after a moment.
      ['open Save', ['press', '[data-open="save"]']],
      ['ask for a new game', ['press', '#sideBody [data-act="new"]']],
      // The new game's seed is random: the same one each time, so a double press is compared with a single one.
      [
        'start it',
        ['pause', 800],
        ['set', 'Math.random = () => 0.5'],
        ['press', '#veil [data-act="newsure"]'],
        ['until', 'window.ui.S.view.minute === 0'],
      ],
    ],
  },
  {
    scene: 'nightfire',
    steps: [
      ['open the fire', ['press', '[data-open="fire"]']],
      ['add fuel', ['press', '#fpLeft .fp-fuel:not(.cold)']],
      ['melt snow', ['press?', '#firepop [data-verb]', 'Melt']],
      ['stop the melting', ['press?', '#firepop [data-verb]', '[Ss]top']],
      ['close the fire', ['press', '#firepop [data-act="close"]']],
      ['open Sleep', ['press', '.dock [data-open="time:sleep"]']],
      // What changed while you slept or washed is a dialog over the panel of what is under way: answered first, then the panel put away.
      ['sleep', ['press', '#sideBody [data-run-mins]']],
      ['see what changed', ['press?', '#veil [data-act="continue"]']],
      ['close the sleep', ['press?', X]],
      ['open Body', ['press', '[data-open="body"]']],
      ['wash', ['press?', '#sideBody [data-verb]', 'Wash']],
      ['see what changed after', ['press?', '#veil [data-act="continue"]']],
      ['close the wash', ['press?', X]],
    ],
  },
  // The light going and gone, with no fire: the map looked over in the dark.
  ...['dusk', 'freezing'].map((scene) => ({
    scene,
    steps: [
      ['sit still', ['pause', 3000]],
      ['tap the tile beside', ['tile', 1]],
      ['zoom in', ['zoom', 1]],
      ['drag the map', ['drag', 60, 30]],
    ],
  })),
  {
    scene: 'fight',
    steps: [
      ['advance', ['press', '.dock .verb', 'Advance']],
      ['advance again', ['press', '.dock .verb', 'Advance']],
      ['step on the grid', ['grid']],
      ['tap the vitals', ['press?', '[data-sheet]']],
      ['close what they opened', ['press?', X]],
    ],
  },
];

/** The first shown element `sel` finds whose text matches `text`, scrolled into its scroller's view: its centre and what
 *  covers it there, null when a tap there reaches it; or null when there is none. */
const findAt = (
  sel,
  text,
) => `(() => { const re = ${JSON.stringify(text ?? '')} ? new RegExp(${JSON.stringify(text ?? '')}) : null;
  const e = [...document.querySelectorAll(${JSON.stringify(sel)})].find(e => e.getClientRects().length && !e.disabled && (!re || re.test(e.textContent.trim())));
  if (!e) return null; e.scrollIntoView({ block: 'nearest', inline: 'nearest' }); const r = e.getBoundingClientRect(), x = r.left + r.width / 2, y = r.top + r.height / 2;
  const hit = document.elementFromPoint(x, y), name = n => n.id ? '#' + n.id : n.nodeName.toLowerCase() + (n.classList[0] ? '.' + n.classList[0] : '');
  return [x, y, !hit || e.contains(hit) ? null : name(hit)]; })()`;
const TILE = (
  n,
) => `(() => { const v = window.ui.S.view, open = d => v.walk.find(w => !w.refused && w.dir === d), w = open('east') ?? open('west');
  const d = w ? { east: 1, west: -1 }[w.dir] : 0, a = window.ui.map.screenOf(v.place.x + d * ${n}, v.place.y), m = document.getElementById('world').getBoundingClientRect();
  return [m.left + a.x + a.size / 2, m.top + a.y + a.size / 2]; })()`;
/** The middle of the tile n east of the one drawn at the map's middle, wherever the player is. */
const SPOT = (
  n,
) => `(() => { const m = document.getElementById('world').getBoundingClientRect(), o = window.ui.map.screenOf(0, 0);
  const x = Math.floor((m.width / 2 - o.x) / o.size) + ${n}, y = Math.floor((m.height / 2 - o.y) / o.size), a = window.ui.map.screenOf(x, y);
  return [m.left + a.x + a.size / 2, m.top + a.y + a.size / 2]; })()`;
/** What the page offers now, as unpressed() counts it and RECORDER names a press: each verb kind not refused, each drawer
 *  a button opens, each other control shown and enabled, a tap,
 *  a drag and a zoom of the map while nothing holds the page, and with a keyboard each key that does something now. */
const OFFERED = `(() => { const S = window.ui.S, v = S.view, shown = e => e && e.getClientRects().length > 0 && !e.disabled && !e.hidden;
  const all = sel => [...document.querySelectorAll(sel)].filter(shown), some = (sel, what) => all(sel).length ? [what] : [];
  const out = [...window.ui.allVerbs().filter(x => !x.refused).map(x => 'verb:' + x.kind), ...(v.combat?.actions ?? []).filter(x => !x.refused).map(x => 'verb:' + x.kind),
    ...all('[data-open]').map(e => 'open:' + e.dataset.open.replace(/:.*/, '')), ...all('[data-act]').map(e => 'act:' + e.dataset.act),
    ...some('[data-mins]', 'pick:minutes'), ...some('[data-focus]', 'pick:focus'), ...some('[data-sheet]', 'act:vitals'), ...some('[data-tip]', 'tip')];
  const veil = document.getElementById('veil').hidden ? null : 'veil', pop = !document.getElementById('firepop').hidden;
  if (!S.busy && !veil && !pop && !S.drawer && !v.combat && shown(document.getElementById('world'))) out.push('map:tap', 'gesture:drag', 'gesture:zoom');
  if (navigator.maxTouchPoints <= 1 && !veil) {
    if (!S.busy && !v.combat) out.push('key:b', 'key:i', 'key:m', 'key:j', 'key:ctrl+s', 'key:x', 'key:f', 'key:space', 'key:walk');
    if (!S.drawer && !v.combat) out.push('key:arrow');
    if (S.drawer || S.trip || S.busy) out.push('key:escape');
    if (!S.busy && !v.combat && v.forage) out.push('key:g');
    if (!S.busy && S.drawer?.kind === 'forage') out.push('key:k');
    if (!S.busy && S.trip) out.push('key:enter');
    if (!S.busy && pop && v.fire?.burning) out.push('key:digit');
    if (!S.busy && !v.combat && v.tile.some(x => x.kind === 'sleep')) out.push('key:z');
  }
  return out; })()`;

/** A press's input stamped with the time it happened, in CDP's seconds: the second of a double press 120 ms after the
 *  first, as a mouse or a touch screen stamps it, however long a busy page takes to handle either. */
const DOUBLE_GAP_MS = 120;
const stamps = () => {
  const t0 = Date.now();
  return (n) => ({ timestamp: (n === 1 ? Date.now() : t0 + DOUBLE_GAP_MS) / 1000 });
};

/** A click, or a finger's tap on a phone, at a point in the window: real input, as the layout shift standard needs.
 *  `twice` presses again at the same point 120 ms later, as a double click or a double tap does. */
async function press(cdp, x, y, touch, twice = false) {
  const at = stamps();
  for (let n = 1; n <= (twice ? 2 : 1); n++) {
    if (n === 2) await new Promise((r) => setTimeout(r, DOUBLE_GAP_MS));
    if (touch) {
      const pt = [{ x, y, radiusX: 4, radiusY: 4, force: 1, id: 1 }];
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: pt, ...at(n) });
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [], ...at(n) });
    } else
      for (const type of ['mousePressed', 'mouseReleased'])
        await cdp.send('Input.dispatchMouseEvent', { type, x, y, button: 'left', clickCount: n, ...at(n) });
  }
  await new Promise((r) => setTimeout(r, 400));
}

async function move(cdp, m, touch, twice = false) {
  const [kind, a, b] = m;
  if (kind === 'tile') return press(cdp, ...(await cdp.evaluate(TILE(a))), touch, twice);
  if (kind === 'spot') return press(cdp, ...(await cdp.evaluate(SPOT(a))), touch, twice);
  if (kind === 'press' || kind === 'press?') {
    const at = await cdp.evaluate(findAt(a, b));
    if (!at) {
      if (kind === 'press?') return;
      throw new Error(`nothing to press at ${a}${b ? ` matching /${b}/` : ''}`);
    }
    if (at[2]) throw new Error(`${a}${b ? ` (${b})` : ''} is covered by ${at[2]} where it would be tapped`);
    return press(cdp, at[0], at[1], touch, twice);
  }
  if (kind === 'tip') {
    const at = await cdp.evaluate(findAt(a));
    if (touch) return tap(cdp, at[0], at[1]);
    await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: at[0], y: at[1] });
    return new Promise((r) => setTimeout(r, 600));
  }
  if (kind === 'untip') {
    if (!touch) {
      await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: 2, y: 2 });
      return new Promise((r) => setTimeout(r, 400));
    }
    const [x, y] = await cdp.evaluate(
      `(() => { const r = document.getElementById('world').getBoundingClientRect(); return [r.left + 30, r.bottom - 30]; })()`,
    );
    return tap(cdp, x, y);
  }
  if (kind === 'hold') {
    await holdKey(cdp, a, b);
    return new Promise((r) => setTimeout(r, 400));
  }
  if (kind === 'key') {
    const at = stamps(),
      ctrl = a.startsWith('Ctrl+'),
      key = a.replace('Ctrl+', ''),
      code =
        key === ' '
          ? 'Space'
          : /^[0-9]$/.test(key)
            ? `Digit${key}`
            : key.length === 1
              ? `Key${key.toUpperCase()}`
              : key;
    for (let n = 1; n <= (twice ? 2 : 1); n++) {
      if (n === 2) await new Promise((r) => setTimeout(r, DOUBLE_GAP_MS));
      for (const type of ['keyDown', 'keyUp'])
        await cdp.send('Input.dispatchKeyEvent', {
          type,
          key,
          code,
          ...(ctrl ? { modifiers: 2 } : key.length === 1 ? { text: key } : {}),
          ...at(n),
        });
    }
    return new Promise((r) => setTimeout(r, 400));
  }
  if (kind === 'grid') {
    // a cell of the fight grid, a little above the middle of what the grid canvas shows, or else nearest it uncovered
    const [x, y] =
      await cdp.evaluate(`(() => { const g = document.getElementById('grid'), r = g.getBoundingClientRect(), at = [];
      for (let i = 1; i < 10; i++) for (let j = 1; j < 10; j++) at.push([r.left + r.width * i / 10, r.top + r.height * j / 10]);
      at.sort(([a, b], [c, d]) => Math.hypot(a - r.left - r.width / 2, b - r.top - r.height * 0.4) - Math.hypot(c - r.left - r.width / 2, d - r.top - r.height * 0.4));
      return at.find(([x, y]) => document.elementFromPoint(x, y) === g) ?? at[0]; })()`);
    return press(cdp, x, y, touch, twice);
  }
  if (kind === 'drag' || kind === 'zoom') {
    const [cx, cy] = await cdp.evaluate(
      `(() => { const r = document.getElementById('world').getBoundingClientRect(); return [r.left + r.width / 2, r.top + r.height / 3]; })()`,
    );
    const steps = 8,
      wait = () => new Promise((r) => setTimeout(r, 16));
    if (kind === 'zoom' && !touch)
      await cdp.send('Input.dispatchMouseEvent', { type: 'mouseWheel', x: cx, y: cy, deltaX: 0, deltaY: -120 * a });
    else if (kind === 'drag' && !touch) {
      await cdp.send('Input.dispatchMouseEvent', {
        type: 'mousePressed',
        x: cx,
        y: cy,
        button: 'left',
        buttons: 1,
        clickCount: 1,
      });
      for (let i = 1; i <= steps; i++) {
        await cdp.send('Input.dispatchMouseEvent', {
          type: 'mouseMoved',
          x: cx + (a * i) / steps,
          y: cy + (b * i) / steps,
          button: 'left',
          buttons: 1,
        });
        await wait();
      }
      await cdp.send('Input.dispatchMouseEvent', {
        type: 'mouseReleased',
        x: cx + a,
        y: cy + b,
        button: 'left',
        buttons: 0,
        clickCount: 1,
      });
    } else {
      // a finger, or two apart: moving apart zooms in, together zooms out
      const at = (i) =>
        kind === 'drag'
          ? [{ x: cx + (a * i) / steps, y: cy + (b * i) / steps, id: 1 }]
          : [-1, 1].map((s, id) => ({
              x: cx + s * (40 + (a > 0 ? (40 * i) / steps : 40 * (1 - i / steps))),
              y: cy,
              id,
            }));
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(0) });
      for (let i = 1; i <= steps; i++) {
        await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: at(i) });
        await wait();
      }
      await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    }
    return new Promise((r) => setTimeout(r, 600));
  }
  if (kind === 'pause') return new Promise((r) => setTimeout(r, a));
  // Until the page shows what the step waits for, such as a new game, which keeps the page no busier while it comes.
  if (kind === 'until') {
    for (let i = 0; i < 600; i++) {
      if (await cdp.evaluate(`!!(${a})`)) return;
      await new Promise((r) => setTimeout(r, 100));
    }
    throw new Error(`never: ${a}`);
  }
  // The step ends where the wall clock had got to when its stop landed: --twice does not compare the minutes it took.
  if (kind === 'timed') return;
  if (kind === 'set') return cdp.evaluate(`(${a}, true)`);
  throw new Error(`no move ${kind}`);
}

/** Plays every scene on the desktop and each phone and measures each step; prints the red, writes the report. */
async function steady(cdp) {
  const report = opt('--report', null),
    only = opt('--viewport', null),
    scene = opt('--scene', null),
    twice = args.includes('--twice');
  const problems = [],
    runs = [],
    offered = [],
    presses = [];
  // A step's measures and what it left the page in are kept by its name.
  for (const sc of SCENES) {
    const named = sc.steps.map(([l]) => l),
      twin = named.find((l, i) => named.indexOf(l) !== i);
    if (twin) throw new Error(`${sc.scene}: two steps named "${twin}"`);
  }
  if (report) fs.mkdirSync(report, { recursive: true });
  const { identifier } = (await cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: RECORDER })).result;
  // The save drawer's buttons are pressed too: a download goes nowhere, and a file chooser is not opened.
  await cdp.send('Page.setDownloadBehavior', { behavior: 'deny' });
  await cdp.send('Page.setInterceptFileChooserDialog', { enabled: true });
  for (const [w, h, , touch] of [DESKTOP, ...SCREENS]) {
    const viewport = `${w}x${h}`;
    if (only && only !== viewport) continue;
    const run = { viewport: `${w}×${h}${touch ? ' (touch)' : ''}`, scenes: [] };
    for (const sc of SCENES.filter((s) => !(s.desktop && touch) && (!scene || s.scene === scene))) {
      const load = async () => {
        await size(cdp, w, h, touch);
        const scenario = 'scenario' in sc ? sc.scenario : sc.scene === 'start' || sc.scene === 'keys' ? null : sc.scene;
        await goto(cdp, `${url}?seed=${seed}${scenario ? `&scenario=${scenario}` : ''}`);
      };
      const quiet = async () => {
        await cdp.evaluate(page.idle);
        await new Promise((r) => setTimeout(r, 1200));
      };
      const label = (l) => cdp.evaluate(`(window.__steady.step = ${JSON.stringify(l)}, true)`);
      // Once: every step measured, with what it left the page in.
      await load();
      const shots = {},
        broke = {},
        after = {};
      const settle = async (name) => {
        await quiet();
        offered.push(...(await cdp.evaluate(OFFERED)).map((what) => ({ what, where: sc.scene, step: name })));
        after[name] = await cdp.evaluate(SNAPSHOT);
        if (!report) return;
        const file = `${viewport}-${sc.scene}-${Object.keys(shots).length}.png`;
        fs.writeFileSync(
          path.join(report, file),
          Buffer.from((await cdp.send('Page.captureScreenshot', { format: 'png' })).result.data, 'base64'),
        );
        shots[name] = file;
      };
      await settle('load');
      for (const [l, ...moves] of sc.steps) {
        await label(l);
        try {
          for (const m of moves) await move(cdp, m, touch);
        } catch (e) {
          broke[l] = e.message;
          break;
        }
        await settle(l);
      }
      const rec = await cdp.evaluate('window.__steady');
      presses.push(...rec.presses);
      const m = measure(rec);
      for (const [l, why] of Object.entries(broke))
        m.steps.push({
          step: l,
          counted: 0,
          exempt: 0,
          shifts: [],
          boxes: [],
          camera: '',
          problems: [`could not play: ${why}`],
        });
      for (const st of m.steps) st.shot = shots[st.step];
      // Twice: each step that presses, with every press doubled, must leave the page as once did. After one that does
      // not, the scene is played again once up to it, so the steps after it start where they did.
      if (twice) {
        const played = sc.steps.filter(([l]) => after[l]),
          pressing = (moves) =>
            moves.some(
              ([k, a]) =>
                ['tile', 'spot', 'press', 'press?', 'key', 'grid'].includes(k) &&
                !(k === 'key' && keyName({ key: a }) === 'walk'),
            ); // two taps of a walk letter walk two steps
        const replay = async (upTo) => {
          await load();
          for (const [l, ...moves] of played.slice(0, upTo)) {
            await label(l);
            for (const mv of moves) await move(cdp, mv, touch);
            await quiet();
          }
        };
        await load();
        for (let i = 0; i < played.length; i++) {
          const [l, ...moves] = played[i],
            doubled = pressing(moves),
            st = m.steps.find((x) => x.step === l);
          await label(l);
          let diff;
          const from = (await cdp.evaluate(SNAPSHOT)).minute,
            onceFrom = after[i ? played[i - 1][0] : 'load'].minute;
          try {
            for (const mv of moves) await move(cdp, mv, touch, doubled);
            await quiet();
            diff = doubled
              ? twiceDiff(
                  after[l],
                  await cdp.evaluate(SNAPSHOT),
                  moves.some(([k]) => k === 'timed') ? null : { once: onceFrom, twice: from },
                )
              : [];
          } catch (e) {
            diff = [`could not play: ${e.message}`];
          }
          if (st && doubled) st.twice = true;
          if (!diff.length) continue;
          if (st) st.problems.push(...diff.map((d) => `pressed twice: ${d}`));
          await replay(i + 1);
        }
      }
      run.scenes.push({ scene: sc.scene, score: m.score, steps: m.steps });
      console.log(`  ${viewport} ${sc.scene}: layout shift ${m.score.toFixed(3)}`);
      for (const st of m.steps)
        for (const p of st.problems) {
          console.error(`    ${st.step}: ${p}`);
          problems.push(`${viewport} ${sc.scene} ${st.step}: ${p}`);
        }
    }
    runs.push(run);
  }
  await cdp.send('Page.removeScriptToEvaluateOnNewDocument', { identifier });
  const missing = scene ? [] : unpressed(offered, presses); // one scene does not offer the whole game
  if (missing.length) {
    console.error(`  never pressed: ${missing.join(', ')}`);
    problems.push(`never pressed: ${missing.join(', ')}`);
  }
  if (report) {
    fs.writeFileSync(path.join(report, 'index.html'), reportHtml(runs, { unpressed: missing }));
    fs.writeFileSync(path.join(report, 'results.json'), JSON.stringify({ runs, offered, presses })); // for --merge, when viewports run apart
    console.log(`  report: ${path.join(report, 'index.html')}`);
  }
  return problems;
}

// ---- modes ----

const { url } = await serve(root);
const cdp = await launch();
let failed = false;
try {
  if (args.includes('--run')) {
    await size(cdp, 1280, 860);
    console.log(`scripted run${replaying ? ', logged' : ''}`);
    await goto(cdp, `${url}?seed=${seed}${replaying ? '&log=1' : ''}`);
    await shot(cdp, 'run-01-start');
    await step(cdp, page.run(`v.kind === 'walk' && v.dir === 'east' && !v.refused`));
    await step(cdp, page.idle);
    await shot(cdp, 'run-02-walked-east');
    await step(cdp, page.run(`v.kind === 'walk' && v.dir === 'west' && !v.refused`));
    await step(cdp, page.idle);
    if (!(await cdp.evaluate(`window.ui.S.view.place.camp`))) throw new Error('walking back did not reach camp');
    // Forage for tinder and wood first: the starting pack holds three or four strikes' worth of tinder.
    await step(cdp, page.run(FORAGE));
    await step(cdp, page.idle);
    await shot(cdp, 'run-03-foraged');
    await step(cdp, page.open('fire'));
    await shot(cdp, 'run-04-fire-odds');
    let lit = false;
    for (let round = 0; round < 4 && !lit; round++) {
      lit = await step(cdp, 'strike').catch((e) => {
        if (/not enough/.test(e.message)) return false;
        throw e;
      });
      if (!lit) {
        await step(cdp, page.run(FORAGE));
        await step(cdp, page.idle);
      }
    }
    if (!lit) throw new Error('the fire never caught');
    await shot(cdp, 'run-05-fire-lit');
    // Wood for a staff: forage until the recipe can start.
    let tries = 0;
    for (
      ;
      tries < 8 && (await cdp.evaluate(`window.ui.allVerbs().find(v => v.make?.recipe === 'staff').refused != null`));
      tries++
    ) {
      await step(cdp, page.run(FORAGE));
      await step(cdp, page.idle);
    }
    const refusal = await cdp.evaluate(`window.ui.allVerbs().find(v => v.make?.recipe === 'staff').refused`);
    if (refusal) throw new Error(`after ${tries} more forages the staff is still refused: ${refusal}`);
    await step(cdp, `(window.ui.S.makeSel = 'staff', window.ui.openDrawer({ kind: 'make' }), true)`);
    await shot(cdp, 'run-06-make-staff');
    await step(cdp, page.run(`v.make?.recipe === 'staff'`));
    await step(cdp, page.idle);
    await shot(cdp, 'run-07-made');
    const before = await cdp.evaluate(
      `({ minute: window.ui.S.view.minute, gear: window.ui.S.view.pack.gear.map(g => g.kind) })`,
    );
    await step(cdp, `window.ui.doSave().then(() => true)`);
    await shot(cdp, 'run-08-saved');
    await step(cdp, page.run(`v.kind === 'wait'`));
    await step(cdp, page.idle);
    await step(cdp, `window.ui.doLoad().then(() => true)`);
    await shot(cdp, 'run-09-loaded');
    const after = await cdp.evaluate(
      `({ minute: window.ui.S.view.minute, gear: window.ui.S.view.pack.gear.map(g => g.kind) })`,
    );
    if (after.minute !== before.minute || JSON.stringify(after.gear) !== JSON.stringify(before.gear))
      throw new Error(`load did not restore the save: ${JSON.stringify(before)} vs ${JSON.stringify(after)}`);
    console.log(`  staff made: ${before.gear.includes('staff')}, save restored at minute ${after.minute}`);
    // What a call costs through the worker, as the page pays it, with the view's JSON and the messaging.
    const ms = await cdp.evaluate(`(async () => {
      const c = window.ui.client, t = () => performance.now();
      let t0 = t(); let v = await c.view(); const view = t() - t0;
      const wait = v.tile.find(x => x.kind === 'wait');
      await c.act({ verb: wait.id });
      t0 = t(); v = await c.act({ advance: wait.minutes }); const waited = t() - t0;
      window.ui.S.view = v; window.ui.render();
      return { view: Math.round(view), wait: Math.round(waited) };
    })()`);
    console.log(`  worker round trip: view ${ms.view} ms, a wait ${ms.wait} ms`);
    if (replaying) {
      // Finish the timing's wait first: the host saves only between verbs.
      await cdp.evaluate(`window.ui.client.act({ stop: true }).then(() => true)`);
      await step(cdp, `(window.ui.log.mark(), true)`);
      await shot(cdp, 'run-10-logged');
      const record = await cdp.evaluate(`JSON.stringify(window.ui.log.toJSON())`);
      const end = await cdp.evaluate(`window.ui.client.save().then(b => new TextDecoder().decode(b))`);
      const n = JSON.parse(record).entries.length;
      await goto(cdp, `${url}?seed=${seed + 1}`); // a fresh page, unlogged, on another world
      const again = await cdp.evaluate(`(async () => {
        const [{ replay }, { createClient }] = await Promise.all([import('./playtest.js'), import('./client.js')]);
        const fresh = createClient(); // its own host: verb ids count views from the host's first
        await replay(${record}, fresh);
        return new TextDecoder().decode(await fresh.save());
      })()`);
      if (again !== end) throw new Error(`the replay of ${n} logged entries did not reach the same world`);
      console.log(`  replayed ${n} logged entries (${Math.round(record.length / 1024)} KB): the same world`);
    }
    await deadKeysCheck(cdp);
  }
  if (args.includes('--observe')) {
    // Observer mode: no player, the whole map, time at a rate, spawn and inspect.
    await size(cdp, 1280, 860);
    console.log('observer');
    await cdp.send('Page.navigate', { url: `${url}observe.html?seed=${seed}&npcs=3` });
    for (let i = 0; i < 300; i++) {
      await new Promise((r) => setTimeout(r, 100));
      try {
        if (await cdp.evaluate(`!!(window.obs && window.obs.ready)`)) break;
      } catch {}
    }
    await cdp.evaluate(`window.obs.ready.then(() => true)`);
    const O = 'window.obs.S';
    const npcs = await cdp.evaluate(`${O}.view.actors.filter(a => a.kind === 'npc').length`);
    if (npcs !== 3) throw new Error(`?npcs=3 spawned ${npcs}`);
    await new Promise((r) => setTimeout(r, 800));
    await shot(cdp, 'observe-01-valley');
    // Six real seconds at an hour a second.
    const m0 = await cdp.evaluate(`${O}.view.minute`);
    await cdp.evaluate(`(document.getElementById('play').click(), true)`);
    await new Promise((r) => setTimeout(r, 6000));
    const run = await cdp.evaluate(
      `({ minute: ${O}.view.minute, achieved: document.getElementById('achieved').textContent })`,
    );
    await cdp.evaluate(`(document.getElementById('play').click(), true)`);
    console.log(`  6 s at 60 min/s ran ${run.minute - m0} game minutes (${run.achieved})`);
    if (run.minute - m0 < 60) throw new Error('time barely moved');
    // In close on the camp: the painted ground, the people, the inspector.
    await cdp.evaluate(`(${O}.cam = { x: ${O}.map.campX + 0.5, y: ${O}.map.campY + 0.5, scale: 64 }, true)`);
    await new Promise((r) => setTimeout(r, 2500)); // the chunks bake over a few frames
    await shot(cdp, 'observe-02-camp');
    // Spawn one more person by the camp through the tool, as a click would.
    const spawned = await cdp.evaluate(`(async () => {
      const S = ${O}, before = S.view.actors.filter(a => a.kind === 'npc').length;
      document.querySelector('[data-spawn="npc"]').click();
      const r = document.getElementById('world').getBoundingClientRect();
      const ev = (type, x, y) => document.getElementById('world').dispatchEvent(new PointerEvent(type, { clientX: x, clientY: y, bubbles: true, pointerId: 1 }));
      ev('pointerdown', r.left + r.width / 2, r.top + r.height / 2); ev('pointerup', r.left + r.width / 2, r.top + r.height / 2);
      for (let i = 0; i < 50 && S.view.actors.filter(a => a.kind === 'npc').length === before; i++) await new Promise(r => setTimeout(r, 100));
      for (let i = 0; i < 50 && !S.inspected; i++) await new Promise(r => setTimeout(r, 100));
      return { npcs: S.view.actors.filter(a => a.kind === 'npc').length - before, inspected: S.inspected?.place, people: S.inspected?.actors.length };
    })()`);
    console.log(`  spawned ${spawned.npcs}, inspected ${spawned.inspected} with ${spawned.people} there`);
    if (spawned.npcs !== 1 || !spawned.inspected)
      throw new Error(`spawn or inspect failed: ${JSON.stringify(spawned)}`);
    await shot(cdp, 'observe-03-spawned');
    // Inspect a person who has been living a while, since the one just spawned has not yet decided: the priorities panel.
    const looked = await cdp.evaluate(`(async () => {
      const S = ${O}, a = S.view.actors.find(a => a.kind === 'npc' && a.id !== S.inspected?.actors[0]?.id) ?? S.view.actors.find(a => a.kind === 'npc');
      S.cam = { x: a.x + 0.5, y: a.y + 0.5, scale: 64 };
      await new Promise(r => setTimeout(r, 300));
      const r = document.getElementById('world').getBoundingClientRect();
      const ev = (type) => document.getElementById('world').dispatchEvent(new PointerEvent(type, { clientX: r.left + r.width / 2, clientY: r.top + r.height / 2, bubbles: true, pointerId: 1 }));
      ev('pointerdown'); ev('pointerup');
      for (let i = 0; i < 50 && !(S.inspected && S.inspected.x === a.x && S.inspected.y === a.y); i++) await new Promise(r => setTimeout(r, 100));
      await new Promise(r => setTimeout(r, 300));
      const rows = [...document.querySelectorAll('#inspector .actor li')].map(li => li.textContent)
        .filter(t => /^(Warmth|Food|Water|Rest): /.test(t));
      return { name: a.name, rows };
    })()`);
    console.log(`  inspected ${looked.name}: ${looked.rows.join(' | ')}`);
    if (looked.rows.length < 4 || looked.rows.some((t) => /: undecided\b/.test(t)))
      throw new Error(`the priorities panel shows no priorities: ${JSON.stringify(looked.rows)}`);
    await shot(cdp, 'observe-04-priorities');
    // What a call costs through the worker, as the page pays it, with the view's JSON and the messaging.
    const ms = await cdp.evaluate(`(async () => {
      const c = window.obs.client, t = () => performance.now();
      let t0 = t(); await c.advance(1); const minute = t() - t0;
      t0 = t(); await c.advance(60); const hour = t() - t0;
      t0 = t(); await c.inspect(${O}.map.campX, ${O}.map.campY); const look = t() - t0;
      t0 = t(); const m = await c.map(); const map = t() - t0;
      return { minute: Math.round(minute), hour: Math.round(hour), inspect: Math.round(look), map: Math.round(map),
        kb: Math.round(JSON.stringify(m).length / 1024) };
    })()`);
    console.log(
      `  worker round trip: a minute ${ms.minute} ms, an hour ${ms.hour} ms, inspect ${ms.inspect} ms, the map ${ms.map} ms (${ms.kb} KB)`,
    );
    // The map is the player's: its ravines and cliffs draw here as on the player's page.
    const edge = await cdp.evaluate(`${O}.map.edges[0] ?? null`);
    if (!edge) throw new Error('the observer map has no ravines or cliffs');
    await cdp.evaluate(
      `(${O}.cam = { x: ${(edge.ax + edge.bx) / 2 + 0.5}, y: ${(edge.ay + edge.by) / 2 + 0.5}, scale: 48 }, true)`,
    );
    await new Promise((r) => setTimeout(r, 2500));
    await shot(cdp, 'observe-05-ravine');
  }
  if (args.includes('--band-follow')) {
    console.log("the band's follow");
    for (const p of await bandFollow(cdp)) {
      console.error(`  ${p}`);
      failed = true;
    }
  }
  if (args.includes('--band-menu')) {
    console.log("the band's tile menu");
    for (const p of await bandMenu(cdp)) {
      console.error(`  ${p}`);
      failed = true;
    }
  }
  if (args.includes('--drawer-held')) {
    console.log('the drawer held still');
    for (const p of await drawerHeld(cdp)) {
      console.error(`  ${p}`);
      failed = true;
    }
  }
  if (args.includes('--idle')) {
    console.log('the idle clock');
    if ((await idleCheck(cdp)).length) failed = true;
  }
  if (args.includes('--walk-keys')) {
    console.log('walking and panning by key');
    if ((await walkKeysCheck(cdp)).length) failed = true;
  }
  if (args.includes('--steady')) {
    console.log('steadiness');
    if ((await steady(cdp)).length) failed = true;
  }
  const [shard, shards] = opt('--shard', '1/1').split('/').map(Number);
  if (!(shards >= 1 && shard >= 1 && shard <= shards))
    throw new Error(`--shard ${opt('--shard')}: want k/n, 1 <= k <= n`);
  // The taps are checked once, by the first shard.
  if (phone && shard === 1)
    for (const p of await phoneTaps(cdp)) {
      console.error(`  taps: ${p}`);
      failed = true;
    }
  const wanted = (
    args.includes('--all') ? Object.keys(STATES) : args.flatMap((a, i) => (a === '--shot' ? [args[i + 1]] : []))
  ).filter((_, i) => i % shards === shard - 1);
  for (const name of wanted) {
    const st = STATES[name];
    if (!st) throw new Error(`No state '${name}': ${Object.keys(STATES).join(', ')}`);
    for (const [w, h, suffix, touch] of phone && !st.desktop ? [DESKTOP, ...SCREENS] : [DESKTOP]) {
      await size(cdp, w, h, touch);
      if (st.start) await goto(cdp, url, { ready: false });
      else
        await goto(
          cdp,
          `${url}?seed=${seed}${st.scenario ? `&scenario=${st.scenario}` : ''}${st.query ? `&${st.query}` : ''}`,
        );
      for (const s of st.steps) await step(cdp, s);
      await shot(cdp, `${name}${suffix}`);
      if (suffix)
        for (const p of await cdp.evaluate(PHONE_LAYOUT)) {
          console.error(`  ${name}${suffix}: ${p}`);
          failed = true;
        }
    }
  }
} catch (e) {
  console.error('FAILED:', e.message);
  failed = true;
} finally {
  cdp.close();
}
for (const n of cdp.notes) console.log(`  ${n}`);
if (cdp.problems.length) {
  console.error('Console errors, and icons showing their names:');
  for (const p of cdp.problems) console.error(`  ${p}`);
  failed = true;
}
process.exit(failed ? 1 : 0);
