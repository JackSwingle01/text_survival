Last modified: 2026-12-07

# Codebase review after two blind runs (seeds 7 and 11)

Read-only look at `rebuild/` after playing blind. Findings are appended as they are confirmed.

## Context
- principles.md opens: "separated from your tribe during the mountain crossing. Survive until midsummer when the pass clears — or gear up and attempt the crossing early." So "the crossing" in the opening line means the *mountain* crossing, not a river. My run-2 reading of it as a river ford was wrong.
- principles.md, Pull: "**The pass is visible.**" In my runs it wasn't, until the map's named list happened to include it.

## The CLI commands I couldn't explain (rebuild/Cli/TextFrontEnd.cs)
- **`try COMMAND`** (lines ~90–104): runs the command; if it throws ArgumentException (a verb or command not on offer), it prints "(skipped: …)" and carries on instead of ending the session. The doc comment says what it's for: "a script that eats or drinks what one seed has and another lacks goes on past it." It's a scripting aid. It does *not* change how refusals print.
- **`do Move X Y`** (Do, ~line 119): only for verbs of kind "fight-move", i.e. moving to a cell in **combat**. It was never a travel/pathfinding command, and `help` doesn't say it's combat-only. I never fought, so it could never work for me.
- **Refusals do print.** `ViewText.JobEnd` (Cli/ViewText.cs:136) prints "  {Label}: refused: {Reason}" for every refused job. **My "silent refusal" findings were my own misreading.** I piped output through `grep -E "place:|…|finished|Error"` filters that dropped the "refused" lines: `do Walk north` at 11,34; `do Take 1 oak branch` (pack full); `do Add oak branches` (fire too cool); and the failed `try do Start a fire` before run-2 night 5 (odds line and "fails to catch" filtered). The game reported all of them. Real problem: none. Retracted.
- What *is* real: a command error (`do LABEL` with a label not on offer, `Sleep 180`) throws and, outside `try`, ends the CLI session, so the later `save` never runs. That's the CLI, not the game.
- **`wait N`** loops the Wait verb and stops early only for "a predator in sight, the body's sleep" (comment ~line 135). It doesn't stop when the fire dies, and nothing says it should.
- **`sleep N`** picks the offered duration nearest N, but **`do Sleep N`** goes through Do, which needs an exact offered duration → "'Sleep' does not run for 180 minutes". Two paths with different rules. That's the CLI.

## Why the forest gave no food

- Forest ground does hold food. `rebuild/Sim/Content/forage.json` "MixedForest" has Berries (abundance 0.6, 0.26-0.77 kg each), Nuts (0.08) and Roots (0.15). Fuel dwarfs it, though: Stick alone is 4.5, plus three branch rows. Finds per hour are density x abundance (`Sim/Things/Pools.cs:669`), so on fresh ground of density 1 a food-focused hour (x1.5, `Work.InFocusFindsFactor`, `Work.cs:250`) gives about one berry find, roughly 0.5 kg. The file's header says "seven food-focused forest hours feed a day". My 30-60 minute tries were far too short to expect food, and the fuel I got is right: `Work.Focus` (`Work.cs:886`) keeps 40-60% of off-focus finds, and sticks are so common that some always survive.
- Ground thins as you search it: density / (1 + 2 x hours foraged), regrowing over `ForageRespawnHours` (`Pools.cs:482-488`). By my second food try on a tile I'd already searched, the ground was a third as rich.
- Animals graze berries and roots off the forage pool (`Sim/Animals/Fauna.cs:284-289`, `Pools.SetGrazed`). A tile deer have grazed gives the player less, and nothing says so.
- Each tile's density is rolled (Normal around the terrain's density, clamped to 0.1-2.0, `Pools.cs:222`). After the first forage the label reads `Forage (<word>)`, which is the only hint of it.
- Hidden: `Work.ExpectedGather` and `ExpectedGatherAt` (`Work.cs:200-218`) compute the expected kg by resource for a forage of N minutes, both here and on a remembered tile elsewhere. Only the NPC planner calls them (`Sim/Minds/Npc.cs:1015`). The player never sees that forecast; the page and CLI show only odds (`ViewBuilder.cs:389`).
- Verdict: a misreading on my part ("the forest has no food"). But it is also a real legibility gap: neither "food is scarce here" nor "grazed" is ever shown, and the game holds the numbers.

## Hunger: what the model really is

- There are two stores. `CaloriesKcal` (the "food %" bar) is gut plus glycogen, capped at 2000 kcal scaled by weight^0.75 (`Sim/Body/BodySurvival.cs:54-57`). Below it sit fat at 7700 kcal/kg and muscle at 1320 kcal/kg. Once the bar is empty, deficits are paid from reserves by Forbes' rule (`ReserveBurn`, `BodySurvival.cs:432-441`). The muscle share of each kg lost is 10.4 / (10.4 + fat kg), so with my ~11.5 kg of fat nearly half of every kilogram lost was **muscle**. The CLI shows fat but no muscle line, so I never saw that cost.
- Death by starvation starts only when the food bar is at 0 **and** muscle has fallen below 50% of fresh (`StarvingToDeath`, `BodySurvival.cs:457-460`). That's weeks away for a fit adult. "Hunger didn't bite" is the model working as designed: a week of fasting is survivable, as in life.
- "Hungry" is a deprivation read live from the bar: onset at 30% of capacity (`Sim/Body/Deprivations.cs:12`). At full severity it multiplies consciousness by 0.9 and **halves healing** (`Deprivations.cs:15-17`). I spent days at "Hungry 100%" without noticing its effect, because consciousness feeds every ability's tier quietly. It did bite; it just never said so in words.
- Scorecard. Right: food doesn't matter on a one-week trip, and fat is the real store. Wrong: "hunger has no teeth". It costs muscle (strength, speed, carrying) and healing, and it ends in death if it lasts long enough. Missed: the muscle loss altogether, and the halved healing, which matters with a wound.

## Temperature: what the model really is

- The "warmth %" bar is your **core temperature** mapped linearly from 90°F (0%) to 98.6°F (100%) (`rebuild/Web/Host/ViewBuilder.cs:162-163`). It isn't comfort or a stock of warmth. 73% is 96.3°F.
- The word next to it (want / need / critical) is a priority (`Sim/Minds/Priorities.cs`). Critical means core at or below 95°F. Need means core below 97.5°F, **or the fire you can have holds fewer hours than tonight** (`WarmthPriority`). Want means less than tonight plus 12 h of spare fire. So "warmth 96% (need)" could mean "not enough wood for tonight", not "you are cold". I read it as the second.
- The heat balance is real physiology (`BodySurvival.cs`, `HeatBalance`): metabolism minus sensible and evaporative loss, over heat capacity. That covers clothing in clo, ISO 9920 convection with wind, vasomotor tone, shivering and sweating, and wetness adding evaporative loss (`Body/Wetness.cs`). Hypothermia damage rises as the fourth power of how far the core has fallen toward 82°F (`BodySurvival.cs:462-467`): days at 90°F, hours at 85°F.
- The felt-temperature breakdown I praised in `body` (`Sim.Feels`, `Sim/Core/Sim.cs:436`) is the exact sum of each factor's share. "Wind +16°F in a snowstorm" (narration2) isn't a bug: by a fire, the air the wind moves is hotter than your skin, so wind *carries the fire's heat to you* (`WindFeltF`, `BodySurvival.cs:142-146`). It is correct but impossible to read without being told. That's a legibility miss, not a sim error.
- **Hidden:** `Sim.CoreAfterF` (`Sim.cs:472`) forecasts your core after any chain of activities: "if you sleep 8 h here, you wake at X°F". The NPCs use it before sleeping (`Sim/Minds/Npc.cs:569`, they sleep only if the forecast stays above hypothermia plus a buffer) and before trips (`Npc.cs:1031`). The player is never shown it. My worst moment (night 5: slept 8 h without a fire, woke at 94.3°F) is exactly what that forecast was built to prevent, and the NPCs get it.
- Sleep ends only on full rest, death, exhaustion, a blow, or a predator in sight (`BodySurvival.cs:614-656`, `Sim.cs:173-175`). Nothing ends it for cold, the fire dying or rising hypothermia. My feature request #5 (wake on danger) half exists: predators and blows, not cold.
- Scorecard. Right: cold is the real killer on the road; wet makes it much worse; fire and shelter are the levers; feels-F is the summary. Wrong: I read the warmth % as a comfort meter, and "need" as "cold now". Missed: the fire-hours side of "need", and that the game can forecast the night.

## Crafting and fire: what the model really is

- `rebuild/Sim/Content/recipes.json` has **74 recipes**. I made about four: crude edge, bow drill, fire, and melt snow (I failed to build a lean-to). The rest:
  - knives (flint, obsidian, bone), stone and flint axes, a bone shovel, a needle;
  - hand drill and fire striker; resin tinder; cordage, willow fibre and hide strips;
  - spears (wooden, flint, obsidian, ivory tipped) and a stone club;
  - cooking, drying, curing and rendering;
  - torches, a pouch, belts, a large bag and a mammoth-hide pack;
  - hide clothing (gloves, cap, wrap, leggings, boots, mammoth coat and hood), mending, four kinds of bedding;
  - shelters (lean-to, branch hut, snow shelter, hide tent), fire pits and a stone ring, a curing rack, a hung cache;
  - medicine (poultices, bandages, resin seal, three teas).
  The `Make` menu showed only what I could make at that moment, so most of this tree never surfaced.
- Odds come from the recipe's `outcomes` (crude edge: 20% wastes the stone, 5% nicks an arm; bow drill: 8% fail). Crafting skill makes failures 4% rarer per level, and poor dexterity makes them likelier (`Sim/Things/Make.cs:221, 437-447`). The CLI prints this odds sheet before each job. The bad-outcome rates aren't random noise; they're per recipe.
- Inputs come only from the pack (`Make.cs` has no ground or pile path). The lean-to needs 6 branches **in the pack**, which with a 15 kg limit and roughly 2 kg branches is only just possible. Feature request #7 (build from the pile) does not exist; my reading was right, and the problem is real.
- The fire ladder (`Content/fire.json`): each fuel has a `minFireTempF` it needs before it catches. Tinder, sticks and charcoal need 0; pine 150°F, birch 250°F, oak 500°F, peat 400°F, bone 600°F. My "oak refused below some temperature" inference was exactly right. Tinder kind also adds to the start odds: plain tinder +15%, birch bark +30%, amadou +40%, resin tinder +45%. I carried a kilo of birch bark and failed a 52% start on night 5 without ever knowing the bark was the better tinder.
- Melt snow (`recipes.json:184-185`) has **no inputs**. The table's own comment says: "Snow is assumed to be there (an existing gap) and needs no vessel." So "Melt snow in rain" is a known gap, not a hidden rain-catching feature. My guess "it's really make-water in any weather" was right about the effect, for the wrong reason.
- Scorecard. Right: the stone, edge, drill chain; the heat ladder; pack-only inputs. Wrong: I thought fire odds hinged mostly on stick count, but tinder quality is a big term. Missed: almost the whole tree (clothing, bedding, shelters beyond the lean-to, spears, medicine), which is where "preparation should matter" lives.

## Where the animals were

- There are 13 species (`rebuild/Sim/Content/species.json`): wolf, bear, cave bear, sabre-tooth, hyena, caribou, megaloceros, bison, mammoth, hare, fox, raven, and humans. Their herds have needs, kin, birth and death (`Sim/Animals/Fauna.cs`, `Needs.cs`, `Kin.cs`, `Population.cs`), grazing, scavenging and hunting each other.
- They are **sparse by design**. The map is 224 x 82 tiles of 100 m (`Sim/Land/Map.cs:153`), about 22 x 8 km. At creation `Population.Populate` (`Sim/Animals/Population.cs:21-100`) places:
  - 1-2 wolf packs (3-8 each) and 3-5 bears;
  - 2-3 caribou herds and 8-15 megaloceros or bison groups;
  - a sabre-tooth and a hyena clan;
  - a mammoth herd (8-12) at the `bone_hollow` site;
  - ravens and foxes at about one group per 1,500 open tiles.
  **No herd starts within 24 tiles (2.4 km) of camp** (`SafeZoneTiles = 24`), and nothing may range up the pass corridor (`Population.cs:121-137`). Arrivals come in from the map edges, caves and the pass corridor, out of everyone's sight.
- So "where were the animals?": on a 22 km map with a few dozen groups, kept 2.4 km off camp, a walker crossing along one band sees very few. I saw one fox. The places in `map`'s named list ("Herd Crossing", "Game Trail", "Salt Lick", "Kill Site", "Fox Earth", "Mammoth Wallow") are where they are found, and I walked past all of them.
- Why I didn't see them: elsewhere on the map, plus too rare along my line. And the forage clues that point to animals (scavenge clues; `Work.Scavenge`, `Work.cs:924`) were filtered out by my own output greps.
- Would knowing have changed play? Yes. A detour to a Game Trail or Herd Crossing with a spear (recipe `wooden_spear`) is the "megafauna hunts" pull goal, and meat and hide open the clothing tree. I treated the world as empty.

## What Hesk and Ubik do

- They are tribe members who "made it to the camp with you" (`rebuild/Web/Host/GameHost.cs:48-49`; names from `Sim/Content/names.json`). Each runs a full survival mind (`Sim/Minds/Npc.cs`, `Planner.cs`). It ranks its own stats (health, warmth, water, rest, food, dirty) into want/need/critical priorities (`Sim/Minds/Priorities.cs`) and commits to a plan: build and feed its own fire, fetch water, forage, sleep. It plans from forecasts of its own core and of trip yields, which the player never gets.
- By decision record (`documentation/decisions/2026-11-21-every-agent-uses-the-sims-public-interface.md`) it acts **only through the same verbs and refusals the player has**. Piles have no owner, so an NPC can take from the camp pile like anyone.
- That explains the "vanished pine pile" in run 1. Hesk most likely took that firewood for its own fire, which `map` later showed at 6,42. The player isn't told: `Sim/Text/Narration.cs:43` narrates `PickedUp` only when `Who == me`, and the same goes for fires lit, fuel added, gathering and building. NPCs are visible only as `map` sightings and tracks.
- There is **no verb to interact** with them: no talk, give, trade, follow or share fire. Grepping `Sim/Core/Verbs.cs` finds only the NPC-only `Rest` (line 119-120). So "we never interacted" is accurate. Living world is real in the code; for the player the companion is a rumour that occasionally steals your wood.
- Why I didn't see it: shown only as `map` sightings, and unnarrated by design.

## Why injury risk said 0.2% and then 6%

- Both numbers come from one function. The verb line `[5 min to Forest, 0.1% injury risk]` (`rebuild/Cli/ViewText.cs:104`) and the sheet printed before the walk (`Cli/TextFrontEnd.cs:164`, "injury risk: Ground 4% +2% Heavy rain +0% Bad legs = 6%") both read the verb's `Trip.Risk`. That is `Trip.Risk` (`Sim/Land/Trip.cs:252`), which is `Travel.InjuryOdds` (`Sim/Land/Travel.cs:221-235`): the tile's footing hazard (terrain plus any named place's `hazard`, e.g. Mammoth Wallow 0.4 in `Content/locations.json:2724`) turned into a fall chance, plus weather, plus "bad legs" (speed short of fresh), times 0.x if Careful.
- So the two can't disagree for the same verb at the same moment. My chained commands moved me between `verbs` and `do`: the 0.1-0.2% lines were for earlier forest steps, and the 6% sheet was for the step onto the wet tile in heavy rain. **My misreading**, though the CLI makes it easy, since a listed verb's risk is stale as soon as you move.
- The real gap is that the sheet comes up *after* you've committed. On the page the risk is on the walk button; in the CLI the verb line rounds to 0.x% and the sheet prints only when the walk starts. "Bad legs +0%" is a term shown at zero, which reads as "you have bad legs".
- Falls are the only walking injury (`Travel.cs:243-263`, pools from `Content/accidents.json`). The cuts entering Mammoth Wallow and a clearing were real rolls on low listed risk, not a hidden "named places hurt" rule. Two hits in a few hundred steps, many of them on worse ground, is within the odds.
- Careful pace exists (`Pace.Careful`, the `Careful` scale term; `Travel.CareMatters` offers it only where the risk is above a floor). I never used it. Knowing would have changed play on the rock corridor at the pass.

## How the pass and "the crossing" are set up

- The premise (`principles.md`): "separated from your tribe during the mountain crossing. Survive until midsummer when the pass clears, or gear up and attempt the crossing early." The opening line "Separated from the tribe in the crossing" (`Web/Host/GameHost.cs:48`; also the page's start screen, `Web/App/wwwroot/main.js:1115`) refers to that crossing. My river reading in run 1 was wrong.
- The map (`Sim/Land/MapGen.cs:302-450`) is "a west-to-east chain of basins, narrow winding valleys between them, lakes draining north or south, ravines and cliffs, caves, and the eastern pass". Between basins it lays intended **routes**: barriers get gaps, and deep water gets rock stepping tiles (`WaterCrossings`, MapGen.cs:431-437). The "Rock (river)" tiles I found by trial were the designed ford. Cut-off pockets are turned into Mountain. The last basin's centre is joined by a one-tile Rock corridor running due east to the map edge (`GeneratePass`, MapGen.cs:626-635), with **six named stages** placed evenly along it (MapGen.cs:40-45; `Map.PassStages`): Pass Approach, Lower Pass, The Pass Proper, Upper Descent, Lower Descent, Far Side. The run is won by standing on the stage flagged `IsCrossingExit` (`Map.Outcome`, `Sim/Land/Map.cs:164-169`), which raises `CrossedThePass` ("You cross the pass.", `Sim/Text/Narration.cs:107`).
- Nothing gates it in time. Midsummer, "the pass clears" and "gear up" have no code behind them: no weather lock on the corridor and no gear check. The pass is open on day 1 to anyone who finds it. The corridor is exposed rock (wind, slow tiles), which is the whole of its difficulty.
- **The goal is stated nowhere a player sees**, on either front end. The page's start screen says only "Separated from the tribe in the crossing." The pass's names appear in `map`'s named list only once explored (`Web/Host/MapView.cs:121`). principles.md's "The pass is visible" is not true in play: nothing marks it until you stand near it. Feature request #1 (state the goal) does not exist.
- Named places *are* announced. Every step logs "You reach <place>." (`Narration.cs:103`), so "You reach The Pass Proper." was printed; my `place:`-only filter dropped it. But it uses `Tone.Plain`, the same as "You reach Forest.", so it doesn't stand out. Request #8 exists as text and lacks emphasis.
- Cliffs and ravines are **edges between tiles**, not tiles (`Barriers`, `EdgeType`). The page draws every blocking edge with an explored side (`MapView.cs:124-128` → `Web/App/wwwroot/terrain.js:58-145`). **The CLI's `map` never prints them** (`Cli/ViewText.cs:173` prints one terrain character per tile). My "cliffs are invisible on the map" was a CLI gap, not a game one; request #3 exists on the page. The same goes for a legend: the page draws terrain art with a hover tip naming each tile (`main.js:924-940`) and labels named places on the map (`map.js:135`). The CLI prints bare letters.

## Other things I never would have guessed

- **93 named place types** (`rebuild/Sim/Content/locations.json`), each with its own forage table, hazard, wind, cover and story. Hot Spring (warm air and water), Cranberry Bog (food that keeps through frost; treacherous footing), Fish Run (spear fishing), Old Campsite (salvage, a collapsed lean-to), Obsidian, Flint and Pyrite outcrops (better blades, sparks), Sheltered Valley ("would make a good camp"), Bear Cave, Wolf Den and Bone Hollow (the mammoth herd). The `map` list showed some of their names. Without the discovery text, a name like "Mammoth Wallow" promised animals that weren't there (it is old wallow ground: a tinder pool, hazard 0.4).
- **Discoveries hidden on tiles** until searched (`Content/discoveries.json`): harvestable stocks, salvage and natural shelters. "You find a fallen tree" was one of these.
- **Forage clues** (`Content/foraging.json` clues, `Sim/Land/Clues.cs`), such as "Dry leaves gathered in hollows (points to fuel)". They raise the yield of the matching focus (`Clues.YieldFactor`), and scavenge clues lay bones or a part-eaten carcass (`Work.Scavenge`, `Work.cs:924`). There are also `Keep walking` (5 minutes to draw fresh clues, `Work.cs:139`) and four tutorials (FirstClue, Axe, Shovel, DayOneFuel). I saw clues and ignored them.
- **Skills** level up (`SkillLeveledUp`; crafting cuts failure 4% a level). The `body` screen lists them; I never watched them.
- **Combat and hunting**, a whole system (`Sim/Combat/`, `do Move X Y` for fight-moves), sightings by behaviour (grazing, alert, wounded), and butchering into meat, hide, sinew, bone, tusks and ivory (`Content/butchering.json`). None of it was reached.
- **Fat is adaptive for NPCs** (`AdaptTargetFat`), and there's a fat floor (`Priorities.FatFloorPct = 0.10`) below which speed and cold resistance suffer. Lean bodies freeze faster, which links hunger to cold.

## Which of my nine feature requests already exist

| # | Request | Exists? |
|---|---|---|
| 1 | State the goal | **No.** Neither front end says the pass is the goal. |
| 2 | Map legend | **On the page, partly.** Terrain is drawn as art with hover names (`main.js:924-940`) and named places are labelled on the map (`map.js:135`). The CLI prints bare letters with no key. |
| 3 | Show cliffs further ahead | **On the page, yes.** Blocking edges beside any explored tile are drawn (`MapView.cs:124-128`, `terrain.js`). The CLI drops them entirely. |
| 4 | Say when there's no food here | **Partly.** The general forage label gets a density word after the first search; clues "point to" a category. Nothing says "little food grows here", and grazing is never shown. NPCs get expected yields (`Work.ExpectedGather`) that the player doesn't. |
| 5 | Sleep/wait wake on danger | **Partly.** Predator in sight, set upon, a blow, exhaustion. Not cold, hypothermia or a dying fire. The NPCs forecast their sleep's end core (`Npc.cs:569`); the player can't. |
| 6 | `do` reports refusals | **Yes, always did** (`ViewText.JobEnd`). My grep filters hid them. My misreading. |
| 7 | Build from the pile | **No.** Inputs come from the pack only (`Make.cs`). |
| 8 | Announce named places | **Yes, plainly.** "You reach <place>." on every step (`Narration.cs:103`), the same tone as plain ground. My filter dropped it. |
| 9 | `do Move` pathfinding | **No.** `do Move` is a combat fight-move. Neither front end has multi-tile travel to a chosen tile, though `Trip.Routes` computes routes and the NPCs use them. |

## Real problems vs my misreadings

My misreadings:
- Silent refusals and silent fire failures: they print, and my greps dropped them.
- "The forest has no food": it does, thinly.
- The river as "the crossing".
- 0.2% vs 6% risk: a stale verb list.
- "Melt snow catches rain": its inputs are missing, a documented gap.
- "Hunger has no teeth": it takes muscle and halves healing.
- "Named places aren't announced": they are, plainly.
- "Cliffs are invisible": only in the CLI.

Real problems in the game, on either front end:
- The goal is never stated.
- The pass isn't visible or hinted until you are on it.
- NPC actions near you go unnarrated (the pile went missing).
- No interaction with companions.
- Sleep has no cold forecast, though NPCs have one.
- No forage yield forecast for the player (NPCs have one).
- Making uses the pack only, which combined with the weight limit makes the lean-to near-impossible early.
- A named place's arrival has no emphasis.
- Melt snow needs no snow.
- The warmth word mixes core temperature with fuel-for-tonight without saying which.
- The muscle cost of fasting isn't shown.

Real problems in the CLI only:
- No edges or legend on `map`.
- `sleep N` rounds but `do Sleep N` must be exact.
- A command error outside `try` ends the session.
- The win ends the session before a pending `save`.
- Joined facts with `·` and commas (ui-rules).
- The injury-risk sheet only after commitment.
- A verb list goes stale inside a command chain.

# Part 2: How well the game I played fits its own principles

Key: **LIVED UP** / **PARTLY** / **BROKE**. [CLI] means the CLI is to blame rather than the game. [CODE-ONLY] means the code meets it but a player can't feel it.

## Experience goals

- **Immersion: PARTLY.** The story lines are strong: Deadfall Maze's "Forest flattened by some ancient storm", Upper Descent's "The far valley glimmers below". The physical model makes the cold feel real. It's broken by bare numbers and clo values, and by gaps like Melt snow in rain. [CLI] Much of the number soup is the CLI; the page draws terrain art and bars.
- **Tension: PARTLY.** Run 2's road (night 5's 94.3°F, the rock corridor at 37°F with Shivering 30%) was real tension. Run 1 had none, because without a stated goal there were only chores. The tension depends on a goal the game never states.
- **Memorable moments: LIVED UP.** Waking hypothermic after a failed fire; recognising the one-tile rock corridor between two lines of X before any text named it; "You crossed the pass."
- **Agency: PARTLY.** Every odds sheet (fire 52%, injury 6%, crafting fail) shows its terms, which is the right tool. My near-deaths were my own choices. But two cuts on walks listed at 0-0.2% felt like dice, and the sheet only came up after the commit. [CLI] The page shows risk on the walk button.
- **A living world: BROKE as felt, [CODE-ONLY].** The code has herds with needs, kin, births, grazing that thins your forage, scavenging, predators hunting prey, and NPC companions with full survival minds. I saw one fox in two runs. My companion's only visible act was that the woodpile vanished, unnarrated (`Narration.cs:43`). Sparse placement, a 2.4 km safe zone and "narrate only my own acts" hide almost all of it.

## Design principles

- **Compound pressure: PARTLY.** On the road, cold, wet, pack weight and the fire's heat ladder truly compounded: I dropped 3 L of water to carry oak. Food never joined, because a week's fast costs nothing I could see (the muscle loss is hidden).
- **Time is the universal currency: LIVED UP.** Fires burn while you're away; walk minutes, dusk and dark times are shown; each forage, sleep or craft has its minutes. The clearest principle in play.
- **Tradeoffs, not right answers: LIVED UP.** Water vs oak, push on vs stop for a fire, carry tinder vs branches. Weakened only where a tradeoff was invisible (birch bark as better tinder).
- **Player knowledge is progression: PARTLY.** I truly learned the heat ladder, the stone → edge → drill chain, ford-finding, and labels over numbers. But much cause and effect was unreadable: what the warmth word means, why food doesn't turn up, who took the wood. Knowledge that can't be read can't progress.
- **Contextual dynamics: PARTLY.** Places differ (Deadfall Maze's fuel, plains' roots, the exposed corridor), and the same night is fine with a fire and nearly lethal without. Encounters, where this principle mostly lives, never happened.
- **Emergence from systems: PARTLY, mostly [CODE-ONLY].** My best stories were emergent (pack weight vs oak vs the fire ladder). But the bigger webs (grazing, predation, NPC competition for wood) ran off-screen.
- **Realism as intuition aid: LIVED UP, with breaks.** Wet clothes chill, oak needs a hot fire, heavy loads slow you: all reasoned correctly from life. Breaks: Melt snow needs no snow (`recipes.json:184`, a known gap), and "Wind +16°F" by a fire is correct physics that reads as a bug.
- **Agents know imperfectly: [CODE-ONLY].** NPCs and animals act from sight and memory (the decision record and `Npc.cs`). I couldn't see any agent reason, so I can't judge it from play.

## Narrative

- **Brevity: LIVED UP.** "You hurt your chest. You are bleeding." Once too brief: "It's gone. All of it." told me nothing about what was gone.
- **Simplicity: PARTLY.** The game text is plain and Germanic. Status labels slip into Latinate jargon: "Precipitation", "clo", "Consciousness 90%", "impaired". [CLI] in part: the `body` screen is a dev-like dump.
- **Second person, present: LIVED UP.** "You reach Mammoth Wallow." "You are shivering." Consistent throughout.

## Legibility

- **Communicate dynamics, not just outcomes: PARTLY.** The best pieces in the game are here: the feels breakdown by factor, odds sheets, and "Hypothermia (Body 94.3°F; Get to a fire now)". The worst gaps are too. The night's cold is shown only as an outcome on waking, though `Sim.CoreAfterF` exists and the NPCs use it. Forage scarcity and grazing are never shown, though `Work.ExpectedGather` exists. NPC acts are unnarrated.
- **Skill and preparation should matter: PARTLY.** Fire skill (the ladder, tinder choice) mattered greatly. But the crossing, which the principles call "the final exam", needs no preparation: no gear gate and no seasonal lock. I won with fur clothes, a bow drill and 0% food, having made four of 74 recipes.

## Pacing

- **Moment-to-moment: LIVED UP** on the road, where every step and camp choice counted.
- **Session-level: PARTLY.** Storms and cold nights built and broke in run 2. Without threats (no animals), the arcs were all weather.
- **Campaign-level: BROKE in run 1, LIVED UP in run 2**, and only because the user handed me the goal. "Pull goals work because they're visible": the game's only pull goal was invisible.

## Pull goals

- **The mountain crossing: BROKE.** "The pass is visible": it isn't, until you're in its corridor. "Reaching it requires preparation": it doesn't. The six stages and the win screen exist and worked.
- **Megafauna hunts: not reached, [CODE-ONLY].** The species, spears, butchering and the mammoth coat all exist; I saw no megafauna.
- **Exploration: PARTLY.** 93 named place types; the `map` list was a real lure once I noticed it. Their contents (Hot Spring, Cranberry Bog, Obsidian Outcrop) went unvisited because nothing said what a name offers until you're there.
- **Camp investment: BROKE as felt.** My one attempt (the lean-to) was blocked by the pack-only inputs and the weight limit. I never felt a camp worth defending.

## Design tests

- **Meaningful decision in under 5 minutes: PARTLY.** Run 2 gave one in the first minutes (which way, what to carry). Run 1 never did.
- **Two players would choose differently: LIVED UP.** The route, the camp spots and the carry choices are all open.
- **Tension without tedium: PARTLY.** Fuel foraging and pack shuffling (drop fibre, retake branches) was the tedium. [CLI] adds to it with stale numbered menus.
- **Stories emerge from systems: LIVED UP** in run 2.

## UI rules (documentation/ui-rules.md)

- **One fact to a line: BROKE, in the game as well as the CLI.** The host builds joined lines: `ViewBuilder.cs:168` "{kcal} kcal in the stomach · fat {kg} kg", `:169` "{pct} · {L} L", and `:358` the eat portion "0.5 kg · 250 kcal · +100 ml water". The page's `main.js` uses `·` 27 times (clock, fire phase, verb subs, the start screen's "Day N, time · place"). [CLI] adds its own comma-joined lines (`ViewText.cs:30` weather, `:166` feels, the `[…]` facts).
- **One word beats two: LIVED UP mostly.** "Roaring", "Dying", "Wet", "Stiff". A few slips ("fully rested", "no longer wet") are event lines, not values.
- **Stripe each entry: n/a in the CLI.** It can't be judged from text; the page has the stripe styling in its CSS for sheets.

## Principles the code meets but a player can't feel

- **Living world:** herds, grazing, predation, births, NPC minds.
- **Agents know imperfectly:** memory and sightings.
- **Realism:** the full heat balance and Forbes' starvation rule. Most of it is invisible, beyond the feels breakdown.
- **Compound pressure through hunger:** muscle loss and halved healing, never surfaced as words.
- **Legibility forecasts:** core after sleep, expected forage. They're built under the clean-room rule "forecasts are exposed by the module that owns the rule", and only NPCs read them.

# Summary

## Top 10 hidden things

1. **The goal (the pass) is never stated.** It is a one-tile rock corridor east of the last basin, with six named stages; standing on Far Side wins (`MapGen.cs:626`, `Map.cs:164`). It has no gear or season gate.
2. **NPCs forecast their own night's core temperature before sleeping** (`Npc.cs:569`, `Sim.CoreAfterF`). The player, who nearly died of exactly this, gets no forecast.
3. **NPCs also see expected forage yields** (`Work.ExpectedGather`); the player sees only odds.
4. **Companions are full survival minds that share your piles**, and their actions are never narrated (`Narration.cs:43`). That is where the wood went.
5. **Cliffs are tile edges, which the page draws and the CLI drops** (`MapView.cs:124`).
6. **74 recipes**, including hide clothing, bedding, four shelters, spears, medicine and teas. I made four.
7. **Animals are placed sparsely, all 2.4 km or more from camp** (`Population.cs:15`). There are 13 species, grazing that thins your forage, and a mammoth herd at Bone Hollow.
8. **Fasting burns muscle** (Forbes' rule, about half of each kg at my fat level) **and halves healing.** Death comes only once muscle has fallen to half.
9. **Tinder quality drives fire odds** (birch bark +30%, resin tinder +45%), and each fuel has a minimum fire temperature (`fire.json`).
10. **93 named place types** (Hot Spring, Cranberry Bog, Obsidian Outcrop, Fish Run, Old Campsite...). Every step prints "You reach <place>" in plain tone; my filters hid it.
