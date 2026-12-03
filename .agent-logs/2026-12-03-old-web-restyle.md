# Restyle the rebuild's UI after the old web game (#565)

Hypothesis:
- Changes: the web page only (`rebuild/Web/App/wwwroot`): the old page's CSS copied in `old-web.css`, the rebuild's
  tokens and classes mapped onto it in `style.css`, Material Symbols for `img()` in `util.js`, and in `main.js` the
  left panels, an Actions column, the weather in the top strip, a progress bar shown only while a job runs, and a
  narrative pane that takes what `toast()` said. No Sim or Host change: the panels read the view as it is.
- Affects: every screen of the page; phones keep their shape (vitals strip, dock, drawer as a sheet).
- Stays green: the node suites (they test `util.js` exports), `PlayerTextTests` (no em dashes in page text),
  `shots.mjs --run` and `--phone` (layout checks select `.top .map .dock .sheets .vitals #drawer .t-clock`).
- Check: screenshots at 1280 × 860 beside the old web game's, and the four phone sizes.

Revised: copying the old stylesheet whole would bring its resets and layout (`* { margin: 0 }`, `body` height,
`.game-container`) over the rebuild's page, so `old-web.css` carries only its tokens and the components the page uses.
Revised: the page turns ligatures off everywhere (the pixel face drew "fi" as one glyph); Material Symbols are
ligatures, so `.ms` turns them back on with `!important`.
Revised: on a wide screen a job is the old progress bar, not the job drawer; a drawer centred over the map would
have covered the bar. Phones keep the job drawer.
Revised: the old fire status coloured by an urgency the old server computed; the rebuild's view has none, so the
colour is read off the fire's own phase (Dying red, Embers amber, Cold blue).
Revised: the fight dock's groups got `overflow-y: auto` from the wide layout; on a phone they are `display: contents`,
so shots.mjs's reach check scrolled them instead of the dock and found ten verbs out of reach. The phone block resets it.
Checked: `shots.mjs --phone` (start here trip make forage-done fight fight-round receipt) passes at all four sizes.
Checked: `shots.mjs --run` passes (walk, forage, light, make, save, load) with no console error.
Follow-up: the old Temperature panel showed clothing insulation as a percentage; the view has only `clothingClo`,
so the panel shows clo. A percentage needs the Host to say what full insulation is.
Follow-up: the old Butcher, Cook, Hunt, Event and Hazard overlays have no counterparts in the rebuild's view yet.
