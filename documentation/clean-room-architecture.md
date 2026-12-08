Last modified: 2026-12-08

# Clean-Room Architecture

*A proposal for rebuilding the game's architecture from scratch. Keep the design and the physics; rebuild the plumbing.*

The rebuild lives in `rebuild/`: the simulation in `rebuild/Sim`, its tests in `rebuild/Sim.Tests`,
the browser front end in `rebuild/Web`, a text front end over the same host in `rebuild/Cli` and the tuner in `rebuild/Tools/Tune`.
"Where things go" below is the rule for new work. The sections after it are the original proposal;
where the code or a decision has moved past it, the text says so in a **Superseded** note.

---

## Where things go

Read this before adding any feature. A **feature** is anything the player meets: a location,
weather type, animal, recipe, effect, condition, item, verb, terrain, discovery and so on
(`GLOSSARY.md`).

### The rules

- **A system owns one set of rules over world data, and its rules live only there.** Everything
  else asks it.
- **Wiring between systems belongs to the system that makes the decision.** The system that
  provides an input publishes one plain read or forecast, never its internals. A combination two
  systems both need is its own rule: a system or a forecast. Example: fire deterrence lives in
  Combat (`CombatAI.FireDeterrence`) and reads `Fire.IntensityPct`.
- **Forecasts** are rough and probabilistic. They assume everything else stays as it is. The owning
  system publishes them, and the player and NPCs read the same ones.
- **Refusals are data:** a reason, plus what is missing and how much (`Refusal` and `Missing`, `Sim/Core/Verbs.cs`;
  `WhereThingsGoTests.RefusalsAreData`).
- **The NPC AI uses only the Sim's public interface:** verbs, refusals, forecasts and memory.
- **Everything outside a body reads its faculties,** never its capacities (`GLOSSARY.md`): the
  capacities are private to `Faculties`, so the compiler holds the sim, the screen (`Web/Host`) and
  the tests to it. The tiers below them (`TissueReads`, `BloodAndBreath`) are internal, and
  `Architecture/CapacityReadTests.cs` reads the compiled code for any read of those from outside the
  body.
- **A body is read in tiers,** each its own type in `Sim/Body/BodyTiers/`, each reading only the ones
  below it: state and effects (`TissueReads`), `BloodAndBreath`, `Capacities`, `Faculties` (which
  holds the capacities, private to it), `Fitness`, with `Alive` (vitality, and so life) read beside the faculties.
  `Body`'s faculties, fitness, vitality and life are the interface over them; no tier reads `Body`. The screen's health
  panel reads a body's capacities, blood and breath through `BodyReadOut` (`Faculties.ReadOut` behind
  it), and nothing else calls either. Held by `Architecture/BodyTierTests.cs`, whose list of breaches
  is empty and stays so. Fitness takes the body's species, since a fresh body of it is what each
  faculty is a share of.
- **An activity is declared once,** by its owning system, with every facet together: its refusal,
  begin, minute and end, how it holds the body, how the page chunks it, its save name, what its verb
  offers the chooser and its page kind (`ActivityDef`, `Sim/Core/Activity.cs`; each owner's `Activities`).
  `Sim.Step` and the save read that one declaration and never ask which activity it is
  (`Architecture/ActivityDeclarationTests.cs`); `Verbs` and the page read its offer, kind and chunking.
  Not yet: the page's view details (`ViewBuilder`'s make, uses and job totals, `GameHost`'s sleep and
  fight log) still test the type, and the test generator (`ActionGen`) does not read it.
- **Combat moves are verbs** costing seconds. The code merge of `CombatAction` into `Verb` comes
  after the MVP.
- **Tables go in content data** (`rebuild/Sim/Content/*.json`): the stats things are built from that
  vary per species, item, terrain, effect or fuel. Single numbers stay in C# as named constants with
  units, and move to data only when we decide to tune them. Content never holds outcomes measured
  from the sim for agents to read in place of the rules; those are forecasts (decision "Content holds
  what things are built from, not forecasts").
- **No special cases.** What a person can do about a situation comes from general systems
  (fighting, moving, waiting, fire, digging), never from a per-situation choice.
- **Location feature** is the one word for anything at a place, told apart by the verbs it offers.
  Harvestable and shelter are named kinds. A discovery is hidden until searched. A sign is a trace
  an agent left.
- **Memory** is what a person has seen and remembers (`Memory`, `Sim/Minds/Memory.cs`).
  **Camp** is temporary, and a person can have several. **Encounter** is run by the combat system.
  **Resolve** replaces "margin". No identifier uses the words the glossary avoids (`Guarded`, `Margin`,
  `Beliefs`, `Thing`; `WhereThingsGoTests.NoBannedGlossaryWords`).
- **Saves** store enums by name, so reordering can't corrupt saves (`WhereThingsGoTests.SavedEnums_AreWrittenByName`).
  Every saved polymorphic type is registered (`WhereThingsGoTests.EverySavedPolymorphicType_IsRegistered`).
- **Comments say why only.** History goes in commits and decision records. The comment ratchet
  (`Architecture/CommentHygieneTests.cs`) enforces it; how to write them is in `principles-code.md`
  ("Self-documenting").
- **One type to a file, named for it.** Related types share a folder, not a file. Enums and records
  with no body may stay beside the type they serve; a partial type's parts may live in topic files
  (`BodySurvival.cs`). `Architecture/OneTypePerFileTests.cs` enforces it across the rebuild but its tests.
- **Where a kind has two homes today, build in the target home if it exists.** If it doesn't exist
  yet, use today's home and don't add a third. The table's "Today also" notes name the second homes
  still open.

Paths below are under `rebuild/` unless they start with `documentation/`.

### Folders

`Sim/` is sorted into one folder per system; `Sim.Tests/` has the same folders, plus its own. Folders
are only for finding things: every file keeps the `Survival` (or `Survival.Tests`) namespace, and a
file's name is unique across `Sim/` (`ArchitectureTests.SimFileNames_AreUniqueAcrossFolders`), so the
checks that read source find it by name (`ArchitectureTests.SimFile`) and a move between folders
breaks nothing. A new file goes in the folder of the system that owns its rule; its tests go in the
same folder under `Sim.Tests/`.

| Folder | What it holds |
|---|---|
| `Core` | The step and the world: `Sim`, `World`, `Agent`, `Activity`, `Verbs`, `WorldEvent`, `StopReason`, `Save`, `Ids`, `Rng`, `Odds`, `Nearby` |
| `Content` | The loader and its tables (`Content`, `Content.Tables`) beside the JSON they read |
| `Body` | Tissues, tiers, effects and what wears a body down: `Body*`, `Effects`, `Injuries`, `Bleeding`, `Infection`, `Frostbite`, `Deprivations`, `Intake`, `Nausea`, `SleepDebt`, `Wetness`, `Crippled`, `Remedies` |
| `Land` | The map and what is on it: `Map`, `MapGen`, `Ground`, `GroundMemory`, `Surface`, `Weather`, `Exposure`, `Shelter`, `Caches`, `Tracks`, `Signs`, `Scent`, `Travel`, `Trip`, `LocationFeatures`, `Conditions`, `Clues`, `Report` |
| `Fire` | `Fire` and the work fires and racks do (`Stations`) |
| `Things` | Items and the work done with them: `Items`, `ItemEffects`, `Make`, `Work`, `Pools`, `Carcass`, `Remains` |
| `Animals` | The animal mind and its populations: `Fauna` and its partials (`Needs`: its goals and steps; `Kin`: whom it flees and when a pack splits; `Scavenging`), `Species`, `Population`. Who keeps with whom is `Company`'s |
| `Combat` | `Combat` and its `CombatAI`, `CombatFlight`, `CombatAftermath`, `CombatObserver` |
| `Minds` | What every agent decides from: the plan runner every mind runs its plans on (`PlanRunner`, `IStepper`, `Plan`, `StepWork`, `Interruption`), the shared planner (`Planner`), the company it keeps (`Company`, `Travelling`), and the NPC's own mind (`Npc`), `Priorities`, `Memory`, `Sight`, `Noticing`, `Skills`, and the settling pass that sends a band of people across the valley before the game (`Settling`) |
| `Text` | Words for the player: `Names`, `Narration`, `Tutorials` |

`Sim.Tests/` adds `Architecture` (the rules over the code), `Verification` (properties and
conservation), `Kit` (worlds, helpers and categories the tests share), `Reports` (benches and reports
that print, never gate) and `Fixtures` (data files).

### The table

| Kind | Home | Rule | Example | Enforced by | Also touch today |
|---|---|---|---|---|---|
| **Location** (named place) | Data: `Sim/Content/locations.json` | One row per place: what standing there is like, and its location features. It overrides its tile's terrain values. | `deadwood_grove` (loaded as `LocationDef`, `Sim/Content/Content.cs`) | `ContentTests.AllContent_LoadsAndEveryReferenceResolves`; loader refusals (unknown field, missing field, bad enum) | `MapGen.cs` only for a new `Placement`; `Report.cs` targets if it shifts finds |
| **Weather type** | Code: `WeatherCondition` in `Sim/Land/Weather.cs`; its per-condition numbers in `Sim/Content/weather.json` (`conditions`, read by condition) | Weather owns fronts and the sky. Everything else reads the sky through `Exposure.At` or `Weather.At`. | `Blizzard`'s `footingDelta` 0.25 in `weather.json` | `WhereThingsGoTests.NoWeatherConditionNumbersInCode` | Every switch on `WeatherCondition` in `Weather.cs`; `weather.json`; `names.json`; the page's sky drawing (`Web/App/wwwroot/`) |
| **Species or animal** | `Species` enum (`Sim/Animals/Species/Species.cs`) + a row in `Sim/Content/species.json`; yields in `butchering.json` | Every number that varies per species is a species.json field, and only what the species is built from (body, diet, temperament, social structure). Code never switches on a species name, and behaviour comes from those stats through general rules, never from a category that names the outcome (decision "Behaviour comes from what an animal is built from"). Today `Role` and `SpeciesBehavior` still do this, to be removed. How behaviour follows from those stats: "Animal behaviour", below. | `Wolf` row: boldness, speeds, sprint | Load check: every `Species` has a row and words; `WhereThingsGoTests.NoSpeciesNamedInCode` (a ratchet) | `names.json`; animal art in the page; how its prints are drawn (`Words.PrintOf`, the screen's choice). Today also: the population table, `Population.IsMegafauna` and the counts in `Population.cs`, `Combat.SelectFormation` |
| **Recipe** (and structure) | Data: `Sim/Content/recipes.json`, made by the Make activity (`Sim/Things/Make.cs`) | One recipe shape for crafting and building. Departures from the result are an outcome table in data, with a closed list of effects (`OutcomeKind`). | `ground_stone_axe` | `ContentTests`; `MakeTests`; `StoneToolsTests`; `ConservationMakeTests` | Camp builds (beddings, the lean-to and branch hut, the snow shelter, the fire pit's mound and stone ring, the tent, the curing rack, the hung cache and the pit under stones) are Camp recipes whose result is placed on the tile; their project is a `TileProject` in `World.Projects`. A built shelter keeps its pieces, given back whole when one that `replaces` it goes up. `ShelterTests`, `CampBuildsTests`, `BuiltCacheTests`. A recipe with a `station` is worked by that station, not through Make: `Sim/Fire/Stations.cs` (a fire's work in `World.Stations`, each rack with its work in `World.Racks`, stepped each minute from `Scheduler.Minute`); `StationTests`, `RackTests`, `StationSteppingTests` |
| **Effect** | `EffectKind` (`Sim/Body/Effects/Effects.cs`) + a row in `Sim/Content/effects.json` | One kernel ticks every effect from its row, under one `Exposure.At`, for bodies and things alike. No floor that only a missing treatment clears. | `Hypothermia` row | Load check: every `EffectKind` has a row and words; `EffectsPropertyTests`; `ArchitectureTests.OnlyExposure_CombinesSkyTileShelterAndFire` | `names.json` ("You are ..."). A row names the holders it applies to (`holders`: `Body`, `Item`); `Effects.Next` is the one pure step, and a body's `Add`, `Set`, `Decay` and `Step` are its calls. Today also: the body turns its exposure into drives in `BodySurvival.Process` (levels for Wet, Bloody, Dirty, Sore and Stiff); Spoiling applies to items (grown by its row's curve, stepped each minute by `ItemEffects.Minute`), and a carcass's Spoiling and Frozen grow by raw meat's rule through the same kernel (`Carcasses.Step`) |
| **Condition** | Code: `Sim/Land/Conditions.cs` (`Conditions.Of`, `Conditions.Refusal`; the `Condition` record) | Read each time from effects, place and the minds nearby, never stored. `Conditions` is the only place a blocking condition is decided: refusals and verbs call it and never read the snow, the occupants or a cache's abilities themselves. A blocking one is cleared by changing the world (digging lowers the snow over it, a break-in opens a cache, the occupants leave), and names its clearing verb where there is one (`Condition.Clear`). Layering: effects are stored and stepped; conditions read effects, place and minds; verbs and refusals read conditions. Effects never read conditions. Every feature is acted on from its own tile. | Buried: a hidden stock under snow deeper than its placement height (`Ground.SnowOverPlacementsM`), cleared by `DigOut` or the thaw. Frozen in: a carcass frozen past the line that has lain still a while (`Carcass.LooseMinute`), cleared by `BreakFree` or the thaw | `Architecture/ConditionsArchitectureTests.cs` (only Conditions decides; effects never depend on it; no saved field named for a condition or a tag; the retired words) and `ConditionsTests` | Its clearing verb's activity (Work); the fact it reads where that fact lives (occupants: `Fauna.Occupants`; snow over a placement: `Ground`). Occupied: predators attending it (`Fauna.Occupants`), cleared by their leaving, their fear (a flame raises it, `Fauna.FearOfFlame`) or an encounter |
| **Item or gear** | `Resource`, `ToolType`, `EquipSlot` enums (`Sim/Things/Items.cs`) + `Sim/Content/items.json` | Every number about an item is in items.json. Tools are asked for by capability (`Capability`), not by name. | `BirchBark` | `ContentTests`; `ItemsTests`; `ConservationItemsTests` | `names.json` for a new `Resource`; `fire.json` if it burns; `forage.json`, `loot.json` or `discoveries.json` to make it findable; `butchering.json` if animals yield it; the page's icon |
| **Verb or activity** | The owning system's file (`Work.cs`, `Fire.cs`, `Make.cs`...) holds one declaration with every facet, in its `Activities` list (`ActivityDef`, `Sim/Core/Activity.cs`, which gathers them in `Activities`); the record sits in `Sim/Core/Activity.cs` | Prefer a recipe, a pool or a content row to a new activity. A mind or the UI only picks an activity; `Sim.Step` runs it the same for everyone, through its declaration. A new one goes at the end of its owner's list: the order is the save format's. Combat moves are `CombatAction`s inside `Fight` for now. | `Wash` (`Work.cs`) | `ActivityDeclarationTests` (each declared once, Sim tests no activity's type); `ArchitectureTests.EveryActivity_IsRegisteredForTheSave`; `VerbsTests.EveryVerb_AtTheStart_IsRefusedExactlyWhenStepRefusesIt`; `WhereThingsGoTests.EveryActivity_HasEveryFacet` | The record; its offer in `Verbs.At` (menus are built by location feature, not by activity); `ActionGen` (`Act`, `Resolve`, `Splittable`) |
| **Terrain** | `Terrain` enum (`Sim/Land/Map.cs`) + a row in `Sim/Content/terrain.json` (substrate included) | Traversal, hazard, wind, cover, visibility, substrate and forage are row values. Code reads them through `Map`. | `Forest` row | Load check: every `Terrain` has a row; `MapTests`; `GroundTests` | `MapGen.cs` to place it; its pool in `discoveries.json`; `names.json`; the page's ground drawing (`wwwroot/terrain.js`, `terrain-core.js`). Today also: the camp tile's own values in `Map.cs` (`t == m.Camp ? ...`) and `Shelters.CampOverhang` in code (to go to data) |
| **Discovery** | Data: `Sim/Content/discoveries.json` (finds and per-terrain pools) + `loot.json`; revealed by searching (`Sim/Things/Pools.cs`) | Hidden until searched; reveal hours are data. Authored discoveries stay until the world produces the same thing. Signs come from what agents really did (`Signs.cs`, `Tracks.cs`). | `BerryBush` find | `ContentTests.EveryLootTable_RollsDeterministically_AndOnlyRealThings`; `ReportTests` | `Report.cs` distribution targets; a named place's features in `locations.json` |
| **Forecast** | The system that owns the rule, as one public read | Rough, probabilistic, assumes everything else stays as it is; worked out from the current state of the agents and place involved, never looked up in a stored table of outcomes; the UI and NPCs call the same function. Each has a test that it agrees with what its system then does (`ForecastTests`). | `Trip.Terms` (`Sim/Land/Trip.cs`): one formula for the crossing and its preview. Also `Fire.Forecast` (the one answer to what fire can be had: strike odds, hours, least heat, what is missing, what to put on next), `Fire.MinutesOfLightLeft`, `Work.MinutesUntilTooDark`, `Pools.ExpectedForage`, `Pools.ExpectedChop` (and `Pools.ExpectedTree`, a whole tree), `Work.ExpectedGather` and `Work.ExpectedGatherAt`, `Work.MinutesUntilTooDarkAt`, `Trip.StepMinutes`, `Trip.Routes` (the one route search, people and animals), `Work.WaterAt` and `Fauna.WaterHere` (what a tile's water pays, snow's kcal included), `SmallGame.HuntForecast` (a hunt for small game here: the chance of a catch and its meat) and `SmallGame.HuntRate` (its first minute, catches a minute and a catch's meat, which animals plan by), `Fauna.RestPerMinute`, `Body.LowestBloodPct`, `Sim.CoreAfterF` | `ForecastTests` (agreement); otherwise not enforced | |
| **Rule inside a system** | That system's file, only | One place per rule. If it needs a table, the table is content. | The fire's catch rule in `Fire.cs` | `Fire_DoesNotDependOnWork`; `OnlyCarcasses_ChangesWhatIsLeftOnACarcass`; `OnlyExposure_CombinesSkyTileShelterAndFire`; `WhereThingsGoTests.OnlyFire_EstimatesBurnTime`, `OneNightRule`, `LightHasOneSource`. Otherwise not enforced | Light is a level from `Weather.LightLevel` (the season's sun, cloud, flames), and dark is `Weather.IsDark`, read by work, an animal's active hours (`Fauna.ActiveNow`, with `Weather.IsTwilight` for dawn and dusk), Npc and the page's daylight (`OneNightRule`, `LightHasOneSource`). Today also: `Weather.IsTwilight` keeps dawn and dusk at 05:00 and 21:00 ±3 h whatever the season, until #103 moves them onto the light |
| **Cross-system wiring** | The system that makes the decision | It owns the formula. Each input system publishes one plain read or forecast. A combination both sides need becomes its own rule. | `CombatAI.FireDeterrence` reads `Fire.IntensityPct`, with its constants in `fire.json` | Not enforced yet | — |
| **Agent behaviour** | One mind type (`Mind`, `Sim/Core/Mind.cs`) for every agent, the player's too (`FromInput`: its choices come from input), and one decide, `Minds.Decide` (`Sim/Minds/Minds.cs`): it takes the world in (`Memories`), drops failures it has outlived, then flees, keeps with its company, walks the plan in force and only then pursues its goals. The deciding is one class for every agent (`Deciding`, `Sim/Minds/Deciding/`, one file per goal or stage: `Food.cs`, `Water.cs`, `Rest.cs`, `Warmth.cs`, `Flight.cs`, `Keeping.cs`...), each goal pursued by one method (`ForFood`, `ForWater`...). Nothing chooses a set of pursuits by body: a source or rule a body lacks is gated where it is weighed, by the property that makes the difference: hands (`Fauna.HasHands`: a pack, a fire, a camp's stock, food carried), where it eats (`Feeding.WhereItLies`: grazing, a carcass, snow as it lies), whether its warmth is lived (`Sim.LivesTheFullBody`), and its behaviour row (a pack comes for people, an opportunist or scavenger for carrion). Its sources' forecasts are `Fauna`'s (`Sim/Animals/Fauna/Forecasts.cs`). It ranks goals off the body's stats (`Priorities.cs`, one ladder for every species) and weighs water, food and rest through the shared planner (`Sim/Minds/Planner.cs`) over the agent's memory (`IMemory`, through `WorldView`). People have their own species row (Forager behaviour, Omnivore diet). A den is an animal's camp (`Mind.Camp`); who keeps with whom is one rule (`Company.KeepsWith`: an agreement to travel, or kin by opinion), gated by role and content rows, never by species name | A mind only chooses the next activity. Every agent has one mind: one memory, one set of verbs, one plan runner, one way of walking a route; agents differ in body and goals, never in which code decides for them, and no rule asks what kind of mind an agent has (decision 2026-12-07-one-mind-for-every-agent). It runs its plans on one runner (`PlanRunner`, `Sim/Minds/PlanRunner.cs`: commit, walk the stored route, work, tick off, fail, flee, follow company; the only writer of a plan, which takes a new one only after news ended the last), through `IStepper`, and knows the world through one memory interface (`IMemory`). It acts by choosing from `Verbs.At` (decision 2026-11-21-every-agent-uses-the-sims-public-interface): what an agent is offered and refused comes from its body, and where bodies really differ in how a verb is done (eating what hands hold, or where food lies) it sits behind one interface with an implementation per kind of body (`IFeeding`, `Sim/Body/Feeding/`). A mind uses only verbs, refusals, forecasts and memory, and never restates a system's rule. The NPC is a priority ladder (`Priorities.cs`): worst priority first, the top goal with a step becomes a plan (`Plan`), whose steps (`PlanStep`: a target, a verb, a done test, a time limit) are chosen once and walked to and done as chosen. Walking runs only the quick checks; it plans again only on news: a step failing (its source marked, `FailedSource`), an interrupt, a time limit, the goal met. A flee and making room are detours on the head of the steps (spec 2026-12-06 plans-and-steps, diagram below). | `Priorities.Of`, shared by the player's alerts and the NPC | `WhereThingsGoTests.TheMindUsesOnlyThePublicInterface` and `TheMindNamesNoFuel` (no exceptions); `OneMindArchitectureTests` (one mind type, one decide for every body, no rule asks a mind's kind, only the runner writes a plan, no goals weighed on a walk, no plan without news, plans across a save); `OneMemoryArchitectureTests`; `MindsBuildNoActivityTests` | — |
| **Memory** | `Sim/Minds/IMemory.cs`: one interface on every agent's `Mind.Memory`, chosen when the agent is made: a person's full `Memory` (`Memory.cs`) or `NativeMemory` (`NativeMemory.cs`) for an agent that knows the land. Written only by `Memories` (`Memories.cs`) in the minute loop: `Watch` (a look about, `Glance`, on arriving at a tile and every 15 minutes, and the tile underfoot taken in, `Receipt`) and the player's `Witness`, through `Noticing` and `Sight` | What an agent has seen and remembers. It can be stale or wrong. The UI and every mind read memory, not the truth, for anything out of sight; looking about is not deciding, so a mind only reads it. A difference between the two lives in an implementation, checked by contract tests run on both (`MemoryContractTests`). The page and a person's own deeds (pools searched, snares) read a person's detail through `Memory.Of`. | `TileMemory` (a tile as last seen) | `OneMemoryArchitectureTests` (minds, the planner and `Memories` use only `IMemory`) | — |
| **Noticing** | `Sim/Minds/Noticing.cs` | Only Noticing decides whether a watcher notices an agent, a food source or a sign. The watcher (sight, nose, attention, searching its tile), the target (what it gives off, its stealth, how plain a sign is) and the medium (wind, visibility, cover) are each worked out once inside it. A sense is an entry in its list. A new effect on noticing (darkness, hearing) is added there and reaches every agent. Combat's close-range detection is outside it until the combat rebuild. | Attention scaling reach (`Noticing.LyingUpAttentionFactor`) | `ArchitectureTests.OnlyNoticing_DecidesWhoNotices` | The `species.json` header |
| **World event or notice** | A record in `Sim/Core/WorldEvent.cs` with its `JsonDerivedType` line; its words in `Sim/Text/Narration.cs` and `names.json` | The Sim emits typed facts, each with a minute and a tile. The log, tile journals, receipts and memory read the one stream. No popups and no director; systems never speak to the player. | `FireDied` | `EveryWorldEvent_IsGivenItsTile`; `EveryWorldEvent_IsRegisteredForTheSave`; `ABusyRun_RaisesNoEventWithoutATile`; `NarrationTests` | `Journal.IsNotable` if a tile should remember it; the log in `Web/Host/ViewBuilder.cs` |
| **UI view or field** | Shape in `Web/Host/Dto.cs`; filled in `Web/Host/ViewBuilder.cs` (the map in `Web/Host/MapView.cs`); drawn in `Web/App/wwwroot/*.js` | The page reaches the game only through `client.js`'s five operations, and acts by verb id, never by building an activity. Views come from the player's side: `Verbs.At`, memory, `Sight`, `Priorities.Of`. Words come from the Sim (`Names`, `Narration`); the host adds only icons (`Words.cs`). If the Sim has no read for a field, add it in the owning system first. | `DaylightLeftMinutes` (`Dto.cs`) | `Web/Host.Tests/GameHostTests.cs`; `ArchitectureTests.SimAssembly_ReferencesNoUiAssembly` | — |
| **A fact the player needs** | The UI: the status bar or an icon if it is always relevant; the tile or item sheet if it depends on the place; hover or click for the detail | Never only in narration, and never as a warning that predicts a consequence. Text is for refusals, status, what happened and tutorials (decision 2026-11-22-the-ui-shows-what-the-game-knows). The prototype (`documentation/rebuild/2026-11-20-ui-prototype.html`) shows the style. | A full pack shows as the bar filling, then a refusal | Not enforced yet | The field's row in this table (UI view or field) |
| **Tutorial** | A once-per-game line, kept in the save so it never repeats | Teaches once; never a refusal, a status or narration. | The day-1 line about gathering fuel before dark | Not enforced yet | The saved field's row (follow `documentation/save-format.md` and regenerate the fixture) |
| **Saved field** | The owning system's state on `World` (`Sim/Core/World.cs`), or kind-specific state on the agent's `Mind` (`Sim/Core/Agent.cs`) | Save only what the seed and the clock can't give back. Refer by id. Derived caches are `internal` and unsaved. Follow `documentation/save-format.md`: regenerate the fixture and commit it with the change. | `World.Trails` (owned by Tracks) | `SaveTests.TheSampleSave_LoadsAndSavesAgain_ByteForByte`; `ABusyWorld_HasNoObjectReachableTwice`; `SavedState_ReferencesNoEntityByObject`; `WhereThingsGoTests.EverySavedPolymorphicType_IsRegistered`, `SavedEnums_AreWrittenByName` and `OwnedWorldState_IsWrittenOnlyByItsOwner` | `Sim.Tests/Fixtures/sample-save.json` |
| **Tunable number** | One number: a named constant with units in the owning system's C#. A table, or a number we have decided to tune: content data | Name units and use the suffixes in `principles-code.md`. Moving a number to data is what makes it reachable by the tuner (`Tools/Tune`, through content overrides). | `Work.DrinkMinutes`; species.json's running numbers | `ContentOverrideTests` | Today also: per-species and per-weather tables in C# (see those rows) |
| **Test** | `Sim.Tests/<System>Tests.cs`; properties and conservation in `Sim.Tests/Verification/`; architecture rules in `ArchitectureTests.cs` and `Architecture/` | A fixed bug gets a regression test named for the behaviour, not a comment. Tag a test of 5 s or more `Slow`. Checks are chosen with the `mp:verification` skill. | `FireDeterrenceTests.cs` | `CommentHygieneTests` | A new activity goes into `ActionGen` so the action-sequence properties drive it |

### Notes

- **Content files** carry a `//` header that says what each field means. Every enum a table keys
  on has exactly one row, and every name has its words in `names.json`; a value added in code
  without its row fails at load.
- **Location features** are listed for a tile by `LocationFeatures.At` (each a `LocationFeature` of a
  `LocationFeatureKind`) and given their verbs by `Verbs.At`. The code still says "pool" for harvestables; the word is
  to be renamed with the conditions refactor.
- **Combat** owns the encounter from awareness to the end. A hunt enters it through the `Hunt`
  activity, the same for players and NPCs.

---

## Why Rebuild

The codebase is about 75k lines of source and 13.5k of tests. Its systems are sound ideas joined in ways that make every change expensive.

| Problem | Where | Cost today |
| --- | --- | --- |
| God object | `GameContext` (914 lines): player, map, UI, travel, combat, notices, hazard-prompt memory | Everything couples to everything; it is also the save format, patched with `[JsonIgnore]` |
| Whole-graph saves | `SaveManager` serializes `GameContext` by reflection | ~28MB saves; object references instead of IDs |
| Two action systems | Player: Handlers + WorkStrategies + Runners. NPCs: `NPCAction` subclasses (`NPC.cs` 1,816 lines) | Every behavior is written twice or half-shared; NPCs can't do what players can |
| Bag-of-fields outcomes | `EventResult`: ~40 optional fields, one 650-line `Apply` | Each new effect edits a central class in two places |
| Content as code | `LocationFactory` 2,769 lines, `NeedCraftingSystem` 1,833, ~20 event registry partials | Can't validate, diff or tune without recompiling |
| Three clocks | Player per-minute, tiles in quarter-hour batches, erosion accumulator | Each special case has its own invariants to keep in sync |

---

## Target Architecture

Eight decisions, each removing one of the problems above. Together they make the simulation a deterministic, headless library that the UI only drives.

### 1. The world is plain data; systems are functions

```csharp
record World(int Seed, long Minute, WeatherState Weather,
             Dictionary<TileId, TileState> Tiles,   // only tiles that differ from generation
             Dictionary<AgentId, Agent> Agents);    // the player, NPCs and herds alike
```

- References are IDs, never object pointers. The save is the `World`.
- Terrain regenerates from `Seed`; saves hold only deltas, so hundreds of KB, not 28MB.
- Systems are static modules over this data: `Fire`, `Body`, `Ground`, `Weather`, `Fauna`, `Narrative`.

> **Superseded:** `World` is a sealed class (`Sim/Core/World.cs`), not a record. Its keyed state is in
> sorted dictionaries, so a loaded save runs on in the same order. The weather is derived from the
> seed, not stored. Derived caches sit on it as `internal`, unsaved fields. **Narrative is not a
> system:** `Narration.cs` and `Names.cs` only put events and names into words. The systems are
> Fire, Body, Ground, Weather, Fauna, Combat, Make, Shelters, Travel, Tracks, Pools, Items and
> Memories.

### 2. One agent model and one activity model for player, NPCs and herds

```csharp
class Agent {
    AgentId Id; TileId Tile; Species Species;
    List<BodyState> Members;   // player and NPCs: one; a herd: many
    Mind Mind;                 // one sealed record for every agent: plan, memory (IMemory), camp, pack, fear; FromInput for the player
    BodyState Body => Members.Single();   // derived, for one-body agents
}
abstract record Activity(AgentId Who);  // Forage, Chop, Travel, TendFire, Sleep, Eat...
static StepResult Step(World w, Activity a, int minutes);
```

- An agent is one or more bodies that move and decide as a unit. A herd is an agent with many members; there is no separate herd type.
- The UI, the NPC utility AI and the herd behaviors (prey, pack, solitary) all just choose the next `Activity`. Everything after that — travel, tracks, trodden edges, lazy catch-up, combat entry — is shared.
- `Step` returns `Interrupted(reason)`: the player gets an event, an NPC or herd re-plans.
- Threat response and cooperation come almost free, because NPCs run the player's code.
- Splitting falls out: a wounded animal leaving its herd is a new agent with one member; a herd sends members, not itself, into a fight.
- An agent's state of mind lives in the one `Mind` record, never as optional fields on `Agent`; what differs between agents is read from the body, the memory behind `IMemory` and the company, never from a kind of mind. Shared code touches only `Tile` and `Members`.
- Animal members do not run the full human survival model. They take damage, bleed and die; fear is on the `Mind`, as in the old game. Thermoregulation, wetness and needs are for human members.

> **Superseded:** the NPC is a **priority ladder**, not utility AI (roadmap, NPC redesign decisions):
> it works on the stat in the worst priority, commits to a goal, and uses only the Sim's public
> interface. `Step` returns a `StepResult` with a `StepOutcome` (finished, refused, interrupted) and
> the reason in the system's words; there are no events for the player to answer. Today's `Npc.cs`
> does not yet run the player's code (see "Where things go", Agent behaviour).

### 3. Lazy catch-up instead of batch scheduling

- Tiles, herds and distant NPCs store `LastUpdatedMinute` and catch up on observation, in bounded sub-steps against recorded weather history.
- Distant actors step hourly; near the player, per minute.
- Replaces quarter-hour batching, the erosion special case, and the settle-before-move rule.

> **Superseded:** **every agent steps every minute** (`Scheduler`, `Sim/Core/Sim.cs`), near or far.
> Item effects and fires step every minute too (decision 2026-11-21-item-effects-tick-every-minute;
> `Fire.Minute`, #437). What remains lazy: ground is computed when observed
> (`Ground`), rot and erosion derive from the seed's weather (`Remains`, `Tracks`). The weather is
> derived from the seed, so there is no recorded history.
> A new catch-up needs a measurement showing that stepping every minute is too slow (decision
> "No lazy catch-up unless it is necessary"); carcass rot is the first to move to stepping (#413).

### 4. Simulation emits typed facts; consumers subscribe

```csharp
abstract record WorldEvent;  // FireDied, Injured, Witnessed, TrackLeft, ...
```

- `Step` returns `List<WorldEvent>`. Log, notices, relationship memory, toasts and moments all read the same stream.
- Replaces `ctx.Notices`, `NarrativeLog` plumbing and `RelationshipEvents` routing. Replays and debug traces come with it.

> **Superseded in part:** there are no moments (decision 2026-11-21-no-moments-no-director). Every
> event carries a minute and a tile and is filed in tile journals (`Journal`, `Sim/Minds/Memory.cs`).

### 5. Content emerges from the simulation; tensions are derived, not tracked

**Superseded design (2026-11-20): see [2026-11-20-emergent-world-design.md](rebuild/2026-11-20-emergent-world-design.md).**

- Tensions are not stored. Each old tension (Stalked, WoundedPrey, FoodScentStrong...) is real state: a pack whose mind follows you, a split-off wounded animal, meat in your pack. What the player feels is their *belief* about it (decision 7).
- Authored events become **moments**: a real dynamic crosses a threshold the player can perceive, and the choices are verbs derived from what is present (its conditions x carried capabilities), emitted as ordinary `Activity` records.
- Discovery content comes from a **settling pass** at world generation: the real sim run forward a year or two, leaving signs with one hop of cause.
- Rule: any event or discovery this system can replace, it replaces. What is left is catalogued and migrated later as authored content.

> **Superseded again (2026-11-21):** no moments and no director
> (decision 2026-11-21-no-moments-no-director). There are no tensions
> (decision 2026-11-20-no-tensions). Derived conditions replace the old vocabulary
> (decision 2026-11-21-conditions-derived-never-stored). Authored discoveries stay until the world
> produces the same thing (decision 2026-11-21-authored-discoveries-stay).

### 6. Tables become data; logic stays code

- Items, recipes, terrain, animals, named locations and loot or discovery pools load from JSON or TOML.
- One test loads all content and checks every reference resolves: "never fail silently" enforced in one place.
- No event or rules scripting language. It would grow into a bad programming language. The one data-driven rule set is the small affordance table (documentation/rebuild/2026-11-20-emergent-world-design.md §3.4).

> **Superseded in part:** content is **JSON only** (`Sim/Content/*.json`, embedded in the
> assembly). There is no affordance table: each owning system offers its verbs through `Verbs.At`.
> The data-driven rule sets are recipe outcome tables
> (decision 2026-11-21-one-make-activity-for-crafting-and-building) and effect definitions.

### 7. One knowledge model per agent

- Player map memory, discovered features, readable tracks, NPC `ResourceMemory` and a herd's learned fear are one thing: an agent's beliefs.
- The UI renders the player's beliefs, not the truth. NPCs can be wrong.

> **Superseded in part:** the word is **memory** (`GLOSSARY.md`), in the code too (`Memory`). A herd's learned fear is not in it yet.

### 8. Deterministic and headless by default

- Seeded RNG stream per system; no UI dependency in the core.
- The page and the CLI act through one host (`GameHost`); NPC sim, balance harness and playtest bots drive the same core. A bug report is a seed plus an action list.

---

## Module Map

Dependencies point down only: front ends know the core, the core never knows a front end.

> **Superseded:** the front end is the **web UI** (`rebuild/Web`: Sim as AOT WebAssembly in a Web
> Worker, reached through `GameHost`), not a desktop one. The NPC mind is a priority ladder. There are
> no moments and no director. The diagram below shows the current shape.

```mermaid
flowchart TD
    UI["Web UI (rebuild/Web)<br/>acts by verb id"] -->|Activity| Step
    CLI["CLI (rebuild/Cli)<br/>the page's host as text, acts by verb id"] -->|Activity| Step
    NPC["NPC priority ladder and herd minds<br/>same choices"] -->|Activity| Step
    Step["Sim.Step(World, Activity, minutes)<br/>one code path for every agent<br/>every other agent lives each minute"]
    Step -->|emits| Stream["WorldEvent stream<br/>log, tile journals,<br/>receipts, memory"]
    Step -->|runs| Systems
    subgraph Systems["Systems: static functions over World data"]
        Fire["Fire<br/>fuel, heat, torches"]
        Body["Body<br/>tissues, capacities, effects"]
        Ground["Ground<br/>snow, water, tracks, trails"]
        Weather["Weather<br/>fronts, temperature, wind"]
        Fauna["Fauna<br/>herds, predators, small game"]
        Combat["Combat<br/>encounters"]
        Make["Make and Shelters<br/>recipes, structures"]
        Signs["Signs<br/>traces agents left"]
    end
    Systems -->|reads| Content["Content tables (JSON)<br/>items, recipes, terrain, animals"]
    Systems -->|reads and writes| World["World state<br/>IDs; seed + deltas = the save"]
```

An agent's plan, beside the ladder that chooses its goal (spec 2026-12-06 plans-and-steps; NPCs today, animals
to follow):

```mermaid
flowchart TD
    Make["Make the plan: the ladder's top goal with a step,<br/>its steps from the mind's planner"] --> Walk
    Walk["Walk to the head step's target<br/>(quick checks each tile)"] -->|arrived| Do["Do the step's verb, as chosen"]
    Walk -->|predator in reach| Flee["Detour: flee to the nearest tile<br/>out of every predator's reach"]
    Flee --> Walk
    Do -->|done test passes| Tick["Tick off; next step"]
    Tick --> Walk
    Do -->|not yet| Do
    Do -->|no room| Room["Detour: make room"] --> Do
    Do -->|refused, nothing there, out of time| Fail["Mark the failed source"]
    Walk -->|no way there, a worse stat, Critical core, time limit| Make
    Fail --> Make
    Tick -->|out of steps, goal not met| Make
```

Rules a test enforces (`Sim.Tests/Architecture/ArchitectureTests.cs`, `Sim.Tests/Architecture/`): nothing in
`Sim` is async, threaded or references a UI assembly; `World` holds IDs, never object references,
and nothing in it is reachable twice; every activity and world event is registered for the save;
every world event names its tile; Fire does not depend on Work; only Carcasses changes what is left
on a carcass; only Exposure combines the sky with tile, shelter and fire; only Noticing decides who notices what;
comments carry no history.

> **Superseded:** an earlier version said a test enforces "no system references another system's
> state directly". No such test exists; the nearest is `WhereThingsGoTests.OwnedWorldState_IsWrittenOnlyByItsOwner`:
> each `World` collection marked "Owned by X" is written only in X's file.

---

## Animal behaviour

*Target state, not built.* How an animal's behaviour follows from what it is built from, in the shape of
the body's tiers: what is stored, what is read from it, what decides on it. Decided in "Behaviour comes from
what an animal is built from" and "One noticing model for every agent"; the faculties read from a body plan
are a direction, not yet decided (spec "Animal behaviour from the body", 2026-11-29).

```mermaid
flowchart LR
    subgraph Static["Static data: species content and the map"]
        Plan[("Body plan<br/>mass and build, legs and gait, muscle,<br/>natural weapons, eyes, ears, nose, foot type")]
        Like[("Diet, temperament, social structure<br/>forage, meat, carrion; boldness, desperation,<br/>flight distance; open herd or closed group")]
        Terrain[("Terrain")]
    end
    subgraph Stored["Stored state: changes as the world runs"]
        State["Body state<br/>injuries, food and water,<br/>fat and muscle, sleep debt"]
        WorldState["World state<br/>snow, light, fire, carried gear"]
    end
    subgraph Derived["Derived: read each time, never stored"]
        Fac("Faculties<br/>speed and sprint, strength, blow and reach,<br/>sight, hearing, smell; fitness")
        Danger("Danger it carries<br/>its blow, reach and mass now")
        Size("Size<br/>from mass")
        Gives("What it gives off<br/>scent, sound, how it shows")
        Notice("Noticing<br/>one model for every agent")
        Forecast("Combat forecast, owned by Combat<br/>kill, injury and death for each side<br/>cached on the agent")
        Decides("What it decides<br/>hunt or not<br/>fear<br/>flee or stand<br/>press or hold<br/>take, hold or yield a kill<br/>which one to go for<br/>come for people")
    end
    State --> Fac
    Plan --> Fac
    Plan --> Size
    State --> Gives
    Fac --> Danger
    Fac --> Notice
    Gives --> Notice
    Terrain --> Notice
    WorldState --> Notice
    Fac --> Forecast
    Danger --> Forecast
    Terrain --> Forecast
    WorldState --> Forecast
    Notice --> Forecast
    Forecast --> Decides
    Like --> Decides
    classDef today fill:#e8e8e8,stroke:#888,color:#111
    classDef changed fill:#d6e6ff,stroke:#5577aa,color:#111
    classDef forecast fill:#ffdcc2,stroke:#b5703c,color:#111
    class State,WorldState,Terrain today
    class Plan,Like,Fac,Danger,Size,Gives,Notice,Decides changed
    class Forecast forecast
```

Shape is the kind: a cylinder is static data (content and the map), a rectangle is stored state, a
rounded box is derived each time it is read and never stored; the forecast is derived too, cached on the
agent and recomputed when stale. Colour is status: grey exists today, blue is new or changed, orange is the
one forecast. Combat's own choices inside a
fight read the same forecast as the decisions before it.

What it replaces:

| Today | Decides | Replaced by |
| --- | --- | --- |
| `Role`, `SpeciesBehavior` | who hunts, is hunted, is feared, presses, scavenges, comes for people | diet and the combat forecast |
| `killChances`, `injuryChances` (species.json) | whether a hunt pays | the combat forecast |
| `IsMegafauna` in `IsQuarry` | mammoths can't be hunted | death risk in the forecast |
| `IsSkittish` | flees the moment a fight starts | flight distance (temperament) |
| `IsSmall` | thrown accuracy, small-game clues | size, from mass: the target's cross-section (`Combat.TargetSizeFactor`) and `SpeciesStats.SmallGameKg` |
| `Threat` (species.json) | how dangerous it is in a fight | the danger it carries, read from the body |
| `Role` in tracks | paw or hoof prints | the species that made the print; the screen draws each species' (`Words.PrintOf`) |
| `PreyNotices`, combat's sighting pools, `StealthFactor`, `ScentLevel` (now `baseScent` and the body's weight, #407) | who notices whom | noticing |
| species speed, attack and sense multipliers | what a fresh body of its kind can do | the body plan |
| `Aggression` | nothing: never read | removed |

---

## Keep, Port, Cut

Port the tuned formulas and the authoring vocabulary; drop distinctions the player never sees.

| Decision | What | Why |
| --- | --- | --- |
| Keep | Async/await control flow (`await ui.Select(...)`) | Already the right shape; becomes the thin layer that picks `Activity` |
| Cut | Tensions, most authored events, outcome templates | Replaced by derived state, signs and moments ([2026-11-20-emergent-world-design.md](rebuild/2026-11-20-emergent-world-design.md)); leftovers catalogued for later migration |
| Keep | `.pxa` pixel-art pipeline | Independent and working |
| Port | Two-mass fire, heat transfer, `GroundSurface` layers, track and trail wear | Tuned physics; move formulas and their tests, not the classes |
| Port | Tactical combat grid | Same mode, built on shared `Body` and `Activity` |
| Cut | Serpentine, arachnid and flying bodies | An Ice Age game needs humans and quadrupeds |
| Cut | `TorchHandler` as its own system | A torch is a carried heat-and-light source in `Fire` |
| Merge | Harvestable, Forage, WoodedArea, Salvage, EnvironmentalDetail | All are a pool on a tile that work draws from, with different parameters |
| Merge | `Herd` into `Agent` | A herd is an agent with many members; one Step, travel and tracks path instead of two |

> **Superseded:** async/await was not kept. The web host is synchronous (`GameHost`: new game, act,
> view, save, load) and the page paces time by asking for more minutes. Moments were not built.

---

## Build Order

Build a fresh `Core` project beside the old one and stop at any gate with a playable game. The current tests on the physics formulas are the spec.

| Phase | Scope | Gate |
| --- | --- | --- |
| 1. Core skeleton | `World`, `Activity`, `Step`, `WorldEvent` stream; Fire and Body ported; player at camp in the CLI | Ported fire and heat tests pass; save round-trips under 1 MB |
| 2. Map and travel | Seeded grid, Ground, Weather, lazy catch-up; hazardous travel; tracks and trails | 30-day headless run completes; same seed + actions = same world |
| 3. Fauna and NPCs | Herd minds (prey, pack, solitary) and NPC utility AI choosing activities for multi-member agents; combat grid on the shared `Body` | An NPC survives 14 days alone; a pack hunt resolves headless; a wounded animal splits into its own agent |
| 4. World content | Named places, the crossing, shelters and bedding; tables moved to data files; then the emergent-world build order ([2026-11-20-emergent-world-design.md](rebuild/2026-11-20-emergent-world-design.md) §9): tools, substrate, kill chain and settling pass, affordances and moments, full interaction table, travellers | Every content reference resolves; a settled valley meets the find-distribution targets; no find offers zero verbs; leftover authored content catalogued |
| 5. Desktop front end | Async driver over `Step`; pixel-art renderers; UI draws the player's knowledge, not the truth | Feature-parity checklist done; old project retired |

The CLI is the first front end, so every phase is playable and testable before any rendering exists. Durations are open: size each phase after phase 1 shows the real porting speed.

> **Superseded:** the project is `rebuild/Sim`, not `Core`. Phase 3's NPC is a priority ladder, and
> the 14-day gate became a bench that reports and never gates (roadmap, NPC redesign decisions).
> Phase 4 has no affordances or moments. Phase 5 is the web front end (`rebuild/Web`), already
> started. The live order is the MVP order in `documentation/rebuild/2026-11-21-rebuild-roadmap.md`.

---

## After the Rebuild

Design work planned to build on this architecture once it lands. It waits for the rebuild, with one exception: the cheap changes listed under "Asks of the Rebuild" in the short-loop plan belong in the phases above.

- [Short-loop plan](rebuild/2026-11-20-short-loop-plan.md): making days 1–3 satisfying. Odds shown before every bet, fire-starting that can fail partway, visible skills, place memory and "while you were away" receipts, the fire as a workbench, the night as a bet. Its **Asks of the Rebuild** table lists changes to make during phases 1–3: every `WorldEvent` carries a tile, catch-up stamps historical minutes, chance functions return their factors, skills live on `Agent`, the knowledge model holds what the receipts need, and a fix for `Fire.cs` ignoring skill and dexterity.
- [UI design](rebuild/2026-11-20-ui-design.md): the phase 5 front end. The map is the screen; a small always-on layer; alerts only past a threshold; conditions shown inside the decision they affect; detail one key away. It adds checks to the phase 5 gate. The reference prototype is `documentation/rebuild/2026-11-20-ui-prototype.html`.
