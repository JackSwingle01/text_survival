Last modified: 2026-12-04

# The blind CLI playtest's findings, triaged

Each interface finding of the [blind playtest](2026-12-04-blind-playtest-answers.md) (and its
[codebase review](2026-12-04-blind-playtest-codebase-review.md)), sorted three ways: fixed in the CLI, which now
shows what the page shows and no more; a change the page would gain from too, left as a follow-up; or not
actionable. The game-design findings (no stated goal, nothing gating the pass, sparse animals, hunger's teeth,
companions you can't deal with) are out of scope here and listed last only for completeness.

## Fixed in the CLI

| Finding | What the page has | The CLI now |
|---|---|---|
| No map legend | Terrain art, and a hover naming each tile | `map` ends with a legend of the codes on it; frozen water is lower case, as the page draws ice |
| Cliffs and ravines not drawn | Draws every blocking edge beside a known tile | `map` lists each: `cliff: between 64,69 and 64,70` |
| Can't plan from a 224-column map | Pans and zooms | `map R`: only R tiles round you, with row and column numbers |
| No way to ask what a tile is | Click a tile: its sheet | `look [X Y]`: the same sheet (place, here, animals, forage, ground, shelter). The dev command that read the world's truth is now `truth` |
| Walk risk stale inside a chain; the walls only found by walking | Walk buttons always on screen with their time and risk | `status` ends with each walk: where it goes and how long, or why it is refused |
| "Bad legs +0%" read as having bad legs | The short odds leave out terms that round to 0 | So does the CLI |
| `do 30 3` dropped water: numbers shift as verbs are used up | Buttons, no numbers | A number names the verb the last `verbs` listing gave it; if this view numbers another verb there, it is an error, not that verb |
| Labels drift ("Take 4 L water", then "Take 3.39 L water"), commas | Buttons | Words of a label in its order name a verb when they name only one: `do take water` |
| `do Sleep 180` refused while `sleep 180` rounds | A duration picker | `do` takes the nearest offered duration too, and says so |
| An error ended the script before its `save`; the win did too; `load` first printed a throwaway world | Autosaves | `--save FILE` saves when the session ends, however it ends; `--load FILE` starts from a save |
| Slept through the fire dying and shivering | The player watches the clock run and presses Stop | A job stops at a new alert (shivering, wet, bleeding, a predator near...) or the fire here going out; `stops off` turns it off |
| `try` and `do Move X Y` unexplained | n/a | `help` says what each command does; `do Move` is marked as a fight's |
| 75 lines of refused recipes in `verbs` | The page's making menu | `verbs` counts refused recipes in one line; `verbs make` lists them all with what they take; `verbs HEADING` lists one heading |

## Follow-ups the page would gain from too (not done)

- **No forecast of the night.** NPCs forecast their core temperature after sleeping (`Sim.CoreAfterF`); the
  player, on either front end, gets none.
- **No forecast of a forage's yield.** `Work.ExpectedGather` exists and only the NPC planner reads it.
- **What the warmth word means.** Done: want, need and critical are an NPC's ranking, and neither front end shows
  them now; a bar is coloured by how low it is.
- **The cost of fasting.** Muscle lost and healing halved are never shown.
- **Companions' acts unnarrated.** On seed 7 the camp's firewood piles are gone within the first hour, most likely to Hesk, and no line says so.
- **Arrival at a named place has no emphasis.** "You reach The Pass Proper." reads like "You reach Forest."
- **Multi-tile travel.** Neither front end walks to a chosen tile, though `Trip.Routes` finds routes for NPCs.
- **"Dying" with hours of fuel**, "No room in the pack" printed before the gather it belongs to, and "Take 8
  sticks" taking 4 with no line why.
- **One fact to a line** is broken by the host's own `·`-joined details ("75 % · 3.0 L", "kcal · fat"). The CLI
  prints them as the host words them.

## Not actionable

- **Silent refusals:** they always printed; the player's own output filters hid them.
- **Risk 0.2% versus 6%:** one function; the player compared a stale list with a later step (the status now
  shows the current one).
- **"Named places aren't announced":** "You reach <place>." prints on every step.
- **The CLI's comma-joined lines** (`time:`, `weather:`, the vitals): ui-rules govern the page; a key and its
  values on one line suit an agent reading text.

## Game design, out of scope here

The goal (the pass) is never stated; nothing gates the crossing in season or gear; animals are kept 2.4 km off
camp and seldom met; hunger costs nothing visible in a week; companions have no verbs; making reads the pack
only, so the lean-to is near-impossible early; "Melt snow" needs no snow; "frozen ground" on a 47°F day.
