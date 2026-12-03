Last modified: 2026-12-03

# Rebuild: what is deferred

Everything the clean-room rebuild (`rebuild/Sim`) knowingly leaves out or simplifies, one entry each,
with where the code says so and how to pick it up. Paths are under `rebuild/Sim/`; a pointer names a file and
a member, never a line. Judgment calls that are settled (a stone weighs 0.3 kg, no leap years, Rng modulo bias)
are not listed.

## Content and crafting

- `Land/Shelter.cs` (`Shelters.CampOverhang`), `Core/World.cs` (bedding `BeddingKind.Camp`), `Things/Pools.cs`
  (`Pools.Drawn`), `Land/Map.cs` (`Map.WindFactor`, `OverheadCover`, `Visibility`, `PlaceName`) - the camp's tile
  (its Overhang, bedding, thin forage, wind, cover, visibility, name) is code, not content: it moves when the camp
  becomes a content site (below).
- `Content/terrain.json` felling (`firewoodKg`), `discoveries.json` (`DryWoodStack`, `Deadfall`) - a piece of
  firewood weighs three ways: 2.0-4.0 kg felled (by wood), 1.5 kg in a Dry Wood Stack and 2.2 kg in deadfall,
  whatever the wood. Values kept as ported. Upgrade: one firewood weight per wood (the felling row's `firewoodKg`)
  that stocks read, re-baselined in one step with its pins listed.
- `Content/locations.json` (Deep Woods and the other named sites), `Content/Content.Tables.cs` (`DeadRows`) - a
  site's forage lists its items inline rather than naming a `forage.json` table, so the every-row-is-used check
  does not reach them and two sites with the same forage repeat it. Upgrade: let a site's forage name a table (and
  a density), inline items only for a site whose forage is its own.
- `Content/forage.json` - the old `Barren` forage table (density 0.32) was only the default arm for impassable
  terrain, which never forages; it was not carried over. Upgrade: add a table and a terrain row if a barren
  passable terrain appears.
- `Content/species.json`, `Content/Content.Tables.cs` (`HerdBehaviorProblem`) - people have the old defaults, herd
  behaviour Prey and diet Carnivore (they never form herds), and the role-and-behaviour check exempts them for it.
  Upgrade: make `behavior` and `diet` optional (null for a species that never forms a herd, refused for one that does).
- `Minds/Npc.cs` (`Npc.Spawn`, the fire starter refusal in `FirePlan`) - NPCs spawn with an axe and knife and cannot
  make a fire starter, standing in for the old NPC's crafting. Upgrade: shrink the kit to the player's and have the
  NPC make these through `Things/Make.cs` at these points.
- `Content/loot.json` (`AncientCache`) - the old ancient cache's fishing rod or net is left out. Upgrade: add with
  fishing.
- `Content/Content.cs` (`SiteSmallGame`, `SiteEvent`, `LocationDef.FirstVisitEvent`), `Things/Pools.cs` (`SitePools`)
  - a site's small game, `FirstVisitEvent` and `SiteEvent` are carried as data only. Upgrade: small game as a
  density to hunt in; events fire on arrival and in `Pools.Search` when found (emergent-world moments).
- `Content/Content.cs` (`LocationDef.Edges`, `Escape`, `Vantage`) - a site's `Edges` (old climb on all sides) is
  carried, not applied (the old game never read it); `Escape` waits for combat escape terrain and `Vantage` (read
  only as rocky ground by `Clues`) for scouting. Upgrade: apply in `GeneratedMap.EdgeBetween` (`Land/Map.cs`) if
  climbing sites should cost.

## Water, ice and ground

- `Content/Content.cs` (`SiteWater`), `Land/Map.cs` (`Map.IsFrozen`), `Things/Work.cs` (`Work.HasOpenWater`) - water
  ice comes and goes by the date alone, at a fixed thickness: no ice holes, fishing, or ice that grows and thaws; a
  frozen lake gives water without a hole. Upgrade: give Ground ice thickness, then port `IceCuttingStrategy`.
- `Content/recipes.json` (`melt_snow`), run by `Fire/Stations.cs` - melting snow never checks there is snow (old:
  "assumed freely available", even in July). Upgrade: take it from `Ground`'s snow depth on the tile.
- `Land/Ground.cs` (`Ground.DigOut`) - digging takes the snow off all of a tile's placements as one hole; burial
  access by placement (old `GroundSurface.Excavation`, `DigUpStrategy`) is not ported. Upgrade: per-placement
  elevation, footprint and hole depth on `TileState`.
- `Land/Ground.cs` (`Column.Compact`) - no route packing (`Compact` is ported, nothing but tests calls it); the old
  game deferred it too.
- `Land/Map.cs` (`EdgeRow`, `Map.Blocked`) - no seasons on edges (the old river could flood in spring).

## Animals

- `Animals/Fauna.cs` (`Fauna.ComeForPeople`) - only a pack comes for the player or an NPC; a solitary predator
  never does (old `SolitaryPredatorBehavior`'s `ShouldEngagePlayer`, den defence). Upgrade: encounters through
  `Combat.BoldnessToward`, as the pack's are.
- `Core/Agent.cs` (`Agent.Members`), `Combat/Combat.cs` (`Fighter.Member`) - `Agent.Members` is a list that always
  holds one body, and `Fighter.Member` is always 0, since every animal became its own agent (#81). Upgrade: one
  `Body` field and fighters named by agent alone; it changes the save and the combat unit model, so it waits for a
  ticket of its own.
- `Animals/Fauna.cs` (`Fauna.AfterEncounter`) - old hungry wolves chased escaping prey 40% of the time; here they
  do not give chase.
- `Animals/Scavenging.cs` (`Fauna.Scavenge`, `Attractor`) - old hyenas shadowed feeding predators and wolf packs;
  only carcasses draw them here. The carrion flock (ravens since #85) is the one that follows predators. Hyenas
  stay the old scavenger in that they fight.
- `Animals/Population.cs`, `Land/Signs.cs` - old territory details (`HerdPopulator.AddTerritoryDetails`: tracks,
  droppings, bones as pools) are not ported; herds leave real prints, trails, grazing and bedding, and kills real
  bones, but nothing leaves droppings.

## Combat and NPCs

- `Combat/Combat.cs` (`Refusal`, `ResolveHeadless`) - only the player fights round by round; anyone else's fight
  (`Animals/Fauna.cs`: `PersonHunt`, `PackHunt`, `ComeFor`) resolves at once, its rounds lived by its wounds alone.
  Upgrade: let other agents step `Fight` when combat allows it.
- `Combat/Combat.cs` (`Finish`) - the remainder of a fight the player left resolves at once (old: a background fight,
  a round a minute).
- `Combat/Combat.cs` (`Behind`), `Minds/Skills.cs` (`Skill`) - no Fighting skill added to blows. Upgrade: with
  progression.
- `Combat/CombatAI.cs` (`Cohesion`) - there are no relationship opinions: pack cohesion reads the species' `Cohesion`
  alone. Upgrade: an opinions store fed from the `WorldEvent` stream (plan decision 4).
- `Fire/Fire.cs` (`FuelHours`) - fuel hours as a person reckons a woodpile (a fuel's description, the page's fire fuel
  list) ignore a stone pit's efficiency and a small fire's slower burn (both under 15%).
- `Minds/Sight.cs` (`BudgetTiles`) - sight is cut by terrain and the weather but not by the dark: a person sees as far
  by night as by day (the old game's sight read no darkness either).
- What an NPC reads from the world rather than its memory, deliberately (plan decision 7): the forage pools of a
  remembered tile and, when it remembers no density, the pool's full density (`Minds/Npc.cs` (`Offers`, `Expected`):
  "the look of the country"); passability and every crossing's minutes, snow and mud included, along its routes over
  the ground it has explored (`Land/Trip.cs` (`Routes`, `StepMinutes`)); and the weather overhead (felt, not seen).
  Upgrade: route the first two through its `Memory` once a person can not know the ground.
- `Minds/Npc.cs` (`Offers`) - an NPC does not hunt: its food is what piles, forage and remembered carcasses give.
  Upgrade: with NPC hunting (`documentation/review/2026-11-20-rebuild-npc-hunting.md`), a kill-odds estimate from the combat model, and tracking or
  remembered herds (`Sighting`s) to reach them.
- `Minds/Npc.cs` (`SleepHere`) - beside a cold pit with nothing to light it, an NPC sleeps the longest stretch (up to
  `MaxSleepMinutes`) that the cold will not take its core under the Critical line plus `ColdSleepBufferF`, but it
  reckons that from the weather now: seed 11 (day 30, before round four) lay down at 00:46 judging 120 minutes safe,
  a cold rain front came through 25 minutes later and it slept through it, core 96.4 to 91.7. Upgrade: wake from a
  fireless sleep when the weather turns (re-decide hourly).
- `Minds/Npc.cs` (`ChooseSite`) - a warmth plan may move camp to where it stands or to one of the nearest tiles it
  remembers trees on, when the fire there is clearly quicker than at camp; the old camp's pile and any shelter stay
  behind. Upgrade, if the hopping reads badly in play: keep camp where a shelter is and walk back with the fire's
  makings instead.
- Seed 5 (no timber within 24 tiles, almost no tinder or kindling on its grassland) is still the hard seed: on main's
  NPC bench it dies of the cold on day 16.1, having felled nothing. Upgrade: a tinder and kindling income on open
  ground (dry grass, dung), camp placement nearer timber, or a timber search that carries its camp.
- `Land/Weather.cs` (`LightLevel`) - a fire lights its own tile only: there is no lit radius to work within, and NPCs
  carry no torches (`Minds/Npc.cs` lights none). Upgrade: a light radius from fire size, and torches.
- `Minds/Npc.cs` (`Tend`, `FirePlan`) - tending puts on what the fire forecast names next, from the pack first, with
  no strike's kindling kept back, and a fire still lit plans no makings for the next strike; at a camp of oak and
  tinder that can leave nothing to follow the next strike (review 4.1's 48-seed sweep, the old mind: most cold deaths
  ended there, seed 11 day 13.7). Upgrade: keep a strike's kindling back from tending, as `MakeRoom` keeps
  `StrikeReserveKg`.
- `Minds/Memory.cs` (`Journal.IsNotable`, `Journal.Files`) - a carcass going (butchered away) is not a notable
  journal entry: `Butchered` is a step's tally and is not filed. Upgrade: a once-only `CarcassGone` event when one
  leaves its tile.
- `Content/accidents.json` (`Sprains`), `Body/Effects.cs` (`EffectKind`) - old sprains also added SprainedAnkle /
  Clumsy effects; there are no such effect kinds yet.

## Knowledge, receipts and skills

- `Minds/Memory.cs` (`Memories.Receipt`) - receipts leave out human prints: yours and another person's are the same
  mark. Upgrade: remember a tile's human traffic as of the visit and report only what was added since.
- `Minds/Memory.cs` (`Memories.CampOf`) - the player's camp, where a receipt tells everything, is the generated camp
  (`Map.Camp`); moving camp does not move it. Upgrade: a camp the player chooses (a tent pitched, a shelter built)
  once camps can move.
- `Minds/Memory.cs` (`Memories.Observe`) - an NPC's receipts are computed and dropped; the old `WitnessedTheft` /
  `StoleFrom` memories wait on them. Allies do not share memory yet (short-loop step 8). Herds keep their learned
  fear on `HerdMind.Fear`, outside `Memory`.
- `Minds/Memory.cs` (`Danger`) - `Danger` has Hurt and Den; no thin ice, since lakes and rivers freeze by the date
  alone (`Map.IsFrozen`), with no ice thickness.
- `Fire/Stations.cs` (`Stations.Minute`), `Minds/Skills.cs` - Cooking teaches the person who set the food and pays
  nothing (cooking has no bad results yet). Upgrade: cooking quality (short-loop feature 8).
- `Core/Odds.cs` - odds come as factors for fire-starting, throws, injury on hazardous ground, forage yield and
  crafting outcomes. Not yet: stalking detection (`Combat.DetectionChance`, a power curve the stalk redesign
  replaces), defence (`Combat.DefenceChance`), shove (`Combat.ShoveOdds`) and the flat 90% blow (`Combat.Attack`)
  (no player choice rides on them yet), butchering yield (one product per resource; a sheet when butchering becomes
  a trickle bar), a forage find's own chance (it hangs on a luck rolled when the forage begins, `Pools.RollLuck`).

## Shelter and bedding

- `Land/Shelter.cs` (`Shelters.Melt`, `MeltPerHourPerF`) - snow shelter melt rate (0.01 of each level per hour per °F
  above freezing) is invented; the old hook was a stub. Upgrade: tune in playtest.
- `Land/Shelter.cs` (`Shelters.Beddings`) - old bedding `HasWindProtection` / `HasGroundInsulation` flags dropped
  (nothing read them). Upgrade: give them numbers when a sleeper's wind is modelled.
- `Core/World.cs` (`World.New`), `Land/Shelter.cs` (`Shelters.CampOverhang`) - the camp's Overhang and bedding are
  placed from code by `World.New`; the camp is not a content site. Upgrade: make the starting camp a
  `Content/locations.json` site, so `Map.PlaceSiteShelters` places them.

## Performance and portability

- `Core/Sim.cs` (`Scheduler`) - every agent steps every minute. Upgrade: distant agents step hourly at hour-aligned
  minutes (plan decision 3). Build step 3 part B. A populated year is about 23 s on seed 17 (1.9 s a sim month, up
  from 1.2: more herds live, since prey renew instead of dying out, plus ravens and foxes).
- `Land/Tracks.cs` (`Tracks.SweepHourly`, `Tracks.Sweep`) - fading tracks are swept by a full pass, at most hourly.
  Upgrade: index by expiry if saves grow.
- `Land/MapGen.cs` (file header) - `Math.Sin/Cos/Pow` are libm calls, so terrain is exact per platform, not across
  platforms. Upgrade: a portable sin if saves must move between operating systems.

## Reports

- `Land/Report.cs` (`Report.MinRegionFactor`, `DistributionReport.TooFew`) - a region with fewer than a third of the
  median finds fails; the design doc gives only the 3x ceiling. Upgrade: tune against playtests.
- `Land/Report.cs` (`Report.MinFuelFireHours`, `Report.WorkHourTableHours`, `Report.Distribution`) - the fuel floor
  is 12 hours of fire from an hour's work by hand on every tile of a region (a night at about a kilo an hour).
  Standing trees, and stock that needs a tool, are felled fuel: counted apart (`fuel_h` vs `felled_h`) and not toward
  the floor, since the floor is about surviving and nobody starts with an axe. About a quarter to a third of regions
  fail it (seed 17: 26 of 115; 22 if trees counted), open steppe, rock and fringe squares with little deadfall.
  Upgrade: tune against playtests, or weigh a region by its passable tiles if fringe squares should not count.

## Emergent-world substrate (build step 2)

- `Land/Conditions.cs` (`Conditions.FrozenIn`) - Frozen in is read only on a carcass (#469). Meat frozen in the
  tile's pile is not: the pile is one feature with one gate, so a blocking condition there would refuse taking the
  wood beside it. Upgrade: a condition per piece, or the pile's frozen meat as its own feature.
- `Things/Items.cs` (`Capabilities.Of`) - capabilities come only from working gear rows. A burning torch lights its
  tile (`Fire.FlameOn`, `Weather.LightLevel`) but adds no `Capability.Light`; meat gives no `Bait`, nothing gives
  `Smoke`. Upgrade: add those sources when the first verb needs them (step 4).
- `Land/Signs.cs` (`Signs.At`) - a pile, fire pit, shelter, bedding or felled stand keeps no minute of its making, so
  its sign's `MadeMinute` is null (a body has its death minute and cause). Upgrade: a made minute beside each Cause.
- `Combat/CombatAftermath.cs` (`KilledBy`) - the side's-first-fighter cause is only the fallback, for a body no blow
  of the fight landed on (each body keeps its last striker and weapon, `BodyState.WoundedBy`). A wounder is forgotten
  once the body has mended, person or animal (`Body.Update` in `Body/BodySurvival.cs`, `Fauna.Tick`).

## Emergent-world kill chain (build step 3, part A)

- `Animals/Population.cs` (`RenewalOf`) - every renewal number is a judgment (the old game had no calving,
  recruitment, arrivals or starving herds): seasons, birth rates, capacity per forage score or prey kg, valley
  capacity, arrivals at 5% a day at the full deficit (`ArrivalsPerDay`). Tuned on five seeds over two years. Newborns
  are full-grown bodies (no growth model). Capacity reads generation's forage, not today's grazing (`ForageScore`).
  Saber-tooths neither breed, arrive nor thin; cave bears breed but never arrive; mammoths breed slowly and never
  arrive.
- `Animals/Population.cs` (`Arrive`, `ArrivalLand`) - arrivals land anywhere on open land outside camp's safe zone
  (`SafeZoneTiles`), for a predator more than `SpacingTiles` from any pack's den, beyond anyone's sight
  (`ArrivalClearanceTiles`, `Sight.MaxTiles`), sized to the room left; not at the valley's edge or along a migration
  route. Upgrade: arrive from the map's edge and walk in.
- `Animals/Population.cs` (`Renew`, `Thin`) - what lives on kills (packs, hyenas, ravens and foxes) loses members to
  hunger over its species' capacity at the birth rate run backwards, all year; grazers, browsers and bears only stop
  breeding. Capacity is one number per species over the whole map (`Population.Capacity`), not per herd's land. All
  judgments. No old age.
- `Animals/Fauna.cs` (`Rest`, `Wait`) - every herd idle is still one minute, so every herd re-decides every minute.
  Multi-minute idles that end on a hunger threshold are exact in the world they make, but a herd's long `Doing` is
  saved where the one-minute one is not, so saves would differ from today's mid-idle. Not needed for the year's
  budget (seed 17 12.7 s after the pristine-capacity and carcass-index changes, 22.6 s at 9cbe8cc on the same
  machine). Upgrade: take it if a populated settle needs it, with the save difference accepted.
- `Things/Carcass.cs` (`Carcasses.Remove`) - cut pieces waiting on a carcass (`Pending`) spoil on the carcass's own
  Spoiling and stay until the carcass itself is gone (`Remains.GoneHours`, 1440 effective hours), and go with it.
  Upgrade: leave them as a pile, or step them by their own clock.
- `Things/Remains.cs` (`SkeletalHours70Kg`, `ScatterHours`, `GoneHours`) - skeletal at 240 effective hours for 70 kg
  (cube root of mass), scatter after 240 more, bones gone at 1440 effective hours from death: judgments (the old body
  was skeletal at 72 and nothing ever went). Bones in a hard frost last up to ~600 days. A grave (no burial yet)
  should be skipped in `Remains.Hour`.
- `Things/Remains.cs` (`Remains.Scatter`) - a dead person's kit goes into the tile's pile when the skeleton scatters,
  not strewn by whatever ate them (interaction table: "pack eats a body, scatters its kit", step 5).
- `Content/species.json` (Raven) - ravens are built on the quadruped body plan (no bird body plan) and leave no prints
  or wear (they fly: `Tracks.RecordMove`).
- `Core/Nearby.cs` (`NearbyIndex.Fits`) - the index cannot see an agent replaced by hand in `World.Agents` under the
  same id (count and next id unchanged); every path in the sim makes or removes agents through `Agents`, which it
  does see.
- `Land/Report.cs` (`Report.Finds`) - a day-10 report is about 17 ms (min of 15 runs, seed 17; HEAD before this step
  15.7 ms by the same measure), not the 9 ms target: `Signs.At` (and the `LocationFeatures.At` it walks) over every
  tile is most of it. Upgrade: skip tiles with no state, agents, fire, shelter or walked edge, if part B's validation
  runs it per settle.

## Exposure (build step 4, first slice)

- `Land/Exposure.cs` (`Exposure.At`) - only people's bodies and packs read `Exposure.At`; things lying out or on racks
  read `Exposure.Standing`, things in a cache `Exposure.InCache`, a thing under snow `Exposure.UnderSnowF`. `Worn`
  cover is named and throws until worn gear gets effects. A body's wind is not capped at a gale (Wind Gap is 1.5,
  67 mph, as the chill already read it); the ground's still is (`SurfaceWeather.WindLevel`, from `Exposure.Surface`).
- `Land/Travel.cs` (`Begin`), `Land/Trip.cs` (`Time`, `Risk`, `StepMinutes`, `MinutesNow`, `PaceMatters`, `Routes`) -
  read `Weather.At` directly to plan and price a crossing, each listed by member in `ArchitectureTests.ExposureRules`.
  Upgrade: an `Exposure` read per question, if one ever costs less than a whole exposure.
- `Body/BodySurvival.cs` (`Body.TotalThermalResistance`, `Body.ClothingWind`) - past a gale the wind through clothing
  rides the square root, as the boundary layer does: at Wind Gap's 2.5 heat loss is 1.42x a gale's (1.33 clo) and
  1.46x (2 clo), but the cooling rate, metabolism unchanged, is 1.52x and 1.61x. Revisit if the rate, not the loss,
  is what should be 1.4x.
- `Land/Exposure.cs` (`Exposure.WindAt`) - multiplies in the spec's order, so with a shelter or walled pit on a
  factor-1 tile the chill's mph can differ from the old `WindMph * windFactor * (1 - walls)` in the last bit. Probed:
  identical saves and events on seeds 1, 7, 17, 42 over ten days with every wind factor forced to 1.
