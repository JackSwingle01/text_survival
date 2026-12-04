// PROTOTYPE (issue #612): the scenes the used-ground page shows, shared by the page and render.mjs.
// A scene is 6 x 4 cells of one terrain: the used block in the middle (columns 1-4, rows 0-2), untouched
// ground either side, a bedding ground's trodden earth at the top left, a trail along the bottom row
// and a path up the right edge.
export const W = 6, H = 4;

export const SEASONS = {
  winter: { label: 'Winter, deep snow', world: { palette: 'winter', snowline: 0.34 },
    state: { dust: 0, patches: 1, snow: 1, laden: true, mud: 0, water: 0, ice: 'thick', trodden: 0 } },
  early: { label: 'Early winter, patchy snow', world: { palette: 'winter', snowline: 0.34 },
    state: { dust: 1, patches: 0.5, snow: 0, laden: false, mud: 0, water: 0, ice: 'none', trodden: 0 } },
  autumn: { label: 'Autumn, bare', world: { palette: 'autumn', snowline: 0.34 },
    state: { dust: 0, patches: 0, snow: 0, laden: false, mud: 0.1, water: 0, ice: 'none', trodden: 0 } },
  summer: { label: 'Summer, bare', world: { palette: 'summer', snowline: 0.5 },
    state: { dust: 0, patches: 0, snow: 0, laden: false, mud: 0, water: 0, ice: 'none', trodden: 0 } },
};

export const TERRAINS = ['forest', 'plain', 'marsh', 'hills'];

/** Columns: what the used block holds. trodden: the block is also a bedding ground. */
export const COLUMNS = [
  { label: 'Untouched', used: {} },
  { label: 'Worked', used: { worked: 1 } },
  { label: 'Grazed', used: { grazed: 1 } },
  { label: 'Felled', used: { felled: 1 } },
  { label: 'Picked', used: { picked: 1 } },
  { label: 'Grazed + trodden', used: { grazed: 1 }, trodden: 0.8 },
  { label: 'Felled + worked', used: { felled: 1, worked: 1 } },
  { label: 'All four', used: { worked: 1, grazed: 1, felled: 1, picked: 1 } },
];

const inBlock = (x, y) => x >= 1 && x <= 4 && y <= 2;

export const KINDS = ['worked', 'grazed', 'felled', 'picked'];
/** Each kind's three styles, A, B and C, as the key names them. */
export const STYLES = {
  worked: { A: 'Dug holes', B: 'Scraped', C: 'Pits and path' },
  grazed: { A: 'Craters and cropping', B: 'Grazed lawn', C: 'Droppings only' },
  felled: { A: 'Stumps, trunks, slash', B: 'Clean stumps', C: 'Stumps and drag paths' },
  picked: { A: 'Stick hollows', B: 'Gatherer\'s round', C: 'Swept floor' },
};
/** The stump view's columns: felled C (stumps and drag paths) with each proposed stump, 1-5. */
export const stumpColumns = names => [{ label: '1 + 2 mixed', used: { felled: 1 }, style: { felled: 'C', stump: [1, 2] } },
  ...names.slice(1).map((name, i) => ({ label: `${i + 1}: ${name}`, used: { felled: 1 }, style: { felled: 'C', stump: i + 1 } }))];
/** The compare view's columns: the kind untouched, then in each style. */
export const compareColumns = kind => [{ label: 'Untouched', used: {} },
  ...Object.entries(STYLES[kind]).map(([k, name]) => ({ label: `${k}: ${name}`, used: { [kind]: 1 }, style: { [kind]: k } }))];

/**
 * The baker's inputs for one scene: map, stateAt and world. level scales every used number; styles
 * picks each kind's style ({ worked: 'B', ... }), and a column's own style wins.
 */
export function scene(terrain, column, level, seasonKey, styles = {}) {
  const season = SEASONS[seasonKey];
  const trails = [];
  for (let x = 0; x < W - 1; x++) trails.push({ ax: x, ay: 3, bx: x + 1, by: 3, tier: 'trail' });
  for (let y = 3; y > 0; y--) trails.push({ ax: 5, ay: y, bx: 5, by: y - 1, tier: 'path' });
  const states = new Map();
  const stateAt = (x, y) => {
    const k = y * W + x;
    let s = states.get(k);
    if (s) return s;
    s = { ...season.state };
    if (x === 0 && y <= 1) s.trodden = 0.75;
    if (inBlock(x, y)) {
      for (const [key, v] of Object.entries(column.used)) s[key] = v * level;
      if (column.trodden) s.trodden = column.trodden;
    }
    states.set(k, s);
    return s;
  };
  return { map: { width: W, height: H, terrainAt: () => terrain, trails }, stateAt, world: { ...season.world, used: { ...styles, ...column.style } } };
}
