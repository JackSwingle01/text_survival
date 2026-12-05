# #693: Small game on the land, and Hunt small game

Hypothesis:
- Changes: new `SmallGame` system (Sim/Things/SmallGame.cs: the ground's density and mix per tile, the stock on `TileState`, the roll, the forecast); `HuntSmallGame` activity declared in `Work.Activities` and run through Work's Refusal/Begin/Minute; `terrain.json` small-game density and mix per land terrain; `species.json` Ptarmigan and GroundSquirrel rows and an `activeHours` curve on each small-game species; `locations.json` sites lose Fox and peak hours/factors; `Content.cs` `SmallGame` enum goes, mixes name `Species`; Verbs offers it on the tile list; a `SmallGameTaken` event narrated; ActionGen; save fixture.
- Affects: content loading (sites' smallGame rows, species completeness loops over every species), `Population.RenewalOf` (small game never spawns), the save format (TileState gains a field, Species gains two names), the CLI/page verb list on land tiles.
- Stays green: ContentTests, ContentStrictTests (one text edit on the first smallGame block moves), VerbsTests, WhereThingsGoTests, ForecastTests, SaveTests (fixture regenerated), GameHostTests (print per species).
- First red: a new `HuntSmallGameTests` case fails because `HuntSmallGame` does not exist; then a success leaves no carcass.

Decisions taken before code (unattended run, no one to ask):
- Small game is derived, not flagged: `SpeciesStats.IsSmallGame` = Role Prey and under `SmallGameKg` (hare, ptarmigan, ground squirrel; fox and raven are Scavengers).
- Land = passable terrain other than Water; caves carry no small game unless a site says so.

Revised (review): the stock record and the event shared the name SmallGameTaken → the tile's record is `SmallGameStock`, the event `SmallGameTaken`.
Revised (review): `TileState.IsEmpty` must count the stock, or `Map.Tidy` drops a hunted tile and its stock comes back full → IsEmpty reads it, and the sweep tidies after dropping a regrown record.
Revised (review): naming Ptarmigan and GroundSquirrel in `Population.RenewalOf` breaks the `NoSpeciesNamedInCode` count → the Hare arm becomes a guard on `IsSmallGame`, one name fewer.
Revised (review): a 24-hour `activeHours` field beside `activity` was a second home for the active hours and ignored the season's light → `activity` gains `Midday`, and one read `Fauna.ActivityPct` (from the light, `Weather.IsTwilight` and the sun's height) gives the share about; `ActiveNow` becomes "at least half about", which keeps today's three patterns exactly.
Revised (review): declared in Work, the hunt inherits Work's pack gate and shuts out animals → declared in `SmallGame.Activities`, its own refusal reusing `Work.TooDarkToWork`/`Work.Dark` and `Crippled.Refusal`; no pack reads as empty-handed.
Revised (review): terrain densities around 1.2 made most named sites (0.3-1.3) poorer than the land round them → terrain densities lowered (forest and marsh 0.7, rock 0.2) so sites stay hotspots; the per-tile draw spreads in proportion (d × Normal(1, 0.3)), not by a fixed amount.
Revised (review): page kind "hunt" is big game's → "huntsmallgame", with its icon in main.js.
Revised (review): `ThrownAccuracy` clamps every throw at a hare or smaller to 5%, so the size term showed nothing → the hit reads `ThrownOdds(...).RawPct`, floored at the empty hand's chance.
Revised (review): the forecast summed past the dark that stops the hunt → capped at `Work.MinutesUntilTooDark`/`MinutesUntilTooDarkAt`, as the gather forecasts are.
Revised (review): a third rule for what a carcass's meat is worth → `Needs.MeatKcalOf` moves to `Carcasses.MeatKcalOf(Species)` and both read it.
Revised (review): sites on Water terrain (beaver dam, springs) carry small game while Water carries none → kept: a site's entry overrides its tile, Water itself has none ("land" is passable ground but water).
Follow-up: `Combat.LeaveCarcass` never sets isBird, so a raven's carcass (and now a ptarmigan's) gives hide, not feathers; deriving it from the Flies ability changes ravens, outside this ticket.
Revised: `ActivityPct` added a pattern to `Species`'s enum and two species, so `Gen.Enum<Species>()` draws a person less often and `WorkSlowingTests`' human-only `Where` ran out of tries → `FacultiesTests.AnyBodyOf(kinds)`, and the work-slowing test draws only people.
Revised: `VerbsTests.Sleep_OffersItsLengths_AndNoOtherTileVerbDoes` pinned that no tile verb but Sleep offers lengths → the hunt offers forage's 15/30/60 like a search; the test (renamed `..._AndNoOtherTileVerbButTheHuntDoes`) excepts it.
Revised: `ContentStrictTests`' small-game case edited the first site block, which named Fox → it edits the Hare-only block, and three cases join it (a site naming Fox, a terrain weight of 0, Forest without small game).
Revised: `HaulReportTests` loads an old copy of locations.json (`Fixtures/forage-before-152`) that still named Fox and peak hours → the same edit applied to that copy; its forage rows are untouched.
Revised: `LazyCatchUpTests` asks every stored clock to be listed → `SmallGameStock.Minute` is not a catch-up: regrowth is a fixed line from it over the breeding season's days, as `Grazing.Minute`.
Revised: tuning by the forecast on Forest at density 1 (seed 17): dawn with a spear 52% an hour, a stone 39%, empty-handed 18%; midday with a spear 17% → `EncountersPerMinute` 0.17 meets the issue's targets.
Revised: the hypothesis named `HuntSmallGameTests` → the tests live in `SmallGameTests`, named for the system.
Revised: `Population.RenewalOf` stays exhaustive with a guard on `IsSmallGame` and a last arm that throws for a species with no renewal row, rather than a silent null.
Revised: the doc's Forecast row (clean-room-architecture.md) lists `SmallGame.HuntForecast`, as "Where things go" asks of a new forecast.
Revised (review): `SmallGame.Ground`, `SmallGameMix` and `SiteSmallGame` were the same pair three times → `GroundAt` returns `SmallGameMix`; the site row keeps its own flat JSON shape.
Revised (review): `HuntForecastAt` had no caller → removed; the NPC and animal tickets add the forecast away when a planner reads it.
Revised (review): `MiddayLullPct` and `SunHeightPct` are 0-baseline values → `MiddayLullLevel`, `SunHeightLevel` (principles-code.md suffixes); `ActivityPct`'s throw names the pattern.
Revised (review): hare on Plain (0.2) and Marsh (0.3) goes past the spec's "hare in forest, brush and edges" → kept: open tundra and marsh edges hold hares, and a night hunt on open ground has something about; a content number to retune.
Revised (review): a minute that both catches and cripples the hunter keeps the catch → kept: Work's minute also does the work, then checks the body for the next.
Follow-up: the forecast reads the hunter's eyes and legs once at its start; a hunt that wears the body down mid-span pays a little less than forecast (the agreement test keeps the body topped up).
Follow-up: `Pools.Normal` became internal for SmallGame's per-tile draw; a normal draw belongs on `Rng` for both.
