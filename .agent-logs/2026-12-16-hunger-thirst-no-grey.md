Last modified: 2026-12-16

# #1128: Hunger and thirst no longer grey the map

## Hypothesis

`body-fx.js`'s `LAYERS` holds two saturation layers, "Hunger drains the whole picture" (from `starve`, up to 85%
grey over the whole map) and "Thirst drains the edges" (from `thirst`). Dropping both rows ends the grey; `drawBody`
loops over `LAYERS`, so nothing else paints them. In `feelOf`, `thirst` feeds muffle, heart rate, heart and breath, and
`starve` feeds the walking breath, so both fields stay: nothing in `feelOf` goes. `body.test.mjs` checks every layer
generically (`LAYERS.length >= 7`, which drops to 5) and the feelings' values, which stay. Docs: the game-feel review's
mapping table lists both looks. No scene in `shots.mjs` shows hunger or thirst, so the acceptance shot needs a
scenario: `deprived`, Hungry and Thirsty near full and nothing else wrong, beside `cold` and `spent`.

The death wash's grey for thirst and starvation (`death.js`) is not the body feel and stays: the issue names only the
living layers.

Seams: `body.test.mjs` for the layers, `GameHostTests` for the scenario's effects, a `shots.mjs` shot for the look.

Revised: scout and design review done inline rather than by sub-agents: the change is two rows, one scenario and a
doc table, every reader of `starve` and `thirst` found by grep (body-feel.js only).
Revised: the scenario leaves 1% of water rather than none, since an empty store is lethal thirst; Thirsty reads 98%.
Revised: a before shot from a copied build needs the swapped file's `.br` and `.gz` deleted too: `serve` sends the
precompressed copy, so the first "before" showed the new file and looked the same as after.

## Evidence

`node --test rebuild/Web/tools/*.test.mjs`: 260 pass, 0 fail. Host.Tests in Release: 216 pass. The new body test fails
on main's `body-fx.js` and passes here. `shots.mjs --shot deprived`: main greys the whole map, this branch keeps it in
colour.

## Review

Revised: the deprived scenario has its own Host test rather than widening the cold-and-spent one's name; the doc rows
drop the copied "within a day" measurement and the issue number; the layer count check is `> 0`, not a number to keep
in step. Kept: the scenario and its test, which the acceptance shot needs.
