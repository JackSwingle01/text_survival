// PROTOTYPE (issue #612), throwaway: a copy of App/wwwroot/terrain-core.js with used ground painted on
// the terrain. Four more numbers in a cell's state, each 0..1: worked (dug and searched for plants),
// grazed (animals fed on its plants), felled (trees cut), picked (deadfall and stock taken). Look for
// "USED GROUND" below; everything else is the map's renderer as it stands on main.
//
// The world-space terrain renderer's pixels: pure functions, no DOM, so the page and the node
// preview tool (tools/terrain-preview.mjs) draw the same thing.
//
// The map is drawn per pixel from known terrain and world pixel coordinates. Tiles supply only
// texture (scripts/build-terrain-layers.py writes them to icons/terrain/); everything that must
// cross cells or must not repeat is computed here:
//   - borders: terrain is looked up through a world-noise displacement, so edges are organic;
//   - water: lake cells (in any wet 2x2) blend into round shores; river cells draw a channel to
//     each wet side, as a quarter arc when they turn; the rest of a water cell is its nearest land;
//   - mountains: ridged, domain-warped height scaled by how deep into the range a pixel is, lit
//     from the top left, with snow above a snowline;
//   - snow: a dusting, then patches spreading over it, then full cover over the patches, each by the
//     cell's depth through one world-noise mask, interpolated between cells so depth changes smoothly;
//   - mud, and standing water on land: mud art through one world-noise mask that grows with how much
//     of each the cell has; standing water that has frozen is ice;
//   - ice, on water and on frozen standing water: tone, cracks, leads and clear windows from world noise;
//   - sprites: trees, shrubs, boulders and reeds on a jittered world grid;
//   - caves: tunnels cut through the mountain as dark passages (the river channel's geometry), the
//     mouth opening onto the ground beside it; the range stays whole over them;
//   - ravines and cliffs, which lie between cells (map.edges): a dark cleft whose far wall catches the
//     light, and a one-sided rock face dropping toward the higher-numbered cell, with its shadow;
//   - worn routes (map.trails): a line between cell centres, by tier, a trench in snow and trodden earth
//     out of it; where most sides around are worn (grazing ground), trampled ground instead of lines;
//   - footprints (printPixels): prints pressed into the ground along the Sim's heading, drawn over
//     the baked ground by the caller.
// A pixel needs only its cell's 5x5 neighbourhood, so the map can be baked a cell at a time.
// Unknown neighbours are read as the cell's own terrain: the renderer never shows what the
// player has not seen.
//
// Ground state per cell (stateAt) and for the world (world) select what is drawn; ground-state.js
// derives both from the view:
//   cell:  { dust: 0 | 1 (where patches are not), patches: 0..1 of the ground under patches, snow: 0..1 under full cover,
//            laden: bool (plants carry snow), mud: 0..1 (wet ground),
//            water: 0..1 (standing water's extent; frozen where ice is not 'none'), ice: 'none' | 'thin' | 'thick',
//            trodden: 0..1 (packed by time spent on it, drawn trampled all over) }
//   world: { palette: 'winter' | 'summer' | 'autumn', snowline: 0..1 mountain height that holds snow }
// The palette sets colour only; every snow, mud and ice layer follows the cell, except the mountains'
// snow, which follows the season's snowline because the Sim keeps no snow on them.

export const CELL = 48, SRC = 96, VARIANTS = 4, STEP = 6;
export const WINTER = Object.freeze({ dust: 0, patches: 1, snow: 1, laden: true, mud: 0, water: 0, ice: 'thick', trodden: 0 });
export const WINTER_WORLD = Object.freeze({ palette: 'winter', snowline: 0.34 });

// ---------------------------------------------------------------- the art that exists
/**
 * The layers and palettes scripts/build-terrain-layers.py paints. tools/terrain.test.mjs fails when
 * this list and assets/icons/terrain disagree.
 */
export const PAINTED = Object.freeze({
  palettes: ['winter', 'summer', 'autumn'],
  layers: ['ground', 'mud', 'snow', 'sprites'],
});

const layerOf = name => name.startsWith('terrain/') ? name.slice(8).split(/[/_]/)[0] : null;
/** A terrain name ends in its palette, or in its variant number when its colours never change. */
const paletteOf = name => { const p = name.slice(name.lastIndexOf('_') + 1); return /^\d+$/.test(p) ? null : p; };

/** `name`, if it is art that has been painted. Anything else is a bug in the caller, so it throws. */
export function resolveArt(name) {
  const layer = layerOf(name);
  if (!layer) return name;
  if (!PAINTED.layers.includes(layer)) throw new Error(`no terrain art for layer "${layer}" (${name})`);
  const pal = paletteOf(name);
  if (pal && !PAINTED.palettes.includes(pal)) throw new Error(`no terrain art in palette "${pal}" (${name})`);
  return name;
}

const WET = t => t === 'water' || t === 'deepwater';
const CAVE = t => t === 'cavefloor' || t === 'caveentrance';
/** Rock for height: a cave runs under the mountain, so the range stays whole over it. */
const ROCKY = t => t === 'mountain' || CAVE(t);
const OPEN = t => t && !ROCKY(t) && !WET(t);
const FLAVOUR = { hills: 'rugged', rock: 'crag' };
const hex = s => [parseInt(s.slice(1, 3), 16), parseInt(s.slice(3, 5), 16), parseInt(s.slice(5, 7), 16)];
const C = Object.fromEntries(Object.entries({
  s0: '#f4f6f4', s1: '#e3eaec', s2: '#ccd7dd', s3: '#b0c0ca', s4: '#8fa3b2', s5: '#6c8193',
  r0: '#b6b8b5', r1: '#8a8d8d', r2: '#646a6e', r3: '#454b52', r4: '#2b3037',
  e3: '#463a2c', sc: '#7d7a6b',
  i0: '#cfe4ea', i1: '#aecfda', i2: '#89b3c4', i3: '#5f8ea3', i4: '#3f6f86',
  ti0: '#9db4bc', ti1: '#7f9aa6', ti2: '#647f8d', ti3: '#4f6a7a',
}).map(([k, v]) => [k, hex(v)]));
/** A sprite's shadow on bare ground, by palette (the build script's `sh`; winter's bare ground is autumn's). */
const SHADOW = { summer: hex('#323d2b'), autumn: hex('#3a3126'), winter: hex('#3a3126') };
const SNOW_LAYERS = ['dust', 'patches', 'snow'];
const SNOW = ['s0', 's1', 's2', 's3', 's4', 's5'].map(k => C[k]);
const ROCK = ['r0', 'r1', 'r2', 'r3', 'r4'].map(k => C[k]);
const ICE = ['i0', 'i1', 'i2', 'i3'].map(k => C[k]);
const THIN = ['ti0', 'ti1', 'ti2', 'ti3'].map(k => C[k]);
/** A cave floor: dry dust and grit, darker toward the walls. */
const CAVE_FLOOR = ['#5a4d40', '#4a3f35', '#3d342c', '#302924', '#25201c', '#1b1815'].map(hex);
const CLEFT = hex('#191c20');
/** The Sim's trail tiers, faintest first; a line's half-width in cells for each (index = tier). */
export const TRAIL_TIERS = ['trace', 'path', 'trail'];
const TRAIL_WIDTH = [0, 0.05, 0.075, 0.115];
/** Trodden earth, light to dark, by palette (winter's bare ground is autumn's). */
const EARTH = {
  summer: ['#8a7856', '#73644a', '#5e513c', '#4a4030', '#383024'].map(hex),
  autumn: ['#7f6c50', '#6a5942', '#564836', '#44392b', '#332b21'].map(hex),
};
/** Trodden snow: packed and dirtied, greyer and warmer than snow lying in shadow. */
const PACKED = ['#e2e1db', '#cfcdc5', '#b8b5ab', '#9c988d', '#7f7a6f'].map(hex);
const mix = (a, b, t) => [0, 1, 2].map(i => Math.round(a[i] + (b[i] - a[i]) * t));

// ---------------------------------------------------------------- world noise
// 32-bit integer hashes, so every platform draws the same pixels.
export function lattice(ix, iy, seed) {
  let h = (Math.imul(ix, 374761393) + Math.imul(iy, 668265263) + Math.imul(seed, 982451653)) >>> 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177) >>> 0;
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}
export function vnoise(x, y, scale, seed) {
  x /= scale; y /= scale;
  const ix = Math.floor(x), iy = Math.floor(y);
  let fx = x - ix, fy = y - iy;
  fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
  const a = lattice(ix, iy, seed), b = lattice(ix + 1, iy, seed), c = lattice(ix, iy + 1, seed), d = lattice(ix + 1, iy + 1, seed);
  return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
}
const hash01 = (px, py, salt) => lattice(px, py, 7000 + salt);
function ramp(cols, v, px, py, salt) {
  const t = hash01(px, py, salt) * 0.5 + vnoise(px, py, 2, 900 + salt) * 0.5;
  v = Math.max(0, Math.min(cols.length - 1, v));
  const lo = Math.floor(v);
  return cols[Math.min(cols.length - 1, lo + (v - lo > t ? 1 : 0))];
}
/** The world mask snow lies by: where it is high, snow lies first and longest. */
export const snowField = (px, py) => vnoise(px, py, 60, 31) * 0.55 + vnoise(px, py, 22, 32) * 0.3 + vnoise(px, py, 7, 33) * 0.15;
/** Which of `count` texture variants a 96px source square uses (same hash as the old TileRenderer). */
export function variant(sx, sy, count) {
  let h = Math.imul(sx, 73856093) ^ Math.imul(sy, 19349663);
  h ^= h >> 13; h = Math.imul(h, 1274126177); h ^= h >> 16;
  return (h >>> 0) % count;
}

// ---------------------------------------------------------------- ice
/**
 * Ice at a world pixel, or null where open water shows through. Painted in world space because a
 * lake spans many textures and any period in its ice would show: cracks follow contours of
 * domain-warped noise, open water shows through leads and clear windows, and thick ice carries a
 * powdering of snow, thicker where the wind drops it.
 */
export function ice(px, py, level) {
  const X = px + (vnoise(px, py, 50, 81) - 0.5) * 60, Y = py + (vnoise(px, py, 50, 82) - 0.5) * 60;
  if (level === 'thin') {
    if (Math.abs(vnoise(X, Y, 40, 83) - 0.5) < 0.016 || Math.abs(vnoise(Y, X, 15, 84) - 0.5) < 0.01) return null;
    if (vnoise(px, py, 90, 85) * 0.7 + vnoise(px, py, 30, 86) * 0.3 > 0.66) return null;
    if (hash01(px, py, 89) < 0.012) return C.s1; // frost
    return ramp(THIN, 1.4 + (vnoise(px, py, 55, 87) - 0.5) * 2.4 + (vnoise(px, py, 18, 88) - 0.5) * 0.6, px, py, 3);
  }
  if (level !== 'thick') throw new Error(`no ice "${level}"`);
  const drift = vnoise(px, py, 70, 95) * 0.6 + vnoise(px, py, 22, 96) * 0.4;
  if (hash01(px, py, 97) < 0.06 + Math.max(0, Math.min(1, drift - 0.5)) * 0.9) return C.s1;
  if (vnoise(px, py, 80, 90) * 0.7 + vnoise(px, py, 26, 91) * 0.3 > 0.72) return null;
  if (Math.abs(vnoise(X, Y, 45, 94) - 0.5) < 0.012) return C.i4;
  return ramp(ICE, 1.1 + (vnoise(px, py, 60, 92) - 0.5) * 1.6 + (vnoise(px, py, 20, 93) - 0.5) * 0.5, px, py, 4);
}

// ---------------------------------------------------------------- textures
/** Art names a world state draws from. */
export function wantedArt(world) {
  const p = world.palette, names = [];
  for (let n = 1; n <= VARIANTS; n++) {
    for (const t of ['forest', 'clearing', 'plain', 'hills', 'rock', 'marsh', 'water', 'deepwater']) names.push(`terrain/ground/${t}_${n}_${p}`);
    for (const level of ['dust', 'patchy', 'full']) for (const f of ['flat', 'rugged', 'crag']) names.push(`terrain/snow/${level}_${f}_${n}`);
    names.push(`terrain/mud_${n}_${p}`);
  }
  for (const s of SPRITE_NAMES) for (const laden of [true, false]) names.push(spriteArt(s, p, laden));
  return names;
}
/** Texture files a world state draws from. */
export const textureNames = world => [...new Set(wantedArt(world).map(n => resolveArt(n)))];
const SPRITE_NAMES = ['spruce_l', 'spruce_m', 'spruce_s', 'shrub', 'boulder', 'reed_2', 'reed_3', 'reed_4'];
/**
 * A bare plant draws its season's palette. Winter's palette is autumn's colours (dead needles and
 * grass), and the files named winter are painted carrying snow, so a bare winter plant draws the
 * autumn file. Snow on a plant follows the cell (laden), not the season.
 */
const BARE_SPRITES = { winter: 'autumn', summer: 'summer', autumn: 'autumn' };
const spriteArt = (name, palette, laden) => `terrain/sprites/${name}_${laden ? 'winter' : BARE_SPRITES[palette]}`;

// ---------------------------------------------------------------- USED GROUND: stumps and fallen trunks
/** Sprite art from rows of keys, '.' clear. */
function art(rows, keys) {
  const h = rows.length, w = rows[0].length, data = new Uint8ClampedArray(w * h * 4);
  rows.forEach((r, y) => [...r].forEach((k, x) => {
    if (k === '.') return;
    const [cr, cg, cb] = hex(keys[k]), i = (y * w + x) * 4;
    data[i] = cr; data[i + 1] = cg; data[i + 2] = cb; data[i + 3] = 255;
  }));
  return { w, h, data };
}
const WOOD = { c: '#e2cb92', r: '#b8955c', b: '#5c4329', B: '#3a2a1a', L: '#7d6040', s: '#f4f6f4', S: '#ccd7dd', g: '#2f3a26', x: '#4a3a26', G: '#22291c' };
const STUMP = art(['.cc.', 'bcrb', 'bBBb'], WOOD);
const STUMP_SNOW = art(['.ss.', 'bcrb', 'bBBb'], WOOD);
/**
 * Proposed stumps, 1-5 (world.used.stump; 0 is the first draft above): [name, bare, in snow]. Drawn
 * in the spruces' own palette and rules: a 1 px trunk (#3b2b20), the near-black outline, lit on the
 * left and dark on the right, snow lying on the lit left pixels.
 */
const TREE = { t: '#3b2b20', a: '#132420', l: '#5a4330', c: '#c9a877', g: '#5d8a6f', s: '#f4f6f4', d: '#1d362e' };
export const STUMPS = [
  ['First draft: pale cut face', ['.cc.', 'bcrb', 'bBBb'], ['.ss.', 'bcrb', 'bBBb'], WOOD],
  ['Trunk alone', ['t'], ['t'], TREE],
  ['Fresh cut', ['c', 't'], ['c', 't'], TREE],
  ['Lit stub', ['lt', 'aa'], ['st', 'aa'], TREE],
  ['Outlined stub', ['aca', 'ltt'], ['asa', 'ltt'], TREE],
  ['A branch left on', ['.t.', 'gta'], ['.t.', 'sta'], TREE],
].map(([name, bare, snow, keys]) => ({ name, bare: art(bare, keys), snow: art(snow, keys) }));
const LOG_ROWS = [
  ['.LLLLLLLL..', 'cbbbbbbbbbB', '.BBBBBBBB..'],
  ['...LLLL....', '.LLbbbbLL..', 'cbbbBBBbbbB', '.BBB...BB..'],
];
const BRUSH = art(['..xgx..', '.gxgxgx', 'xgGxgGg', 'gGxgGxx'], WOOD);
const BRUSH_SNOW = art(['..sss..', '.sxsxsS', 'xgSxgSg', 'gGxgGxx'], WOOD);
const turn = rows => rows[0].split('').map((_, x) => rows.map(r => r[x]).reverse().join(''));
const snowTop = rows => rows.map((r, y) => y === 0 ? r.replace(/L/g, 's') : r);
const LOGS = [art(LOG_ROWS[0], WOOD), art(LOG_ROWS[1], WOOD), art(turn(LOG_ROWS[0]), WOOD)];
const LOGS_SNOW = [art(snowTop(LOG_ROWS[0]), WOOD), art(snowTop(LOG_ROWS[1]), WOOD), art(turn(LOG_ROWS[0]).map(r => r.replace(/L/, 's')), WOOD)];

// ---------------------------------------------------------------- footprints
/**
 * One print of each drawing (a species' TrackDto.print, Words.PrintOf), heading north (front = -y), in art
 * pixels, and how far apart a line of them falls. Bigger than life (a cell is 100 m), so a print reads as a print: a
 * boot's long stride either side of the line, a wolf's paws almost in one line, a hoof's split cleats, a hare's
 * bound (two long hind feet side by side ahead of two small fore feet one behind the other), a bird's three toes
 * forward and one back.
 */
const PRINTS = {
  boot: { step: 16, side: 4, shape: [[-1, -4], [0, -4], [-2, -3], [-1, -3], [0, -3], [1, -3], [-2, -2], [-1, -2], [0, -2], [1, -2], [-2, -1], [-1, -1], [0, -1], [1, -1], [-1, 0], [0, 0], [-1, 2], [0, 2], [-1, 3], [0, 3]] },
  paw: { step: 12, side: 2, shape: [[-2, -3], [1, -3], [-3, -2], [2, -2], [-1, -1], [0, -1], [-2, 0], [-1, 0], [0, 0], [1, 0], [-2, 1], [-1, 1], [0, 1], [1, 1], [-1, 2], [0, 2]] },
  hoof: { step: 13, side: 3, shape: [[-2, -2], [2, -2], [-2, -1], [-1, -1], [1, -1], [2, -1], [-2, 0], [-1, 0], [1, 0], [2, 0], [-2, 1], [-1, 1], [1, 1], [2, 1], [-1, 2], [1, 2]] },
  hare: { step: 15, side: 0, shape: [[-4, -4], [-3, -4], [2, -4], [3, -4], [-4, -3], [-3, -3], [2, -3], [3, -3], [-4, -2], [-3, -2], [2, -2], [3, -2], [-4, -1], [-3, -1], [2, -1], [3, -1], [-4, 0], [-3, 0], [2, 0], [3, 0], [-1, 2], [0, 2], [-1, 3], [0, 3], [-1, 5], [0, 5], [-1, 6], [0, 6]] },
  bird: { step: 8, side: 1, shape: [[-2, -3], [0, -3], [2, -3], [-1, -2], [0, -2], [1, -2], [0, -1], [0, 0], [0, 1]] },
};
const HEADINGS = { north: [0, -1], east: [1, 0], south: [0, 1], west: [-1, 0] };
/**
 * A mark's tint and its strength when fresh, in snow and on bare ground: a print's shadowed upper-left
 * wall, its floor, its lit lower-right rim. Snow takes a blue shadow and a bright rim; earth only darkens.
 */
export const MARKS = {
  snow: { s: [[52, 66, 86], 0.72], d: [[52, 66, 86], 0.5], l: [[255, 255, 255], 0.75] },
  earth: { s: [[30, 24, 16], 0.62], d: [[30, 24, 16], 0.42], l: [[255, 244, 220], 0.16] },
};
/** Whether prints in a cell are pressed into snow (else into the ground under it). */
export const snowyCell = state => state.snow + state.patches * 0.5 >= 0.5;
/**
 * The marks of a cell's prints: [[x, y, kind, strength]] in art pixels from the cell's top-left, kind
 * a key of MARKS.snow. track: { x, y, print: 'boot' | 'paw' | 'hoof' | 'hare' | 'bird', heading: 'north' | ..., pattern:
 * 'heading' | 'northsouth' | 'eastwest' | 'mixed', traffic: n, freshness: 0..1 }. Lines run along the
 * heading (both ways for a two-way pattern, across too for a mixed one), one per individual up to
 * three; old prints fill in and go missing.
 */
export function trackMarks(t) {
  const pr = PRINTS[t.print], h = HEADINGS[t.heading];
  if (!pr) throw new Error(`no print drawn "${t.print}"`);
  if (!h) throw new Error(`no heading "${t.heading}"`);
  const dirs = { heading: [h], northsouth: [[0, -1], [0, 1]], eastwest: [[1, 0], [-1, 0]], mixed: [h, [-h[1], h[0]]] }[t.pattern];
  if (!dirs) throw new Error(`no traffic pattern "${t.pattern}"`);
  const f = Math.max(0, Math.min(1, t.freshness));
  const strength = 0.4 + 0.6 * f; // a print fades, but a print you can see at all you can see
  const lanes = Math.max(1, Math.min(3, Math.round(t.traffic / dirs.length)));
  const dent = new Map();
  dirs.forEach(([hx, hy], di) => {
    for (let lane = 0; lane < lanes; lane++) {
      const seed = di * 7 + lane, lx = -hy, ly = hx;
      const off = lanes === 1 && dirs.length === 1 ? 0 : Math.round((lattice(t.x, t.y, 400 + seed) - 0.5) * 22);
      const phase = Math.floor(lattice(t.x, t.y, 410 + seed) * pr.step);
      for (let k = 0, s = -24 + phase; s < 24; s += pr.step, k++) {
        if (lattice(t.x * 64 + k, t.y * 64 + seed, 420) > 0.35 + 0.65 * f) continue; // drifted over
        const side = (k % 2 ? 1 : -1) * pr.side;
        const cx = 24 + hx * s + lx * (side + off), cy = 24 + hy * s + ly * (side + off);
        for (const [sx, sy] of pr.shape) {
          const x = Math.round(cx + sx * lx - sy * hx), y = Math.round(cy + sx * ly - sy * hy);
          if (x >= 1 && x < CELL - 1 && y >= 1 && y < CELL - 1) dent.set(y * CELL + x, [x, y]);
        }
      }
    }
  });
  // Old prints fill with snow: their edges soften before they go.
  const sharp = f > 0.4, out = [];
  for (const [k, [x, y]] of dent) {
    out.push([x, y, sharp && !dent.has(k - CELL - 1) ? 's' : 'd', strength]);
    if (sharp && !dent.has(k + CELL + 1)) out.push([x + 1, y + 1, 'l', strength]);
  }
  return out;
}
/**
 * A track's print pixels as drawn over the baked ground: [[x, y, tint, alpha]] from the cell's
 * top-left, a tint laid over the ground at alpha (a mix toward it). Prints are pressed only into
 * open ground: none on water, rock, a cave, ravine or cliff, or under a tree. baker: the ground's
 * (classify, covered); snowy: snowyCell of the track's cell.
 */
export function printPixels(t, baker, snowy) {
  const out = [];
  for (const [x, y, kind, strength] of trackMarks(t)) {
    const px = t.x * CELL + x, py = t.y * CELL + y, p = baker.classify(px, py);
    if (!p || p.water || p.mountain || (p.feature && p.feature !== 'cliffshadow') || baker.covered(px, py)) continue;
    const [tint, k] = MARKS[snowy ? 'snow' : 'earth'][kind];
    out.push([x, y, tint, k * strength]);
  }
  return out;
}

// ---------------------------------------------------------------- ravines and cliffs
/**
 * Ravines and cliffs (map.edges: [{ ax, ay, bx, by, type }]) as straight pieces in cell coordinates.
 * The boundary segments of each kind are chained, and each chain is rounded (corner cutting), so a
 * ravine that steps from cell to cell reads as one curving line; an open chain's ends taper. A piece
 * depends on its whole chain, so the map's pieces are worked out once, and a cell baked on its own is
 * handed the pieces in its reach (piecesNear).
 */
export function edgePieces(edges) {
  const pieces = [];
  for (const type of ['ravine', 'cliff']) {
    const at = new Map(), key = (x, y) => `${x},${y}`, segs = [];
    for (const e of edges) {
      if (e.type !== type) continue;
      const side = e.bx !== e.ax; // neighbours side by side share a vertical boundary
      const bx = Math.max(e.ax, e.bx), by = Math.max(e.ay, e.by);
      const g = side ? [[bx, e.ay], [bx, e.ay + 1]] : [[e.ax, by], [e.ax + 1, by]];
      segs.push(g);
      for (const v of g) { const k = key(...v); if (!at.has(k)) at.set(k, []); at.get(k).push(g); }
    }
    const used = new Set();
    const walk = start => {
      const pts = [start];
      for (let v = start; ;) {
        const next = (at.get(key(...v)) ?? []).find(g => !used.has(g));
        if (!next) break;
        used.add(next);
        v = next[0][0] === v[0] && next[0][1] === v[1] ? next[1] : next[0];
        pts.push(v);
      }
      return pts;
    };
    const chains = [];
    for (const [k, list] of at) if (list.length === 1 && !used.has(list[0])) chains.push({ pts: walk(k.split(',').map(Number)), open: true });
    for (const g of segs) if (!used.has(g)) chains.push({ pts: walk(g[0]), open: false });
    for (const { pts: raw, open } of chains) {
      // A closed chain ends on its first point; corner cutting goes round it, so it is cut as a ring
      // (each pass wrapping from the last point to the first) and closed again after.
      let pts = open ? raw : raw.slice(0, -1);
      for (let it = 0; it < 3; it++) {
        const out = open ? [pts[0]] : [];
        for (let i = 0; i < (open ? pts.length - 1 : pts.length); i++) {
          const [a, b] = [pts[i], pts[(i + 1) % pts.length]];
          out.push([a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25], [a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75]);
        }
        if (open) out.push(pts[pts.length - 1]);
        pts = out;
      }
      if (!open) pts.push(pts[0]);
      let run = 0, total = 0;
      for (let i = 0; i < pts.length - 1; i++) total += Math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]);
      for (let i = 0; i < pts.length - 1; i++) {
        const [[x1, y1], [x2, y2]] = [pts[i], pts[i + 1]], len = Math.hypot(x2 - x1, y2 - y1);
        if (len === 0) continue;
        // The normal that points to the lower right: a cliff drops that way, so its face is in shadow.
        let nx = -(y2 - y1) / len, ny = (x2 - x1) / len;
        if (nx + ny < 0) { nx = -nx; ny = -ny; }
        pieces.push({ x1, y1, x2, y2, len, nx, ny, type, start: run, total, open });
        run += len;
      }
    }
  }
  return pieces;
}

/** The cells a piece is drawn from: every cell within one of either end. */
function pieceCells(p, fn) {
  for (const [x, y] of [[p.x1, p.y1], [p.x2, p.y2]]) for (let oy = -2; oy <= 1; oy++) for (let ox = -2; ox <= 1; ox++)
    fn(Math.floor(x) + ox, Math.floor(y) + oy);
}

/**
 * The trails (map.trails) with an end within REACH of (cx, cy), in the map's order: all a cell's
 * pixels need (a trail's line reaches the cells beside its ends; trampled ground counts the worn
 * sides of the cells around a neighbour).
 */
export function trailsNear(trails, cx, cy) {
  return trails.filter(t => Math.max(Math.abs(t.ax - cx), Math.abs(t.ay - cy)) <= REACH || Math.max(Math.abs(t.bx - cx), Math.abs(t.by - cy)) <= REACH);
}

/** The pieces drawn from any cell within REACH of (cx, cy), in the map's order: all a cell's pixels need. */
export function piecesNear(pieces, cx, cy) {
  return pieces.filter(p => {
    let near = false;
    pieceCells(p, (x, y) => { if (Math.abs(x - cx) <= REACH && Math.abs(y - cy) <= REACH) near = true; });
    return near;
  });
}

// ---------------------------------------------------------------- the map
/**
 * map: { width, height, terrainAt(x, y) -> terrain name, or null where unknown,
 *        edges?: [{ ax, ay, bx, by, type: 'ravine' | 'cliff' }] between 4-adjacent known cells, or
 *        pieces?: edgePieces of them, worked out already }.
 * stateAt(x, y) -> cell state; world -> world state; tex(name) -> { w, h, data } (RGBA).
 */
export function createBaker(map, stateAt, world, tex) {
  const { width: W, height: H } = map;
  const cells = new Map();
  // Ravines and cliffs, indexed by the cells they are drawn from.
  const edgeIndex = new Map();
  for (const piece of map.pieces ?? edgePieces(map.edges ?? []))
    pieceCells(piece, (cx, cy) => {
      const k = cy * W + cx;
      if (!edgeIndex.has(k)) edgeIndex.set(k, new Set());
      edgeIndex.get(k).add(piece);
    });

  // Worn routes (map.trails) between neighbouring cell centres: each cell's worn sides, by tier.
  const links = new Map();
  for (const t of map.trails ?? []) {
    const tier = TRAIL_TIERS.indexOf(t.tier) + 1;
    if (!tier) throw new Error(`no trail tier "${t.tier}"`);
    if (Math.abs(t.ax - t.bx) + Math.abs(t.ay - t.by) !== 1) throw new Error(`trail (${t.ax}, ${t.ay})-(${t.bx}, ${t.by}) joins cells that are not neighbours`);
    for (const [x, y, dx, dy] of [[t.ax, t.ay, t.bx - t.ax, t.by - t.ay], [t.bx, t.by, t.ax - t.bx, t.ay - t.by]]) {
      const k = y * W + x;
      if (!links.has(k)) links.set(k, []);
      links.get(k).push([dx, dy, tier]);
    }
  }
  /**
   * Grazing ground, 0..1: where most sides of most cells around are worn, the ground is trampled all
   * over and drawn without lines (lines there would draw the grid). A route, even where it forks, has
   * few worn sides around it and keeps its line. A tile trodden by time spent on it (a bedding ground)
   * is trampled as much as the Sim says.
   */
  const churns = new Map();
  const churnAt = (x, y) => {
    const k = y * W + x;
    let v = churns.get(k);
    if (v !== undefined) return v;
    let sum = 0;
    for (let oy = -1; oy <= 1; oy++) for (let ox = -1; ox <= 1; ox++) sum += links.get((y + oy) * W + x + ox)?.length ?? 0;
    v = Math.max(0, Math.min(1, (sum - 13) / 13), stateAt(x, y)?.trodden ?? 0);
    churns.set(k, v);
    return v;
  };

  /** A cell's 5x5 neighbourhood, terrain and ground state, with unknown cells read as the cell's own. */
  function cell(cx, cy) {
    const key = cy * W + cx;
    let c = cells.get(key);
    if (c) return c;
    const own = map.terrainAt(cx, cy);
    const nb = new Array(25), st = new Array(25), mine = own ? stateAt(cx, cy) : null;
    let wet = false, mtn = false, cave = false;
    for (let oy = -2; oy <= 2; oy++) for (let ox = -2; ox <= 2; ox++) {
      const x = Math.min(W - 1, Math.max(0, cx + ox)), y = Math.min(H - 1, Math.max(0, cy + oy));
      const t = map.terrainAt(x, y);
      nb[(oy + 2) * 5 + ox + 2] = t ?? own;
      st[(oy + 2) * 5 + ox + 2] = t ? stateAt(x, y) : mine;
      if (WET(t ?? own)) wet = true;
      if (ROCKY(t ?? own)) mtn = true;
      if (Math.abs(ox) <= 1 && Math.abs(oy) <= 1 && CAVE(t ?? own)) cave = true;
    }
    const tl = new Array(9), churn = new Array(9);
    let trails = false;
    for (let oy = -1; oy <= 1; oy++) for (let ox = -1; ox <= 1; ox++) {
      const x = cx + ox, y = cy + oy, inside = x >= 0 && x < W && y >= 0 && y < H, list = inside ? links.get(y * W + x) : undefined;
      tl[(oy + 1) * 3 + ox + 1] = list ?? null;
      churn[(oy + 1) * 3 + ox + 1] = inside ? churnAt(x, y) : 0;
      if (list || churn[(oy + 1) * 3 + ox + 1] > 0) trails = true; // PROTOTYPE: a bedding ground with no route near is trodden too
    }
    c = { own, nb, st, wet, mtn, cave, edges: [...(edgeIndex.get(key) ?? [])], tl, churn, trails };
    cells.set(key, c);
    return c;
  }
  const at = (c, ox, oy) => c.nb[(oy + 2) * 5 + ox + 2];

  function height(c, cx, cy, fx, fy) {
    const rx = fx - cx - 0.5, ry = fy - cy - 0.5;
    let acc = 0, norm = 1e-6;
    for (let oy = -2; oy <= 2; oy++) for (let ox = -2; ox <= 2; ox++) {
      const d2 = (rx - ox) ** 2 + (ry - oy) ** 2;
      const k = Math.max(0, Math.min(1, 1 - d2 / 4)) ** 2;
      if (ROCKY(at(c, ox, oy))) acc += k;
      norm += k;
    }
    const m = acc / norm, lift = Math.max(0, Math.min(1, m * 1.6 - 0.3));
    if (lift === 0) return [0, m];
    const X = fx * CELL, Y = fy * CELL;
    // Ridged value noise crests along lattice lines; rotate and warp it so ridges wander.
    const wx = X + (vnoise(X, Y, 90, 61) - 0.5) * 120, wy = Y + (vnoise(X, Y, 90, 62) - 0.5) * 120;
    const ax1 = wx * 0.866 - wy * 0.5, ay1 = wx * 0.5 + wy * 0.866;
    const ax2 = wx * 0.6 + wy * 0.8, ay2 = -wx * 0.8 + wy * 0.6;
    const r1 = (1 - Math.abs(vnoise(ax1, ay1, 150, 21) * 2 - 1)) ** 1.6;
    const r2 = (1 - Math.abs(vnoise(ax2, ay2, 60, 22) * 2 - 1)) ** 1.6;
    const r3 = vnoise(X, Y + 11, 16, 23);
    const crag = (1 - Math.abs(vnoise(ax2 + 500, ay2, 22, 27) * 2 - 1)) * 0.07 + vnoise(X, Y, 7, 28) * 0.025;
    return [lift * (0.25 + 0.5 * r1 + 0.2 * r2 + 0.05 * r3 + crag), m];
  }

  /**
   * What is at a pixel: { kind, water, bank, mountain, h, h1, h2, state }, or null in an unknown cell.
   * The state is that of the cell whose terrain the pixel shows, so a lake reaching into a land cell is
   * frozen with the lake and snow follows the same organic borders as the ground under it.
   */
  function classify(px, py) {
    const cx = Math.floor(px / CELL), cy = Math.floor(py / CELL);
    const c = cell(cx, cy);
    if (!c.own) return null;
    const fxc = (px + 0.5) / CELL, fyc = (py + 0.5) / CELL;
    // Borders: terrain through a smooth displacement (under half a cell) plus a fine jitter.
    const dx = (vnoise(px, py, 26, 51) - 0.5) * 0.62 + (vnoise(px, py, 8, 52) - 0.5) * 0.16 + (hash01(px, py, 53) - 0.5) * 0.06;
    const dy = (vnoise(px, py, 26, 54) - 0.5) * 0.62 + (vnoise(px, py, 8, 55) - 0.5) * 0.16 + (hash01(px, py, 56) - 0.5) * 0.06;
    const lx = Math.min(1, Math.max(-1, Math.floor(fxc + dx) - cx)), ly = Math.min(1, Math.max(-1, Math.floor(fyc + dy) - cy));
    const pick = at(c, lx, ly);

    let water = false, bank = false, kind = pick, sx = lx, sy = ly;
    // The meandered position relative to the cell centre, shared by water and the land fallback.
    const mx = (vnoise(px, py, 40, 11) - 0.5) * 0.24 + (vnoise(px, py, 13, 12) - 0.5) * 0.06;
    const my = (vnoise(px, py, 40, 13) - 0.5) * 0.24 + (vnoise(px, py, 13, 14) - 0.5) * 0.06;
    const qx = fxc - cx - 0.5 + mx, qy = fyc - cy - 0.5 + my;
    if (c.wet) {
      const w5 = (ox, oy) => WET(at(c, ox, oy));
      const wobble = (vnoise(px, py, 30, 15) - 0.5) * 0.08;
      let sdist = 9, wtype = 'water', wx = 0, wy = 0, kb = 0, kn = 1e-6, kbest = 0, btype = 'deepwater', bx = 0, by = 0;
      for (let coy = -1; coy <= 1; coy++) for (let cox = -1; cox <= 1; cox++) {
        const here = w5(cox, coy);
        let body = false;
        if (here) for (const bx of [-1, 0]) for (const by of [-1, 0])
          if (w5(cox + bx, coy + by) && w5(cox + bx + 1, coy + by) && w5(cox + bx, coy + by + 1) && w5(cox + bx + 1, coy + by + 1)) body = true;
        const rx = qx - cox, ry = qy - coy;
        const kc = Math.max(0, Math.min(1, 1 - (rx * rx + ry * ry) / 1.5)) ** 2;
        if (body) kb += kc;
        kn += kc;
        if (body && kc > kbest) { kbest = kc; btype = at(c, cox, coy); bx = cox; by = coy; }
        if (!here || body) continue;
        const conn = { e: w5(cox + 1, coy), w: w5(cox - 1, coy), s: w5(cox, coy + 1), n: w5(cox, coy - 1) };
        const count = conn.e + conn.w + conn.s + conn.n;
        let chan = 9;
        for (const [ddx, ddy, ok] of [[1, 0, conn.e], [-1, 0, conn.w], [0, 1, conn.s], [0, -1, conn.n]]) {
          if (!ok) continue;
          const t = Math.max(0, Math.min(1, (rx * ddx + ry * ddy) / 0.5));
          chan = Math.min(chan, Math.hypot(rx - ddx * 0.5 * t, ry - ddy * 0.5 * t));
        }
        if (count === 0) chan = Math.hypot(rx, ry) - 0.12; // a lone pool
        if (count === 2) for (const sx of [1, -1]) for (const sy of [1, -1]) {
          if (!((sx > 0 ? conn.e : conn.w) && (sy > 0 ? conn.s : conn.n))) continue;
          const kx = sx * 0.5, ky = sy * 0.5;
          const inq = (rx - kx) * -sx >= 0 && (ry - ky) * -sy >= 0;
          chan = inq ? Math.abs(Math.hypot(rx - kx, ry - ky) - 0.5) : Math.min(Math.hypot(rx - kx, ry), Math.hypot(rx, ry - ky));
        }
        const kindC = at(c, cox, coy);
        const s = chan - ((kindC === 'deepwater' ? 0.19 : 0.14) + wobble);
        if (s < sdist) { sdist = s; wtype = kindC; wx = cox; wy = coy; }
      }
      const lake = kb / kn + (vnoise(px, py, 20, 16) - 0.5) * 0.25 + (vnoise(px, py, 6, 17) - 0.5) * 0.08;
      const sLake = (0.5 - lake) * 0.7;
      if (sLake < sdist) { wtype = btype; wx = bx; wy = by; sdist = sLake; }
      water = sdist < 0;
      bank = sdist >= 0 && sdist < 2.5 / CELL;
      if (water) { kind = wtype; sx = wx; sy = wy; }
    }
    if (!water && WET(pick)) {
      // Land the lookup gave to a water cell belongs to the nearest land cell instead.
      let best = 9; kind = null;
      for (let oy = -1; oy <= 1; oy++) for (let ox = -1; ox <= 1; ox++) {
        const t = at(c, ox, oy), d = Math.hypot(qx - ox, qy - oy);
        if (!WET(t) && d < best) { best = d; kind = t; sx = ox; sy = oy; }
      }
      kind ??= 'marsh'; // a cell wholly surrounded by water
    }

    let mountain = false, h = 0, h1 = 0, h2 = 0;
    if (c.mtn) {
      let m;
      [h, m] = height(c, cx, cy, fxc, fyc);
      mountain = m > 0.375 && m + (vnoise(px, py, 14, 24) - 0.5) * 0.25 > 0.5;
      if (mountain) { h1 = height(c, cx, cy, fxc + 1 / CELL, fyc)[0]; h2 = height(c, cx, cy, fxc, fyc + 1 / CELL)[0]; }
      if (ROCKY(kind) && !mountain) {
        let best = 9; kind = 'plain';
        for (let oy = -1; oy <= 1; oy++) for (let ox = -1; ox <= 1; ox++) {
          const t = at(c, ox, oy), d = Math.hypot(qx - ox, qy - oy);
          if (OPEN(t) && d < best) { best = d; kind = t; sx = ox; sy = oy; }
        }
      }
    }
    // Caves: a passage through the rock along the cave's cells, out of the mouth onto open ground.
    let feature = null, across = 0, lit = false, mouth = 0;
    if (c.cave && !water) {
      const open = (ox, oy) => OPEN(at(c, ox, oy));
      const wx = qx + (vnoise(px, py, 80, 130) - 0.5) * 0.9 + (vnoise(px, py, 26, 128) - 0.5) * 0.16,
        wy = qy + (vnoise(px, py, 80, 129) - 0.5) * 0.9 + (vnoise(px, py, 26, 127) - 0.5) * 0.16;
      let best = 9;
      for (let coy = -1; coy <= 1; coy++) for (let cox = -1; cox <= 1; cox++) {
        const t = at(c, cox, coy);
        if (!CAVE(t)) continue;
        const links = [[1, 0], [-1, 0], [0, 1], [0, -1]].filter(([dx, dy]) =>
          CAVE(at(c, cox + dx, coy + dy)) || (t === 'caveentrance' && open(cox + dx, coy + dy)));
        const rx = wx - cox, ry = wy - coy;
        let d = links.length ? 9 : Math.hypot(rx, ry) - 0.1, near = [0, 0];
        for (const [dx, dy] of links) {
          const k = Math.max(0, Math.min(1, (rx * dx + ry * dy) / (open(cox + dx, coy + dy) ? 0.75 : 0.5)));
          const ex = dx * (open(cox + dx, coy + dy) ? 0.75 : 0.5) * k, ey = dy * (open(cox + dx, coy + dy) ? 0.75 : 0.5) * k;
          const dd = Math.hypot(rx - ex, ry - ey);
          if (dd < d) { d = dd; near = [ex, ey]; }
        }
        // Ragged walls, and a chamber where passages meet or turn.
        const chamber = links.length > 2 || (links.length === 2 && links[0][0] !== -links[1][0]) ? 0.1 * Math.max(0, 1 - Math.hypot(rx, ry) / 0.45) : 0;
        const r = 0.2 + chamber + (vnoise(px, py, 26, 131) - 0.5) * 0.14 + (vnoise(px, py, 6, 126) - 0.5) * 0.07;
        if (d - r < best) {
          best = d - r;
          across = Math.min(1, d / r);
          lit = (rx - near[0]) + (ry - near[1]) > 0; // the wall on the lower right faces the light
          mouth = t === 'caveentrance' ? Math.max(0, 1 - Math.hypot(rx, ry) / 0.8) : 0;
        }
      }
      if (best < 0) { feature = 'cave'; mountain = false; }
      else if (best < 1.5 / CELL && mountain) feature = 'caverim';
    }
    // Ravines and cliffs, along the boundaries between cells.
    if (!feature && c.edges.length && !water) {
      const ex = qx + cx + 0.5 + (vnoise(px, py, 80, 121) - 0.5) * 0.8 + (vnoise(px, py, 25, 119) - 0.5) * 0.14,
        ey = qy + cy + 0.5 + (vnoise(px, py, 80, 122) - 0.5) * 0.8 + (vnoise(px, py, 25, 120) - 0.5) * 0.14;
      // The nearest ravine and the nearest cliff, then which part of either the pixel is in.
      let rav = null, cliff = null;
      for (const g of c.edges) {
        const tx = (g.x2 - g.x1) / g.len, ty = (g.y2 - g.y1) / g.len;
        const raw = (ex - g.x1) * tx + (ey - g.y1) * ty, along = Math.max(0, Math.min(g.len, raw));
        const ox = ex - g.x1 - tx * along, oy = ey - g.y1 - ty * along, d = Math.hypot(ox, oy);
        // An open chain narrows to nothing over its last 0.6 cell.
        const pos = g.start + along, taper = g.open ? Math.max(0, Math.min(1, (pos + 0.1) / 0.6, (g.total - pos + 0.1) / 0.6)) : 1;
        if (g.type === 'ravine') {
          const r = (0.19 + (vnoise(px, py, 40, 123) - 0.5) * 0.16 + (vnoise(px, py, 7, 125) - 0.5) * 0.05) * taper;
          if (!rav || d - r < rav.s) rav = { s: d - r, across: r > 0 ? Math.min(1, d / r) : 1, lit: ox + oy > 0 };
        } else if (!cliff || d < cliff.d) {
          cliff = { d, side: ox * g.nx + oy * g.ny, w: (0.34 + (vnoise(px, py, 24, 124) - 0.5) * 0.14) * taper, taper };
        }
      }
      if (rav && rav.s < 0) { feature = 'ravine'; across = rav.across; lit = rav.lit; }
      else if (rav && rav.s < 2 / CELL) feature = 'ravinerim';
      else if (cliff && cliff.w > 0 && Math.abs(cliff.side) >= cliff.d - 0.02) {
        if (cliff.side >= 0 && cliff.side < cliff.w) { feature = 'cliff'; across = cliff.side / cliff.w; }
        else if (cliff.side >= cliff.w && cliff.side < cliff.w + 0.22 * cliff.taper) { feature = 'cliffshadow'; across = (cliff.side - cliff.w) / (0.22 * cliff.taper); }
        else if (cliff.side < 0 && cliff.side > -2.5 / CELL) feature = 'clifflip';
      }
    }
    // Worn routes: a line from each cell's centre to each worn side, a quarter arc where it turns (the
    // river channel's geometry), meandered in world space so it joins its neighbour's line at the border.
    let tr = 0, trAcross = 1, trLit = false, churn = 0;
    if (c.trails && !water && !feature) {
      const fx = fxc - cx - 0.5, fy = fyc - cy - 0.5, ox = Math.floor(fx), oy = Math.floor(fy), ax = fx - ox, ay = fy - oy;
      const dn = (dx, dy) => c.churn[(oy + dy + 1) * 3 + ox + dx + 1];
      churn = (dn(0, 0) * (1 - ax) + dn(1, 0) * ax) * (1 - ay) + (dn(0, 1) * (1 - ax) + dn(1, 1) * ax) * ay;
      const tx = qx + (vnoise(px, py, 70, 150) - 0.5) * 0.3 + (vnoise(px, py, 17, 151) - 0.5) * 0.07,
        ty = qy + (vnoise(px, py, 70, 152) - 0.5) * 0.3 + (vnoise(px, py, 17, 153) - 0.5) * 0.07;
      const wobble = (vnoise(px, py, 20, 154) - 0.5) * 0.03;
      let best = 9;
      for (let coy = -1; coy <= 1; coy++) for (let cox = -1; cox <= 1; cox++) {
        const L = c.tl[(coy + 1) * 3 + cox + 1];
        if (!L) continue;
        const rx = tx - cox, ry = ty - coy;
        // Lines thin out over grazing ground, where the trampling takes over.
        const thin = Math.max(0, 1 - c.churn[(coy + 1) * 3 + cox + 1] * 1.6);
        const consider = (d, offx, offy, tier) => {
          if (thin <= 0) return;
          const s = d - (TRAIL_WIDTH[tier] * thin + wobble);
          if (s < best) { best = s; tr = tier; trAcross = Math.min(1, d / Math.max(1e-6, TRAIL_WIDTH[tier] * thin + wobble)); trLit = offx + offy > 0; }
        };
        const turn = L.length === 2 && L[0][0] !== -L[1][0] && L[0][1] !== -L[1][1] ? L : null;
        if (turn) {
          const kx = (turn[0][0] + turn[1][0]) * 0.5, ky = (turn[0][1] + turn[1][1]) * 0.5;
          const sx = Math.sign(kx), sy = Math.sign(ky);
          if ((rx - kx) * -sx >= 0 && (ry - ky) * -sy >= 0) {
            const r0 = Math.hypot(rx - kx, ry - ky), k = (r0 - 0.5) / Math.max(1e-6, r0);
            consider(Math.abs(r0 - 0.5), (rx - kx) * k, (ry - ky) * k, Math.min(turn[0][2], turn[1][2]));
            continue;
          }
        }
        for (const [dx, dy, tier] of L) {
          const t = Math.max(0, Math.min(1, (rx * dx + ry * dy) / 0.5));
          const offx = rx - dx * 0.5 * t, offy = ry - dy * 0.5 * t;
          consider(Math.hypot(offx, offy), offx, offy, tier);
        }
      }
      if (best >= 0) tr = 0;
      // A route through a pass cuts the rock it crosses.
      if (tr && mountain) { mountain = false; if (ROCKY(kind)) kind = 'rock'; }
    }
    return { kind, water, bank, mountain: mountain && !water, h, h1, h2, feature, across, lit, mouth, tr, trAcross, trLit, churn, state: c.st[(sy + 2) * 5 + sx + 2] };
  }

  const art = new Map();
  const texture = name => { let a = art.get(name); if (!a) art.set(name, a = tex(resolveArt(name))); return a; };
  function sample(name, px, py) {
    const t = texture(name), sx = Math.floor(px / SRC), sy = Math.floor(py / SRC);
    const x = Math.floor((px - sx * SRC) * t.w / SRC), y = Math.floor((py - sy * SRC) * t.h / SRC);
    const i = (y * t.w + x) * 4;
    return t.data[i + 3] ? [t.data[i], t.data[i + 1], t.data[i + 2]] : null;
  }

  /** The colour of a pixel before sprites, or null in an unknown cell. */
  function colour(px, py) {
    const p = classify(px, py);
    if (!p) return null;
    const s = p.state, pal = world.palette;
    const n = variant(Math.floor(px / SRC), Math.floor(py / SRC), VARIANTS) + 1;
    if (p.feature === 'cave') {
      // The walls: the far one catches what light there is, the near one is black.
      if (p.across > 0.78) return p.lit ? ramp(ROCK, 2.4 - (p.across - 0.78) * 3 + (vnoise(px, py, 5, 132) - 0.5), px, py, 7) : C.r4;
      // Fallen rock and grit on the floor.
      if (vnoise(px, py, 5, 125) > 0.76) return ramp(ROCK, 3 + (vnoise(px, py, 3, 133) - 0.5) * 1.2, px, py, 11);
      if (hash01(px, py, 133) < 0.03) return CAVE_FLOOR[0];
      // Dark toward the walls, and darkest where the mouth gives way to the unlit inside.
      return ramp(CAVE_FLOOR, 1.8 + p.across * 2.4 + (1 - p.mouth) * 1.1 + (vnoise(px, py, 9, 134) - 0.5) * 1.2, px, py, 8);
    }
    if (p.feature === 'caverim') return hash01(px, py, 135) < 0.85 ? C.r4 : C.r3;
    if (p.feature === 'ravine') {
      const [, , cover] = between(px, py, SNOW_LAYERS);
      if (p.across < 0.3) return hash01(px, py, 136) < 0.04 ? C.r3 : CLEFT; // the floor, out of the light
      if (!p.lit) return p.across > 0.85 && hash01(px, py, 137) < 0.5 ? C.r3 : C.r4;
      // The lit wall: ledges catch snow when the ground around has it.
      if (cover > 0.5 && vnoise(px, py, 5, 138) > 0.62) return C.s2;
      return ramp(ROCK, 2.9 - p.across * 2 + (vnoise(px, py, 4, 139) - 0.5) * 0.9, px, py, 9);
    }
    if (p.feature === 'cliff') {
      // Strata run along the face; fissures cut down it.
      const strata = Math.floor(p.across * 5 + vnoise(px, py, 30, 141) * 2) % 2;
      if (vnoise(px, py, 3, 142) > 0.8) return C.r4; // fissures
      // Snow on the ledges of the face, when the ground above has it.
      const [, , cover] = between(px, py, SNOW_LAYERS);
      if (cover > 0.5 && strata && vnoise(px, py, 4, 145) > 0.6) return C.s3;
      return ramp(ROCK, (strata ? 1.8 : 2.6) + p.across * 0.9 + (vnoise(px, py, 7, 143) - 0.5) * 0.6, px, py, 10);
    }
    if (p.mountain) {
      const shade = Math.max(-1.4, Math.min(1.4, ((p.h1 - p.h) + (p.h2 - p.h)) * 40));
      let rock = ramp(ROCK, 2.1 - shade * 2.2 + (vnoise(px, py, 9, 25) - 0.5) * 0.4, px, py, 1);
      const line = world.snowline + (vnoise(px, py, 16, 26) - 0.5) * 0.12;
      const holds = p.h > line && shade > -0.35 + (p.h - line) * 1.5; // steep shaded faces shed snow
      const band = Math.floor(p.h * 9) !== Math.floor(p.h1 * 9) || Math.floor(p.h * 9) !== Math.floor(p.h2 * 9);
      if (band && shade < -0.15 && vnoise(px, py, 12, 29) > 0.45) rock = C.r4;
      if (holds) return ramp(SNOW, 1.2 - shade * 1.7, px, py, 2);
      if (p.h < 0.2 && hash01(px, py, 6) < 0.25) return between(px, py, ['snow'])[0] >= 1 ? C.s3 : C.sc; // scree, buried only under full cover
      return rock;
    }
    if (WET(p.kind)) {
      let col = sample(`terrain/ground/${p.kind}_${n}_${pal}`, px, py);
      return (s.ice === 'none' ? null : ice(px, py, s.ice)) ?? col;
    }
    if (CAVE(p.kind)) p.kind = 'rock'; // the ground around a cave mouth, outside the rock
    let col = sample(`terrain/ground/${p.kind}_${n}_${pal}`, px, py);
    const flav = FLAVOUR[p.kind] ?? 'flat', [dust, patches, cover] = between(px, py, SNOW_LAYERS);
    const lies = snowed(px, py, cover);
    // Mud, and standing water in the wettest of it: wet ground while liquid, ice where it has frozen.
    // One mask for both, so water lies in the lowest of the mud. Its noise lies almost wholly within
    // 0.15..0.85, so its threshold spans that range: the least wetness shows, and a soaked cell shows
    // all of the (itself sparse) mud art.
    const wet = vnoise(px, py, 34, 41) * 0.65 + vnoise(px, py, 11, 42) * 0.35;
    const shows = level => level > 0 && !lies && wet > 0.85 - level * 0.7;
    if (shows(s.mud)) col = sample(`terrain/mud_${n}_${pal}`, px, py) ?? col;
    if (shows(s.water)) col = (s.ice === 'none' ? null : ice(px, py, s.ice)) ?? sample(`terrain/mud_${n}_${pal}`, px, py) ?? col;
    const patched = snowed(px, py, patches);
    if (snowed(px, py, dust) && !patched) col = sample(`terrain/snow/dust_${flav}_${n}`, px, py) ?? col;
    if (patched && !lies) col = sample(`terrain/snow/patchy_${flav}_${n}`, px, py) ?? col;
    if (lies) col = sample(`terrain/snow/full_${flav}_${n}`, px, py) ?? col;
    if (!p.feature || p.feature === 'cliffshadow') col = used(col, p, px, py, lies || patched, s, n);
    if (p.tr || p.churn > 0) col = worn(col, p, px, py, lies || patched, s, n);
    // Banks: a dark wet edge, or a shadowed snow lip where the ground is covered.
    if (p.bank && hash01(px, py, 5) < (cover >= 1 ? 0.8 : 0.75)) col = cover >= 1 ? C.s4 : C.e3;
    if (p.feature === 'ravinerim' && hash01(px, py, 140) < 0.7) col = C.r4; // a broken dark lip
    if (p.feature === 'clifflip') col = cover >= 0.5 ? C.s0 : C.r0;
    if (p.feature === 'cliffshadow' && hash01(px, py, 144) < 1 - p.across * 0.7) col = col.map(v => Math.round(v * 0.66));
    return col;
  }

  /**
   * Worn ground over the ground's own colour. In snow a route is a trench, lit from the top left: its
   * upper-left wall in shadow, its lower-right wall catching the light, a trail trodden through to the
   * earth. On bare ground a trace is flattened plants, a path is trodden earth, a trail a bare band
   * with stones in it, and mud where the ground is wet. Grazing ground is pocked all over.
   */
  function worn(col, p, px, py, snowy, s, n) {
    const E = EARTH[world.palette === 'summer' ? 'summer' : 'autumn'];
    const muddy = s.mud > 0.15 && !snowy;
    const mud = () => sample(`terrain/mud_${n}_${world.palette}`, px, py) ?? E[3];
    if (!p.tr) {
      // Patchy at the edge of the grazed ground, solid in the middle of it.
      const amount = vnoise(px, py, 14, 161) * 0.5 + vnoise(px, py, 45, 162) * 0.5;
      if (amount < 1.05 - p.churn) return col;
      // Hoof holes: each a shadowed upper-left wall and a lit lower-right rim; more where it is most trodden.
      const pit = (x, y) => vnoise(x, y, 2.6, 163) > 0.78 - (amount - 0.5) * 0.3;
      if (snowy) {
        if (pit(px, py)) return pit(px - 1, py - 1) ? PACKED[2] : PACKED[3];
        if (pit(px - 1, py - 1)) return C.s0;
        return vnoise(px, py, 6, 164) > 0.55 ? ramp(PACKED, 0.6 + (vnoise(px, py, 3, 168) - 0.5) * 1.2, px, py, 16) : col;
      }
      if (pit(px, py)) return muddy ? mud().map(v => Math.round(v * 0.8)) : E[pit(px - 1, py - 1) ? 3 : 4];
      if (vnoise(px, py, 9, 165) > 0.62) return muddy ? mud() : ramp(E, 1.5 + (vnoise(px, py, 4, 166) - 0.5) * 1.5, px, py, 12);
      return hash01(px, py, 167) < 0.4 ? col.map(v => Math.round(v * 0.86)) : col;
    }
    const a = p.trAcross, wall = a > 0.55;
    if (snowy) {
      // A trace is a broken line of prints, not yet a trench.
      if (p.tr === 1 && vnoise(px, py, 3.2, 170) < 0.48) return col;
      if (wall && !p.trLit) return a > 0.8 ? C.s4 : PACKED[3];
      if (wall && p.trLit) return a > 0.75 ? C.s0 : PACKED[0];
      if (p.tr === 3 && vnoise(px, py, 6, 171) > 0.68 - (1 - a) * 0.1) return ramp(E, 2 + (vnoise(px, py, 3, 172) - 0.5), px, py, 13); // trodden through
      // The floor: packed snow, dimpled with prints.
      if (vnoise(px, py, 2.2, 173) > 0.74) return PACKED[3];
      return ramp(PACKED, 1.2 + a * 0.8 + (vnoise(px, py, 4, 169) - 0.5) * 1.1, px, py, 14);
    }
    if (p.tr === 1) return hash01(px, py, 174) < 0.55 ? col.map(v => Math.round(v * 0.82)) : col;
    if (wall) {
      if (p.tr === 2) return col.map(v => Math.round(v * (p.trLit ? 0.9 : 0.76)));
      return p.trLit ? E[0] : E[4];
    }
    if (muddy && vnoise(px, py, 8, 175) < 0.4 + s.mud * 0.6) {
      if (s.water > 0.2 && vnoise(px, py, 11, 176) > 0.72) return (s.ice === 'none' ? null : ice(px, py, s.ice)) ?? C.i4; // a puddle in the rut
      return mud();
    }
    if (p.tr === 3 && hash01(px, py, 177) < 0.03) return hash01(px, py, 178) < 0.5 ? C.r1 : C.r3; // stones
    const floor = ramp(E, (p.tr === 2 ? 1.6 : 1.1) + a * 1.4 + (vnoise(px, py, 5, 179) - 0.5) * 1.2, px, py, 15);
    return p.tr === 2 && hash01(px, py, 180) < 0.25 ? mix(floor, col, 0.5) : floor;
  }

  // ---------------------------------------------------------------- USED GROUND
  const USED = ['worked', 'grazed', 'felled', 'picked'];
  /** The cell's used-ground levels at a pixel, interpolated between cell centres like the snow. */
  function usedAt(px, py) {
    const cx = Math.floor(px / CELL), cy = Math.floor(py / CELL), st = cell(cx, cy).st;
    const fx = (px + 0.5) / CELL - cx - 0.5, fy = (py + 0.5) / CELL - cy - 0.5;
    const ox = Math.floor(fx), oy = Math.floor(fy), tx = fx - ox, ty = fy - oy;
    const o = {};
    for (const key of USED) {
      const v = (dx, dy) => st[(oy + dy + 2) * 5 + ox + dx + 2]?.[key] ?? 0;
      o[key] = (v(0, 0) * (1 - tx) + v(1, 0) * tx) * (1 - ty) + (v(0, 1) * (1 - tx) + v(1, 1) * tx) * ty;
    }
    return o;
  }
  /** Patchy where little is used, solid where much is: the same rule as grazing ground's trampling. */
  const inRegion = (px, py, level, seed) => level > 0 && vnoise(px, py, 14, seed) * 0.5 + vnoise(px, py, 45, seed + 1) * 0.5 > 1.02 - level * 0.97;
  /**
   * Marks scattered on a jittered world grid of `step` px: each grid point within `reach` whose roll
   * passes `density(level at the mark)` inside its region, as { dx, dy, a, b, c } (offset from the
   * mark, three rolls).
   */
  function marks(px, py, step, seed, reach, key, density) {
    const out = [];
    const gx0 = Math.floor((px - reach) / step), gx1 = Math.floor((px + reach) / step);
    const gy0 = Math.floor((py - reach) / step), gy1 = Math.floor((py + reach) / step);
    for (let gy = gy0; gy <= gy1; gy++) for (let gx = gx0; gx <= gx1; gx++) {
      const x = gx * step + lattice(gx, gy, seed + 1) * step, y = gy * step + lattice(gx, gy, seed + 2) * step;
      if (x < 0 || y < 0 || x >= W * CELL || y >= H * CELL) continue;
      const level = usedAt(Math.floor(x), Math.floor(y))[key];
      if (!inRegion(x, y, level, seed + 50) || lattice(gx, gy, seed) >= density(level)) continue;
      const p = classify(Math.floor(x), Math.floor(y));
      if (!p || p.water || p.mountain || p.tr) continue;
      out.push({ dx: px - x, dy: py - y, a: lattice(gx, gy, seed + 3), b: lattice(gx, gy, seed + 4), c: lattice(gx, gy, seed + 5) });
    }
    return out;
  }
  /** Distance from an offset to a mark's short segment, and which side of it (lower right > 0). */
  function stroke(m, len) {
    const ang = m.c * Math.PI, ux = Math.cos(ang), uy = Math.sin(ang);
    const t = Math.max(-len / 2, Math.min(len / 2, m.dx * ux + m.dy * uy));
    const ox = m.dx - ux * t, oy = m.dy - uy * t;
    let nx = -uy, ny = ux;
    if (nx + ny < 0) { nx = -nx; ny = -ny; }
    return { d: Math.hypot(ox, oy), side: ox * nx + oy * ny };
  }
  const STRAW = { summer: hex('#a49a62'), autumn: hex('#9b8a62'), winter: hex('#9b8a62') };
  const DUNG = hex('#2a2116'), CHIP = [hex('#e6d29c'), hex('#c8a96c')], SLASH = [hex('#2f3a26'), hex('#4a3a26')];

  /** Which style (A, B or C) each kind is drawn in: world.used, else A. */
  const STYLE = { worked: 'A', grazed: 'A', felled: 'A', picked: 'A', ...(world.used ?? {}) };
  /** A pit lit from the top left: its upper-left wall in shadow, the rim below-right catching light. */
  const pitAt = (px, py, scale, seed, cut) => {
    const pit = (x, y) => vnoise(x, y, scale, seed) > cut;
    return pit(px, py) ? (pit(px - 1, py - 1) ? 'floor' : 'wall') : pit(px - 1, py - 1) ? 'rim' : null;
  };
  const snowPit = k => k === 'floor' ? PACKED[2] : k === 'wall' ? PACKED[3] : k === 'rim' ? C.s0 : null;

  /**
   * Used ground over the ground's own colour, under worn routes, lit from the top left like the rest.
   * Each kind has three styles, A, B and C (the page's key says what each is); felled's sprites are in
   * spriteAt.
   */
  function used(col, p, px, py, snowy, s, n) {
    if (p.water || p.mountain) return col;
    const u = usedAt(px, py);
    if (!(u.worked || u.grazed || u.felled || u.picked)) {
      // marks reach a few pixels past their cell's levels
      const any = USED.some(k => [[-8, 0], [8, 0], [0, -8], [0, 8]].some(([ox, oy]) => usedAt(Math.max(0, px + ox), Math.max(0, py + oy))[k] > 0));
      if (!any) return col;
    }
    const ctx = { px, py, p, u, snowy, s, n, pal: world.palette, E: EARTH[world.palette === 'summer' ? 'summer' : 'autumn'],
      bare: () => sample(`terrain/ground/${p.kind}_${n}_${world.palette}`, px, py) ?? EARTH.autumn[1] };
    for (const kind of ['felled', 'worked', 'grazed', 'picked']) {
      const r = PAINT[kind][STYLE[kind]](col, ctx);
      if (r.stop) return r.col;
      col = r.col;
    }
    return col;
  }
  const done = col => ({ col, stop: true }), keep = col => ({ col, stop: false });

  const PAINT = {
    felled: {
      // A: slash and pale chips strewn among the stumps and trunks.
      A(col, { px, py, p, u, snowy }) {
        if (u.felled > 0 && inRegion(px, py, u.felled, 340)) {
          if (hash01(px, py, 341) < 0.008 * u.felled) return done(CHIP[hash01(px, py, 342) < 0.6 ? 0 : 1]);
          if (snowy && vnoise(px, py, 2.4, 343) > 0.85) return done(PACKED[2]);
        }
        if (p.kind === 'forest' || p.kind === 'clearing') for (const m of marks(px, py, 8, 350, 4, 'felled', l => l * 0.5)) {
          const k = stroke(m, 3 + m.a * 4);
          if (k.d < 0.55 && !(snowy && vnoise(px, py, 2, 351) > 0.72)) return done(SLASH[m.b < 0.6 ? 0 : 1]);
        }
        return keep(col);
      },
      // B: a clean clearing: stumps alone, each in a halo of sawdust and chips; open ground between.
      B(col, { px, py, u, snowy }) {
        for (const m of stumpsNear(px, py)) {
          const d = Math.hypot(m.dx, m.dy - 1);
          if (d < 3.2 && hash01(px, py, 361) < 0.32 - d * 0.08) return done(CHIP[hash01(px, py, 362) < 0.5 ? 0 : 1]);
          if (snowy && d < 4.5 && d >= 2 && hash01(px, py, 363) < 0.3) return done(PACKED[1]);
        }
        return keep(col);
      },
      // C: stumps alone, the ground between scored where trunks were dragged out.
      C(col, { px, py, p, u, snowy, E }) {
        if (u.felled > 0 && (p.kind === 'forest' || p.kind === 'clearing') && inRegion(px, py, u.felled, 370)) {
          const drag = Math.abs(vnoise(px * 0.9 + py * 0.3, py * 0.15, 9, 371) - 0.5);
          if (drag < 0.025) return done(snowy ? PACKED[3] : E[3]);
          if (drag < 0.045) return done(snowy ? PACKED[1] : col.map(v => Math.round(v * 0.85)));
          if (hash01(px, py, 372) < 0.004) return done(CHIP[0]);
        }
        return keep(col);
      },
    },
    worked: {
      // A: holes dug with their spoil heaped beside; boot dimples or turned clods between.
      A(col, { px, py, u, snowy, E, pal }) {
        let best = null;
        for (const m of marks(px, py, 15, 400, 9, 'worked', l => 0.15 + l * 0.4)) {
          const r = 3 + m.a * 2.2, ang = m.c * Math.PI * 2, hx = Math.cos(ang) * r * 1.25, hy = Math.sin(ang) * r * 1.25;
          const rough = (vnoise(px, py, 2.5, 401) - 0.5) * 0.45;
          const dh = Math.hypot(m.dx, m.dy) / r + rough;
          if (dh < 1 && (!best || best.k !== 'hole' || dh < best.d)) { best = { k: 'hole', d: dh, m }; continue; }
          const sx = m.dx - hx, sy = m.dy - hy, ds = Math.hypot(sx, sy) / (r * 0.85) + rough;
          if (ds < 1 && !best) best = { k: 'heap', d: ds, lit: sx + sy > 0 };
        }
        if (best?.k === 'hole') {
          const wall = best.d > 0.55 && best.m.dx + best.m.dy < 0;
          if (snowy) return done(wall ? (best.d > 0.8 ? C.s4 : PACKED[3]) : ramp(E, 2.4 + (vnoise(px, py, 2, 402) - 0.5) * 2.2, px, py, 40));
          return done(wall ? E[4] : ramp(E, 2.8 + (vnoise(px, py, 2, 402) - 0.5) * 1.8, px, py, 40));
        }
        if (best?.k === 'heap') {
          if (snowy) return done(hash01(px, py, 403) < 0.12 ? E[2] : best.lit ? (best.d < 0.6 ? C.s1 : C.s0) : PACKED[best.d > 0.7 ? 2 : 1]);
          return done(best.lit ? (hash01(px, py, 404) < 0.3 ? E[0] : E[1]) : E[3]);
        }
        if (u.worked > 0 && inRegion(px, py, u.worked, 410)) {
          if (snowy) { const k = snowPit(pitAt(px, py, 2.4, 411, 0.83)); if (k) return done(k); }
          else {
            const clod = (x, y) => vnoise(x, y, 1.8, 412) > 0.7 && vnoise(x, y, 7, 413) > 0.5;
            if (clod(px, py)) return done(clod(px - 1, py - 1) ? E[2] : E[0]);
            if (clod(px - 1, py - 1)) return done(E[4]);
            if (hash01(px, py, 414) < 0.012) return done(STRAW[pal].map(v => Math.min(255, v + 40)));
          }
        }
        return keep(col);
      },
      // B: scraped: broad patches where the snow (or the turf) was scraped back in strokes, all one way.
      B(col, { px, py, u, snowy, E, bare }) {
        if (!(u.worked > 0 && inRegion(px, py, u.worked, 420))) return keep(col);
        const patch = vnoise(px, py, 11, 421) * 0.7 + vnoise(px, py, 4, 422) * 0.3;
        if (patch < 0.5) return keep(col);
        const streak = vnoise(px * 0.35 + py * 0.35, (py - px) * 1.4, 3, 423); // strokes run down-right
        if (snowy) {
          if (streak > 0.62) return done(mix(bare(), E[2], 0.35));
          if (streak > 0.5) return done(PACKED[3]);
          return done(patch > 0.62 ? PACKED[1] : PACKED[0]);
        }
        if (streak > 0.58) return done(ramp(E, 2.2 + (vnoise(px, py, 2, 424) - 0.5) * 1.6, px, py, 41));
        return done(mix(col, E[1], 0.45));
      },
      // C: small digging-stick pits, dense, linked by the forager's wandering footpath.
      C(col, { px, py, u, snowy, E }) {
        for (const m of marks(px, py, 6, 430, 2, 'worked', l => 0.1 + l * 0.35)) {
          const d = Math.hypot(m.dx, m.dy);
          if (d < 1.1) return done(snowy ? E[3] : E[4]);
          if (d < 1.9 && m.dx + m.dy > 0) return done(snowy ? C.s0 : E[0]);
          if (d < 1.9) return done(snowy ? PACKED[3] : E[3]);
        }
        if (u.worked > 0 && inRegion(px, py, u.worked, 431)) {
          const path = Math.abs(vnoise(px, py, 16, 432) - 0.5);
          if (path < 0.03) return done(snowy ? PACKED[2] : col.map(v => Math.round(v * 0.8)));
        }
        return keep(col);
      },
    },
    grazed: {
      // A: feeding craters pawed through the snow, with a thrown rim; bare ground cropped pale and bitten.
      A(col, { px, py, u, snowy, E, pal, bare }) {
        if (snowy) {
          let cr = null;
          for (const m of marks(px, py, 9, 450, 6, 'grazed', l => 0.2 + l * 0.65)) {
            const rx = 2.4 + m.a * 1.6, ry = 1.7 + m.b * 1.0;
            const d = Math.hypot(m.dx / rx, m.dy / ry) + (vnoise(px, py, 2, 451) - 0.5) * 0.3;
            if (d < 1.55 && (!cr || d < cr.d)) cr = { d, m, rx, ry };
          }
          if (cr && cr.d < 1) {
            if (cr.d > 0.55 && cr.m.dx / cr.rx + cr.m.dy / cr.ry < -0.3) return done(PACKED[3]);
            const g = bare();
            return done(hash01(px, py, 452) < 0.35 ? mix(g, STRAW[pal], 0.5) : g.map(v => Math.round(v * 0.82)));
          }
          if (cr) return done(cr.m.dx + cr.m.dy > 0 ? C.s0 : PACKED[1]);
          if (u.grazed > 0 && inRegion(px, py, u.grazed, 460)) { const k = snowPit(pitAt(px, py, 2.6, 461, 0.84)); if (k) return done(k); }
        } else if (u.grazed > 0 && inRegion(px, py, u.grazed, 460)) {
          if (vnoise(px, py, 3, 462) > 0.74) return done(mix(col, E[1], 0.7));
          if (vnoise(px, py, 6, 463) > 0.36) col = mix(col, STRAW[pal], 0.5);
        }
        return dung(col, px, py, 0.22);
      },
      // B: a grazed lawn: one even cropped tone with a crisp edge; in snow, trampled flat and grey all over.
      B(col, { px, py, u, snowy, pal }) {
        if (!(u.grazed > 0 && inRegion(px, py, u.grazed, 470 + 3))) return keep(col);
        if (snowy) {
          const k = pitAt(px, py, 2, 474, 0.78);
          if (k) return done(snowPit(k));
          return done(mix(col, ramp(PACKED, 1.1 + (vnoise(px, py, 5, 475) - 0.5) * 1.4, px, py, 42), 0.6));
        }
        const even = mix(col, STRAW[pal], 0.55);
        return keep(mix(even, STRAW[pal].map(v => v * 0.9), hash01(px, py, 476) * 0.25));
      },
      // C: barely there: the ground untouched but for droppings and browsed shrubs, and a few hoof dimples.
      C(col, { px, py, u, snowy }) {
        if (snowy && u.grazed > 0 && inRegion(px, py, u.grazed, 480)) { const k = snowPit(pitAt(px, py, 2.6, 481, 0.88)); if (k) return done(k); }
        return dung(col, px, py, 0.45);
      },
    },
    picked: {
      // A: stick-shaped hollows lifted out of the snow; pale flattened strips where they lay.
      A(col, { px, py, u, snowy, pal }) {
        for (const m of marks(px, py, 9, 500, 5, 'picked', l => 0.15 + l * 0.6)) {
          const k = stroke(m, 3 + m.a * 4);
          if (snowy) {
            if (k.d < 0.9) return done(k.side < 0 ? PACKED[3] : PACKED[2]);
            if (k.d < 1.7 && k.side > 0) return done(C.s0);
          } else {
            if (k.d < 1.0) return done(mix(col, STRAW[pal], 0.7).map(v => Math.min(255, Math.round(v * 1.22))));
            if (k.d < 1.8 && k.side < 0) return done(col.map(v => Math.round(v * 0.7)));
          }
        }
        if (u.picked > 0 && inRegion(px, py, u.picked, 510) && snowy) {
          const k = pitAt(px, py, 2.4, 511, 0.86);
          if (k === 'floor' || k === 'wall') return done(PACKED[2]);
          if (k) return done(C.s0);
        }
        return keep(col);
      },
      // B: a gatherer's round: a boot track wandering from one round scuff to the next.
      B(col, { px, py, u, snowy, E }) {
        for (const m of marks(px, py, 12, 520, 4, 'picked', l => 0.2 + l * 0.6)) {
          const d = Math.hypot(m.dx, m.dy);
          if (d < 2.4) return done(snowy ? (m.dx + m.dy < 0 ? PACKED[3] : PACKED[2]) : mix(col, E[1], 0.5));
          if (d < 3.2) return done(snowy ? (m.dx + m.dy > 0 ? C.s0 : PACKED[1]) : col.map(v => Math.round(v * 0.82)));
        }
        if (u.picked > 0 && inRegion(px, py, u.picked, 521)) {
          const line = Math.abs(vnoise(px, py, 13, 522) - 0.5);
          if (line < 0.022 && hash01(Math.floor(px / 2), Math.floor(py / 2), 523) < 0.7) return done(snowy ? PACKED[3] : col.map(v => Math.round(v * 0.72)));
        }
        return keep(col);
      },
      // C: a swept floor: the litter gone, the ground smoother and plainer than round it.
      C(col, { px, py, p, n, u, snowy }) {
        if (!(u.picked > 0 && inRegion(px, py, u.picked, 530))) return keep(col);
        if (snowy) {
          const k = pitAt(px, py, 3, 531, 0.9);
          if (k) return done(snowPit(k));
          return keep(col);
        }
        // the ground's own colour, flattened toward its local average
        const avg = [0, 0, 0], kind = `terrain/ground/${p.kind}_${n}_${world.palette}`;
        for (const [ox, oy] of [[-3, 0], [3, 0], [0, -3], [0, 3]]) { const c2 = sample(kind, Math.max(0, px + ox), Math.max(0, py + oy)) ?? col; avg[0] += c2[0]; avg[1] += c2[1]; avg[2] += c2[2]; }
        const flat = mix(col, mix(STRAW[world.palette], [avg[0] / 4, avg[1] / 4, avg[2] / 4], 0.6), 0.6);
        return keep(flat.map(v => Math.min(255, Math.round(v * 1.06))));
      },
    },
  };
  /** Droppings: small dark pellets, 1-2 px, scattered where animals fed. */
  function dung(col, px, py, rate) {
    for (const m of marks(px, py, 6, 470, 1, 'grazed', l => l * rate))
      if (Math.abs(m.dx) < 1 && Math.abs(m.dy) < 1) return done(Math.round(m.dx + 0.5) === 0 ? DUNG : DUNG.map(v => v + 18));
    return keep(col);
  }
  /** Stump anchors near a pixel (spriteAt's grid), as offsets: for the chips round them. */
  function stumpsNear(px, py) {
    const out = [];
    for (let gy = Math.floor((py - 5) / STEP); gy <= Math.floor((py + 5) / STEP); gy++)
      for (let gx = Math.floor((px - 5) / STEP); gx <= Math.floor((px + 5) / STEP); gx++) {
        if (gx < 0 || gy < 0) continue;
        const s = spriteAt(gx, gy);
        if (s?.stump) out.push({ dx: px - s.x, dy: py - s.y });
      }
    return out;
  }

  /**
   * Cell state numbers at a pixel, interpolated between cell centres, so snow deepens smoothly from
   * cell to cell rather than stepping at their borders.
   */
  function between(px, py, keys) {
    const cx = Math.floor(px / CELL), cy = Math.floor(py / CELL), st = cell(cx, cy).st;
    const fx = (px + 0.5) / CELL - cx - 0.5, fy = (py + 0.5) / CELL - cy - 0.5;
    const ox = Math.floor(fx), oy = Math.floor(fy), tx = fx - ox, ty = fy - oy;
    return keys.map(key => {
      const v = (dx, dy) => {
        const x = st[(oy + dy + 2) * 5 + ox + dx + 2][key];
        if (!Number.isFinite(x)) throw new Error(`cell state near (${cx}, ${cy}) has no number "${key}": ${x}`);
        return x;
      };
      return (v(0, 0) * (1 - tx) + v(1, 0) * tx) * (1 - ty) + (v(0, 1) * (1 - tx) + v(1, 1) * tx) * ty;
    });
  }

  // One world mask decides where the dusting, patches and full cover lie, so deeper snow grows from
  // the same hollows. Its noise lies almost wholly within 0.2..0.8, so a cover's threshold spans that range:
  // a little snow shows a little, and half cover is world.py's half.
  const threshold = cover => 0.8 - cover * 0.6;
  const snowed = (px, py, cover) => cover >= 1 || (cover > 0 && snowField(px, py) > threshold(cover));

  /**
   * Bakes the pixels of cells [x0, x1) x [y0, y1) into out (RGBA, (x1 - x0) * CELL wide), then the
   * sprites over them. Cells may be baked in any order and in separate calls; sprites last.
   */
  function bakeCell(out, x0, y0, x1, cx, cy) {
    const stride = (x1 - x0) * CELL;
    for (let y = 0; y < CELL; y++) for (let x = 0; x < CELL; x++) {
      const px = cx * CELL + x, py = cy * CELL + y, col = colour(px, py);
      const i = (((cy - y0) * CELL + y) * stride + (cx - x0) * CELL + x) * 4;
      if (!col) { out[i + 3] = 0; continue; }
      out[i] = col[0]; out[i + 1] = col[1]; out[i + 2] = col[2]; out[i + 3] = 255;
    }
  }

  const solid = p => !p || p.water || p.mountain || p.tr || (p.feature && p.feature !== 'cliffshadow');
  /**
   * The sprite standing at grid point (gx, gy) of the jittered world grid: { x, y, art, shadow, laden }
   * with (x, y) its bottom-centre pixel, or null. One rule, for baking sprites and for what they cover.
   */
  function spriteAt(gx, gy) {
    const ax = gx * STEP + Math.floor(lattice(gx, gy, 101) * STEP), ay = gy * STEP + Math.floor(lattice(gx, gy, 102) * STEP);
    const roll = lattice(gx, gy, 103), r = lattice(gx, gy, 104);
    const dens = vnoise(ax, ay, 40, 105) * 0.7 + vnoise(ax, ay, 12, 106) * 0.3;
    const p = classify(ax, ay);
    if (solid(p)) return null;
    const t = p.kind, laden = p.state.laden;
    let what = null;
    if (t === 'forest' && dens > 0.2 && roll < 0.92) what = 'LLMMS'[Math.floor(r * 5)];
    else if (t === 'clearing' && dens > 0.6 && roll < 0.14) what = 'MSS'[Math.floor(r * 3)];
    else if (t === 'clearing' && dens > 0.35 && roll >= 0.14 && roll < 0.34) what = 'H';
    else if ((t === 'plain' || t === 'hills') && dens > 0.68 && roll < 0.06) what = 'SM'[Math.floor(r * 2)];
    else if ((t === 'plain' || t === 'hills') && dens > 0.5 && roll >= 0.06 && roll < 0.16) what = 'H';
    else if (t === 'rock' && roll < 0.3) what = 'B';
    else if (t === 'hills' && roll >= 0.16 && roll < 0.24) what = 'B';
    else if (t === 'marsh' && roll < (laden ? 0.45 : 1) && dens > 0.25) what = 'R'; // snow buries reeds
    // USED GROUND: browsed shrubs and cropped reeds are gone; a felled tree leaves a stump, or lies
    // where it fell. A few stumps where scattered trees stood on open ground.
    const u = usedAt(ax, ay);
    if (u.grazed > 0 && (what === 'H' || what === 'R') && lattice(gx, gy, 311) < u.grazed * 0.75) what = null;
    // A: stumps, a trunk lying here and there; B and C: stumps alone (C drags the trunks out, in used()).
    const fallen = { A: 'G', B: 'T', C: 'P' }[STYLE.felled], fallenShare = { A: 0.16, B: 0, C: 0 }[STYLE.felled];
    if (u.felled > 0 && 'LMS'.includes(what ?? '-') && lattice(gx, gy, 312) < u.felled * 0.85) what = lattice(gx, gy, 313) < fallenShare ? fallen : 'T';
    else if (u.felled > 0 && !what && lattice(gx, gy, 314) < u.felled * 0.035) what = 'T';
    // stump: one proposal, or several mixed, each stump one of them
    if (what === 'T') { const pick = [STYLE.stump ?? 0].flat(), st = STUMPS[pick[Math.floor(lattice(gx, gy, 316) * pick.length)]]; return { x: ax, y: ay, art: laden ? st.snow : st.bare, shadow: true, laden, stump: true }; }
    if (what === 'G') return { x: ax, y: ay, art: (laden ? LOGS_SNOW : LOGS)[Math.floor(lattice(gx, gy, 315) * 3)], shadow: true, laden };
    if (what === 'P') return { x: ax, y: ay, art: laden ? BRUSH_SNOW : BRUSH, shadow: true, laden };
    if (!what) return null;
    let name, shadow;
    if ('LMS'.includes(what)) { name = `spruce_${what.toLowerCase()}`; shadow = true; }
    else if (what === 'B') { name = 'boulder'; shadow = false; }
    else if (what === 'H') { name = 'shrub'; shadow = !laden; }
    else { name = `reed_${2 + (ax * 7 + ay * 3) % 3}`; shadow = false; }
    return { x: ax, y: ay, art: texture(spriteArt(name, world.palette, laden)), shadow, laden };
  }
  // Sprites are at most 12 rows tall and 9 wide, standing on their bottom-centre pixel.
  const SPRITE_UP = 12, SPRITE_SIDE = 5;

  /** Whether a tree, shrub, boulder or reed stands over a world pixel. */
  function covered(px, py) {
    const MW = W * CELL, MH = H * CELL;
    if (px < 0 || py < 0 || px >= MW || py >= MH) return false;
    const gx0 = Math.max(0, Math.floor((px - SPRITE_SIDE) / STEP)), gx1 = Math.min(MW / STEP - 1, Math.floor((px + SPRITE_SIDE) / STEP));
    const gy0 = Math.max(0, Math.floor(py / STEP)), gy1 = Math.min(MH / STEP - 1, Math.floor((py + SPRITE_UP) / STEP));
    for (let gy = gy0; gy <= gy1; gy++) for (let gx = gx0; gx <= gx1; gx++) {
      const s = spriteAt(gx, gy);
      if (!s) continue;
      const i = px - (s.x - Math.floor(s.art.w / 2)), j = py - (s.y - s.art.h + 1);
      if (i >= 0 && i < s.art.w && j >= 0 && j < s.art.h && s.art.data[(j * s.art.w + i) * 4 + 3]) return true;
    }
    return false;
  }

  function bakeSprites(out, x0, y0, x1, y1) {
    const stride = (x1 - x0) * CELL, X0 = x0 * CELL, Y0 = y0 * CELL, X1 = x1 * CELL, Y1 = y1 * CELL;
    const MW = W * CELL, MH = H * CELL, pal = world.palette;
    const put = (x, y, col) => {
      if (x < X0 || x >= X1 || y < Y0 || y >= Y1) return;
      const i = ((y - Y0) * stride + (x - X0)) * 4;
      out[i] = col[0]; out[i + 1] = col[1]; out[i + 2] = col[2]; out[i + 3] = 255;
    };
    const blocked = (x, y) => solid(classify(x, y));
    const found = [];
    // Any anchor whose sprite (up to 12 rows tall, 9 wide, a 2-row shadow) can reach this area.
    const gx0 = Math.max(0, Math.floor((X0 - 8) / STEP)), gx1 = Math.min(MW / STEP - 1, Math.floor((X1 + 8) / STEP));
    const gy0 = Math.max(0, Math.floor((Y0 - 4) / STEP)), gy1 = Math.min(MH / STEP - 1, Math.floor((Y1 + 14) / STEP));
    for (let gy = gy0; gy <= gy1; gy++) for (let gx = gx0; gx <= gx1; gx++) {
      const s = spriteAt(gx, gy);
      if (s) found.push(s);
    }
    found.sort((a, b) => a.y - b.y || a.x - b.x);
    for (const { x, y, art: sp, shadow, laden } of found) {
      const shadowTones = laden ? [C.s4, C.s3] : [SHADOW[pal]];
      if (shadow) for (let xx = 0; xx < Math.floor(sp.w / 2) + 2; xx++) shadowTones.forEach((tone, yy) => {
        const sx = x + xx - 1, sy = y + yy;
        if (sx >= 0 && sx < MW && sy >= 0 && sy < MH && sx >= X0 && sx < X1 && sy >= Y0 && sy < Y1 && !blocked(sx, sy)) put(sx, sy, tone);
      });
      const left = x - Math.floor(sp.w / 2), top = y - sp.h + 1;
      for (let j = 0; j < sp.h; j++) for (let i = 0; i < sp.w; i++) {
        const k = (j * sp.w + i) * 4, sx = left + i, sy = top + j;
        if (sp.data[k + 3] && sx >= 0 && sx < MW && sy >= 0 && sy < MH) put(sx, sy, [sp.data[k], sp.data[k + 1], sp.data[k + 2]]);
      }
    }
  }

  return { bakeCell, bakeSprites, classify, covered };
}

// ---------------------------------------------------------------- one cell on its own
/**
 * How far a cell's finished pixels reach for their inputs: sprites anchored in the next cell read
 * that cell's 5x5 neighbourhood, so terrain three cells away and ground state two cells away.
 */
export const REACH = 3, GROUND_REACH = 2;
const SIDE = 2 * REACH + 1;

/** fn(x, y) for every cell within REACH of (cx, cy), row by row, clamped to the map as the baker clamps. */
export function around(width, height, cx, cy, fn) {
  const out = new Array(SIDE * SIDE);
  for (let oy = -REACH; oy <= REACH; oy++) for (let ox = -REACH; ox <= REACH; ox++)
    out[(oy + REACH) * SIDE + ox + REACH] = fn(Math.min(width - 1, Math.max(0, cx + ox)), Math.min(height - 1, Math.max(0, cy + oy)));
  return out;
}

/**
 * The finished pixels (ground and sprites, RGBA, CELL x CELL) of cell (cx, cy), from its
 * neighbourhood alone: the same pixels as baking the whole map, so a cell can be baked anywhere
 * (a worker) and kept until its neighbourhood changes.
 * job: { width, height, cx, cy, world, terrain, states, pieces, trails } with terrain and states from
 * around(), pieces from piecesNear() and trails from trailsNear().
 */
export function bakeAlone({ width, height, cx, cy, world, terrain, states, pieces = [], trails = [] }, tex) {
  const look = (arr, x, y) => {
    const dx = x - cx + REACH, dy = y - cy + REACH;
    if (dx < 0 || dy < 0 || dx >= SIDE || dy >= SIDE) throw new Error(`cell (${cx}, ${cy}) read (${x}, ${y}), beyond its reach`);
    return arr[dy * SIDE + dx];
  };
  const baker = createBaker({ width, height, terrainAt: (x, y) => look(terrain, x, y), pieces, trails }, (x, y) => look(states, x, y), world, tex);
  const out = new Uint8ClampedArray(CELL * CELL * 4);
  baker.bakeCell(out, cx, cy, cx + 1, cx, cy);
  baker.bakeSprites(out, cx, cy, cx + 1, cy + 1);
  return out;
}
