Last modified: 2026-12-08

# Code cleanup backlog

What the rebuild leaves rough that the player would never notice: code structure, performance, portability, the
generation reports' thresholds and a few numbers too small to feel. Moved here from the deferred list on 2026-12-03,
when Jack split it into what the player meets (`documentation/review/2026-11-20-rebuild-deferred.md`) and this.

Its purpose: a backlog for the cleanup agent (`.github/workflows/cleanup.yml`) to work from. It is not wired into
that agent's prompt yet. A PR that takes an entry deletes it here. An entry whose fix would change behaviour (a save,
a number, what a run does) is an issue for the queue, not a cleanup PR. Paths are under `rebuild/Sim/`; a pointer
names a file and a member, never a line.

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
- `Content/species.json`, `Content/Content.Tables.cs` (`SpeciesBehaviorProblem`) - people have the old defaults, herd
  behaviour Prey and diet Carnivore (they never form herds), and the role-and-behaviour check exempts them for it.
  Upgrade: make `behavior` and `diet` optional (null for a species that never forms a herd, refused for one that does).
- `Core/Agent.cs` (`Agent.Members`), `Combat/Combat.cs` (`Fighter.Member`) - `Agent.Members` is a list that always
  holds one body, and `Fighter.Member` is always 0, since every animal became its own agent (#81). Upgrade: one
  `Body` field and fighters named by agent alone; it changes the save and the combat unit model, so it waits for a
  ticket of its own.
- `Core/World.cs` (`World.New`), `Land/Shelter.cs` (`Shelters.CampOverhang`) - the camp's Overhang and bedding are
  placed from code by `World.New`; the camp is not a content site. Upgrade: make the starting camp a
  `Content/locations.json` site, so `Map.PlaceSiteShelters` places them.
- `Core/Sim.cs` (`Scheduler`) - every agent steps every minute. Upgrade: distant agents step hourly at hour-aligned
  minutes (plan decision 3). Build step 3 part B. A populated year is about 23 s on seed 17 (1.9 s a sim month, up
  from 1.2: more herds live, since prey renew instead of dying out, plus ravens and foxes).
- `Land/MapGen.cs` (file header) - `Math.Sin/Cos/Pow` are libm calls, so terrain is exact per platform, not across
  platforms. Upgrade: a portable sin if saves must move between operating systems.
- `Land/Report.cs` (`Report.MinRegionFactor`, `DistributionReport.TooFew`) - a region with fewer than a third of the
  median finds fails; the design doc gives only the 3x ceiling. Upgrade: tune against playtests.
- `Land/Report.cs` (`Report.MinFuelFireHours`, `Report.WorkHourTableHours`, `Report.Distribution`) - the fuel floor
  is 12 hours of fire from an hour's work by hand on every tile of a region (a night at about a kilo an hour).
  Standing trees, and stock that needs a tool, are felled fuel: counted apart (`fuel_h` vs `felled_h`) and not toward
  the floor, since the floor is about surviving and nobody starts with an axe. About a quarter to a third of regions
  fail it (seed 17: 26 of 115; 22 if trees counted), open steppe, rock and fringe squares with little deadfall.
  Upgrade: tune against playtests, or weigh a region by its passable tiles if fringe squares should not count.
- `Animals/Fauna/Fauna.cs` (`Rest`, `Wait`) - every herd idle is still one minute, so every herd re-decides every minute.
  Multi-minute idles that end on a hunger threshold are exact in the world they make, but a herd's long `Doing` is
  saved where the one-minute one is not, so saves would differ from today's mid-idle. Not needed for the year's
  budget (seed 17 12.7 s after the pristine-capacity and carcass-index changes, 22.6 s at 9cbe8cc on the same
  machine). Upgrade: take it if a populated settle needs it, with the save difference accepted.
- `Land/Report.cs` (`Report.Finds`) - a day-10 report is about 17 ms (min of 15 runs, seed 17; HEAD before this step
  15.7 ms by the same measure), not the 9 ms target: `Signs.At` (and the `LocationFeatures.At` it walks) over every
  tile is most of it. Upgrade: skip tiles with no state, agents, fire, shelter or walked edge, if part B's validation
  runs it per settle.
- `Land/Exposure.cs` (`Exposure.At`) - only people's bodies and packs read `Exposure.At`; things lying out or on racks
  read `Exposure.Standing`, things in a cache `Exposure.InCache`, a thing under snow `Exposure.UnderSnowF`. `Worn`
  cover is named and throws until worn gear gets effects. A body's wind is not capped at a gale (Wind Gap is 1.5,
  67 mph, as the chill already read it); the ground's still is (`SurfaceWeather.WindLevel`, from `Exposure.Surface`).
- `Body/BodySurvival.cs` (`Body.TotalThermalResistance`, `Body.ClothingWind`) - past a gale the wind through clothing
  rides the square root, as the boundary layer does: at Wind Gap's 2.5 heat loss is 1.42x a gale's (1.33 clo) and
  1.46x (2 clo), but the cooling rate, metabolism unchanged, is 1.52x and 1.61x. Revisit if the rate, not the loss,
  is what should be 1.4x.
