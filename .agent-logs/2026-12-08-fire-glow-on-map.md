# The fire's glow on its tile follows its heat and the night (#874)

## Hypothesis

`map.js`'s `places` loop draws a flickering radial gradient on any visible tile whose remembered fire is
lit and not Embers: a fixed 1.4-tile radius, fixed alpha .42, drawn under the night overlay
(`0.6 * dimLevel` of night blue), so at night the overlay dims the glow with the ground rather than the glow
lighting it. Map places carry only the fire's phase (`PlaceMarkDto.Fire`); the fire's temperature reaches
the page only for the player's own tile (`v.fire.temperatureF`, `FireDto`). Reduced motion already drops the
flicker (`fl = 1`). Change: one pure `fireGlow(heatK, dimLevel, reach)` in `fire-fx.js` beside `heatK`, gives
radius (tiles from the tile centre) and alpha; the map gathers each lit fire's glow in the places loop and
draws them after the night overlay with 'screen', so they light the ground. Heat: `v.fire.temperatureF`
where the place is the player's tile, a per-phase heat otherwise. Reach: 1 tile (the fire's tile and a
half-tile around it) until #659 sets a lit radius. Embers now glow too, small and faint.

The scout and the design review were done inline, not by sub-agents: the change is one draw call in one
file and a pure function, with no Sim or view change.

Revised: no seam to confirm with a person; the seam is the pure function the acceptance names (`fireGlow`),
node-tested in `page.test.mjs` beside the other `fire-fx.js` tests.
Revised: heat for a place out of the player's tile comes from its phase (`PHASE_HEAT`), not a new DTO field:
the issue says "the place's fire as the view gives it", and the view gives places a phase. Adding the
temperature to `PlaceMarkDto` would show the player a remembered fire's exact heat, which the view does not
model as known.
Revised: the glow is drawn after the night overlay, in world space again, so it lights rather than tints; it
is drawn over the sprites on and around the fire's tile, which reads as their being lit.
