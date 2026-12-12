namespace Survival.Tests;

/// The merged resource pool (old ForageFeature, HarvestableFeature, WoodedAreaFeature, SalvageFeature,
/// EnvironmentalDetail) and discovery (old HiddenFeature, DiscoveryGenerator). Old WoodedAreaFeatureTests
/// ported; statistical goldens measured by running the old code (harness golden3a).
public class PoolsTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);

    static World New(int seed = 17)
    {
        var w = TestWorlds.Bare(seed);
        w.FixedWeather = Mild;
        return w;
    }

    /// A world whose camp tile holds exactly these pools.
    static World WithPools(params PoolDef[] pools)
    {
        var w = New();
        w.PoolCache = new() { [Map.Of(w).Camp] = pools };
        return w;
    }

    static PoolId Camp(World w, int i = 0) => new(Map.Of(w).Camp, i);

    // ---- generation ----

    /// The same puddle, found in July and in January: its name, verb and found line follow its water as the map's
    /// art does.
    [Theory]
    [InlineData("puddle")]
    [InlineData("forest_puddle")]
    public void APuddle_ReadsAsOpenWaterInSummer_AndAsIceInWinter(string detail)
    {
        var puddle = Pools.Make(Content.Tables.Discoveries.Details[detail], Rng.ForSystem(1, "test"), 1);
        (string Name, string Verb, string Line) Found(long minute)
        {
            var w = WithPools(puddle);
            w.Minute = minute;
            w.Agent(P).Tile = Map.Of(w).Camp;
            var events = new List<WorldEvent>();
            Pools.Search(w, w.Agent(P), 1000, events);
            var found = Assert.Single(events.OfType<PoolDiscovered>());
            return (found.Name, Pools.Look(w, found.Pool).Verb, Pools.FoundLine(w, found.Pool)!);
        }
        var summer = Found(30 * 1440);
        var winter = Found(198 * 1440);
        Assert.Equal("Draw water", summer.Verb);
        Assert.All(new[] { summer.Name, summer.Line }, s => Assert.DoesNotMatch("(?i)ice|frozen", s));
        Assert.Equal("Break the ice", winter.Verb);
        Assert.Contains("Frozen", winter.Name);
        Assert.Matches("(?i)ice|frozen", winter.Line);
    }

    /// A warm, wet late October on the plain: the lakes' ice season has begun, but the pond the rain left is open, and
    /// the map draws it blue, so its puddle reads as open water.
    [Fact]
    public void APuddle_ReadsAsTheGroundsStandingWater_NotTheCalendar()
    {
        var w = PlannerTests.Strip(sky: new WeatherSample(0, WeatherCondition.Rainy, 12, 0.1, 0.8, 0.8, WindDirection.North));
        w.Minute = Weather.MinuteOn(297); // October 24th
        Sim.Advance(w, 2 * 1440);
        var at = new TileId(20, 1);
        Assert.True(Map.IsIceSeason(w.Minute) && Ground.Within(w, at).WaterDepthM > 0 && !Ground.Within(w, at).Iced);
        w.PoolCache![at] = [Pools.Make(Content.Tables.Discoveries.Details["puddle"], Rng.ForSystem(1, "test"), 1)];
        Assert.Equal("Draw water", Pools.Look(w, new PoolId(at, 0)).Verb);
    }

    /// The old discovery tables' natural shelters (rock overhang, ice cave, a cave's sleeping recess):
    /// hidden until searched for, doing nothing until then, and on the tile for good once found.
    [Theory]
    [InlineData("Rock Overhang", ShelterKind.RockOverhang)]
    [InlineData("Ice Cave", ShelterKind.Cave)]
    [InlineData("Dry Sleeping Recess", ShelterKind.Cave)]
    public void HiddenShelter_IsPlacedWhenFound(string name, ShelterKind kind)
    {
        var w = New();
        var m = Map.Of(w);
        var tile = (from x in Enumerable.Range(0, m.Width)
                    from y in Enumerable.Range(0, m.Height)
                    let t = new TileId(x, y)
                    where !w.Shelters.ContainsKey(t) && Pools.At(w, t).Any(p => p is ShelterFind f && f.Name == name)
                    select t).First();
        var find = (ShelterFind)Pools.At(w, tile).First(p => p.Name == name);
        Assert.Equal(kind, find.Shelter.Kind);
        Assert.True(Pools.IsHidden(find));
        w.Agent(P).Tile = tile;
        Assert.Equal(default, Shelters.CoverNow(w, tile, stationary: true));
        var events = new List<WorldEvent>();
        Pools.Search(w, w.Agent(P), 1000, events);
        Assert.Contains(events, e => e is PoolDiscovered d && d.Name == name);
        var s = Assert.IsType<ShelterState>(Shelters.At(w, tile));
        Assert.Equal((name, kind), (s.Name, s.Kind));
        // The old values: an overhang's insulation 0.3-0.6 and wind 0.4-0.7 under a 0.8 roof; an ice
        // cave's 0.25-0.40 and 0.7-0.9 under 0.95; the recess the cave's own levels.
        var (ins, over, wind) = name switch
        {
            "Rock Overhang" => ((0.3, 0.6), (0.8, 0.8), (0.4, 0.7)),
            "Ice Cave" => ((0.25, 0.40), (0.95, 0.95), (0.7, 0.9)),
            _ => ((0.25, 0.25), (0.9, 0.9), (0.2, 0.2)),
        };
        Assert.InRange(s.InsulationLevel, ins.Item1, ins.Item2);
        Assert.InRange(s.OverheadLevel, over.Item1, over.Item2);
        Assert.InRange(s.WindLevel, wind.Item1, wind.Item2);
        var gather = Sim.Step(w, new Gather(P, Pools.At(w, tile).ToList().IndexOf(find)), 10);
        Assert.Equal(0, gather.MinutesElapsed); // underground it is too dark first; either way nothing to gather
        Assert.Contains(gather.InterruptedReason, new[] { "the " + name + " is shelter, not something to gather", Work.TooDark });
        Assert.Equal(Save.ToJson(w), Save.ToJson(TestWorlds.Load(Save.ToJson(w))));
    }

    [Fact]
    public void Pools_AreAPureFunctionOfSeedAndTile_AndCostTheSaveNothingUntilDrawnFrom()
    {
        var a = New();
        var b = New();
        var tile = new TileId(Map.Of(a).Camp.X + 1, Map.Of(a).Camp.Y);
        Assert.Equal(Pools.At(a, tile), Pools.At(b, tile)); // records: value equality
        // old game: drew terrain forage density from the process-wide RNG, so the same seed gave different tiles (bug, fixed).
        Assert.Equal(((ForagePool)Pools.At(a, tile)[0]).Density, ((ForagePool)Pools.At(TestWorlds.Load(Save.ToJson(a)), tile)[0]).Density);
        Assert.DoesNotContain("Pools", Save.ToJson(a));
        Assert.NotEqual(Pools.At(a, tile), Pools.At(TestWorlds.Bare(18), tile));
    }

    [Fact]
    public void Camp_HasThinMixedForage_AndNoTimberOrHiddenFinds()
    {
        var w = New();
        var pools = Pools.At(w, Map.Of(w).Camp);
        var forage = Assert.IsType<ForagePool>(Assert.Single(pools));
        Assert.Equal(0.38, forage.Density);
        var forest = Enumerable.Range(0, Map.DefaultWidth).Select(x => new TileId(x, Map.Of(w).Camp.Y))
            .First(t => t != Map.Of(w).Camp && Map.Of(w).TerrainAt(t) == Terrain.Forest && Map.Of(w).StageAt(t) == null && Map.Of(w).CaveAt(t) == Cave.None);
        Assert.IsType<TreePool>(Pools.At(w, forest)[1]);
    }

    /// Statistical golden: old DiscoveryGenerator over 20000 forest seeds spawned a berry bush 7.995%
    /// of the time, revealed at a mean 1.0002 h (exponential, capped at ten times the expected).
    [Fact]
    public void Discoveries_SpawnAndRevealLikeTheOldPools()
    {
        var m = TestWorlds.Map(17);
        var forest = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Where(t => m.TerrainAt(t) == Terrain.Forest && t != m.Camp && m.StageAt(t) == null && m.CaveAt(t) == Cave.None).ToList();
        var bushes = forest.SelectMany(t => Pools.Generate(17, m, t)).OfType<StockPool>().Where(p => p.Name == "Wild Berry Bush").ToList();
        double rate = bushes.Count / (double)forest.Count;
        Assert.InRange(rate, 0.08 * 0.85, 0.08 * 1.15);
        Assert.InRange(bushes.Average(b => b.RevealAtHours), 0.85, 1.15);
        Assert.All(bushes, b => Assert.InRange(b.RevealAtHours, 0, 10.0));
    }

    /// old game: the hunter's blind spear rolled durability as a share of an unlimited maximum (-1),
    /// which always came to 0: every one was found broken (bug, fixed).
    [Fact]
    public void AHuntersBlindSpear_IsFoundWhole()
    {
        var m = TestWorlds.Map(17);
        var spears = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .SelectMany(t => Pools.Generate(17, m, t)).OfType<StockPool>().Where(p => p.Gear?.Any(g => g.Kind == "wooden_spear") == true).ToList();
        Assert.NotEmpty(spears);
        Assert.All(spears.SelectMany(p => p.Gear!), g => Assert.True(Items.Works(g)));
    }

    // ---- forage ----

    /// Statistical golden: mixed forest at density 1.0, one call a minute, at #286's rates: 6.3682 kg in the first
    /// hour (3.3063 branches, 0.3264 food), 8.6875 kg in hours 2-3. The first hour is the haul report's forest hour
    /// (Report.HaulText). #152's, before food weighed 1.28x: 6.2968 (3.3063, 0.2550), 8.5891. The old ForageFeature's,
    /// before the rates rose: 5.2956 (3.5905, 0.2575), 8.1236.
    [Fact]
    public void Forage_YieldsAndThins_AtTheHaulRates()
    {
        int trials = 2000;
        double hour1 = 0, wood = 0, food = 0, later = 0;
        var rng = Rng.ForSystem(5, "test");
        var w = WithPools(new ForagePool("test", 1.0, Pools.MixedForest));
        for (int t = 0; t < trials; t++)
        {
            w.Tiles.Remove(Map.Of(w).Camp); // fresh ground each trial
            for (int m = 0; m < 180; m++)
                foreach (var (r, kg) in Pools.Forage(w, Camp(w), 1.0 / 60, rng))
                {
                    if (m >= 60) { later += kg; continue; }
                    hour1 += kg;
                    if (r is Resource.PineBranch or Resource.BirchBranch or Resource.OakBranch) wood += kg;
                    if (Items.Resources[r].Category == ResourceCategory.Food) food += kg;
                }
        }
        Assert.InRange(hour1 / trials, 6.3682 * 0.95, 6.3682 * 1.05);
        Assert.InRange(wood / trials, 3.3063 * 0.93, 3.3063 * 1.07);
        Assert.InRange(food / trials, 0.5508 * 0.85, 0.5508 * 1.15); // 0.3264 before food rows rose to 2.16 times their pre-#152 weight
        Assert.InRange(later / trials, 8.6875 * 0.95, 8.6875 * 1.05);
    }

    [Fact]
    public void ForageDensity_ThinsAsWorked_AndRegrowsOverFourCalendarWeeks()
    {
        // Abundant enough that every minute finds something: the old ground only thinned when a
        // search turned something up (kept quirk), so a sparse table thins far slower than 1/(1 + 2h).
        var w = WithPools(new ForagePool("test", 1.0, [new ForageItem(Resource.Stick, 600, 0.1, 0.1)]));
        var id = Camp(w);
        var rng = Rng.ForSystem(1, "test");
        for (int i = 0; i < 60; i++) Pools.Forage(w, id, 1.0 / 60, rng);
        double thinned = Pools.ForageDensity(w, id);
        Assert.Equal(1.0 / 3, thinned, 9);
        w.Minute += (long)(Pools.ForageRespawnHours / 2 * 60);
        Assert.Equal(thinned + 0.5 * (1 - thinned), Pools.ForageDensity(w, id), 3); // to the whole minute
        w.Minute += (long)(Pools.ForageRespawnHours * 0.6 * 60);
        Assert.Equal(1.0, Pools.ForageDensity(w, id), 9);
    }

    /// old game: a search kept the raw hours-foraged total and reset the regrowth clock, so one
    /// minute's find on a fully regrown tile thinned it straight back to where it was (bug, fixed).
    [Fact]
    public void ASearchAfterRegrowth_StartsFromTheRegrownGround()
    {
        var w = WithPools(new ForagePool("test", 1.0, [new ForageItem(Resource.Stick, 600, 0.1, 0.1)]));
        var id = Camp(w);
        var rng = Rng.ForSystem(1, "test");
        for (int i = 0; i < 180; i++) Pools.Forage(w, id, 1.0 / 60, rng);
        Assert.True(Pools.ForageDensity(w, id) < 0.2);
        w.Minute += 700 * 60; // past full regrowth
        Pools.Forage(w, id, 1.0 / 60, rng);
        Assert.True(Pools.ForageDensity(w, id) > 0.95, $"one minute after regrowth the density is {Pools.ForageDensity(w, id)}");
    }

    [Fact]
    public void Grazing_ThinsOneResource_AndRegrows()
    {
        var w = WithPools(new ForagePool("test", 1.0, Pools.MixedForest));
        Pools.SetGrazed(w, Camp(w), Resource.Berries, 0.5);
        Assert.Equal(0.5, Pools.GrazedLevel(w, Camp(w), Resource.Berries));
        w.Minute += (long)(Pools.ForageRespawnHours / 4 * 60);
        Assert.Equal(0.25, Pools.GrazedLevel(w, Camp(w), Resource.Berries), 3); // to the whole minute
        Assert.Equal(0, Pools.GrazedLevel(w, Camp(w), Resource.Roots));
    }

    /// Grazing that has grown back reads as none, so the hourly sweep (a crossing anywhere sets it off) drops
    /// it, then a forage state with nothing left to say, then the tile: the save holds only what differs
    /// from the land as generated. A month of herds left two grazing records in three dead in the save.
    [Fact]
    public void GrazingGrownBack_IsDroppedByTheSweep_WithItsStateAndTile()
    {
        var w = WithPools(new ForagePool("test", 1.0, Pools.MixedForest));
        var camp = Map.Of(w).Camp;
        Pools.SetGrazed(w, Camp(w), Resource.Berries, 0.01);
        Pools.SetGrazed(w, Camp(w), Resource.Roots, 0.5);
        var away = new TileId(camp.X + 5, camp.Y);
        void Sweep() => Tracks.RecordMove(w, away, new TileId(away.X + 1, away.Y), Species.Caribou);

        w.Minute += (long)(0.01 * Pools.ForageRespawnHours * 60) + 60;
        Sweep();
        var grazed = ((ForageState)Pools.StateOf(w, Camp(w))!).Grazed;
        Assert.DoesNotContain(Resource.Berries, grazed.Keys); // grown back
        Assert.Contains(Resource.Roots, grazed.Keys);         // still thin
        Assert.True(Pools.GrazedLevel(w, Camp(w), Resource.Roots) > 0);

        w.Minute += (long)(0.5 * Pools.ForageRespawnHours * 60);
        Sweep();
        Assert.Null(Pools.StateOf(w, Camp(w)));
        Assert.False(w.Tiles.ContainsKey(camp));
    }

    /// Ground a person has searched keeps its state through the sweep, grazed or not: its thinning is still
    /// to be read.
    [Fact]
    public void SearchedGround_KeepsItsState_WhenItsGrazingHasGrownBack()
    {
        var w = WithPools(new ForagePool("test", 1.0, Pools.MixedForest));
        var camp = Map.Of(w).Camp;
        Pools.SetGrazed(w, Camp(w), Resource.Berries, 0.01);
        Pools.ForageStateFor(w, Camp(w)).HoursForaged = 2;
        w.Minute += (long)(0.01 * Pools.ForageRespawnHours * 60) + 60;
        Tracks.RecordMove(w, new TileId(camp.X + 5, camp.Y), new TileId(camp.X + 6, camp.Y), Species.Caribou);
        var state = Assert.IsType<ForageState>(Pools.StateOf(w, Camp(w)));
        Assert.Empty(state.Grazed);
        Assert.Equal(2, state.HoursForaged);
    }

    // ---- stock (harvestables, salvage, details) ----

    static StockPool Bush(double respawnHours = 168, ToolType? tool = null) =>
        new("Bush", "Pick berries", StockKind.Harvest, 5, [new StockItem(Resource.Berries, 5, 0.4, respawnHours, RequiresTool: tool)], RevealAtHours: 0);

    [Fact]
    public void Stock_GivesAUnitACycle_AndRegrowsAUnitPerRespawnTime()
    {
        var w = WithPools(Bush());
        var id = Camp(w);
        var got = Pools.WorkStock(w, id, 12, null);
        Assert.Equal(0.8, Items.Have(got, Resource.Berries), 9); // two whole cycles of five minutes
        Assert.Equal(3, Pools.UnitsNow(w, id)[0]);
        Pools.WorkStock(w, id, 15, null);
        Assert.False(Pools.HasStock(w, id));
        w.Minute += (long)Math.Ceiling(168 * 60 * 2 / SlowClock.Factor);
        Assert.Equal(2, Pools.UnitsNow(w, id)[0]);
        w.Minute += (long)Math.Ceiling(168 * 60 * 10 / SlowClock.Factor);
        Assert.Equal(5, Pools.UnitsNow(w, id)[0]); // never above its max
    }

    /// Regrowth is counted once: worked a minute at a time a week after it was picked clean, the
    /// bush gives the one unit that grew back, not that unit again every minute it is worked.
    [Fact]
    public void Stock_RegrowthIsCountedOnce_HoweverManyMinutesItIsWorked()
    {
        var w = WithPools(Bush());
        var id = Camp(w);
        Pools.WorkStock(w, id, 25, null);
        Assert.False(Pools.HasStock(w, id));
        w.Minute += (long)Math.Ceiling(168 * 60 / SlowClock.Factor);
        Assert.Equal(1, Pools.UnitsNow(w, id)[0]);
        var got = new Inventory();
        for (int minute = 0; minute < 30; minute++) Items.AddAll(got, Pools.WorkStock(w, id, 1, null));
        Assert.Equal(0.4, Items.Have(got, Resource.Berries), 9);
        Assert.False(Pools.HasStock(w, id));
        // And the clock still runs: two more weeks, two more units.
        w.Minute += (long)Math.Ceiling(2 * 168 * 60 / SlowClock.Factor);
        Assert.Equal(2, Pools.UnitsNow(w, id)[0]);
    }

    /// old game: a respawn time of 0 was meant as "never" but refilled the stock every tick (bug, fixed).
    [Fact]
    public void Stock_ThatNeverRegrows_StaysEmpty()
    {
        var w = WithPools(Bush(respawnHours: 0));
        Pools.WorkStock(w, Camp(w), 30, null);
        w.Minute += 10_000;
        Assert.Equal(0, Pools.UnitsNow(w, Camp(w))[0]);
    }

    // ---- trees (old WoodedAreaFeatureTests) ----

    [Fact]
    public void Chopping_AccumulatesAndPersists_FellsTheTree_ThenCutsItsTrunkPieceByPiece()
    {
        var w = WithPools(new TreePool("Trees", Resource.BirchFirewood, 100));
        var id = Camp(w);
        var rng = Rng.ForSystem(1, "test");
        var start = Pools.Chop(w, id, 20, rng);
        Assert.False(start.CameDown);
        Assert.True(Items.IsEmpty(start.Got));
        Assert.Equal(0.2, Pools.ChopProgressPct(w, id), 9);
        var fall = Pools.Chop(w, id, 20, rng); // down at 40% of its minutes: sticks and tinder, the trunk left lying
        Assert.True(fall.CameDown);
        Assert.Equal(0, Items.Have(fall.Got, Resource.BirchFirewood));
        Assert.True(Items.Have(fall.Got, Resource.Stick) > 0 && Items.Have(fall.Got, Resource.Tinder) > 0);
        Assert.NotNull(Pools.NextPieceKg(w, id));
        var trunk = ((TreeState)Pools.StateOf(w, id)!).TrunkPieces;
        Assert.InRange(trunk, 8, 10);

        // Leaving and coming back: the save keeps the trunk and the minutes toward its next piece.
        Pools.Chop(w, id, 60.0 / trunk * 1.5, rng);
        double progress = Pools.ChopProgressPct(w, id);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        loaded.PoolCache = w.PoolCache;
        Assert.Equal(progress, Pools.ChopProgressPct(loaded, id), 9);
        Assert.Equal(Pools.NextPieceKg(w, id), Pools.NextPieceKg(loaded, id));

        var rest = Pools.Chop(loaded, id, 60 - 60.0 / trunk * 1.5, rng);
        Assert.True(rest.CutUp);
        Assert.Equal(trunk - 1, Items.Count(rest.Got, Resource.BirchFirewood)); // the first piece came off before the save
        Assert.Equal(0, Pools.ChopProgressPct(loaded, id));
        Assert.Null(Pools.NextPieceKg(loaded, id));
        Assert.True(Pools.HasTrees(loaded, id)); // unlimited
    }

    /// Old WoodedAreaFeature: a limited stand counts down, and regrows only once cleared, a calendar week a tree,
    /// and only to one tree (Update stops once a tree stands). Kept quirk.
    [Fact]
    public void ALimitedStand_ClearsAndRegrowsOneTreeAWeek()
    {
        var w = WithPools(new TreePool("Grove", null, 10, Trees: 2));
        var id = Camp(w);
        var rng = Rng.ForSystem(1, "test");
        Pools.Chop(w, id, 10, rng);
        Assert.True(Pools.HasTrees(w, id));
        Assert.True(Pools.Chop(w, id, 4, rng).CameDown);
        Assert.True(Pools.HasTrees(w, id)); // the last tree is down, but its trunk still lies here to cut
        Assert.True(Pools.Chop(w, id, 6, rng).CutUp);
        Assert.False(Pools.HasTrees(w, id));
        long week = (long)Math.Ceiling(168 * 60 / SlowClock.Factor); // a calendar week, on the slow clock
        w.Minute += week - 60;
        Assert.False(Pools.HasTrees(w, id));
        w.Minute += 60;
        Assert.True(Pools.HasTrees(w, id));
        Pools.Chop(w, id, 10, rng);
        Assert.False(Pools.HasTrees(w, id));
    }

    /// Statistical golden: old WoodedAreaFeature.FellTree over 20000 mixed trees: 8.9956 logs (firewood now),
    /// 24.307 kg of logs, 1.751 kg of sticks, 0.1376 kg of tinder; pine 39.7%, birch 35.1%, oak 25.2%.
    [Fact]
    public void FelledTrees_YieldLikeTheOld()
    {
        var w = WithPools(new TreePool("Trees", null, 1));
        var rng = Rng.ForSystem(2, "test");
        int n = 8000;
        double logs = 0, sticks = 0, tinder = 0;
        var types = new Dictionary<Resource, int>();
        for (int i = 0; i < n; i++)
        {
            var chop = Pools.Chop(w, Camp(w), 1, rng);
            Assert.True(chop.CutUp);
            var y = chop.Got;
            foreach (var r in new[] { Resource.PineFirewood, Resource.BirchFirewood, Resource.OakFirewood })
                if (Items.Have(y, r) > 0) { logs += Items.Have(y, r); types[r] = types.GetValueOrDefault(r) + 1; }
            sticks += Items.Have(y, Resource.Stick);
            tinder += Items.Have(y, Resource.Tinder);
        }
        Assert.InRange(logs / n, 24.307 * 0.97, 24.307 * 1.03);
        Assert.InRange(sticks / n, 1.751 * 0.97, 1.751 * 1.03);
        Assert.InRange(tinder / n, 0.1376 * 0.97, 0.1376 * 1.03);
        Assert.InRange(types[Resource.PineFirewood] / (double)n, 0.37, 0.43);
        Assert.InRange(types[Resource.OakFirewood] / (double)n, 0.22, 0.28);
    }

    // ---- discovery is the agent's memory ----

    [Fact]
    public void AHiddenPool_CannotBeWorkedUntilFound_AndOnlyItsFinderKnowsIt()
    {
        var bush = Bush() with { RevealAtHours = 0.5 };
        var w = WithPools(new ForagePool("forage", 0.5, Pools.MixedForest), bush);
        var r = Sim.Step(w, new Gather(P, 1), 10);
        Assert.Equal(("nothing like that here", 0), (r.InterruptedReason, r.MinutesElapsed));
        var found = Sim.Step(w, new Gather(P, 0), 60);
        var discovered = Assert.Single(found.Events.OfType<PoolDiscovered>());
        Assert.Equal(Camp(w, 1), discovered.Pool);
        Assert.InRange(discovered.Minute, 25, 40); // half an hour of perception-weighted search, roughly
        Assert.True(Pools.Knows(w, P, Camp(w, 1)));
        Assert.Equal("the Bush is picked clean", Sim.Step(w, new Gather(P, 1), 60).InterruptedReason);

        var other = new Agent { Id = new AgentId(3), Tile = Map.Of(w).Camp, Mind = new Mind { FromInput = true, Memory = new Memory() } };
        w.Agents[other.Id] = other;
        Assert.False(Pools.Knows(w, other.Id, Camp(w, 1)));
        Assert.Contains("\"Discovered\":[\"", Save.ToJson(w));
    }

    /// Old BuriedDiscoveryTests.DeeperBurialSlowsNewSearchingButNeverRevaluesEarnedEffort: snow over a
    /// find slows the search for it, and effort already earned stays earned.
    [Fact]
    public void Snow_SlowsTheSearch_ButKeepsEffortAlreadySpent()
    {
        var bush = Bush() with { RevealAtHours = 100 };
        var bare = WithPools(new ForagePool("forage", 0.5, Pools.MixedForest), bush);
        var snowy = WithPools(new ForagePool("forage", 0.5, Pools.MixedForest), bush);
        var camp = Map.Of(snowy).Camp;
        TestKit.EditGround(snowy, camp, (g, sub) => new Ground.Column(g, sub).AddSnow(0.1)); // about a metre of fresh snow
        Pools.Search(bare, bare.Agent(P), 1.0, []);
        Pools.Search(snowy, snowy.Agent(P), 1.0, []);
        double Hours(World w) => Memory.Of(w.Agent(P)).SearchHours[Camp(w, 1)];
        Assert.Equal(1.0, Hours(bare), 9);
        Assert.InRange(Hours(snowy), 0.099, 0.99); // buried: down to the 0.1 floor
        double earned = Hours(snowy);
        TestKit.EditGround(snowy, camp, (g, sub) => new Ground.Column(g, sub).AddSnow(0.1));
        Assert.Equal(earned, Hours(snowy), 12);
    }
}

/// Named sites (Content/locations.json) as pools: the old site's features on the old tile.
public class SitePoolsTests
{
    static readonly AgentId P = AgentId.Player;

    [Fact]
    public void EverySite_PutsItsForageFirst_ItsVisibleStockInSight_AndKeepsTheTerrainsHiddenFinds()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        foreach (var (t, site) in m.Sites)
        {
            var pools = Pools.At(w, t);
            var features = Map.SiteFeatures(w.Seed, m, t);
            if (features.FirstOrDefault() is SiteForage f)
            {
                var forage = Assert.IsType<ForagePool>(pools[0]);
                Assert.Equal(f.Density, forage.Density);
                Assert.Equal(f.Items, forage.Items);
            }
            var inSight = features.OfType<SiteStock>().Where(s => s.RevealAtHours == 0).Select(s => s.Name).ToList();
            for (int i = 0; i < pools.Count; i++)
                if (pools[i] is StockPool s && inSight.Contains(s.Name))
                    Assert.True(Pools.Knows(w, P, new PoolId(t, i)), $"{site.Name}: {s.Name} should be in plain sight");
            Assert.Equal(inSight.Count, pools.OfType<StockPool>().Count(s => s.RevealAtHours == 0 && s.Name != "Cave Seep"
                && features.OfType<SiteWater>().All(x => x.Name != s.Name)));
        }
    }

    [Fact]
    public void ANamedSiteOnForest_CanBeFelled_InItsOwnTreesOrElseTheForests()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var onForest = m.Sites.Where(s => s.Value.Placement == Placement.Named && m.TerrainAt(s.Key) == Terrain.Forest).ToList();
        Assert.Contains(onForest, s => !Map.SiteFeatures(w.Seed, m, s.Key).OfType<SiteTrees>().Any());
        foreach (var (t, site) in onForest)
        {
            var own = Map.SiteFeatures(w.Seed, m, t).OfType<SiteTrees>().Select(f => f.Name).ToList();
            var trees = Pools.At(w, t).OfType<TreePool>().Select(p => p.Name).ToList();
            Assert.Equal(own.Count > 0 ? own : ["Forest Trees"], trees);
            Assert.True(Pools.HasStandingTrees(w, t), $"{site.Name} has no trees");
        }
    }

    [Fact]
    public void SearchingASite_FindsOnlyWhatWasHidden()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var (tile, _) = m.Sites.First(s => Pools.At(w, s.Key).Any(p => p is StockPool { RevealAtHours: 0 }));
        w.Agent(P).Tile = tile;
        var events = new List<WorldEvent>();
        Pools.Search(w, w.Agent(P), 1000, events);
        var found = events.OfType<PoolDiscovered>().Select(e => Pools.Def(w, e.Pool)).ToList();
        Assert.All(found, d => Assert.True(Pools.IsHidden(d)));
        Assert.Equal(Pools.At(w, tile).Count(Pools.IsHidden), found.Count);
    }

    [Fact]
    public void ASalvage_IsRolledOnce_FromTheSeedAndTile()
    {
        for (int seed = 1; seed <= 40; seed++)
        {
            var m = Map.Generate(seed);
            if (m.Sites.FirstOrDefault(s => s.Value.All.Any(f => f is SiteStock { Work: StockKind.Salvage })) is not { Value: not null } hit) continue;
            var a = Pools.At(World.New(seed), hit.Key).OfType<StockPool>().First(p => p.Kind == StockKind.Salvage);
            var b = Pools.At(World.New(seed), hit.Key).OfType<StockPool>().First(p => p.Kind == StockKind.Salvage);
            Assert.Equal(a.Items, b.Items);
            Assert.Equal(a.Gear?.Select(g => g.Kind), b.Gear?.Select(g => g.Kind));
            Assert.Equal(0, a.RevealAtHours);
            return;
        }
        Assert.Fail("no salvage site in 40 seeds");
    }

    [Fact]
    public void OpenWaterAtASite_IsASourceToDrawFrom()
    {
        for (int seed = 1; seed <= 40; seed++)
        {
            var m = Map.Generate(seed);
            foreach (var (t, site) in m.Sites)
                if (Map.SiteFeatures(seed, m, t).OfType<SiteWater>().FirstOrDefault(x => !x.Frozen) is { } water)
                {
                    var pool = Pools.At(World.New(seed), t).OfType<StockPool>().Single(p => p.Name == water.Name);
                    Assert.Equal(Resource.Water, Assert.Single(pool.Items).Resource);
                    Assert.False(Pools.IsHidden(pool));
                    return;
                }
        }
        Assert.Fail("no open water site in 40 seeds");
    }

    [Fact]
    public void CavePassages_HaveTheOldCaveForage_AMouthCatchesSticks()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var tiles = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).ToList();
        var floor = tiles.First(t => m.CaveAt(t) == Cave.Floor && m.SiteAt(t) == null);
        var mouth = tiles.First(t => m.CaveAt(t) == Cave.Entrance);
        var f = Assert.IsType<ForagePool>(Pools.At(w, floor)[0]);
        Assert.Equal(0.52, f.Density);
        Assert.Contains(f.Items, i => i.Resource == Resource.Flint);
        Assert.DoesNotContain(f.Items, i => i.Resource == Resource.Stick);
        Assert.Contains(((ForagePool)Pools.At(w, mouth)[0]).Items, i => i.Resource == Resource.Stick);
        Assert.DoesNotContain(Pools.At(w, floor), p => p is TreePool);
        Assert.True(Map.IsDark(m, floor));
        Assert.False(Map.IsDark(m, mouth));
    }

    [Fact]
    public void SiteShelters_StandFromTheStart_CampKeepsOneOverhang()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        foreach (var (t, site) in m.Sites)
            if (site.All.OfType<SiteShelter>().FirstOrDefault() is { } s)
            {
                var placed = Shelters.At(w, t);
                Assert.NotNull(placed);
                Assert.Equal((s.Name, s.Type, s.Insulation), (placed!.Name, placed.Kind, placed.InsulationLevel));
            }
            else Assert.Null(Shelters.At(w, t));
        Assert.Equal("Overhang", Shelters.At(w, m.Camp)!.Name);
    }
}
