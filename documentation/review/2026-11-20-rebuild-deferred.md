Last modified: 2026-12-04

# Rebuild: what is deferred

Everything the clean-room rebuild (`rebuild/Sim`) knowingly leaves out or simplifies that the player would meet,
one entry each, with where the code says so and how to pick it up. Paths are under `rebuild/Sim/`; a pointer names a
file and a member, never a line. Judgment calls that are settled (a stone weighs 0.3 kg, no leap years, Rng modulo
bias) are not listed. Gaps the player would never notice (code structure, performance, reports) are in
`documentation/rebuild/2026-12-04-code-cleanup-backlog.md`.

## Content and crafting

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

## Emergent-world substrate (build step 2)

- `Land/Conditions.cs` (`Conditions.FrozenIn`) - Frozen in is read only on a carcass (#469). Meat frozen in the
  tile's pile is not: the pile is one feature with one gate, so a blocking condition there would refuse taking the
  wood beside it. Upgrade: a condition per piece, or the pile's frozen meat as its own feature.
- `Things/Items.cs` (`Capabilities.Of`) - capabilities come only from working gear rows. A burning torch lights its
  tile (`Fire.FlameOn`, `Weather.LightLevel`) but adds no `Capability.Light`; meat gives no `Bait`, nothing gives
  `Smoke`. Upgrade: add those sources when the first verb needs them (step 4).
- `Land/Signs.cs` (`Signs.At`) - a pile, fire pit, shelter, bedding or felled stand keeps no minute of its making, so
  its sign's `MadeMinute` is null (a body has its death minute and cause). Upgrade: a made minute beside each Cause.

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

