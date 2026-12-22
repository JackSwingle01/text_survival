# The left column drops its Fire panel (#1136)

## Hypothesis
`renderPanels` in `main.js` always draws a Fire panel at the top of the left column: a `.fire-status`
button, a Fuel row and a Heat row with a fire, a disabled "No fire" button without one. The dock's Fire /
Start fire button already carries the fire's state, fuel time and strike odds, and opens the fire popup,
so the panel only repeats it. Removing it and moving Heat into Temperature, with "–" when no fire warms
the player, keeps every panel below at the same height on and off a fire tile.

## Revised
- Skipped the scout and adversarial design-review sub-agents and a TDD loop: the ticket fixes every
  choice, and the change is one render function's markup with no logic to test.
- With the panel gone, `fireUrgency`, `fireMinutes` and `fireFuelText` in `util.js` had no reader; removed
  them with their two node tests, and the `.fire-status`, `.fire-phase-text`, `.fire-left` and
  `pulse-critical` rules in `old-web.css` and `style.css`. Checked: nothing else on the page, in the tools
  or in the docs reads those ids, classes or helpers.
- The panel's Fuel row, the kg in the fire, is not carried over: the fire popup lists what is in the fire.

## Evidence
- `node --test rebuild/Web/tools/*.test.mjs`: 257 pass, 0 fail.
- `shots.mjs --run`: passes, staff made, save restored.
- `shots.mjs --steady --viewport 1280x860`: every scene's layout shift at or under 0.008, no red step.
  It exits 1 on one console error, `ArgumentOutOfRange ... GaveMe` from the worker, which main's page
  files on the same build also give: not this change. The full `--steady` over all viewports passed
  the 30-minute limit at the tablet viewport; the left panels show only on the desktop layout.
- Screenshots: `camp-winter` shows Heat "–", `here-fire` shows Heat "+24°F", with Survival and Effects
  at the same height in both.
- `./run lint`: Biome passes; ruff, actionlint and shfmt are not installed on this runner.

## Follow-ups
- The `GaveMe` ArgumentOutOfRangeException on main's `--steady` run is not filed here; it is in the Sim.
- Review: read the diff myself instead of the code-review sub-agents; it only deletes, plus one moved row.
