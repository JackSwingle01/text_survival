// The map's ground follows the Sim's ground, not the calendar: run with
//   node --test tools/terrain.test.mjs
// Oracles are the brief's (0 snow never draws snow, deep snow never draws bare) and the art on disk.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  createBaker,
  bakeAlone,
  around,
  edgePieces,
  piecesNear,
  trailsNear,
  REACH,
  GROUND_REACH,
  wantedArt,
  resolveArt,
  ice,
  snowField,
  PAINTED,
  CELL,
  SRC,
  VARIANTS,
  variant,
  trackMarks,
  printPixels,
} from '../App/wwwroot/terrain-core.js';
import { trailsOf, trailsSignature } from '../App/wwwroot/terrain.js';
import { cellState, worldState, createGround, GROUND, SEASONS, BARE } from '../App/wwwroot/ground-state.js';
import { decodePng } from './png.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const icons = path.resolve(here, '../../../assets/icons');
const fixture = JSON.parse(fs.readFileSync(path.join(here, 'fixtures/seed17.json'), 'utf8'));
const CODES = {
  forest: 'F',
  clearing: 'C',
  plain: 'P',
  hills: 'H',
  water: 'W',
  marsh: 'M',
  rock: 'R',
  mountain: 'X',
  deepwater: 'D',
  cavefloor: 'c',
};
const TERRAIN = Object.fromEntries(Object.entries(CODES).map(([k, v]) => [v, k]));

const textures = new Map();
const tex = (name) => {
  if (!textures.has(name)) textures.set(name, decodePng(path.join(icons, `${name}.png`)));
  return textures.get(name);
};
const resolved = new Map();
function sampleOf(name, px, py) {
  if (!resolved.has(name)) resolved.set(name, tex(resolveArt(name)));
  const t = resolved.get(name),
    sx = Math.floor(px / SRC),
    sy = Math.floor(py / SRC);
  const x = Math.floor(((px - sx * SRC) * t.w) / SRC),
    y = Math.floor(((py - sy * SRC) * t.h) / SRC),
    i = (y * t.w + x) * 4;
  return t.data[i + 3] ? [t.data[i], t.data[i + 1], t.data[i + 2]] : null;
}

const WET = (t) => t === 'water' || t === 'deepwater';

/** The fixture as a MapDto with every tile in sight, `surfaceOf(x, y)` as its ground, and its lake and deep-water tiles ice when `frozen`. */
function mapDto(surfaceOf, frozen = false) {
  const { W, H } = fixture,
    surface = [],
    frozenWater = [];
  let known = '';
  for (let y = 0; y < H; y++)
    for (let x = 0; x < W; x++) {
      known += CODES[fixture.terrain[y][x]];
      const s = surfaceOf(x, y);
      if (s) surface.push({ i: y * W + x, ...s });
      if (frozen && WET(fixture.terrain[y][x])) frozenWater.push(y * W + x);
    }
  return { width: W, height: H, known, visible: [...Array(W * H).keys()], surface, frozenWater };
}

/** Land cells far enough from water and mountains that every pixel is the cell's own ground. */
function openLand(terrain) {
  const out = [];
  for (let y = 2; y < fixture.H - 2; y++)
    for (let x = 2; x < fixture.W - 2; x++) {
      let ok = true;
      for (let dy = -2; dy <= 2; dy++)
        for (let dx = -2; dx <= 2; dx++) if (fixture.terrain[y + dy][x + dx] !== terrain) ok = false;
      if (ok) out.push([x, y]);
    }
  return out;
}

/** Per pixel of cell (cx, cy) baked from `m`: whether it is any snow layer, the bare ground, or neither. */
function layers(m, cx, cy, world) {
  const ground = createGround((c) => TERRAIN[c]);
  ground.see(m);
  const baker = createBaker(
    { width: m.width, height: m.height, terrainAt: (x, y) => TERRAIN[m.known[y * m.width + x]] },
    ground.stateAt,
    world,
    (n) => tex(n),
  );
  const out = new Uint8ClampedArray(CELL * CELL * 4);
  baker.bakeCell(out, cx, cy, cx + 1, cx, cy);
  const terrain = TERRAIN[m.known[cy * m.width + cx]],
    flav = { hills: 'rugged', rock: 'crag' }[terrain] ?? 'flat';
  let snow = 0,
    bare = 0;
  for (let y = 0; y < CELL; y++)
    for (let x = 0; x < CELL; x++) {
      const px = cx * CELL + x,
        py = cy * CELL + y,
        i = (y * CELL + x) * 4,
        got = [out[i], out[i + 1], out[i + 2]];
      const n = variant(Math.floor(px / SRC), Math.floor(py / SRC), VARIANTS) + 1;
      const g = sampleOf(`terrain/ground/${terrain}_${n}_${world.palette}`, px, py),
        isBare = g && String(g) === String(got);
      const isSnow = ['full', 'patchy', 'dust'].some((level) => {
        const s = sampleOf(`terrain/snow/${level}_${flav}_${n}`, px, py);
        return s && String(s) === String(got);
      });
      if (isSnow && !isBare) snow++;
      if (isBare && !isSnow) bare++;
    }
  return { snow, bare, pixels: CELL * CELL };
}

/** Of the pixels of cell (cx, cy) where `paint(n, px, py)` gives a colour that differs from the bare ground, the share baked in it. */
function shownShare(m, cx, cy, world, paint) {
  const ground = createGround((c) => TERRAIN[c]);
  ground.see(m);
  const baker = createBaker(
    { width: m.width, height: m.height, terrainAt: (x, y) => TERRAIN[m.known[y * m.width + x]] },
    ground.stateAt,
    world,
    (n) => tex(n),
  );
  const out = new Uint8ClampedArray(CELL * CELL * 4),
    terrain = TERRAIN[m.known[cy * m.width + cx]];
  baker.bakeCell(out, cx, cy, cx + 1, cx, cy);
  let shown = 0,
    total = 0;
  for (let y = 0; y < CELL; y++)
    for (let x = 0; x < CELL; x++) {
      const px = cx * CELL + x,
        py = cy * CELL + y,
        i = (y * CELL + x) * 4;
      const n = variant(Math.floor(px / SRC), Math.floor(py / SRC), VARIANTS) + 1;
      const a = paint(n, px, py),
        g = sampleOf(`terrain/ground/${terrain}_${n}_${world.palette}`, px, py);
      if (!a || String(a) === String(g)) continue;
      total++;
      if (String(a) === String([out[i], out[i + 1], out[i + 2]])) shown++;
    }
  return total ? shown / total : 0;
}

const dry = { snowCm: 0, crust: false, mudLevel: 0, waterCm: 0, ice: false };
const deep = { ...dry, snowCm: 40, crust: true };
const WINTER_WORLD = worldState({ season: 'Winter' }),
  SUMMER_WORLD = worldState({ season: 'Summer' });

test('a tile with no snow draws no snow layer, in winter colours too', () => {
  const cells = openLand('plain').concat(openLand('forest')).slice(0, 6);
  assert.ok(cells.length >= 2, 'fixture has open land');
  for (const world of [WINTER_WORLD, SUMMER_WORLD])
    for (const [x, y] of cells) {
      const r = layers(
        mapDto(() => dry),
        x,
        y,
        world,
      );
      assert.equal(r.snow, 0, `cell ${x},${y} with 0 cm of snow drew ${r.snow} snow pixels (${world.palette})`);
      assert.ok(r.bare > r.pixels * 0.5, `cell ${x},${y} with 0 cm of snow drew bare ground on only ${r.bare} pixels`);
    }
});

test('a tile under deep snow draws the snow layer, never bare ground, in summer colours too', () => {
  const cells = openLand('plain').concat(openLand('forest')).slice(0, 6);
  for (const world of [WINTER_WORLD, SUMMER_WORLD])
    for (const [x, y] of cells) {
      const r = layers(
        mapDto(() => deep),
        x,
        y,
        world,
      );
      assert.equal(r.bare, 0, `cell ${x},${y} under 40 cm of snow drew ${r.bare} bare pixels (${world.palette})`);
      assert.ok(r.snow > r.pixels * 0.9, `cell ${x},${y} under 40 cm of snow drew snow on only ${r.snow} pixels`);
    }
});

const art = (name) => (n, px, py) => sampleOf(name(n), px, py);

/**
 * A map of one terrain, `width` x `height` cells, with `snowCmAt(cx)` of snow down each column of
 * cells, baked. For each snow art, the pixels where it can be told from every other layer: per pixel
 * column the share of them that show it, and in all the count that show it.
 */
function snowArt(terrain, width, height, snowCmAt, world = WINTER_WORLD) {
  const baker = createBaker(
    { width, height, terrainAt: () => terrain },
    (cx) => cellState({ ...dry, snowCm: snowCmAt(cx) }, terrain),
    world,
    (n) => tex(n),
  );
  const PW = width * CELL,
    out = new Uint8ClampedArray(PW * height * CELL * 4),
    flav = { hills: 'rugged', rock: 'crag' }[terrain] ?? 'flat';
  for (let cy = 0; cy < height; cy++) for (let cx = 0; cx < width; cx++) baker.bakeCell(out, 0, 0, width, cx, cy);
  const ARTS = ['full', 'patchy', 'dust'],
    shown = { full: [], patchy: [], dust: [] },
    counts = { full: 0, patchy: 0, dust: 0, ground: 0 };
  let blind = 0;
  for (let px = 0; px < PW; px++) {
    const c = { full: [0, 0], patchy: [0, 0], dust: [0, 0] };
    for (let py = 0; py < height * CELL; py++) {
      const n = variant(Math.floor(px / SRC), Math.floor(py / SRC), VARIANTS) + 1,
        i = (py * PW + px) * 4;
      // Colours packed to one number (-1 where clear): the loop runs per pixel of the whole map.
      const got = (out[i] << 16) | (out[i + 1] << 8) | out[i + 2],
        at = (name) => {
          const v = sampleOf(name, px, py);
          return v ? (v[0] << 16) | (v[1] << 8) | v[2] : -1;
        };
      const s = {
        full: at(`terrain/snow/full_${flav}_${n}`),
        patchy: at(`terrain/snow/patchy_${flav}_${n}`),
        dust: at(`terrain/snow/dust_${flav}_${n}`),
        ground: at(`terrain/ground/${terrain}_${n}_${world.palette}`),
      };
      if (got === s.ground && s.full !== got && s.patchy !== got && s.dust !== got) counts.ground++;
      for (const k of ARTS) {
        if (s[k] === -1 || ['full', 'patchy', 'dust', 'ground'].some((o) => o !== k && s[o] === s[k])) continue;
        c[k][1]++;
        if (got === s[k]) {
          c[k][0]++;
          counts[k]++;
        }
      }
    }
    for (const k of ARTS) {
      if (!c[k][1]) blind++;
      shown[k].push(c[k][1] ? c[k][0] / c[k][1] : (shown[k].at(-1) ?? 0));
    }
  }
  assert.ok(
    blind < PW * ARTS.length * 0.02,
    `${blind} pixel columns have no pixel where some snow art can be told apart`,
  );
  return { shown, counts };
}

test('thin snow draws the patchy art with ground between, and no full cover', () => {
  for (const terrain of ['plain', 'hills', 'rock'])
    for (const cm of [6, 8, 9.5]) {
      const { counts } = snowArt(terrain, 4, 4, () => cm);
      assert.ok(counts.patchy > 0, `${cm} cm on ${terrain} drew no patchy art`);
      assert.ok(counts.ground > 0, `${cm} cm on ${terrain} showed no ground between the patches`);
      assert.equal(counts.full, 0, `${cm} cm on ${terrain} drew ${counts.full} pixels of full cover`);
    }
});

test('deep snow draws full cover and no patches, and closes over them only at full depth', () => {
  for (const terrain of ['plain', 'hills', 'rock']) {
    for (const cm of [GROUND.fullCm, 20, 40]) {
      const { counts } = snowArt(terrain, 4, 4, () => cm);
      assert.ok(counts.full > 0, `${cm} cm on ${terrain} drew no full cover`);
      assert.equal(counts.patchy, 0, `${cm} cm on ${terrain} drew ${counts.patchy} pixels of patchy art`);
    }
    const { counts } = snowArt(terrain, 4, 4, () => GROUND.fullCm - 1);
    assert.ok(
      counts.full > 0 && counts.patchy > 0,
      `${GROUND.fullCm - 1} cm on ${terrain}: full ${counts.full}, patches ${counts.patchy}`,
    );
  }
});

test("the dusting shows from a dusting's depth until patches cover it", () => {
  for (const terrain of ['plain', 'hills', 'rock']) {
    for (const cm of [(GROUND.dustCm + GROUND.patchyCm) / 2, GROUND.patchyCm, (GROUND.patchyCm + GROUND.patchedCm) / 2])
      assert.ok(snowArt(terrain, 4, 4, () => cm).counts.dust > 0, `no dusting at ${cm} cm on ${terrain}`);
    for (const cm of [GROUND.dustCm / 2, GROUND.patchedCm, (GROUND.patchedCm + GROUND.fullCm) / 2, GROUND.fullCm + 5]) {
      const { counts } = snowArt(terrain, 4, 4, () => cm);
      assert.equal(counts.dust, 0, `${cm} cm on ${terrain} drew ${counts.dust} pixels of dusting`);
    }
  }
});

test("the snow mask's noise lies almost wholly within the range its thresholds span", () => {
  let low = 0,
    high = 0,
    n = 0;
  for (let py = 0; py < 3000; py += 7)
    for (let px = 0; px < 3000; px += 7, n++) {
      const v = snowField(px, py);
      if (v < 0.2) low++;
      if (v > 0.8) high++;
    }
  assert.ok(
    low / n < 0.02 && high / n < 0.02,
    `${((low / n) * 100).toFixed(1)}% below 0.2, ${((high / n) * 100).toFixed(1)}% above 0.8`,
  );
});

test("bare plants take their season's palette", () => {
  const files = (palette) =>
    fs.readdirSync(path.join(icons, 'terrain/sprites')).filter((f) => f.endsWith(`_${palette}.png`));
  const colours = (palette) =>
    new Set(
      files(palette).flatMap((f) => {
        const t = decodePng(path.join(icons, 'terrain/sprites', f)),
          out = [];
        for (let i = 0; i < t.data.length; i += 4)
          if (t.data[i + 3]) out.push(String([t.data[i], t.data[i + 1], t.data[i + 2]]));
        return out;
      }),
    );
  const summer = colours('summer'),
    autumn = colours('autumn');
  const only = (a, b) => new Set([...a].filter((c) => !b.has(c)));
  const own = { summer: only(summer, autumn), autumn: only(autumn, summer) };
  // Spruce needles are the same in every palette; shrubs and reeds are not.
  const width = 8,
    height = 8,
    map = { width, height, terrainAt: (x) => (x < width / 2 ? 'clearing' : 'marsh') };
  for (const season of Object.keys(SEASONS)) {
    const world = worldState({ season }),
      bare = cellState(dry, 'clearing');
    const baker = createBaker(
        map,
        () => bare,
        world,
        (n) => tex(n),
      ),
      out = new Uint8ClampedArray(width * CELL * height * CELL * 4);
    baker.bakeSprites(out, 0, 0, width, height);
    const seen = { summer: 0, autumn: 0 };
    for (let i = 0; i < out.length; i += 4)
      if (out[i + 3])
        for (const p of ['summer', 'autumn']) if (own[p].has(String([out[i], out[i + 1], out[i + 2]]))) seen[p]++;
    const want = world.palette === 'summer' ? 'summer' : 'autumn',
      other = want === 'summer' ? 'autumn' : 'summer';
    assert.ok(
      seen[want] > 0 && seen[other] === 0,
      `${season} plants: ${seen.summer} summer pixels, ${seen.autumn} autumn`,
    );
  }
});

test("snow deepening from cell to cell shows no seam at the cells' edges", () => {
  // A centimetre more snow in each cell, through patches into full cover. A seam is a step in the art
  // shown across a cell edge larger than any across the middle of a cell. Only odd edges are compared:
  // at even ones the art's textures change variant, which changes the art shown with or without snow.
  const width = 11,
    k = CELL / 4,
    lo = GROUND.patchyCm,
    hi = GROUND.fullCm;
  const { shown } = snowArt('plain', width, 48, (cx) => lo + ((hi - lo) * cx) / (width - 1));
  for (const art of ['full', 'patchy']) {
    const a = shown[art],
      band = (x0, x1) => a.slice(x0, x1).reduce((u, v) => u + v, 0) / (x1 - x0);
    const step = (x) => Math.abs(band(x - k, x) - band(x, x + k));
    let within = 0;
    for (let cx = 0; cx < width; cx++) within = Math.max(within, step(cx * CELL + CELL / 2));
    for (let cx = 1; cx < width; cx += 2)
      assert.ok(
        step(cx * CELL) <= within * 1.25,
        `${art} art steps ${step(cx * CELL).toFixed(2)} at the edge of cell ${cx}, against at most ${within.toFixed(2)} inside a cell`,
      );
  }
});

test('dust, patches, mud and pond ice each draw their own art', () => {
  const [x, y] = openLand('plain').concat(openLand('forest'))[0];
  const cases = [
    ['dusting', { ...dry, snowCm: 2 }, art((n) => `terrain/snow/dust_flat_${n}`), 0.95],
    ['patchy snow', { ...dry, snowCm: GROUND.patchedCm }, art((n) => `terrain/snow/patchy_flat_${n}`), 0.8],
    ['soaked ground', { ...dry, mudLevel: 1 }, art((n) => `terrain/mud_${n}_summer`), 0.95],
    ['thick pond ice', { ...dry, waterCm: 5, ice: true }, (_n, px, py) => ice(px, py, 'thick'), 0.95],
    [
      'thin ice on a flooded cell',
      { ...dry, waterCm: GROUND.thickIceCm - 0.1, ice: true },
      (_n, px, py) => ice(px, py, 'thin'),
      0.95,
    ],
  ];
  // Every cell carries the surface: a pixel shows the state of the cell whose terrain it shows.
  for (const [what, surface, paint, share] of cases) {
    const got = shownShare(
      mapDto(() => surface),
      x,
      y,
      SUMMER_WORLD,
      paint,
    );
    assert.ok(got >= share, `${what} showed only ${(got * 100).toFixed(0)}% of its art`);
  }
});

test('saturated mud under a thin frozen film draws mostly mud, not a sheet of ice', () => {
  const [x, y] = openLand('plain').concat(openLand('forest'))[0];
  const m = mapDto(() => ({ ...dry, mudLevel: 1, waterCm: 1, ice: true }));
  const film = shownShare(m, x, y, SUMMER_WORLD, (_n, px, py) => ice(px, py, 'thin')),
    mud = shownShare(
      m,
      x,
      y,
      SUMMER_WORLD,
      art((n) => `terrain/mud_${n}_summer`),
    );
  assert.ok(mud > 0.6, `the soaked ground showed only ${(mud * 100).toFixed(0)}% of its mud`);
  assert.ok(film > 0 && film < 0.4, `a 1 cm frozen film covered ${(film * 100).toFixed(0)}% of the ice`);
});

test('ice is painted pixel for pixel as the reference painter paints it', () => {
  // fixtures/ice-<level>.png: dev/prototypes/art/seasons/world.py's ice() on worktree-short-loop-plan, over
  // world pixels (2000, 1100) to (2128, 1228); clear where open water shows.
  for (const level of ['thin', 'thick']) {
    const ref = decodePng(path.join(here, `fixtures/ice-${level}.png`));
    for (let y = 0; y < ref.h; y++)
      for (let x = 0; x < ref.w; x++) {
        const i = (y * ref.w + x) * 4,
          want = ref.data[i + 3] ? String(ref.data.subarray(i, i + 3)) : 'null';
        const got = ice(2000 + x, 1100 + y, level);
        assert.equal(got ? String(got) : 'null', want, `${level} ice at (${2000 + x}, ${1100 + y})`);
      }
  }
});

test('a lake reaching into a land cell freezes with the lake', () => {
  const m = mapDto(() => null, true),
    ground = createGround((c) => TERRAIN[c]);
  ground.see(m);
  const baker = createBaker(
    { width: m.width, height: m.height, terrainAt: (x, y) => TERRAIN[m.known[y * m.width + x]] },
    ground.stateAt,
    WINTER_WORLD,
    (n) => tex(n),
  );
  const out = new Uint8ClampedArray(CELL * CELL * 4);
  let shore = 0;
  // Only a land cell beside water has lake pixels, so only those are baked.
  const wetBeside = (cx, cy) =>
    [-1, 0, 1].some((dy) => [-1, 0, 1].some((dx) => WET(fixture.terrain[cy + dy]?.[cx + dx])));
  for (let cy = 0; cy < fixture.H; cy++)
    for (let cx = 0; cx < fixture.W; cx++) {
      if (['water', 'deepwater', 'mountain'].includes(fixture.terrain[cy][cx]) || !wetBeside(cx, cy)) continue;
      baker.bakeCell(out, cx, cy, cx + 1, cx, cy);
      for (let y = 0; y < CELL; y++)
        for (let x = 0; x < CELL; x++) {
          const px = cx * CELL + x,
            py = cy * CELL + y,
            p = baker.classify(px, py),
            want = ice(px, py, 'thick');
          if (!p.water || !want) continue;
          shore++;
          const i = (y * CELL + x) * 4;
          assert.equal(
            String(out.subarray(i, i + 3)),
            String(want),
            `open water at (${px}, ${py}) in a ${fixture.terrain[cy][cx]} cell beside a frozen lake`,
          );
        }
    }
  assert.ok(shore > 100, `fixture has ${shore} lake pixels in land cells`);
});

test('the map draws the lakes and rivers the view calls frozen as ice, and the rest as open water', () => {
  // The Sim's answer, not the season's: the world state is the same summer in both.
  const thick = (px, py) => ice(px, py, 'thick');
  const lakePixels = (m) => {
    const ground = createGround((c) => TERRAIN[c]);
    ground.see(m);
    const baker = createBaker(
      { width: m.width, height: m.height, terrainAt: (x, y) => TERRAIN[m.known[y * m.width + x]] },
      ground.stateAt,
      SUMMER_WORLD,
      (n) => tex(n),
    );
    const out = new Uint8ClampedArray(CELL * CELL * 4);
    let ice = 0,
      open = 0;
    for (let cy = 0; cy < fixture.H; cy++)
      for (let cx = 0; cx < fixture.W; cx++) {
        if (!WET(fixture.terrain[cy][cx])) continue;
        baker.bakeCell(out, cx, cy, cx + 1, cx, cy);
        for (let y = 0; y < CELL; y++)
          for (let x = 0; x < CELL; x++) {
            const px = cx * CELL + x,
              py = cy * CELL + y,
              p = baker.classify(px, py),
              want = thick(px, py);
            if (!p.water || !want) continue;
            const i = (y * CELL + x) * 4,
              n = variant(Math.floor(px / SRC), Math.floor(py / SRC), VARIANTS) + 1;
            const got = String(out.subarray(i, i + 3)),
              water = sampleOf(`terrain/ground/${p.kind}_${n}_${SUMMER_WORLD.palette}`, px, py);
            if (got === String(want)) ice++;
            else if (water && got === String(water)) open++;
          }
      }
    return { ice, open };
  };
  const winter = lakePixels(mapDto(() => null, true)),
    summer = lakePixels(mapDto(() => null, false));
  assert.ok(winter.ice > 1000 && winter.open === 0, `frozen: ${winter.ice} ice pixels, ${winter.open} open`);
  assert.ok(summer.open > 1000 && summer.ice === 0, `open: ${summer.open} open-water pixels, ${summer.ice} ice`);
});

test('a lone pool is a plain oval of one colour: water open, white frozen, never cracked ice (#769)', () => {
  const [x, y] = openLand('plain').concat(openLand('forest'))[0];
  const colours = (frozen) => {
    const m = mapDto(() => null),
      i = y * m.width + x;
    m.known = m.known.slice(0, i) + CODES.water + m.known.slice(i + 1);
    if (frozen) m.frozenWater = [i];
    const ground = createGround((c) => TERRAIN[c]);
    ground.see(m);
    const baker = createBaker(
      { width: m.width, height: m.height, terrainAt: (tx, ty) => TERRAIN[m.known[ty * m.width + tx]] },
      ground.stateAt,
      frozen ? WINTER_WORLD : SUMMER_WORLD,
      (n) => tex(n),
    );
    const out = new Uint8ClampedArray(CELL * CELL * 4),
      seen = new Set();
    baker.bakeCell(out, x, y, x + 1, x, y);
    let pixels = 0;
    for (let py = 0; py < CELL; py++)
      for (let px = 0; px < CELL; px++) {
        const p = baker.classify(x * CELL + px, y * CELL + py);
        if (!p.water) continue;
        assert.ok(p.pool, `a water pixel of a lone pool at (${px}, ${py}) is not the pool`);
        pixels++;
        seen.add(String(out.subarray((py * CELL + px) * 4, (py * CELL + px) * 4 + 3)));
      }
    assert.ok(pixels > CELL * CELL * 0.1, `${pixels} pool pixels`);
    return [...seen];
  };
  const open = colours(false),
    ice = colours(true);
  assert.equal(open.length, 1, `open pool colours ${open}`);
  assert.equal(ice.length, 1, `frozen pool colours ${ice}`);
  assert.notEqual(open[0], ice[0]);
  const [r, g, b] = ice[0].split(',').map(Number);
  assert.ok(Math.min(r, g, b) > 220, `frozen pool ${ice[0]} is white`);
});

test("lake ice does not repeat with the textures' period", () => {
  const map = { width: fixture.W, height: fixture.H, terrainAt: (x, y) => fixture.terrain[y][x] };
  for (const level of ['thin', 'thick']) {
    const state = { dust: 1, patches: 0, snow: 0, laden: false, mud: 0, water: 0, ice: level };
    const baker = createBaker(
      map,
      () => state,
      WINTER_WORLD,
      (n) => tex(n),
    );
    const out = new Uint8ClampedArray(fixture.W * CELL * fixture.H * CELL * 4);
    for (let cy = 0; cy < fixture.H; cy++)
      for (let cx = 0; cx < fixture.W; cx++)
        if (fixture.terrain[cy][cx] === 'deepwater') baker.bakeCell(out, 0, 0, fixture.W, cx, cy);
    const PW = fixture.W * CELL,
      water = new Uint8Array(PW * fixture.H * CELL);
    for (let cy = 0; cy < fixture.H; cy++)
      for (let cx = 0; cx < fixture.W; cx++)
        if (fixture.terrain[cy][cx] === 'deepwater')
          for (let py = cy * CELL; py < (cy + 1) * CELL; py++)
            for (let px = cx * CELL; px < (cx + 1) * CELL; px++)
              water[py * PW + px] = baker.classify(px, py).water ? 1 : 0;
    const lake = (px, py) => water[py * PW + px];
    const at = (px, py) => String(out.subarray((py * fixture.W * CELL + px) * 4, (py * fixture.W * CELL + px) * 4 + 3));
    // Pixels a texture period apart against pixels unrelated distances apart, along both axes: art
    // that repeats matches far more often at the period. The shapes of the pairs that fall inside the
    // lake move the match rate a few points from shift to shift, so the control is a mean.
    const same = (sx, sy) => {
      let eq = 0,
        n = 0;
      for (let py = 0; py + sy < fixture.H * CELL; py += 2)
        for (let px = 0; px + sx < fixture.W * CELL; px += 2) {
          if (!lake(px, py) || !lake(px + sx, py + sy)) continue;
          n++;
          if (at(px, py) === at(px + sx, py + sy)) eq++;
        }
      assert.ok(n > 2000, `fixture has ${n} lake pixel pairs (${sx}, ${sy}) px apart`);
      return eq / n;
    };
    const unrelated = [61, 83, 107, 131];
    for (const [axis, shift] of [
      ['x', (d) => [d, 0]],
      ['y', (d) => [0, d]],
    ]) {
      const period = same(...shift(SRC)),
        control = unrelated.reduce((sum, d) => sum + same(...shift(d)), 0) / unrelated.length;
      assert.ok(
        period < control + 0.15,
        `${level} lake ice matches itself ${SRC} px away along ${axis} on ${(period * 100).toFixed(0)}% of pixels, against ${(control * 100).toFixed(0)}% at unrelated distances`,
      );
    }
  }
});

test('wetter ground shows more mud, from the least wetness that shows', () => {
  const cells = openLand('plain').concat(openLand('forest')).slice(0, 8);
  const share = (mudLevel) => {
    const m = mapDto(() => ({ ...dry, mudLevel }));
    return (
      cells.reduce(
        (sum, [x, y]) =>
          sum +
          shownShare(
            m,
            x,
            y,
            SUMMER_WORLD,
            art((n) => `terrain/mud_${n}_summer`),
          ),
        0,
      ) / cells.length
    );
  };
  const shares = [GROUND.wetMin, 0.3, 0.5, 0.7, 1].map(share);
  assert.ok(shares[0] > 0, `wetness ${GROUND.wetMin} drew no mud`);
  for (let i = 1; i < shares.length; i++)
    assert.ok(shares[i] > shares[i - 1], `mud shown does not grow with wetness: ${shares.map((v) => v.toFixed(2))}`);
});

test('a tile in sight with no surface entry is bare, dry ground', () => {
  const [x, y] = openLand('plain').concat(openLand('forest'))[0];
  const r = layers(
    mapDto(() => null),
    x,
    y,
    WINTER_WORLD,
  );
  assert.equal(r.snow, 0);
});

test('snow depth maps to dust, patches and full cover at the thresholds', () => {
  const at = (cm) => cellState({ ...dry, snowCm: cm }, 'plain');
  assert.deepEqual([at(0).dust, at(0).patches, at(0).snow, at(0).laden], [0, 0, 0, false]);
  assert.deepEqual([at(GROUND.dustCm).dust, at(GROUND.dustCm).patches, at(GROUND.dustCm).snow], [1, 0, 0]);
  assert.deepEqual([at(GROUND.patchyCm).dust, at(GROUND.patchyCm).patches], [1, 0]);
  assert.deepEqual([at(GROUND.patchedCm - 0.01).dust, at(GROUND.patchedCm).dust], [1, 0]);
  const thin = at((GROUND.patchyCm + GROUND.patchedCm) / 2);
  assert.ok(thin.patches > 0 && thin.patches < 1 && thin.snow === 0, `half way to patched: ${thin.key}`);
  assert.deepEqual([at(GROUND.patchedCm).patches, at(GROUND.patchedCm).snow], [1, 0]);
  const deepening = at((GROUND.patchedCm + GROUND.fullCm) / 2);
  assert.ok(deepening.patches === 1 && deepening.snow > 0 && deepening.snow < 1, `half way to full: ${deepening.key}`);
  assert.deepEqual([at(GROUND.fullCm).snow, at(GROUND.fullCm).laden], [1, true]);
  for (let cm = 0; cm < 60; cm += 0.5)
    for (const k of ['patches', 'snow'])
      assert.ok(at(cm + 0.5)[k] >= at(cm)[k], `${k} never falls as snow deepens (${cm} cm)`);
});

test('mud and standing water are apart; frozen standing water is ice', () => {
  assert.equal(cellState({ ...dry, mudLevel: GROUND.wetMin / 2 }, 'plain').mud, 0);
  assert.deepEqual(
    [cellState({ ...dry, mudLevel: 0.6 }, 'plain').mud, cellState({ ...dry, mudLevel: 0.6 }, 'plain').water],
    [0.6, 0],
  );
  assert.deepEqual(
    [
      cellState({ ...dry, waterCm: GROUND.wetFullCm }, 'plain').water,
      cellState({ ...dry, waterCm: GROUND.wetFullCm }, 'plain').mud,
    ],
    [1, 0],
  );
  assert.equal(cellState({ ...dry, waterCm: 1, mudLevel: 1 }, 'plain').water, 0.2);
  assert.equal(cellState({ ...dry, waterCm: 1 }, 'plain').ice, 'none');
  assert.equal(cellState({ ...dry, waterCm: 1, ice: true }, 'plain').ice, 'thin');
  assert.equal(cellState({ ...dry, waterCm: GROUND.thickIceCm, ice: true }, 'plain').ice, 'thick');
  assert.equal(cellState(null, 'water', true).ice, 'thick');
  assert.equal(cellState(null, 'water').ice, 'none');
  assert.equal(cellState(null, 'plain').ice, 'none');
  assert.throws(() => cellState(null, 'plain', true), /frozen water on plain/);
});

test('the date sets the palette and snowline only', () => {
  for (const season of ['Winter', 'Spring', 'Summer', 'Fall']) {
    const w = worldState({ season });
    assert.deepEqual(
      [w.palette, w.snowline],
      [SEASONS[season.toLowerCase()].palette, SEASONS[season.toLowerCase()].snowline],
    );
  }
  assert.throws(() => worldState({ season: 'Monsoon' }));
  assert.equal(cellState(null, 'plain'), BARE);
});

test("the ground is the view's own, out of sight too: the page keeps nothing between views", () => {
  const g = createGround((c) => TERRAIN[c]);
  const i = 3 * fixture.W + 3,
    m = mapDto((x, y) => (x === 3 && y === 3 ? deep : null));
  const away = { ...m, visible: m.visible.filter((v) => v !== i) };
  g.see(away);
  assert.equal(g.stateAt(3, 3).snow, 1, "out of sight, the ground is the Sim's memory of it");
  const before = g.version;
  g.see({ ...away, surface: [] });
  assert.equal(g.stateAt(3, 3), cellState(null, TERRAIN[m.known[i]]), 'a known tile the view does not list is bare');
  assert.ok(g.version > before);
  const unseen = { ...away, known: `${m.known.slice(0, i)}.${m.known.slice(i + 1)}`, surface: [] };
  g.see(unseen);
  assert.equal(g.stateAt(3, 3), BARE);
  assert.throws(() => g.see({ ...unseen, surface: [{ i, ...deep }] }), /never been seen/);
});

test('a new view with the same ground does not rebake the map', () => {
  const g = createGround((c) => TERRAIN[c]);
  const m = mapDto((x, y) => (x === 3 && y === 3 ? deep : null));
  g.see(m);
  const v = g.version;
  g.see({ ...m, surface: m.surface.map((s) => ({ ...s })) });
  assert.equal(g.version, v);
});

test('every art name a world state draws is a file, and PAINTED matches the files', () => {
  for (const season of Object.keys(SEASONS))
    for (const name of wantedArt(worldState({ season })))
      assert.ok(fs.existsSync(path.join(icons, `${name}.png`)), `${name}.png is missing`);
  const files = fs
    .readdirSync(path.join(icons, 'terrain'), { recursive: true })
    .filter((f) => f.endsWith('.png'))
    .map((f) => `terrain/${f.replaceAll(path.sep, '/').slice(0, -4)}`);
  for (const name of files)
    assert.doesNotThrow(
      () => resolveArt(name),
      `${name}.png exists: add its layer or palette to PAINTED in terrain-core.js`,
    );
  for (const layer of PAINTED.layers)
    assert.ok(
      files.some((f) => f.slice(8).split(/[/_]/)[0] === layer),
      `layer "${layer}" is marked painted but has no file`,
    );
  for (const palette of PAINTED.palettes)
    assert.ok(
      files.some((f) => f.endsWith(`_${palette}`)),
      `palette "${palette}" is marked painted but has no file`,
    );
});

test('art that was never painted is an error', () => {
  assert.equal(resolveArt('terrain/ground/plain_1_summer'), 'terrain/ground/plain_1_summer');
  assert.throws(() => resolveArt('terrain/lichen/x_1_winter'), /no terrain art for layer/);
  assert.throws(() => resolveArt('terrain/ground/plain_1_spring'), /no terrain art in palette/);
});

// ---------------------------------------------------------------- caves, ravines and cliffs
const hexRgb = (s) => [1, 3, 5].map((i) => parseInt(s.slice(i, i + 2), 16));
const CLEFT = hexRgb('#191c20');
const ROCKS = ['#b6b8b5', '#8a8d8d', '#646a6e', '#454b52', '#2b3037'].map(hexRgb);
const same = (a, b) => a[0] === b[0] && a[1] === b[1] && a[2] === b[2];
const BARE_STATE = { dust: 0, patches: 0, snow: 0, laden: false, mud: 0, water: 0, ice: 'none' };

/** Bakes a small map (rows of terrain names) with edges; returns pixel(x, y) -> [r, g, b]. */
function bake(rows, edges = [], trails = []) {
  const H = rows.length,
    W = rows[0].length;
  const baker = createBaker(
    { width: W, height: H, terrainAt: (x, y) => rows[y][x], edges, trails },
    () => BARE_STATE,
    SUMMER_WORLD,
    tex,
  );
  const out = new Uint8Array(W * CELL * H * CELL * 4);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) baker.bakeCell(out, 0, 0, W, x, y);
  baker.bakeSprites(out, 0, 0, W, H);
  const px = (x, y) => {
    const i = (y * W * CELL + x) * 4;
    return [out[i], out[i + 1], out[i + 2]];
  };
  px.classify = baker.classify;
  px.covered = baker.covered;
  return px;
}
const field = (w, h, t) => Array.from({ length: h }, () => Array(w).fill(t));
/** Counts pixels in [x0, x1) x [y0, y1) for which `is` holds. */
function count(px, x0, y0, x1, y1, is) {
  let n = 0;
  for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) if (is(px(x, y))) n++;
  return n;
}

test('a ravine draws a dark cleft along its boundary, and none without the edge', () => {
  const rows = field(8, 7, 'plain');
  // A ravine down the boundary between columns 3 and 4, rows 1 to 5.
  const edges = [1, 2, 3, 4, 5].map((y) => ({ ax: 3, ay: y, bx: 4, by: y, type: 'ravine' }));
  const box = [4 * CELL - 30, 2 * CELL, 4 * CELL + 30, 5 * CELL];
  const cleft = (p) => same(p, CLEFT);
  assert.ok(count(bake(rows, edges), ...box, cleft) > 200, 'the cleft is drawn');
  assert.equal(count(bake(rows), ...box, cleft), 0, 'no edge, no cleft');
});

test('a ravine that closes on itself is drawn all the way round', () => {
  // Regression: corner cutting did not wrap a closed chain, leaving a gap where its walk began.
  const edges = [];
  for (let i = 2; i <= 4; i++)
    edges.push(
      { ax: i, ay: 1, bx: i, by: 2, type: 'ravine' },
      { ax: i, ay: 4, bx: i, by: 5, type: 'ravine' },
      { ax: 1, ay: i, bx: 2, by: i, type: 'ravine' },
      { ax: 4, ay: i, bx: 5, by: i, type: 'ravine' },
    );
  const px = bake(field(7, 7, 'plain'), edges),
    cleft = (p) => same(p, CLEFT);
  // A ray from the middle of the ringed block out past each corner crosses the ring.
  for (const [dx, dy] of [
    [-1, -1],
    [1, -1],
    [-1, 1],
    [1, 1],
  ]) {
    let hits = 0;
    for (let k = 0; k < 2.4 * CELL; k++) {
      const x = Math.round(3.5 * CELL + dx * k),
        y = Math.round(3.5 * CELL + dy * k);
      for (let o = -3; o <= 3; o++)
        if (cleft(px(x + o, y)) || cleft(px(x, y + o))) {
          hits++;
          break;
        }
    }
    assert.ok(hits > 3, `the ring is broken toward corner ${dx},${dy}: ${hits} cleft pixels on the ray`);
  }
});

test("a cliff's face lies on the lower-right side of its boundary", () => {
  const rows = field(8, 7, 'plain');
  const edges = [1, 2, 3, 4, 5].map((y) => ({ ax: 3, ay: y, bx: 4, by: y, type: 'cliff' }));
  const px = bake(rows, edges),
    rock = (p) => ROCKS.some((r) => same(p, r));
  let left = 0,
    right = 0;
  for (let y = 2 * CELL; y < 5 * CELL; y++) {
    // Where the face begins on this row: the boundary wanders, so measure from the first rock pixel.
    let x0 = -1;
    for (let x = 3 * CELL; x < 5 * CELL && x0 < 0; x++) if (rock(px(x, y))) x0 = x;
    if (x0 < 0) continue;
    left += count(px, x0 - 12, y, x0, y + 1, rock);
    right += count(px, x0, y, x0 + 12, y + 1, rock);
  }
  assert.ok(right > 1000 && right > left * 4, `face to the right: ${right} rock pixels right, ${left} left`);
});

test('a cave cuts a dark passage through the mountain, out of its mouth', () => {
  const rows = field(9, 7, 'mountain');
  for (let y = 0; y < 7; y++) rows[y][0] = rows[y][1] = 'plain';
  for (let x = 3; x < 8; x++) rows[3][x] = 'cavefloor';
  rows[3][2] = 'caveentrance';
  const lum = (p) => p[0] + p[1] + p[2];
  const solid = bake(field(9, 7, 'mountain').map((r) => r.map((t, x) => (x < 2 ? 'plain' : t))));
  const cave = bake(rows);
  let darker = 0;
  for (let x = 3; x < 8; x++) {
    // Mean brightness of the cell's middle: the passage wanders, but it runs through the middle.
    let a = 0,
      b = 0,
      n = 0;
    for (let y = 3 * CELL + 14; y < 4 * CELL - 14; y++)
      for (let px = x * CELL + 14; px < (x + 1) * CELL - 14; px++) {
        a += lum(cave(px, y));
        b += lum(solid(px, y));
        n++;
      }
    if (a / n < (b / n) * 0.8) darker++;
  }
  assert.equal(darker, 5, 'every cave cell is darker than the same rock without a cave');
  assert.ok(
    !wantedArt(SUMMER_WORLD).some((n) => n.startsWith('cavefloor_tile')),
    'the old cave-floor tiles are retired',
  );
});

// ---------------------------------------------------------------- routes and prints
/** Pixels of cell (cx, cy) that classify as a route line. */
const routePixels = (px, cx, cy) => {
  let n = 0;
  for (let y = cy * CELL; y < (cy + 1) * CELL; y++)
    for (let x = cx * CELL; x < (cx + 1) * CELL; x++) if (px.classify(x, y).tr) n++;
  return n;
};

test('a route draws a line through the cells it joins, and none without it', () => {
  const rows = field(8, 5, 'plain');
  // A path along row 2 from column 1 to column 6.
  const trails = [1, 2, 3, 4, 5].map((x) => ({ ax: x, ay: 2, bx: x + 1, by: 2, tier: 'path' }));
  const worn = bake(rows, [], trails),
    bare = bake(rows);
  for (let x = 2; x <= 5; x++)
    assert.ok(routePixels(worn, x, 2) > 150, `the path crosses cell ${x}: ${routePixels(worn, x, 2)} pixels`);
  assert.equal(routePixels(worn, 3, 0), 0, 'nothing two rows away');
  let changed = 0;
  for (let y = 2 * CELL; y < 3 * CELL; y++)
    for (let x = 2 * CELL; x < 6 * CELL; x++) if (!same(worn(x, y), bare(x, y))) changed++;
  assert.ok(changed > 600, `${changed} pixels changed along the path`);
  assert.throws(() => bake(rows, [], [{ ax: 1, ay: 1, bx: 2, by: 1, tier: 'road' }]), /no trail tier/);
  assert.throws(() => bake(rows, [], [{ ax: 1, ay: 1, bx: 3, by: 1, tier: 'path' }]), /not neighbours/);
});

test('grazing ground, worn on every side, is trampled, not drawn as a grid of lines', () => {
  const rows = field(9, 9, 'plain'),
    trails = [];
  for (let y = 0; y < 9; y++)
    for (let x = 0; x < 9; x++) {
      if (x < 8) trails.push({ ax: x, ay: y, bx: x + 1, by: y, tier: 'trail' });
      if (y < 8) trails.push({ ax: x, ay: y, bx: x, by: y + 1, tier: 'trail' });
    }
  const px = bake(rows, [], trails);
  for (let y = 3; y <= 5; y++)
    for (let x = 3; x <= 5; x++) assert.equal(routePixels(px, x, y), 0, `no line in cell ${x},${y}`);
  assert.ok(px.classify(4 * CELL + 20, 4 * CELL + 20).churn > 0.9, 'the middle is trampled');
});

test('prints run along their heading, and an unknown print, heading or pattern is an error', () => {
  const spread = (marks) => {
    const xs = marks.map((m) => m[0]),
      ys = marks.map((m) => m[1]);
    return [Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys)];
  };
  const track = { x: 3, y: 4, print: 'boot', pattern: 'heading', traffic: 1, freshness: 1 };
  const [ex, ey] = spread(trackMarks({ ...track, heading: 'east' })),
    [nx, ny] = spread(trackMarks({ ...track, heading: 'north' }));
  assert.ok(ex > 2 * ey, `east: ${ex} across, ${ey} down`);
  assert.ok(ny > 2 * nx, `north: ${nx} across, ${ny} down`);
  assert.throws(() => trackMarks({ ...track, heading: 'up' }), /no heading/);
  assert.throws(() => trackMarks({ ...track, heading: 'east', print: 'hand' }), /no print drawn/);
  assert.throws(() => trackMarks({ ...track, heading: 'east', pattern: 'loop' }), /no traffic pattern/);
});

test('each print the host sends draws its own marks: a hare is not a hoof', () => {
  const track = { x: 3, y: 4, heading: 'north', pattern: 'heading', traffic: 1, freshness: 1 };
  const drawn = Object.fromEntries(
    ['boot', 'paw', 'hoof', 'hare', 'bird'].map((p) => [p, JSON.stringify(trackMarks({ ...track, print: p }))]),
  );
  for (const p of Object.keys(drawn)) assert.ok(drawn[p] !== '[]', `${p} draws nothing`);
  assert.equal(new Set(Object.values(drawn)).size, 5);
});

test("prints are pressed only into ground, darker into snow than onto earth's colour alone", () => {
  // Water fills the east half of cell 3: a print line heading east runs into it.
  const rows = field(6, 5, 'plain');
  rows[2][4] = rows[2][5] = 'water';
  const px = bake(rows);
  const track = { x: 3, y: 2, print: 'paw', heading: 'east', pattern: 'heading', traffic: 3, freshness: 1 };
  const onSnow = printPixels(track, px, true),
    onEarth = printPixels(track, px, false);
  assert.ok(onSnow.length > 20, `${onSnow.length} print pixels`);
  for (const [dx, dy] of onSnow)
    assert.ok(!px.classify(3 * CELL + dx, 2 * CELL + dy).water, `a print on water at ${dx},${dy}`);
  const tint = (marks) => new Set(marks.map((m) => m[2].join()));
  assert.notDeepEqual(tint(onSnow), tint(onEarth));
});

test('a cell rebakes when a trail it can reach changes, and not for one beyond its reach', () => {
  const W = 40,
    H = 12;
  const sig = (trails) => trailsSignature(trailsOf({ width: W, trails }), W, H, 5, 4);
  const near = [{ ax: 8, ay: 4, bx: 9, by: 4, tier: 'path' }],
    far = [{ ax: 9, ay: 4, bx: 10, by: 4, tier: 'path' }];
  assert.notEqual(sig(near), sig([]), 'a trail ending three cells off changes it');
  assert.notEqual(sig(near), sig([{ ...near[0], tier: 'trail' }]), 'so does its tier');
  assert.equal(sig(far), sig([]), 'a trail four cells off does not');
});

// CI runs these beside the .NET suites, which can more than double a test's time, so each cell-baking test
// checks a share of the cells (every PARTS-th of them), and bakes only those cells of the whole map.
const PARTS = 4;
const share = (cells, part) => cells.filter((_, i) => i % PARTS === part);

for (let part = 0; part < PARTS; part++)
  test(`a cell baked on its own with the trails in its reach is the cell of the whole map with its trails (part ${part + 1} of ${PARTS})`, () => {
    const p = patchwork(),
      trails = [];
    // A path wandering across, and a grazing patch worn on every side.
    for (let x = 1; x < 17; x++)
      trails.push({
        ax: x,
        ay: 6 + (x > 8 ? 1 : 0),
        bx: x + 1,
        by: 6 + (x > 8 ? 1 : 0),
        tier: x < 5 ? 'trail' : 'path',
      });
    trails.push({ ax: 9, ay: 6, bx: 9, by: 7, tier: 'path' });
    for (let y = 9; y <= 12; y++)
      for (let x = 3; x <= 7; x++) {
        trails.push({ ax: x, ay: y, bx: x + 1, by: y, tier: 'trail' });
        if (y < 12) trails.push({ ax: x, ay: y, bx: x, by: y + 1, tier: 'trail' });
      }
    const whole = new Uint8ClampedArray(p.W * CELL * p.H * CELL * 4);
    const baker = createBaker(
      { width: p.W, height: p.H, terrainAt: p.terrainAt, trails },
      p.stateAt,
      WINTER_WORLD,
      (n) => tex(n),
    );
    // Only the cells with a trail in reach differ from the cells the test above covers, so only those are baked.
    const inReach = [];
    for (let cy = 0; cy < p.H; cy++)
      for (let cx = 0; cx < p.W; cx++) if (trailsNear(trails, cx, cy).length) inReach.push([cx, cy]);
    const reached = share(inReach, part);
    for (const [cx, cy] of reached) baker.bakeCell(whole, 0, 0, p.W, cx, cy);
    baker.bakeSprites(whole, 0, 0, p.W, p.H);
    for (const [cx, cy] of reached) {
      const one = bakeAlone(
        {
          width: p.W,
          height: p.H,
          cx,
          cy,
          world: WINTER_WORLD,
          terrain: around(p.W, p.H, cx, cy, p.terrainAt),
          states: around(p.W, p.H, cx, cy, p.stateAt),
          trails: trailsNear(trails, cx, cy),
        },
        (n) => tex(n),
      );
      assert.ok(Buffer.from(one).equals(Buffer.from(cellOf(whole, p.W, cx, cy))), `cell (${cx}, ${cy})`);
    }
  });

test('prints in a forest show between the trees, never on them', () => {
  const rows = field(5, 5, 'forest'),
    px = bake(rows),
    bare = bake(field(5, 5, 'clearing'));
  const track = { x: 2, y: 2, print: 'boot', heading: 'east', pattern: 'mixed', traffic: 6, freshness: 1 };
  const all = printPixels(track, bare, true),
    shown = printPixels(track, px, true);
  assert.ok(
    shown.length > 0 && shown.length < all.length,
    `${shown.length} of ${all.length} print pixels show among the trees`,
  );
  let onTree = 0,
    trees = 0;
  for (let y = 2 * CELL; y < 3 * CELL; y++) for (let x = 2 * CELL; x < 3 * CELL; x++) if (px.covered(x, y)) trees++;
  for (const [dx, dy] of shown) if (px.covered(2 * CELL + dx, 2 * CELL + dy)) onTree++;
  assert.ok(trees > 300, `${trees} tree pixels in the cell`);
  assert.equal(onTree, 0);
});

/**
 * A crop of the fixture with its left map edge, lakes, river, marsh and mountains, ground varying cell
 * to cell, and a ragged unknown edge, so every way a cell reads its neighbours is exercised.
 */
function patchwork(W = 19, H = 15, Y0 = 8) {
  const terrain = [],
    surfaces = [];
  for (let y = 0; y < H; y++)
    for (let x = 0; x < W; x++) {
      const t = (x + y * 3) % 11 === 0 ? null : fixture.terrain[Y0 + y][x],
        r = (x * 7 + y * 13) % 10;
      terrain.push(t);
      // Used ground on some cells, each kind alone and together, so marks reaching across cells are covered too.
      const used = (x * 5 + y * 3) % 7,
        level = [0, 0.3, 0.6, 1][(x + y) % 4];
      surfaces.push(
        t &&
          cellState(
            {
              snowCm: [0, 0.6, 7, 12, 30][r % 5],
              mudLevel: r / 10,
              waterCm: (r % 3) * 2,
              ice: r > 6,
              workedLevel: used === 1 || used === 5 ? level : 0,
              grazedLevel: used === 2 || used === 5 ? level : 0,
              felledLevel: used === 3 || used === 5 ? level : 0,
              pickedLevel: used === 4 || used === 5 ? level : 0,
            },
            t,
            WET(t) && r < 5,
          ),
      );
    }
  return { W, H, terrainAt: (x, y) => terrain[y * W + x], stateAt: (x, y) => surfaces[y * W + x] ?? BARE };
}
const cellOf = (out, W, cx, cy) => {
  const px = new Uint8ClampedArray(CELL * CELL * 4);
  for (let y = 0; y < CELL; y++)
    px.set(
      out.subarray(((cy * CELL + y) * W * CELL + cx * CELL) * 4, ((cy * CELL + y) * W * CELL + cx * CELL + CELL) * 4),
      y * CELL * 4,
    );
  return px;
};
const alone = (p, cx, cy, world, stateAt = p.stateAt) =>
  bakeAlone(
    {
      width: p.W,
      height: p.H,
      cx,
      cy,
      world,
      terrain: around(p.W, p.H, cx, cy, p.terrainAt),
      states: around(p.W, p.H, cx, cy, stateAt),
    },
    (n) => tex(n),
  );

for (const world of [WINTER_WORLD, SUMMER_WORLD]) {
  const p = patchwork(),
    cells = [];
  for (let cy = 0; cy < p.H; cy++) for (let cx = 0; cx < p.W; cx++) cells.push([cx, cy]);
  for (let part = 0; part < PARTS; part++)
    test(`a cell baked on its own is pixel for pixel the cell of the whole map baked at once in ${world.palette} (part ${part + 1} of ${PARTS})`, () => {
      // The whole map's sprites over this part's cells: the cells outside the share are left unbaked.
      const whole = new Uint8ClampedArray(p.W * CELL * p.H * CELL * 4),
        checked = share(cells, part);
      const baker = createBaker({ width: p.W, height: p.H, terrainAt: p.terrainAt }, p.stateAt, world, (n) => tex(n));
      for (const [cx, cy] of checked) baker.bakeCell(whole, 0, 0, p.W, cx, cy);
      baker.bakeSprites(whole, 0, 0, p.W, p.H);
      for (const [cx, cy] of checked)
        assert.ok(
          Buffer.from(alone(p, cx, cy, world)).equals(Buffer.from(cellOf(whole, p.W, cx, cy))),
          `cell (${cx}, ${cy}) in ${world.palette}`,
        );
    });
}

for (let part = 0; part < PARTS; part++)
  test(`a cell baked on its own with the edge pieces in its reach is the cell of the whole map with its ravines and cliffs (part ${part + 1} of ${PARTS})`, () => {
    const p = patchwork(),
      edges = [];
    // A ravine down column 6's east side, a ring of cliff round cells 11..12, an open cliff along row 3.
    for (let y = 2; y < 12; y++) edges.push({ ax: 6, ay: y, bx: 7, by: y, type: 'ravine' });
    for (const i of [11, 12])
      edges.push(
        { ax: i, ay: 8, bx: i, by: 9, type: 'cliff' },
        { ax: i, ay: 10, bx: i, by: 11, type: 'cliff' },
        { ax: 10, ay: i - 2, bx: 11, by: i - 2, type: 'cliff' },
        { ax: 12, ay: i - 2, bx: 13, by: i - 2, type: 'cliff' },
      );
    for (let x = 1; x < 5; x++) edges.push({ ax: x, ay: 3, bx: x, by: 4, type: 'cliff' });
    const pieces = edgePieces(edges);
    const whole = new Uint8ClampedArray(p.W * CELL * p.H * CELL * 4);
    const baker = createBaker(
      { width: p.W, height: p.H, terrainAt: p.terrainAt, edges },
      p.stateAt,
      WINTER_WORLD,
      (n) => tex(n),
    );
    // Only the cells with a piece in reach differ from the cells the test above covers, so only those are baked.
    const inReach = [];
    for (let cy = 0; cy < p.H; cy++)
      for (let cx = 0; cx < p.W; cx++) if (piecesNear(pieces, cx, cy).length) inReach.push([cx, cy]);
    const reached = share(inReach, part);
    for (const [cx, cy] of reached) baker.bakeCell(whole, 0, 0, p.W, cx, cy);
    baker.bakeSprites(whole, 0, 0, p.W, p.H);
    for (const [cx, cy] of reached) {
      const one = bakeAlone(
        {
          width: p.W,
          height: p.H,
          cx,
          cy,
          world: WINTER_WORLD,
          terrain: around(p.W, p.H, cx, cy, p.terrainAt),
          states: around(p.W, p.H, cx, cy, p.stateAt),
          pieces: piecesNear(pieces, cx, cy),
        },
        (n) => tex(n),
      );
      assert.ok(Buffer.from(one).equals(Buffer.from(cellOf(whole, p.W, cx, cy))), `cell (${cx}, ${cy})`);
    }
  });

test("a cell's pixels do not depend on ground state beyond its reach", () => {
  const p = patchwork(),
    far = cellState(
      {
        snowCm: 40,
        mudLevel: 1,
        waterCm: 9,
        ice: true,
        workedLevel: 1,
        grazedLevel: 1,
        felledLevel: 1,
        pickedLevel: 1,
      },
      'plain',
    );
  for (const [cx, cy] of [
    [4, 4],
    [9, 7],
    [14, 10],
    [0, 3],
  ]) {
    const near = (x, y) => Math.max(Math.abs(x - cx), Math.abs(y - cy)) <= GROUND_REACH;
    const before = alone(p, cx, cy, WINTER_WORLD),
      after = alone(p, cx, cy, WINTER_WORLD, (x, y) => (near(x, y) ? p.stateAt(x, y) : far));
    assert.ok(Buffer.from(before).equals(Buffer.from(after)), `cell (${cx}, ${cy})`);
  }
  assert.equal(REACH, GROUND_REACH + 1);
});

// ---------------------------------------------------------------- used ground
/** A surface's used ground from { worked: 1, ... }: SurfaceDto's workedLevel and the rest. */
const usedSurface = (used) => Object.fromEntries(Object.entries(used).map(([k, v]) => [`${k}Level`, v]));
/** A 3x3 field of one terrain, the middle cell used as `used` says ({ worked: 1, ... }), in a world; pixel(x, y) -> [r, g, b]. */
function bakeUsed(terrain, used, world, snowCm = 0) {
  const ground = cellState({ snowCm }, terrain),
    middle = cellState({ snowCm, ...usedSurface(used) }, terrain);
  const baker = createBaker(
    { width: 3, height: 3, terrainAt: () => terrain },
    (x, y) => (x === 1 && y === 1 ? middle : ground),
    world,
    tex,
  );
  const out = new Uint8Array(3 * CELL * 3 * CELL * 4);
  for (let y = 0; y < 3; y++) for (let x = 0; x < 3; x++) baker.bakeCell(out, 0, 0, 3, x, y);
  baker.bakeSprites(out, 0, 0, 3, 3);
  return (x, y) => {
    const i = (y * 3 * CELL + x) * 4;
    return [out[i], out[i + 1], out[i + 2]];
  };
}
/** Pixels of the middle cell that differ between two bakes. */
const middleChanged = (a, b) =>
  count(
    (x, y) => (same(a(x, y), b(x, y)) ? null : 1),
    CELL,
    CELL,
    2 * CELL,
    2 * CELL,
    (v) => v !== null,
  );

test('cellState carries each kind of used ground, quantised, and a used cell keys apart from an unused one', () => {
  const s = cellState({ workedLevel: 0.42, grazedLevel: 1, felledLevel: 0.05, pickedLevel: 0 }, 'plain');
  assert.deepEqual([s.worked, s.grazed, s.felled, s.picked], [0.4, 1, 0.05, 0]);
  assert.notEqual(s.key, cellState(null, 'plain').key);
  assert.notEqual(cellState({ workedLevel: 1 }, 'plain').key, cellState({ grazedLevel: 1 }, 'plain').key);
});

for (const terrain of ['forest', 'plain', 'marsh', 'hills'])
  test(`each kind of used ground marks ${terrain}, bare and under snow, and only where used`, () => {
    for (const [world, snowCm] of [
      [SUMMER_WORLD, 0],
      [WINTER_WORLD, 30],
    ]) {
      const plainGround = bakeUsed(terrain, {}, world, snowCm);
      for (const kind of ['worked', 'grazed', 'felled', 'picked']) {
        // Felled ground shows as stumps where spruces stood and drag marks on forest; there are no trees to fell on the rest.
        if (kind === 'felled' && terrain !== 'forest') continue;
        const used = bakeUsed(terrain, { [kind]: 1 }, world, snowCm);
        const changed = middleChanged(used, plainGround);
        assert.ok(changed > 40, `${kind} on ${terrain} (${world.palette}, ${snowCm} cm): ${changed} pixels changed`);
        // Nothing two cells off: the corner cell is as unused ground draws it.
        assert.equal(
          count(
            (x, y) => (same(used(x, y), plainGround(x, y)) ? null : 1),
            0,
            0,
            CELL / 2,
            CELL / 2,
            (v) => v !== null,
          ),
          0,
          `${kind} reaches the far corner`,
        );
      }
    }
  });

test("felled forest leaves stumps where spruces stood: far fewer tree pixels, the trunk's colour among them", () => {
  const TRUNK = [0x3b, 0x2b, 0x20];
  const forest = bakeUsed('forest', {}, SUMMER_WORLD),
    felled = bakeUsed('forest', { felled: 1 }, SUMMER_WORLD);
  const dark = (px) => count(px, CELL, CELL, 2 * CELL, 2 * CELL, (c) => c[0] + c[1] + c[2] < 150);
  assert.ok(dark(felled) < dark(forest) * 0.75, `dark pixels: forest ${dark(forest)}, felled ${dark(felled)}`);
  assert.ok(count(felled, CELL, CELL, 2 * CELL, 2 * CELL, (c) => same(c, TRUNK)) > 5, "stumps in the trunk's colour");
});

test('grazed ground loses its shrubs and reeds', () => {
  for (const terrain of ['clearing', 'marsh']) {
    const shrubs = (used, x0 = CELL) => {
      let n = 0;
      const b = createBaker(
        { width: 3, height: 3, terrainAt: () => terrain },
        (x, y) => (x === 1 && y === 1 ? cellState(usedSurface(used), terrain) : cellState(null, terrain)),
        SUMMER_WORLD,
        tex,
      );
      for (let y = CELL; y < 2 * CELL; y++) for (let x = x0; x < x0 + CELL; x++) if (b.covered(x, y)) n++;
      return n;
    };
    assert.ok(
      shrubs({ grazed: 1 }) < shrubs({}) * 0.7,
      `${terrain}: ${shrubs({})} pixels under plants, ${shrubs({ grazed: 1 })} grazed`,
    );
  }
});
