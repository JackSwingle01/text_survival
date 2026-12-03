// PROTOTYPE (issue #612): bakes every scene in the page with the prototype baker, a tile at a time.
import { createBaker, textureNames, CELL } from './terrain-core.prototype.js';
import { scene, SEASONS, TERRAINS, COLUMNS, W, H } from './scenes.js';

const LEVELS = { light: 0.35, half: 0.65, heavy: 1 };
const ZOOMS = [1, 2, 3];
const q = new URLSearchParams(location.search);
const opts = { season: q.get('season') ?? 'winter', level: q.get('level') ?? 'heavy', zoom: Number(q.get('zoom') ?? 1) };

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

function segment(id, entries, key, after) {
  const el = document.getElementById(id);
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

const canvases = [];
function buildGrid() {
  const t = document.getElementById('grid');
  const head = document.createElement('tr');
  head.append(document.createElement('th'), ...COLUMNS.map(c => Object.assign(document.createElement('th'), { textContent: c.label })));
  t.append(head);
  for (const terrain of TERRAINS) {
    const tr = document.createElement('tr');
    tr.append(Object.assign(document.createElement('th'), { className: 'row', textContent: terrain[0].toUpperCase() + terrain.slice(1) }));
    for (const column of COLUMNS) {
      const td = document.createElement('td'), c = document.createElement('canvas');
      c.width = W * CELL; c.height = H * CELL;
      c.title = `${terrain}: ${column.label}`;
      c.onclick = () => enlarge(c);
      td.append(c); tr.append(td);
      canvases.push({ c, terrain, column });
    }
    t.append(tr);
  }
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
    const { map, stateAt, world: w } = scene(terrain, column, LEVELS[opts.level], opts.season);
    const baker = createBaker(map, stateAt, w, tex);
    const out = new Uint8ClampedArray(W * CELL * H * CELL * 4);
    for (let cy = 0; cy < H; cy++) for (let cx = 0; cx < W; cx++) baker.bakeCell(out, 0, 0, W, cx, cy);
    baker.bakeSprites(out, 0, 0, W, H);
    c.getContext('2d').putImageData(new ImageData(out, W * CELL, H * CELL), 0, 0);
  }
  status.textContent = `${SEASONS[opts.season].label}, ${opts.level} use`;
}

buildGrid();
segment('season', Object.entries(SEASONS).map(([k, s]) => [k, s.label]), 'season', render);
segment('level', Object.keys(LEVELS).map(k => [k, k[0].toUpperCase() + k.slice(1)]), 'level', render);
segment('zoom', ZOOMS.map(z => [z, `${z}x`]), 'zoom', applyZoom);
applyZoom();
render().catch(e => { document.getElementById('status').textContent = `Failed: ${e.message}`; throw e; });
