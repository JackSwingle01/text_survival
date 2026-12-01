# Rebuild: what is deferred

Everything the clean-room rebuild (`rebuild/Sim`) knowingly leaves out or simplifies, one line each,
with where the code says so and how to pick it up. Paths are under `rebuild/Sim/`. Judgment calls
that are settled (a stone weighs 0.3 kg, no leap years, Rng modulo bias) are not listed.

## Content and crafting

- `Shelter.cs:90`, `Pools.cs:121`, `Map.cs:208` - the camp's tile (its Overhang, bedding, thin forage, wind, cover,
  visibility, name) is code, not content: it moves when the camp becomes a content site (below).
- `Content/terrain.json` felling, `shelters.json` materials, `discoveries.json` (Dry Wood Stack, deadfall), `forage.json` -
  a "log" weighs five ways: 2.0 kg as a shelter piece, 2.0-4.0 kg felled (by wood), 1.5 kg in a Dry Wood Stack, 2.5 kg
  in deadfall, 1.5-3.5 kg foraged. Values kept as ported. Upgrade: one log weight per wood (the felling row's `logKg`)
  that shelter pieces, stocks and forage read, re-baselined in one step with its pins listed.
- `Content/locations.json` (Deep Woods and the other named sites) - a site's forage lists its items inline rather than
  naming a `forage.json` table, so the every-row-is-used check (`Content.DeadRows`) does not reach them and two sites
  with the same forage repeat it. Upgrade: let a site's forage name a table (and a density), inline items only for a
  site whose forage is its own.
- `Content/forage.json` - the old `Barren` forage table (density 0.32) was only the default arm for impassable terrain,
  which never forages; it was not carried over. Upgrade: add a table and a terrain row if a barren passable terrain appears.
- `Content/species.json` - rabbits and foxes have the old defaults, herd behaviour Prey and diet Carnivore (they never form
  herds yet), and the role-and-behaviour check (`Content.HerdBehaviorProblem`) exempts small game and people for it.
  Upgrade: make `behavior` and `diet` optional (null for a species that never forms a herd, refused for one that does),
  then give rabbits and foxes real rows with small game.
- `Shelter.cs:60` - only the simplest camp recipes exist (bedding, frames, snow shelter, pitching a tent; `Content/shelters.json`);
  no general crafting, no hide tent recipe. Upgrade: port `NeedCraftingSystem` as its own system, its recipes born as content rows.
- `Npc.cs:48`, `Npc.cs:519` - NPCs spawn with an axe and knife and cannot make a fire starter, standing in
  for the old NPC's crafting. Upgrade: once crafting exists, shrink the kit to the player's and craft at these points.
- `Shelter.cs:81` - old `CacheFeature` (capacity, predator/weather protection, food preservation) not ported;
  no branch-to-log frame rebuild (old 60% salvage), no reclaim from an abandoned project. Ravens raid
  unwatched stashes now (`Scavenging.cs`), so a cache's protection has something to protect against. Upgrade: port it.
- `Content/loot.json:16` - the old ancient cache's fishing rod or net is left out. Upgrade: add with fishing.
- `Content.cs:61`, `Pools.cs:162` - a site's small game, caches, `FirstVisitEvent` and `SiteEvent` are carried as data only.
  Upgrade: small game as a density to hunt in; events fire on arrival and in `Pools.Search` when found (emergent-world moments).
- `Content.cs:12` - a site's `Edges` (old climb on all sides) is carried, not applied (the old game never read it);
  `Escape` and `Vantage` wait for combat escape terrain and scouting. Upgrade: apply in `Map.EdgeBetween` if climbing sites should cost.

## Water, ice and ground

- `Content.cs:54`, `Map.cs` (`IsFrozen`), `Work.cs` (`HasOpenWater`) - water ice comes and goes by the date alone, at a
  fixed thickness: no ice holes, fishing, or ice that grows and thaws; a frozen lake gives water without a hole. Upgrade: give Ground ice thickness, then port `IceCuttingStrategy`.
- `Work.cs:310` - melting snow never checks there is snow (old: "assumed freely available", even in July).
  Upgrade: take it from `Ground`'s snow depth on the tile.
- `Ground.cs:208` - burial access and digging (old `GroundSurface.Excavation`, `DigUpStrategy`) not ported.
  Upgrade: per-placement elevation, footprint and hole depth on `TileState`.
- `Ground.cs:210` - no route packing (`Compact` is ported, nothing calls it); the old game deferred it too.
- `Map.cs:77` - no seasons on edges (the old river could flood in spring).
- `Travel.cs:118` - herds ignore snow and mud when they walk. Upgrade: read the ground if deep snow should slow herds
  (costs a ground catch-up and save state on every tile a herd crosses).

## Animals

- `Fauna.cs:47` - herds never come for the player or an NPC (old `ShouldEngagePlayer`, stalking, pack attacks on NPCs).
  Upgrade: encounters through `Combat.Boldness`, which is ready for them.
- `Agent.cs` - `Agent.Members` is a list that always holds one body, and `Fighter.Member` is always 0, since every
  animal became its own agent (#81). Upgrade: one `Body` field and fighters named by agent alone; it changes the save
  and the combat unit model, so it waits for a ticket of its own.
- `Fauna.cs:281` - old hungry wolves chased escaping prey 40% of the time; here they patrol on.
- `Fauna.cs:505` - old hyenas shadowed feeding predators and wolf packs; only carcasses draw them here. The carrion
  flock (`Scavenging.cs`, ravens since #85) is the one that follows predators. Hyenas stay the old scavenger: they fight, and never starve
  (`Renewal.cs`, judgment: the old hyena never went hungry).
- `Populate.cs:8` - old territory details (tracks, droppings, bones as pools) not ported; herds leave real prints instead.
  Upgrade: emergent-world signs.
- `Body.cs:523` - the inner-organ hit threshold (5) predates the 0-1 damage scale, so only huge hits reach organs.
  Upgrade: rescale when combat damage is tuned.
- `Carcass.cs:298` - cut meat left waiting on a carcass does not rot further until the carcass goes to bones, when
  it rots away with the rest (`Carcasses.RotAway`).

## Combat and NPCs

- `Combat.cs:436`, `Npc.cs:965` - only the player fights round by round; an NPC's own fight resolves at once,
  its rounds lived by its wounds alone. Upgrade: let other agents step `Fight` when combat allows it.
- `Combat.cs:490` - the remainder of a fight the player left resolves at once (old: a background fight, a round a minute).
- `Combat.cs:636` - no Fighting skill added to blows. Upgrade: with progression.
- `Combat.cs:724`, `CombatAI.cs:37`, `Npc.cs:26` - relationship opinions are never written, so companions'
  help and pack cohesion ignore them. Upgrade: feed `Opinions` from the `WorldEvent` stream (plan decision 4).
- `Fire.cs:126` - fuel hours as a person reckons them (`Fire.FuelHours`, the NPC's camp fuel and remembered fire hours)
  ignore a stone pit's efficiency and a small fire's slower burn (both under 15%).
- `Knowledge.cs:89`, `Npc.cs:883`, `Map.cs:118` - no sight rays or fog of war: everyone's sight is `Sight.Visible`, a fixed
  5-tile radius blind to terrain, weather and dark, and NPC threat checks read herds' true positions.
  Upgrade: port old `GameMap.UpdateVisibility` behind `Sight.Visible`; nothing else needs to change.
- What an NPC still reads from the world rather than its beliefs, deliberately (plan decision 7; the camp's fire
  and stash now come from memory out of sight, `Npc.CampFuelHours`): `Npc.cs:714` the forage pool kind and full
  density of a remembered tile (the land itself, fixed content: "the look of the country"); `Npc.cs:1046` passability
  for its walks (terrain, cliffs and ravines, which never change and every map shows); the crossing off its own tile
  and off camp, snow and mud included (`Npc.MinutesOff`: felt underfoot, and camp's ground is the ground it lives on),
  and the weather overhead (felt, not seen); herds within 1-3 tiles (the sight-rays entry above).
  Upgrade: route the first two through `Beliefs` once fog of war means a person can not know the ground.
- `Npc.cs` (`Afford`, `TripCoolingFPerHour`) - every NPC trip and every stint of work away from camp is held to one
  budget (`Npc.Afford`: home warm enough, rested enough, by the home-by hour). Its chill is the tiles the trip crosses
  (`Exposure.Walking`, each tile's share of the walk, work counted as walking at the far tile), but along the straight
  staircase between the ends, not `Route`'s path, and its time is a walk of the first crossing off its own tile, the
  rest at the going off camp (`Npc.WalkMinutes`). Rough or exposed ground the path goes round is only found on the
  way. Only `Stranded` and the warming and fetching walks go by the path's time (`Npc.RouteMinutes`). Upgrade:
  reckon every trip's time and chill along the path (one BFS per candidate tile, so cache routes per decision first).
- `Npc.cs:285` (`Warm`) - cold beside a small fire with no wood, tired, by day: the trip budget refuses the walk for
  wood while its core is under the wanted line (the walk home would bring it home colder than it wants), so it keeps
  the fire fed by groping the camp ground fifteen minutes at a time (seed 17 scenario: core 96.7 to 95.8 over four
  hours, energy 0.35 to 0.10). The wood plan's half-hour fallback no longer stands in for the walk, but the outcome
  over those hours is about the same. Upgrade: weigh the walk for wood against what staying costs (the fire's hours
  left against the trip's), rather than against the wanted line alone; or warm first at a fire built up from the
  reserve, then go.
- `Npc.cs:517`, `Npc.cs:533` - `HuntKcalPerHour` uses a fixed 40% kill chance for any species and caps meat at pack
  room; which herds a lone NPC takes on is by species role (`Npc.WouldHunt`: fleeing prey whenever food is wanted,
  dangerous prey only starving, nothing over 2 t alone), not by odds. And it only looks 3 tiles out: on the 16 review
  seeds no caribou herd ever comes that close (nearest 26-132 tiles over 30 days on seeds 17, 42, 123, 5), so in 60
  days no NPC hunts at all. Upgrade: with NPC hunting (`rebuild-npc-hunting.md`), a kill-odds estimate from the
  combat model, and tracking or remembered herds (`Sighting`s) to reach them.
- `Npc.cs:389` (`ColdBed`) - beside a cold pit with nothing to light it, an NPC sleeps a full stretch only if the
  cold will not take its core under the freezing line, but it reckons that from the weather now: seed 11 (day 30,
  before round four) lay down at 00:46 judging 120 minutes safe, a cold rain front came through 25 minutes later and
  it slept through it, core 96.4 to 91.7. Its two upstream causes are fixed (`Stranded` no longer moves camp a tile
  from its own fire and shelter; the walk back to makings is a warming walk, not held to the trip budget). Upgrade:
  wake from a fireless sleep when the weather turns (re-decide hourly).
- `Npc.cs:957` - a warming walk (to makings, or from a camp with no fire to the trees) is judged against a lethal core
  line (`LethalCoreF` 93.5) and the energy the walk takes, not the critical lines (`FreezingCoreF`, `RestCriticalPct`)
  the review suggested: seed 11's state is at the critical rest line exactly (0.10), and an NPC already under the
  freezing line by a dead camp is the one most in need of the walk. Revisit with playtests. Since the walk-to-the-
  trees fix it also keeps `WarmingReserveMinutes` (45) of energy in hand on arrival: a judgment, under the critical
  rest line, which would refuse seed 11's walk next door to its own makings at energy 0.10.
- `Npc.cs` (`Wood`, warming) - a warming walk to the trees moves home to them, the nearest stand it knows, even one
  tile off, as a walk to makings does. The old camp's stash and any shelter stay behind. On the 16 review seeds camp
  moves rose from 0-14 to 1-17 a run, nearly all one- or two-tile hops from a cold camp with no wood on its stash to
  the next standing timber; ABA (back to the camp before last) 0 -> 1 (seed 2024). Upgrade, if the hopping reads
  badly in play: keep camp where a shelter is and walk back with the fire's makings instead.
- `Npc.cs` (`Light`, `Makings`) - what follows a struck tinder is a threshold, not the fire's own ladder: 0.1 kg of
  kindling in hand, or any pine (a tinder fire peaks near 225F, which takes pine at 150 but not birch at 250 or oak at
  500; birch wants about 0.3 kg of kindling under it, oak about 1 kg). So 0.1 kg of kindling and oak still counts as
  makings, and is still struck. Upgrade: ask `Fire` what the fire that would be built catches.
- `Npc.cs` (`CampFireBurning`) - out of sight it still reads the remembered phase without ageing it, unlike
  `CampHasWarmth`, which now goes by `CampFireHours`. It gates a cold NPC's walk home (`Warm`) and the flee rule's camp
  move; a fire remembered burning days ago still sends a cold NPC within 12 tiles home when it cannot light one itself.
- Seed 5 (no timber within 24 tiles, almost no tinder or kindling on its grassland) is still a knife edge after the
  stat-tiers step. `NoTimberInReach_MovesCampToTimber` runs from the real spawn kit again (tinder kept for a fire that
  lasts, sticks shaved for tinder down to 0.15 kg) and passes at the id `Npc.Spawn` gives it, so it is left there; at
  the bench id (`NpcBench`) the same seed dies on day 5.5 with exposure in (day 60 alive on f0223c0's weather): its
  timber search, a ring of day trips home to a dead camp each night, ends a day short. Upgrade: a tinder and kindling
  income on open ground (dry grass, dung), camp placement nearer timber, or a timber search that carries its camp.
- `Npc.cs` (`Warm`) - on a bitter day (-30, a strong wind) at a dead camp with the nearest timber twelve tiles off, the
  walk does not fit (70 minutes of snow, lethal core in 52) and it gropes the camp ground until it dies. Nothing it has
  saves it; a fire's makings carried out of every camp it leaves would.
- `Npc.cs` (`StarvingFatPct`) - starving (food Critical, the stat priorities) reads the fat the body burns down to as its
  own 3%, a copy of BodySurvival's private `MinFatPct`. Upgrade: make that one public and read it.
- `Npc.cs` (`TripHomeCoreF`) - trips are held to coming home above 96.8F (plus 0.3 setting out), inside warmth's Need
  (97.5F): a wood trip is what getting through the day takes. Held to the Need line itself, seed 17 froze at its fire in
  a blizzard on day 16. On a cold camp (`ColdCamp`) a trip that turns cold out there becomes a warming trip, held to
  the lethal line, so it can come home well under 96.8 (`Seed7_WorkAtTheTreesInAFrost`, 95.2F). The 16-seed table
  moves a death or two either way with the line (review 4.1's report).
- `Npc.cs` (`StaysOut`) - only an option that outranks the evening and is not tonight's wood may keep it out past the
  home-by hour; the Critical priority and threats always do. Tonight's wood is warmth's at every hour; in the dark (`Me.Lit`:
  the sun up and out of Work's 21:00-05:00 night, or a torch) it walks nowhere for it, and gropes the camp ground only
  while an hour of it finds an hour of fire (birch the yardstick). A fire lights its own tile only: there is no lit
  radius to fetch within, and NPCs carry no torches (no crafting). Upgrade: a light radius from fire size, and torches.
- `Npc.cs` (`Bed`, `Stoke`) - banking for the night with no log the fire will take burns the kindling, the reserve
  included once logs wait; at a camp of oak and tinder that leaves nothing to follow the next strike. Most cold
  deaths on review 4.1's 48-seed sweep end there (seed 11 day 13.7: tinder and oak, no kindling, groping a dead camp).
  Upgrade: keep a strike's kindling back from a bank, as Light keeps tinder.
- `Npc.cs` (`FoodPriority`, `FoodToHand`) - food on the stash of the tile it stands on makes food Want there, though
  nothing eats from a stash short of food's Need; so from a camp with none it walks to a tile with some, is "fed"
  there, and walks home, and back (review 4.1's 48 seeds: runs of 17-52 on day 0.9 on seeds 13, 15, 23, 27; base had
  them too, 87 on seed 27). Out of scope there (food priorities). Upgrade: food to hand is food it would eat.
- `Npc.cs` (`FireMakings`, `FetchMakingsTiles`) - makings a tile off a sheltered home are fetched home (`WoodGoal`,
  picked up by `GoHome`); two tiles off, home still moves to them and the next wood trip brings it back. Upgrade:
  fetch from further once a fetch can span several steps whatever plan runs on the way.
- Food under the stat priorities: fat under the floor is Need, below tonight's wood, so on the 16 seeds most NPCs live to
  day 60 at 2-5 kg of fat, near the floor the body burns to; past 60 days starving (food Critical) is the next death.
  The forage economy (review item 2, `rebuild-npc-food-and-forage-review.md`) is what decides it now.
- `Knowledge.cs:315` - a carcass going (butchered away) is not a notable journal entry: `Butchered` is a step's tally and
  is not filed. Upgrade: a once-only `CarcassGone` event when one leaves its tile.
- `Content/accidents.json` (Sprains) - old sprains also added SprainedAnkle / Clumsy effects; there are no such effect kinds yet.
- `Npc.cs` (`Stoke`, `KindlingReserveKg`) - oak camps. Decided and done: wood counts as fire only with the kindling
  to light it, by the fire's own catch rule (`Npc.Lit`, through `Fire.CanAddFuel`), in `Makings`, `ColdCamp` and the
  fuel-hours reckoning alike, so being short of kindling is warmth's Need and a wood trip brings kindling first
  (`LyingOrder`). Still open: `Stoke` spends the 0.6 kg reserve on fires too small to take the logs waiting, and the
  reserve itself is below what lights oak (about 1 kg burning, the 0.9 kg starting kit included), so a camp that has
  lit and lost its fire can be left without the kindling to relight. Nothing aims gathering at the reserve; the
  shortfall now shows as fuel short of tonight instead.

## Knowledge, receipts and skills

- `Knowledge.cs:18` - a bare tile seen from a distance is not remembered (only tiles stood on or with something notable),
  so memory cannot draw "explored but empty" ground. Upgrade: a seen-tiles bitset per person when the map needs fog.
- `Knowledge.cs:236` - receipts leave out human prints: yours and another person's are the same mark.
  Upgrade: remember a tile's human traffic as of the visit and report only what was added since.
- `Knowledge.cs:122` - the player's camp, where a receipt tells everything, is the generated camp; moving camp does not move it.
  Upgrade: a camp the player chooses (a tent pitched, a shelter built) once camps can move.
- `Knowledge.cs:145` - an NPC's receipts are computed and dropped; the old `WitnessedTheft` / `StoleFrom` memories wait on them.
  Allies do not share beliefs yet (short-loop step 8). Herds keep their learned fear on `HerdMind`, outside `Beliefs`.
- `Knowledge.cs:58` - `Danger` has Hurt and Den; no thin ice, since Ground models no ice thickness yet.
- `Npc.cs:36` - an NPC's last close threat (`ThreatTile`) stays its own decision state, not a `Sighting`: it keeps the
  flight logic exactly as tuned. Upgrade: derive it from `Beliefs.Sightings` if the two should agree.
- `Shelter.cs:407`, `Skills.cs:62` - Crafting teaches but pays nothing (crafting has no failures to spare yet); Cooking
  teaches the person who set the food and pays nothing (cooking has no bad results yet). Upgrade: crafting luck and
  cooking quality (short-loop feature 8).
- `Odds.cs` - odds come as factors for fire-starting, throws, injury on hazardous ground and forage yield. Not yet:
  stalking detection (`Combat.DetectionChance`, a power curve the stalk redesign replaces), dodge, shove and the flat
  90% blow (no player choice rides on them yet), butchering yield (one product per resource; a sheet when butchering
  becomes a trickle bar), a forage find's own chance (it hangs on a luck roll made inside the minute).

## Shelter and bedding

- `Shelter.cs:240` - snow shelter melt rate (0.01 of each level per hour per °F above freezing) is invented;
  the old hook was a stub. Upgrade: tune in playtest.
- `Shelter.cs:293` - old bedding `HasWindProtection` / `HasGroundInsulation` flags dropped (nothing read them).
  Upgrade: give them numbers when a sleeper's wind is modelled.
- `Shelter.cs:90` - the camp's Overhang and bedding are placed from code by `World.New`; the camp is not a content site.
  Upgrade: make the starting camp a `Content/locations.json` site, so `Map.PlaceSiteShelters` places them.
- `Sim.cs:254` - a known physics question: a shelter's wind cover cuts both the wind chill and the body's own wind
  (convection, wind through clothing, ambient drying), as a fire pit's walls do, but a tile's wind factor reaches
  only the chill (old game). One of them is wrong. Drying by a fire is decided: it reads the open wind less the
  pit's walls, never the shelter's (old game parity, `SurvivalContext.FireDryingWindLevel`).
  Upgrade: decide what a tile's wind factor does to a body.

## Performance and portability

- `Sim.cs:279` - every agent steps every minute. Upgrade: distant agents step hourly at hour-aligned minutes (plan decision 3).
  Build step 3 part B. A populated year is about 23 s on seed 17 (1.9 s a sim month, up from 1.2: more herds live,
  since prey renew instead of dying out, plus ravens and foxes).
- `Tracks.cs:174` - fading tracks are swept by a full pass, at most hourly. Upgrade: index by expiry if saves grow.
- `MapGen.cs:8` - `Math.Sin/Cos/Pow` are libm calls, so terrain is exact per platform, not across platforms.
  Upgrade: a portable sin if saves must move between operating systems.

## Reports

- `Report.cs:41` - a region with fewer than a third of the median finds fails; the design doc gives only the 3x ceiling.
  Upgrade: tune against playtests.
- `Report.cs:239` - the fuel floor is 12 hours of fire from an hour's work by hand on every tile of a region (a night
  at about a kilo an hour). Standing trees, and stock that needs a tool, are felled fuel: counted apart (`fuel_h`
  vs `felled_h`) and not toward the floor, since the floor is about surviving and nobody starts with an axe. About
  a quarter to a third of regions fail it (seed 17: 26 of 115; 22 if trees counted), open steppe, rock and fringe
  squares with little deadfall.
  Upgrade: tune against playtests, or weigh a region by its passable tiles if fringe squares should not count.

## Emergent-world substrate (build step 2)

- `Access.cs:27` - `Access.Wired` is `Gate.None`: buried (no Digging), guarded (a predator herd on the tile, unless
  confronting), frozen in (no Striking or Cutting) and across water are implemented and tested with `Gate.All`, but
  none was enforced before, so none is on. Only "out of reach" (anything not on your tile or a neighbour) always
  applies, and no caller passes another tile yet. Upgrade: switch a gate on in `Access.Wired` with the step that
  wants it (guarded carcasses, digging out a stash), and re-baseline its pins.
- `Tags.cs:49` - tags with no state to read yet: Sealed, FrozenIn, Elevated, Unstable (moves to edges), Occupied by
  small game (not a density yet), Buried for a carcass, stash or body (no placement elevation on TileState).
  Upgrade: derive each in `Tags.Of` when its system lands.
- `Tags.cs:29` - capabilities come only from working gear rows. A burning torch (a fire carried, not gear) gives no
  Light, meat gives no Bait, nothing gives Smoke. Upgrade: add those sources when the first verb needs them (step 4).
- `Things.cs:8` - `ThingKind.Sign` and `ThingKind.Item` are reserved: no stored signs exist, and carried gear has no
  id (a list position shifts). Upgrade: ids for stored signs (step 3/5) and for gear (step 4's first item verb).
- `Signs.cs:10` - a stash, fire pit, shelter or felled stand keeps no minute of its making, so its sign's
  `MadeMinute` is null (a body now has its death minute and cause). Upgrade: a made minute beside each Cause.
- `CombatAftermath.cs:76` - the side's-first-fighter cause is only the fallback now, for a body no blow of the fight
  landed on (each body keeps its last striker and weapon, `BodyState.WoundedBy`). A wounder is forgotten once the
  animal has mended; a person keeps theirs for good, and it names their death only if the wounds were mortal.

## Emergent-world kill chain (build step 3, part A)

- `Tags.cs` (Beacon) - ravens circling flesh sets `Tag.Beacon`, read by `Report` ("ravens circling"),
  but nothing reveals a beacon at range yet: `Knowledge.Glance` sees a 5-tile diamond. Upgrade: part B's computed
  reveal reads `Beacon` (and `Fauna.CarrionRangeTiles`) for the find's vantage term.
- `Renewal.cs` - every renewal number is a judgment (the old game had no calving, recruitment, arrivals or starving
  herds): seasons, birth rates, capacity per forage score or prey kg, valley capacity, starvation after 14 days for
  wolves, arrivals at 5% a day at the full deficit. Tuned on five seeds over two years. Newborns are full-grown
  bodies (no growth model). Capacity reads generation's forage, not today's grazing. Saber-tooths neither breed nor
  starve (they forage); cave bears breed but never arrive; mammoths breed slowly and never arrive.
- `Renewal.cs` (Arrive) - arrivals land anywhere on open land outside camp's safe zone, off the packs' land for a
  predator, out of everyone's sight (twice `Sight.RadiusTiles`), sized to the room left on that land; not at the
  valley's edge or along a migration route. Upgrade: arrive from the map's edge and walk in.
- `Renewal.cs` (Thin, CurrentOn) - what lives on kills (packs, hyenas, ravens and foxes) loses members to hunger
  over its land's capacity at the birth rate run backwards, all year; grazers, browsers and bears only stop breeding
  (Populate puts some herds on land far below their size, and a cave bear's cave floor carries nothing). Overlapping
  herds share capacity by the share of each one's land inside the other's; for meat-eaters, by the overlap of their
  dens' hunting ranges as open-ground diamonds (edges and walls ignored). All judgments. No old age.
- `Fauna.cs` (Rest, Wait) - every herd idle is still one minute, so every herd re-decides every minute. Multi-minute
  idles that end on a hunger threshold are exact in the world they make, but a herd's long `Doing` is saved where
  the one-minute one is not, so saves would differ from today's mid-idle. Not needed for the year's budget (seed 17
  12.7 s after the pristine-capacity and carcass-index changes, 22.6 s at 9cbe8cc on the same machine). Upgrade:
  take it if a populated settle needs it, with the save difference accepted.
- `Carcass.cs` (Remove) - cut pieces waiting on a carcass (`Pending`) stay until the carcass itself is gone (1440
  effective hours), and go with it. Upgrade: leave them as a stash, or rot them by their own clock, once item decay
  exists.
- `Remains.cs` - skeletal at 240 effective hours for 70 kg (cube root of mass), scatter after 240 more, bones gone at
  1440 effective hours from death: judgments (the old body was skeletal at 72 and nothing ever went). Bones in a hard
  frost last up to ~600 days. A grave (no burial yet) should be skipped in `Remains.Hour`.
- `Remains.cs` (Scatter) - a dead person's kit goes into the tile's stash when the skeleton scatters, not strewn by
  whatever ate them (interaction table: "pack eats a body, scatters its kit", step 5).
- `Signs.cs` - bones that weather away leave nothing: no kill site sign yet (step 5's stored signs).
- `Scavenging.cs` - ravens are built on the quadruped body plan (no bird body plan) and leave no prints or wear (they fly).
  It raids at most about once per eight unwatched hours, 0.05 kg a member. Upgrade: split ravens (beacon) from
  wolverines (raiders) if the information side needs separate tuning (design open question 4).
- `Nearby.cs` - the index cannot see an agent replaced by hand in `World.Agents` under the same id (count and next
  id unchanged); every path in the sim makes or removes agents through `Agents`, which it does see.
- `Report.cs` - a day-10 report is about 17 ms (min of 15 runs, seed 17; HEAD before this step 15.7 ms by the same
  measure), not the 9 ms target: `Things.At` and `Signs.At` over every tile are most of it. Upgrade: skip tiles with
  no state, agents, fire, shelter or walked edge, if part B's validation runs it per settle.

## Exposure (build step 4, first slice)

- `Exposure.cs` - only bodies and packs read `Exposure.At`; `Worn` cover is named and throws until worn gear
  gets effects. A thing under snow reads `Exposure.UnderSnowF`, not `At`. A body's wind is not capped at a gale (Wind Gap is 1.5, 67 mph, as the
  chill already read it); the ground's still is (`SurfaceWeather.WindLevel`).
- `Travel.cs` (`Begin`), `Npc.cs` (`Me.Sky`), `Remains.cs` - read `Weather.At` directly for planning (crossing pace,
  the NPC's forecast, rot's hourly air), each listed by member in `ArchitectureTests.ExposureRules`. Upgrade: an
  `Exposure` read per question, if one ever costs less than a whole exposure.
- `BodySurvival.cs` (`TotalThermalResistance`) - past a gale the wind through clothing rides `ConvectiveWind` with
  the boundary layer: at Wind Gap's 2.5 heat loss is 1.42x a gale's (1.33 clo) and 1.46x (2 clo), but the cooling rate,
  metabolism unchanged, is 1.52x and 1.61x. Revisit if the rate, not the loss, is what should be 1.4x.
- `Exposure.WindAt` multiplies in the spec's order, so with a shelter or walled pit on a factor-1 tile the chill's
  mph can differ from the old `WindMph * windFactor * (1 - walls)` in the last bit. Probed: identical saves and
  events on seeds 1, 7, 17, 42 over ten days with every wind factor forced to 1.
