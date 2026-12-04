// PROTOTYPE (issue #612): bakes every scene in the page with the prototype baker, a tile at a time.
import { createBaker, textureNames, CELL, STUMPS } from './terrain-core.prototype.js';
import { scene, SEASONS, TERRAINS, COLUMNS, KINDS, STYLES, compareColumns, stumpColumns, W, H } from './scenes.js';

const LEVELS = { light: 0.35, half: 0.65, heavy: 1 };
const ZOOMS = [1, 2, 3];
const VIEWS = { stumps: 'Stumps 1-5', worked: 'Worked A/B/C', grazed: 'Grazed A/B/C', felled: 'Felled A/B/C', picked: 'Picked A/B/C', grid: 'Combinations' };
/** What each style draws, for the key. */
const NOTES = {
  worked: {
    A: 'Holes dug through the snow (or turned earth), the spoil heaped beside each; boot dimples or clods between.',
    B: 'Broad patches scraped back in strokes, all one way: snow thinned to streaks of earth, turf scuffed to soil.',
    C: 'Many small digging-stick pits, linked by the forager\'s wandering footpath.',
  },
  grazed: {
    A: 'Feeding craters pawed down to the plants, with a thrown rim. Bare ground cropped pale and bitten, droppings.',
    B: 'One even, crisp-edged patch: snow trampled flat and grey, or a cropped lawn. No individual marks.',
    C: 'Barely there: droppings, a few hoof dimples, browsed shrubs gone. The ground itself unchanged.',
  },
  felled: {
    A: 'Stumps, a trunk lying here and there, slash and pale chips strewn among them.',
    B: 'A clean clearing: stumps alone, each in a halo of chips. Open ground between.',
    C: 'Stumps alone, the ground scored where the trunks were dragged out.',
  },
  picked: {
    A: 'Stick-shaped hollows where deadwood was lifted out of the snow; pale flattened strips on bare ground.',
    B: 'A gatherer\'s round: round scuffs where pieces were lifted, a boot track wandering between them.',
    C: 'A swept floor: on bare ground plainer and smoother than round it; in snow, hardly a mark.',
  },
};
const q = new URLSearchParams(location.search);
const opts = { season: q.get('season') ?? 'winter', level: q.get('level') ?? 'heavy', zoom: Number(q.get('zoom') ?? 1), view: q.get('view') ?? 'stumps' };
/** Jack's picks on #612 (2026-12-03): the combinations view opens in these. */
const PICKED = { worked: 'C', grazed: 'B', felled: 'C', picked: 'B' };
for (const k of KINDS) opts[k] = q.get(k) ?? PICKED[k];
/** The kinds' styles, and the stumps: 1 and 2 mixed, Jack's pick. */
const styles = () => ({ ...Object.fromEntries(KINDS.map(k => [k, opts[k]])), stump: [1, 2] });

const textures = new Map();
function load(name) {
  if (textures.has(name)) return textures.get(name);
  const p = new Promise((ok, fail) => {
    const im = new Image();
    im.onload = () => {
      const c = document.createElement('canvas');
      c.width = im.width; c.height = im.height;
      const g = c.getContext('2d');
      g.drawImage(im, 0, 0);
      ok({ w: im.width, h: im.height, data: g.getImageData(0, 0, im.width, im.height).data });
    };
    im.onerror = () => fail(new Error(`missing texture ${name}`));
    im.src = `icons/${name}.png`;
  });
  textures.set(name, p);
  return p;
}

function segment(el, entries, key, after) {
  el.replaceChildren(...entries.map(([value, label]) => {
    const b = document.createElement('button');
    b.textContent = label;
    b.setAttribute('aria-pressed', String(opts[key] === value));
    b.onclick = () => {
      opts[key] = value;
      for (const o of el.children) o.setAttribute('aria-pressed', String(o === b));
      const u = new URL(location.href); u.searchParams.set(key, value); history.replaceState(null, '', u);
      after();
    };
    return b;
  }));
}

const el = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };

/** The proposed stumps drawn large beside a spruce, bare and in snow, each pixel a square. */
async function stumpKey(key) {
  const Z = 10, grounds = { bare: '#7f8a4e', snow: '#e3eaec' };
  const spruce = { bare: await load('terrain/sprites/spruce_m_summer'), snow: await load('terrain/sprites/spruce_m_winter') };
  const paint = (x, a, ox, oy) => {
    for (let j = 0; j < a.h; j++) for (let k = 0; k < a.w; k++) {
      const o = (j * a.w + k) * 4;
      if (!a.data[o + 3]) continue;
      x.fillStyle = `rgb(${a.data[o]},${a.data[o + 1]},${a.data[o + 2]})`;
      x.fillRect((ox + k) * Z, (oy + j) * Z, Z, Z);
    }
  };
  key.replaceChildren(el('div', { className: 'kind stumps' },
    el('h2', { textContent: 'Stumps: 1 and 2 mixed, and the five proposals, in the trees\' palette' }),
    el('p', { textContent: 'Each beside the spruce it was cut from, every pixel a square, on bare ground and in snow. Below, each on felled ground as the map draws it: click a tile to see it larger.' }),
    el('div', { className: 'stumprow' }, ...[{ name: '1 + 2 mixed', parts: [STUMPS[1], STUMPS[2], STUMPS[1]] },
      ...STUMPS.slice(1).map((s, i) => ({ name: `${i + 1}. ${s.name}`, parts: [s] }))].map(({ name, parts }) => el('figure', {},
      ...['bare', 'snow'].map(g => {
        const t = spruce[g], W = 1 + t.w + 1 + parts.reduce((n, s) => n + s[g].w + 1, 0) + 1, H = 1 + t.h + 1;
        const c = el('canvas', { width: W * Z, height: H * Z, className: 'big' }), x = c.getContext('2d');
        x.fillStyle = grounds[g]; x.fillRect(0, 0, c.width, c.height);
        paint(x, t, 1, 1);
        let ox = 1 + t.w + 2;
        for (const s of parts) { paint(x, s[g], ox, 1 + t.h - s[g].h); ox += s[g].w + 1; }
        return c;
      }),
      el('figcaption', { textContent: name }))))));
}

function buildKey() {
  const key = document.getElementById('key');
  if (opts.view === 'stumps') { document.getElementById('picks').hidden = true; stumpKey(key).catch(fail); return; }
  const kinds = opts.view === 'grid' ? KINDS : [opts.view];
  key.replaceChildren(...kinds.map(k => el('div', { className: 'kind' },
    el('h2', { textContent: k[0].toUpperCase() + k.slice(1) }),
    ...Object.entries(STYLES[k]).map(([s, name]) => el('p', { className: opts.view === 'grid' && opts[k] === s ? 'on' : '' },
      el('b', { textContent: `${s}. ${name}: ` }), NOTES[k][s])))));
  const picks = document.getElementById('picks');
  picks.hidden = opts.view !== 'grid';
  picks.replaceChildren(...KINDS.map(k => {
    const seg = el('span', { className: 'seg' });
    segment(seg, ['A', 'B', 'C'].map(s => [s, s]), k, () => { buildKey(); redraw(); });
    return el('label', {}, k[0].toUpperCase() + k.slice(1), seg);
  }));
}

let canvases = [];
function buildGrid() {
  const t = document.getElementById('grid'), columns = opts.view === 'grid' ? COLUMNS : opts.view === 'stumps' ? stumpColumns(STUMPS.map(s => s.name)) : compareColumns(opts.view);
  canvases = [];
  t.replaceChildren(el('tr', {}, el('th'), ...columns.map(c => el('th', { textContent: c.label }))));
  for (const terrain of TERRAINS) {
    const tr = el('tr', {}, el('th', { className: 'row', textContent: terrain[0].toUpperCase() + terrain.slice(1) }));
    for (const column of columns) {
      const c = el('canvas', { width: W * CELL, height: H * CELL, title: `${terrain}: ${column.label}` });
      c.onclick = () => enlarge(c);
      tr.append(el('td', {}, c));
      canvases.push({ c, terrain, column });
    }
    t.append(tr);
  }
  applyZoom();
}
function applyZoom() { for (const { c } of canvases) c.style.width = `${c.width * opts.zoom}px`; }

function enlarge(c) {
  const d = document.getElementById('big'), big = d.querySelector('canvas');
  big.width = c.width; big.height = c.height;
  big.getContext('2d').drawImage(c, 0, 0);
  const z = Math.max(1, Math.floor(Math.min(innerWidth * 0.94 / c.width, innerHeight * 0.85 / c.height)));
  big.style.width = `${c.width * z}px`;
  d.querySelector('p').textContent = `${c.title}. ${SEASONS[opts.season].label}, ${opts.level} use. Shown at ${z}x; one map pixel per square.`;
  big.onclick = () => d.close();
  d.showModal();
}

let run = 0;
async function render() {
  const mine = ++run, status = document.getElementById('status');
  const world = SEASONS[opts.season].world;
  status.textContent = 'Loading art…';
  const names = textureNames(world);
  const loaded = new Map(await Promise.all(names.map(async n => [n, await load(n)])));
  const tex = name => loaded.get(name) ?? (() => { throw new Error(`texture not loaded: ${name}`); })();
  for (let i = 0; i < canvases.length; i++) {
    if (mine !== run) return;
    status.textContent = `Painting ${i + 1} of ${canvases.length}…`;
    await new Promise(r => setTimeout(r, 0));
    const { c, terrain, column } = canvases[i];
    const { map, stateAt, world: w } = scene(terrain, column, LEVELS[opts.level], opts.season, styles());
    const baker = createBaker(map, stateAt, w, tex);
    const out = new Uint8ClampedArray(W * CELL * H * CELL * 4);
    for (let cy = 0; cy < H; cy++) for (let cx = 0; cx < W; cx++) baker.bakeCell(out, 0, 0, W, cx, cy);
    baker.bakeSprites(out, 0, 0, W, H);
    c.getContext('2d').putImageData(new ImageData(out, W * CELL, H * CELL), 0, 0);
  }
  status.textContent = `${SEASONS[opts.season].label}, ${opts.level} use`;
}
const fail = e => { document.getElementById('status').textContent = `Failed: ${e.message}`; throw e; };
const redraw = () => render().catch(fail);

segment(document.getElementById('view'), Object.entries(VIEWS), 'view', () => { buildKey(); buildGrid(); redraw(); });
segment(document.getElementById('season'), Object.entries(SEASONS).map(([k, s]) => [k, s.label]), 'season', redraw);
segment(document.getElementById('level'), Object.keys(LEVELS).map(k => [k, k[0].toUpperCase() + k.slice(1)]), 'level', redraw);
segment(document.getElementById('zoom'), ZOOMS.map(z => [z, `${z}x`]), 'zoom', applyZoom);
buildKey();
buildGrid();
redraw();
