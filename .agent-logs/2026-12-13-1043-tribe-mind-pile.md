# #1043: Tribe page: a clearer Mind section, and the pile collapsed to a summary

Hypothesis:
- Changes: the host builds a person's or animal's mind as the sheet's entries (`SheetEntryDto`), not
  strings, so the page draws it as the tile sheet draws a tile: one fact to a line, striped, the plan's
  steps beneath the plan. A pile's entry carries `Parts` (food in kcal, fuel, water, other), and the
  page draws it as a disclosure, shut until pressed, its open state kept by the page across redraws.
- Affects: the Tribe page's tile menu and the main game's place drawer, which share `tile-menu.js` and
  `sheetHtml`; the Observer page's insides stay as they are.
- Stays green: Host.Tests' TileSheet, TileMenu and BandHost classes; the node suites; `--band-follow`.
- First red: the host tests that read `Panel.Mind` as strings; a new pile test on `TileSheet.PileEntry`.
- Measurement: screenshots before and after with a new `shots.mjs --band-menu` (desktop and phone):
  three people's minds early in the day, then at dusk a pile shut, pressed open, open after the night ran.

Revised: the camp's tile found by pressing the map's middle missed once a person had been followed, as
  `centreOn` moves the camera → the check runs the day to dusk and follows whoever stands on a pile.
Revised: the Camp line said "Camp" for a person's own camp → their camp reads as "Here" or its ground
  and how far which way; steps still say "Camp".
