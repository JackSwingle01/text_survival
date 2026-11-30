# Playtest 2026-11-30 (second notes): bugs and layout

Ask (Jack, playtest voice notes and log 2026-11-30, build e8fd06e7): do every note, in three PRs. This is the first:
bugs and layout. The second is the drawers, pack, item cards and vitality; the third the start screen, autosave and a
companion. #457 (merged) already did the forage bar, pack order, sleep lengths, eat and drink detail and trends.

Hypothesis:
- A short job's bar never moves: `playClock` redraws only the top strip, and the job drawer's bar is drawn from
  `S.displayMinute` only when `apply` runs after a chunk; a 10-minute meal is one chunk. Redraw the job drawer each frame.
- The dock wraps to a second row when a verb joins it (lit torch, the camp's features): `.dock .verbs` is `flex-wrap:
  wrap`. One row that scrolls sideways.
- Opening a drawer moves the map: `cameraTarget` centres the player in the uncovered part. Move the camera only as far as
  keeps the player's tile clear of the drawer.
- Injury lines break after every word: `.kv` is `20px 1fr auto` and injury rows have no icon, so the text sits in the
  20 px column.
- Sticks in the forage finds light up on hover: a find's category is its class, and `fuel` is also the fire drawer's
  fuel button class (`.fuel:hover`).
- Examine and Harvest say 30 min whatever is left: `Verbs.StockMinutes` is fixed; `Work.StockMinutesLeft` is the forecast
  the running job already uses.
- A failed make reads "Spoiled": the reason code is shown as is.
- The fire's odds say "hurt or cold hands": `BodyTiers.DexterityCosts` names both causes whichever it is.
- Em dashes in player-facing text: a node check over the content JSON, the Sim's strings and the page.
- Map zoom: the wheel and a pinch, a few steps.
- To check, not assumed: a strike's "2 sticks"; "eyes -10%" at 17:25; "sparse" before a rich hour of foraging.

Revised: the strike's "2 sticks" is right but misleading: a failed strike takes only the tinder, and the sticks go on
as kindling only when it catches (Fire.Kindle) → the note says so.
Revised: "eyes -10%" at 17:25 was replayed from the log on e8fd06e7 (a throwaway Host test): the body was whole (pain
gone at 16:39, blood 100%) and DarknessLevel was 0.2. Weather.DarknessLevel was a fixed hour table (dim from 17:00)
apart from the light window the screen counts down (5:00-21:00) → Jack: a parenthetical on the factor is not the
fix → DimLevel is read off IsNight's window (same numbers: half dark the first hour, 0.2 the last four hours, 0.6 the
last), the view carries it, and the light chip says Dusk with a line on what it costs; the forage sheet's Eyes term
names its causes (PerceptionCosts) as Hands does (DexterityCosts).
Revised: "Resources look sparse" after a rich hour is the ground as it is after the search (ForageDensity is live) →
"What's left looks sparse".
Revised: DexterityCosts named "hurt or cold hands" whatever it was → "hurt hands" from tissue, and each effect that
takes manipulation by its own name ("shivering", "in pain").
Revised: the drawer did not shift the map by itself; cameraTarget centred the player in the uncovered part → it moves
only as far as keeps the player two cells clear of the drawer.
Revised: the em-dash check is a Sim.Tests architecture test (PlayerTextTests), beside RetiredWordsTests, not a node check: it
scans the content JSON, the Sim and Host strings and the page, comments aside.
Follow-up: three light models remain: IsNight's window (work, the screen), Sunlight's season sun (warmth), and now
DimLevel read off the first. Whether dusk should follow the season's sunset is a design call (#103 is related).
Revised: WorkTests.AHarvest_WorksHalfAnHourAPress_UntilPickedClean (pre-existing) now asserts the last press says 20
minutes and steps by it: the press's minutes are what is left, not a flat half hour.
Revised (review): Making.Spoiled held "failed" under its old name → renamed Failed.
Revised (review): where dusk begins was worked out again in the host and the page told dawn from dusk by the clock →
Weather.LightPhaseAt names the phase (Day, Dawn, Dusk, LastLight, Night) and DuskFromMinute where dusk begins; DimLevel,
the view, the light chip and the map's tint all read it, so the map no longer darkens on a clock of its own.
Revised (review): the cost read "dusk" at dawn too → "dim light", the chip's own words; the two light-cost lines share
AddLightCost.
Revised (review): a classic scrollbar would grow the dock when the row overflows → no scrollbar; a fade at the right
edge says there is more.
Follow-up: the em-dash check reads " //" as the start of a comment, so a string holding " //" goes unchecked.
