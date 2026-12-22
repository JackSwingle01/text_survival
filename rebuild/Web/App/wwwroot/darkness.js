// The night over the map. It multiplies what it covers, so a colour keeps its hue and black stays black, and it is a layer
// of its own, so what is lit is cut out of it and shows as it does by day.

/** What the full dark multiplies the world by. */
export const NIGHT_RGB = [58, 74, 128];
/** How far a burning fire or a lit torch shows the ground's own colour, in tiles from its middle. The Sim's lit radius
 *  replaces it when darkness comes to cut sight. */
export const POOL_RADIUS_TILES = 1.75;
/** How much of the dark an icon is spared, to be read against its ground. */
const ICON_LIT_LEVEL = 0.6;
/** How much darker still the full dark leaves a tile out of sight. */
const OUT_OF_SIGHT_LEVEL = 0.25;

/** The multiplier for a night this deep: 0 full light, white; 1 the full dark. */
export const nightRGB = (night) => NIGHT_RGB.map((c) => Math.round(255 + (c - 255) * night));

/** Where the player sees a flame, in cells: burning fires, and lit torches at whoever carries them, the player's at pos. */
export function flamesSeen(v, pos, inSight) {
  const fires = v.map.places.filter((p) => p.fireBurns && inSight(p.x, p.y)),
    torches = v.map.sightings.filter((s) => s.holdsLitTorch);
  return [...fires, ...torches, ...(v.holdsLitTorch ? [pos] : [])].map(({ x, y }) => ({ x, y }));
}

/** One frame's darkness, in the world's own coordinates: begin, the pools, the tiles out of sight, which no pool lights, then
 *  each icon and text as it is drawn, and lay it. */
export function createDarkness() {
  const layer = document.createElement('canvas'),
    g = layer.getContext('2d');
  let dark = false,
    outOfSight = '';
  return {
    /** Covers ctx's canvas in a night this deep, and takes the transform ctx draws the world with now, shake and all. */
    begin(ctx, night) {
      dark = night > 0;
      if (!dark) return;
      const { width, height } = ctx.canvas,
        shade = nightRGB(night);
      outOfSight = `rgb(${shade.map((c) => Math.round(c * (1 - OUT_OF_SIGHT_LEVEL * night)))})`;
      if (layer.width !== width || layer.height !== height) Object.assign(layer, { width, height });
      g.setTransform(1, 0, 0, 1, 0, 0);
      g.globalCompositeOperation = 'source-over';
      g.fillStyle = `rgb(${shade})`;
      g.fillRect(0, 0, width, height);
      g.setTransform(ctx.getTransform());
      g.globalCompositeOperation = 'destination-out';
      g.imageSmoothingEnabled = false;
    },
    /** A flame's pool: the ground's own colour at its middle, the night at radius r. */
    pool(x, y, r) {
      if (!dark) return;
      const edge = g.createRadialGradient(x, y, 0, x, y, r);
      for (const [at, lit] of [
        [0, 1],
        [0.35, 0.95],
        [0.7, 0.4],
        [1, 0],
      ])
        edge.addColorStop(at, `rgba(0,0,0,${lit})`);
      g.fillStyle = edge;
      g.fillRect(x - r, y - r, r * 2, r * 2);
    },
    /** A tile out of sight, square at x, y: darker than the night, whatever burns beside it. */
    outOfSight(x, y, size) {
      if (!dark) return;
      g.globalCompositeOperation = 'source-over';
      g.fillStyle = outOfSight;
      g.fillRect(x, y, size, size);
      g.globalCompositeOperation = 'destination-out';
    },
    /** An icon, spared most of the dark in its own shape. */
    icon(im, x, y, size) {
      if (!dark) return;
      g.globalAlpha = ICON_LIT_LEVEL;
      g.drawImage(im, x, y, size, size);
      g.globalAlpha = 1;
    },
    /** Text on its plate or a bracket's bar, spared all of it. */
    box(x, y, w, h) {
      if (!dark) return;
      g.fillStyle = '#000';
      g.fillRect(x, y, w, h);
    },
    /** Multiplies ctx's whole canvas by what is left of the dark. Leaves ctx's transform and blend as they were. */
    lay(ctx) {
      if (!dark) return;
      ctx.save();
      ctx.setTransform(1, 0, 0, 1, 0, 0);
      ctx.globalCompositeOperation = 'multiply';
      ctx.drawImage(layer, 0, 0);
      ctx.restore();
    },
  };
}
