Last modified: 2026-12-22

# Playtest triage, 2026-12-14 (day-2 save, seed 382197)

Jack's spoken notes from a browser playtest, each traced to a root cause, with a suggested fix and why.
File references are under `rebuild/`; `wwwroot/` is `rebuild/Web/App/wwwroot`.

**Corrections (2026-12-22),** from re-checking against the save and current main. Where they differ from the
sections below, these hold.
- **1, settling:** the pass Jack played was stopped at 8 h 10 m, not after a day, so the game opened at 17:10. The cost per
  day does not keep growing; it falls as the band crosses or dies. One day takes 66 s in headless Chrome on the deployed
  build. A 3-day default would lose what Jack liked: on six seeds fresh prints near camp last 24 h on all six and 72 h
  on one, and three bands lose 12 to 18 of 20 by 72 h. The worn path stays.
- **2, hunger:** hunger and starving are already apart (decision 2026-11-27). An empty stomach costs up to 10% of
  consciousness and half of healing.
- **3 and 4, night:** at 04:30 in Jack's game it was light, so that grey was hunger. Tiredness and the exhaustion
  vignette had not started (12 h awake; they start at 18), and the weather was clear, so neither closed the view in.
- **5, overheating:** at 68°F in the starting clothes a person standing still does sweat, 4% with no fire and 13%
  beside one, which costs water and soaks clothes.
- **6, camera:** `lazyCamera` moves only once the player's tile is off screen or covered, so it is a poor follow rule.
- **10, rest:** 72% was about 12 hours awake because the game opened at 17:10. A day awake now reads 28%, red.
- **12, dock order:** Wait comes before Sleep, as #1132 has it.

**Where each item went (2026-12-16):** the clear fixes are filed as #1127 (settling: butchering cache), #1128 (2),
#1129 (5), #1130 (7), #1131 (8, presses and autosave), #1132 (9), #1133 (10), #1134 (11), #1135 (13), #1136 (14) and
#1137 (12, the icon). Calls for Jack: the settling pass's length and route reuse (1), what Hungry means (2), night's
look (3), whether darkness cuts sight (4, #659), the camera rule while walking (6), controls and walk pacing,
the dock's order (12) and overheating (5).

Measured from the save: day 2 13:08, **Hungry 100%** (0 kcal in the stomach, though 11.6 kg of fat),
rest 56% (Tired only 10%), Sim is still "Summer" but heavy snow, 26°F.

## Summary

| # | Problem | Root cause, in one line | Fix | Size |
|---|---|---|---|---|
| 1 | Settling pass very slow | NPC planning: route searches (59%) and building a whole animal body for each hunt forecast (19%); the cost per day also grows | Cache per-species butcher/meat numbers; reuse routes; shorter default pass | M |
| 2 | Grey screen | Hunger turns the whole picture grey once the **stomach** is under 30%, which happens within a day | Remove the hunger and thirst grey (decided) | S |
| 3 | Night reads as grey, not dark | Night is drawn as a flat 60% navy wash in normal blend, which takes colour out instead of light | Multiply blend, cut out pools around fires | M |
| 4 | Fire doesn't clear the fog at night | Sim sight ignores light; what closes in is tiredness, thirst and hunger lowering consciousness, plus the black exhaustion vignette | Draw firelight pools; say why sight shrinks; #659 decides whether night cuts sight | M, plus a decision |
| 5 | Amber glow reads as overheating | Warmth glow = how much the fire adds, not whether you need it | Scale it by how cold you would be without the fire | S |
| 6 | Camera snaps back after each arrow step | Walk centres on the player, then `lazyCamera` puts the clicked tile first | One dead-zone rule with the player first | S |
| 7 | Clicking a tile while panned jumps the map | `lazyCamera` judges visibility from the un-panned camera, then the pan is added on top | Judge from `rest + pan` | S |
| 8 | Movement feels laggy | Presses during a step are dropped, repeat taps within 400 ms are eaten, 5 round trips plus an autosave per step | Buffer the next arrow, debounce the autosave, one round trip per step | M |
| 9 | Can't find Sleep | The page deliberately moves Sleep into the Body drawer | Sleep as a dock button after Wait (Z) | S |
| 10 | Rest bar reads "rested" after a long day | Bar is linear over 48 h of sleep debt; Sim says "tired" at 18 h, when the bar shows 62% | Map the bar onto the Sim's own lines | S |
| 11 | Make camp buried in Make | Placed recipes are sorted into the last section | Show "Make camp" in the dock when there's no camp | S |
| 12 | Right menu order / hand-heart icon | Order follows a Sim enum (people second); a person borrows their first verb's icon (Give) | Survival actions first, people last; person icon/portrait | S |
| 13 | Company meter too prominent | It's a vital bar beside food and water, but only costs sleep quality below 50% | Body drawer only, plus a "Lonely" chip | S |
| 14 | "No fire" panel on the left | Fire panel is always drawn | Remove it; the dock's fire button already says it all | S |

## 1. The settling pass is far too slow

**Measured** (native .NET Release on this container, seed 382197, 20-person band):

| | Time |
|---|---|
| 1 settling day | ~20 s |
| Days 1 / 2 / 3 | ~9 s, ~14 s, ~18 s: **each day costs more than the last** |
| Band of 1 / 5 / 20, one day | 8.8 s / 13.5 s / 20 s |

The page runs the AOT WASM build, which is several times slower than native, so 10 days lands in the tens of
minutes. The estimate is also optimistic, because the cost per day keeps growing.

**Root cause:** a profile of a 3-day pass:

- 98% `Scheduler.Minute`, of which 73% is NPCs deciding what to do (`Minds.Decide`).
- **59% `Trip.Routes`**: Dijkstra route maps, rebuilt over and over as NPCs weigh food, gathering, fire and
  hunting sites (`Deciding.ForFood` → `GatherSite` → `PlanRunner.Routes`). It grows with the ground each
  settler knows: by day 2 a settler remembers about 350 places (`Mind.Memory.Places`, which is ~80–135 KB of
  each settler in the save).
- **19% `Body.QuadrupedRegions()`**, from `SmallGame.ForecastFrom` (`Sim/Animals/.../SmallGame.cs:205`) →
  `Carcasses.ButcherMinutesOf` (`Sim/Things/Carcass.cs:80`) → `SpeciesTable.Average`. That builds a whole
  animal body, for each animal, for each hunt forecast, to get a number that depends only on the species.
  Pure waste.

**Fix:**
1. Cache `ButcherMinutesOf(species, mode)` and `MeatKcalOf(species)` per species. That's about a fifth of
   the pass for free, and the same saving applies to NPCs in normal play.
2. Reuse route maps: per agent and origin tile for a short age, as `SettlingPass.ToExit` already does with
   `RouteAgeMinutes`, or cap a search's radius for nearby-site questions. This is the big one; it needs a
   profile per call site to choose.
3. Make the default pass shorter (10 → 2–3 days). Jack found a pass stopped after one day already gave the
   best part: a clear, fresh trail to follow and a band to catch up with.

**Why:** (1) is free. (2) is where the time actually goes, and it grows over the pass. (3) matches what was
fun, and a pass the player waits through should take seconds, not minutes.

## 2. The grey screen is hunger

`wwwroot/body-fx.js:27` desaturates the whole picture by up to 85% with `Hungry` severity. Thirst greys the
edges (`:36`). Hungry starts when the **stomach** store falls under 30% of 2000 kcal
(`Sim/Body/Deprivations.cs:12,26`). That ignores fat: the save has 11.6 kg of fat and Hungry 100%. Walking
burns more than 2000 kcal a day, so a player is "starving" within a day and stays grey.

**Fix:** remove both layers (Jack's call). Hunger and thirst still lower consciousness, and with it sight
(see 4).

**Worth deciding separately:** whether an empty stomach with a lot of fat should be shown as "Hungry 100%"
at all. The label and every penalty keyed to it read as starvation, when in this Sim it's "hasn't eaten
today".

## 3. Night reads as grey, not dark

`wwwroot/map.js:325-328` paints `rgba(14,22,40, 0.6·dim)` over the map in normal blend (`sky.js:6`). A 60%
blend toward a nearly colourless navy strips saturation and lifts the shadows, so colours fade rather than
go dark. Remembered tiles are already desaturated and slate-tinted (`map.js:217-224`), so after the wash,
in-sight and remembered tiles look the same. Add hunger's grey on top and the screen reads as black and white.

**Fix:**
- Night as a **multiply** toward deep blue (e.g. white→`rgb(60,80,150)` by `dim`). This keeps hue and
  contrast, and black stays black.
- Draw the darkness on an offscreen layer and cut radial holes around lit fires (`destination-out`), so
  firelight shows true colour.
- Keep remembered tiles clearly *darker* than tiles in sight at night, not just greyer.

**Why:** multiply is what less light looks like. Raising the alpha of the current wash would only make it
greyer.

## 4. The fog closes in at night and a fire doesn't open it

The Sim's sight has no light term: `Sight.BudgetTiles` = range × vision × weather (`Sim/Minds/Sight.cs:52-54`).
Day, dusk, night, and night by a fire all see 124 tiles on seed 3. What actually closes in:

- **Vision = Sight × Consciousness** (`Sim/Body/BodyTiers/Faculties.cs:177`), and consciousness is multiplied
  down by Tired (×0.5 at worst), Thirsty (×0.7) and Hungry (×0.9) (`Deprivations.cs:15,55-58`). A probe
  waiting from 09:00: 112 tiles at 21:00, 81 at 01:00, 68 at 03:00, 16 by day 2 17:00. It follows nightfall
  only because the body runs down overnight, and a fire can't help.
- The **exhaustion vignette** (`body-fx.js:84`) draws black inward from the edges, up to 0.95 alpha. It looks
  exactly like darkness closing in.
- The fire glow is tiny (`fire-fx.js:35`, `GLOW_REACH = 1`) and is a `screen` tint over the grey wash.

**Fix:**
- The light pools from 3.
- Say why sight shrinks (a line on the Tired/Thirsty/Hungry effects).
- If night *should* cut sight with fire opening it, that is open issue #659 (firelight radius, grilling):
  `Weather.SeeingPct(LightLevel)` in the budget, plus a lit radius per fire.

**Why:** today there is nothing for a fire to reveal. Fixing only the drawing leaves the shrinking sight
unexplained; fixing only the Sim leaves the black vignette that looks like the dark.

## 5. Amber fire glow reads as overheating

`warm = clamp(Fire.deltaF / 20)` (`wwwroot/body-feel.js:17,30`) measures what the fire adds, including air
heat that doesn't fade when you're warm (`Sim/Core/Sim.cs:488`). So on a mild day a fire gives near-full
amber. Every other edge layer means distress (blue cold, black exhaustion, red blood), so amber reads as
"too hot". A mild Sweating did probably fire (core ~99°F, `BodySurvival.cs:39-40`), so the reading wasn't
entirely wrong, but there was no hyperthermia.

**Fix:** `warm = clamp(fireDelta/20) · smooth(60, 35, feltWithoutFire)`, and 0 while sweating. If overheating
should be felt at all, give it its own look (washed-out brightness or shimmer), not amber.

**Why:** the glow should mean "the fire is saving you from the cold". Weakening it overall would also weaken
it on a winter night, where it belongs.

**On removing overheating outright:** the Sim's sweating/hyperthermia only bites well above 99°F core, and a
fire's radiant share already fades to 0 at the sweating point (`BodySurvival.cs:70-72`). It is unlikely to
hurt anyone near 67°F. The visual is the real problem.

## 6. The camera snaps back after every arrow step

`wwwroot/map.js:183-189`: while walking, the camera centres on the walker (`cameraTarget`). When a walk ends
with a tile still selected, it switches to `lazyCamera([S.selected, pos])`, which gives the *selected tile*
priority and glides back to it. That's two motions for one step (breaks ui-rules' "one action, one motion").

**Fix:** a single dead-zone rule, `lazyCamera(rest, [pos, S.selected])` with the player first, during walks
and after them. This changes ui-rules' "the camera follows the walker" line, so it's Jack's call. The minimal
alternative: clear `S.selected` when an arrow key walks.

## 7. Clicking a tile while panned jumps the map away

Same lines. `lazyCamera` is given `rest` (the camera without your drag), but the picture is drawn at
`rest + pan`. A tile you clicked mid-screen looks off screen to it, it moves `rest` to fit it, and the pan is
added on top, so the map overshoots away from the player. Simulated with the real functions: a pan of 12
cells and a click right of centre moves the camera 8.75 cells and puts the player off screen. Closing the
panel moves it part of the way back.

**Fix:**
```js
const aim = { x: rest.x + pan.x, y: rest.y + pan.y }, panned = pan.x || pan.y;
const next = lazyCamera(aim, [S.selected, panned ? null : pos].filter(Boolean), cover, TS, view);
rest = { x: next.x - pan.x, y: next.y - pan.y };
```
With no pan this is identical to today. Add a `shots.mjs` scene for "pan, then click" and one for "walk with a
drawer open"; neither 6 nor 7 is covered now.

## 8. Movement feels laggy

From the code (`wwwroot/main.js`), most likely first:
1. **Presses during a step are dropped.** `if (S.busy) return` (`:2327`); each step is busy at least
   `500 + 30·minutes` ms (`util.js:437`), about 650 ms for a 5-minute tile.
2. **A second tap of the same arrow within 400 ms is eaten** as a double press (`pressGate`, `:141-159`).
3. **About 5 sequential worker round trips per step** (1-minute chunks, `:332`), each building and parsing a
   ~95 KB view, each with an 80 ms floor (`:371`).
4. **An autosave on every step** (~490 KB into IndexedDB, `:391`) queues ahead of the next step in the
   single-threaded worker.
5. The camera trails with a ~200 ms lag, plus the snap-back in 6.

**Fix:** buffer the latest arrow pressed during a walk and fire it when the walk lands, and exempt arrows
from the double-press gate. Debounce the autosave while walking (save 1–2 s after the last step). Run a short
walk as one round trip and animate it on the client. Optionally shorten the pacing (300 + 20·min).

**Why:** the "I pressed and nothing happened" feeling is 1 and 2, not raw speed. Faster pacing alone wouldn't
fix it.

## 9. Sleep is hard to find

The Sim offers Sleep next to Wait, but the page hides it in the Body drawer on purpose
(`main.js:174-175` `BODY_KINDS`, `:925-926`; `documentation/rebuild/2026-11-20-ui-design.md:162`). The Z key
works but nothing on screen shows it. Sleep is never gated by tiredness (`Activities.cs:10-14`).

**Fix:** drop `'sleep'` from `BODY_KINDS`, so it becomes a dock button after Wait ("Sleep Z", 1–10 h picker;
`:929-931` already handles it). Update the design doc and `shots.mjs` scenes.

## 10. The rest bar reads "rested" after a long day

The bar is linear over 48 h of sleep debt (`Sim/Body/SleepDebt.cs:27`, `species.json:77`), about 2.1% an
hour. The Sim's own lines: Want at 16 h (bar shows 67%), Tired/Need at 18 h (62%), Exhausted/collapse at 36 h
(25%). The bar has no Want/Need lines, so it only turns amber after about 31 h. The 72% Jack saw is about
12–13 h of debt, not 24. Either he dozed during waits, or the day felt longer than it was. Either way, a
full day would read about 48%: "half rested" while the Sim already says tired.

**Fix:** display only, penalties unchanged. Map the bar piecewise onto the Sim's lines (0 h 100%, 16 h 50%,
18 h 35% amber, 36 h 15% red, 48 h 0), so a day awake reads about 28% and amber.

## 11. Make camp is buried

`make_camp` is a placed recipe, so it's sorted into "Build here", the last section of Make
(`Sim/Things/Make.cs:157,239`; `main.js:1564-1566,1627-1630`). The dock's Camp button only appears once a
camp exists.

**Fix:** when there's no camp, show "Make camp" in the Camp button's slot in the dock, and move "Build here"
above the recipe lists.

## 12. Right menu order, and the hand-heart icon

The dock's order is Fire, Camp, then features in `LocationFeatureKind` order, where `Agent` comes first, so
every person sits right under Fire; then Wait, Drink, Hunt, Make (`main.js:851-942`). A person's button
borrows its first verb's icon: Give → `volunteer_activism`, the hand-heart (`main.js:908-920`,
`util.js:48,155`). Elsewhere the same person shows as `person`, which breaks "a thing has one icon".

**Fix:** order it Fire, Camp/Make camp, Wait, Sleep, this tile's work (Forage, Drink, Hunt, carcass, items),
Make, then people. Give people their `FEATURE_ICON` or, better, their pixel portrait (`npc/...`, already
rendered by `img()`).

## 13. The company meter is too prominent

It's in the Survival panel next to food and water (`main.js:764`), and in the phone strip. In the Sim it only
matters below 50%: `Lonely` slows how fast sleep repays debt (by up to 25%) and can wake you up to once an hour
(`BodySurvival.cs:169,330-334`, `Company.cs:27-29`). It drains about 3% an hour when alone.

**Fix:** keep it in the Body drawer only, and raise a "Lonely: sleep less restful" chip when `Lonely > 0`
(`ViewBuilder.Alerts`).

## 14. The "No fire" panel on the left

`renderPanels` always draws the Fire panel, and with no fire it is a disabled "No fire" (`main.js:745,752`).

**Fix:** remove the left Fire panel. The dock's Fire/Start fire button (right column) already shows state,
fuel and odds, and the place line says "Fire <phase>". Move its Heat row into the Temperature panel.

**Why:** this agrees with Jack's "fire belongs on the right". Hiding the panel only when there's no fire
would make the panels below it jump each time you step on or off a fire tile ("things stay where they were").

## Controls: panning and moving

Today the arrow keys walk, drag pans, the wheel zooms, and letters open drawers (W wait, S save, B body,
M make, Z sleep, F fire, G forage).

Recommendation:
- **Fix 6, 7 and 8 first.** Most of the clunk is the camera fighting you and dropped presses, not the input
  scheme. Then make the camera follow by default: a dead-zone follow, so you rarely need to pan at all.
- **WASD and arrows both walk.** That means moving Wait to Space only and Save to its drawer or Ctrl+S, and
  finding new keys for anything on A/D. Don't split arrows for panning and WASD for walking: two movement-like
  key sets that mean different things is a constant mis-press.
- **Drag still pans, and one key re-centres** (C, or Space when nothing is under way). The pan already resets
  when you walk.
- **Skip edge-panning.** The dock and drawers sit at the screen edges, so reaching for a button scrolls the
  map. It also misfires in a windowed browser when the cursor leaves the window. It suits RTS games, where
  the camera has no character to follow; here it does.
