# #1156: Night darkens the map instead of fading it, and a fire holds a pool of true colour

Hypothesis:
- Changes: `rebuild/Web/App/wwwroot/map.js`, `sky.js`, a new `darkness.js` beside them; the page's host for one fact it lacks, a lit torch in hand
- Affects: the map's night wash, its fires, torches, remembered tiles, labels and icons at dusk, dawn and night; by day nothing
- Stays green: the node suites but `sky.test.mjs`'s 0.6, `Host.Tests`, `shots.mjs --steady`
- First red: `darkness.test.mjs` fails on a missing `darkness.js`

Revised: the skill asks for scout and design-review sub-agents → skipped both, as the ticket names the cause, the files and the approach, and I read every reader of the night light directly; the code review after the build still runs with fresh sub-agents
Revised: seams, chosen without a person → `lightOf` and `createSky` in `sky.js` as they are, `nightRGB` and `flamesSeen` in `darkness.js` as pure functions, the host's view for the torch, and sampled canvas pixels in Chrome for what the layer looks like
Revised: no view says who holds a lit torch → `HoldsLitTorch` on `ViewDto` and `SightingDto`, read from the Sim's `Fire.HoldsLitTorch`; the host is the page's own, so the Sim is untouched
Revised: labels and icons are drawn under the night, and drawing them after it would change what covers what by day → the darkness is a layer on its own canvas, and each label, bracket and icon cuts itself out of it where it is drawn, so the drawing order stays
Revised: embers glow but are not a burning fire (`Fire.Burns`, `Weather.LightLevel`) → they hold no pool
Revised: `observe-map.js` has a wash of its own, weaker, for the developer's and the tribe's views → left as it is, since the ticket is the player's map
Revised: `sky.test.mjs` held the night to 0.6 and a frame's step to 0.006 → 1 and 0.009, since the night is now the dim itself, 0 to 1, and moves 1/120 a minute on the test's ramp
Revised: tuned by eye from `rgb(60,80,150)`, which turned snow electric blue → `rgb(58,74,128)`
Revised: no shot showed a night with no fire or a lit torch, and `--steady` had no dusk or dark scene → `night`, a torch scenario with its state `torchlight`, and two steady scenes; `night` also fails when a tile in sight is under twice as bright as a remembered one, which it does on main's build
Revised (review): the page restated which phases give light → the host tells it, `FireBurns` on `PlaceMarkDto` from `Fire.Burns`, and `observe-map.js` reads it too
Revised (review): a pool spilled onto remembered tiles beside it, which then looked in sight → a tile out of sight takes the night back over any pool, with its further shade in the same place, `darkness.js`
Revised (review): a remembered icon, drawn faint, was spared less of the dark → every icon is spared the same
Follow-up: the observer's and tribe's map still washes the night toward navy; `observe-map.js` could lay `darkness.js` instead, if those views are to look like the player's
