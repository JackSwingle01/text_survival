// The map's light (game feel idea 8, documentation/review/2026-12-07-game-feel.md): as dim as eyes and hands find it
// (Weather.DimLevel), warm at dusk and at dawn (Weather.LightPhaseAt). A view gives the light at its own minute only;
// while a Wait or a Sleep plays its minutes out, the light between two views is eased by the minute played, so dusk to
// dark to dawn sweeps across the map instead of stepping a chunk at a time.

/** How dark the night lays over the map, at its darkest. */
const NIGHT_ALPHA = 0.6;
/** The warm tint at its strongest, halfway between full sight and the dark. */
const WARM_ALPHA = 0.12;
/** The dim at which the clock turns to night (Weather.IsDark: under 0.05 of the light, where full sight is 0.5). */
const NIGHT_FROM_DIM = 0.9;
const DUSK_PHASES = new Set(['dusk', 'lastlight']);

/** The light of a clock (the view's): the night's alpha, and the dusk's and dawn's warm tints. A tint is warmest
 *  halfway between full sight and the night and nothing at either, so neither steps when the phase turns. */
export function lightOf(clock) {
  const dim = clock.dimLevel, toNight = Math.min(1, dim / NIGHT_FROM_DIM), warm = WARM_ALPHA * 4 * toNight * (1 - toNight);
  return { night: NIGHT_ALPHA * dim, dusk: DUSK_PHASES.has(clock.light) ? warm : 0, dawn: clock.light === 'dawn' ? warm : 0 };
}

const mix = (a, b, k) => Object.fromEntries(Object.keys(a).map(t => [t, a[t] + (b[t] - a[t]) * k]));

/** The light drawn each frame. at(clock, minute, played): the view's clock and minute, and the minute being played
 *  (main.js's displayMinute), or null when none is. A view with a new minute is eased toward from what was last drawn,
 *  so a chunk that lands mid-frame, or one no frame drew, never steps the light. */
export function createSky() {
  let from = null, to = null, drawn = null;
  return {
    at(clock, minute, played) {
      const light = lightOf(clock);
      if (to?.minute === minute) to.light = light;
      else { to = { minute, light }; from = drawn ?? to; }
      const shown = played ?? minute, span = to.minute - from.minute;
      const k = span === 0 ? 1 : Math.max(0, Math.min(1, (shown - from.minute) / span));
      drawn = { minute: shown, light: mix(from.light, to.light, k) };
      return drawn.light;
    },
  };
}
