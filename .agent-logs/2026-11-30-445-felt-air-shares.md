# #445: Felt air, share by share, in a popup

Hypothesis:
- Changes: Sim.Feels (Sim.cs), Exposure (carries the place, sun and falling parts it already adds), FeelsTests, web main.js (top strip, a `feels` drawer), util.js (the shares' rows and the open routing), page.test.mjs, shots.mjs (a `feels` state).
- Affects: today's terms are Air (sky + place), "Wind and sky" / "Sky" (sun, rain or snow, body wind), Shelter, Fire, Torch, Bedding; the top strip's felt-air number carries them in a hover tip; the Body drawer lists them too (kept).
- Stays green: FeelsTests' sum and still-air checks, ArchitectureTests' exposure rules (only Exposure.cs combines sky and tile), GameHostTests.
- First red: FeelsTests' new place test fails on no "Place" term.

Revised: scout done inline (Feels has one reader, ViewBuilder; the page reads terms in the top strip, the Body drawer and `warming`) → no scout sub-agent.
Revised: ArchitectureTests forbid Sim.cs from reading the tile's cold or overhead or subtracting the sky's air → Exposure carries PlaceF, SunF and FallingF, computed once where WeatheredAirF adds them.
Revised: "the page's other detail popups" read as the drawer (Body, Pack, Place: opened by a data-open tap, closed by a second tap, ESC or its close button; a bottom sheet on a phone) → the felt-air number is a data-open="feels" button and the shares open in a `feels` drawer.
Revised: the issue's page test is a node test without a DOM → the open routing (which drawer a data-open tap leaves) moves into util.js as `drawerAfter`, and the test feeds it the data-open the felt-air button renders.
Revised: Blizzard is snow blown about, falling counts it as snow → the share is named "Snow" for Snow and Blizzard, "Rain" for Rain.
Revised: a damp sky with nothing falling (Cloudy or a Whiteout with a precipitation share) still takes up to 1 F → named "Rain" above Weather.RainAboveC and "Snow" otherwise; Rain and Snow by the sky's phased precipitation (a Blizzard is Snow).
