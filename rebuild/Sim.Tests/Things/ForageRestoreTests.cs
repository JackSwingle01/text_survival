using Xunit.Abstractions;

namespace Survival.Tests;

/// The old forage screen restored (porting restore 1): Keep Walking, the
/// discoveries that lay real things, search effort, the ground's word and the tutorials.
public class ForageRestoreTests(ITestOutputHelper output)
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
    static readonly ForagePool Forage = new("forage", 1.0, Pools.MixedForest);

    static World WithPools(params PoolDef[] pools)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Mild;
        w.PoolCache = new() { [Map.Of(w).Camp] = pools };
        return w;
    }

    static TileId Camp(World w) => Map.Of(w).Camp;
    static PoolId ForageId(World w) => new(Camp(w), 0);

    // ---- yields from the ground, not a roll ----

    static World Fresh(int seed)
    {
        var w = TestWorlds.Bare(seed);
        w.FixedWeather = Mild;
        w.PoolCache = new() { [Map.Of(w).Camp] = [Forage] };
        return w;
    }

    [Theory, InlineData(1), InlineData(30), InlineData(60)]
    public void TwoSearches_OfOneLength_OnLikeGround_ExpectTheSameYield(int minutes)
    {
        // Two worlds whose dice differ, the same fresh ground at the same density.
        var a = Fresh(17);
        var b = Fresh(18);
        Assert.Equal(Pools.ExpectedForage(a, ForageId(a), minutes), Pools.ExpectedForage(b, ForageId(b), minutes));
    }

    [Theory, InlineData(1), InlineData(30), InlineData(60)]
    public void ASearchExpects_TheMeanOfTheOldLuck(int minutes)
    {
        var w = Fresh(17);
        var expected = Pools.ExpectedForage(w, ForageId(w), minutes);
        var before = MeanOverTheOldLuck(Forage, minutes);
        output.WriteLine($"{minutes} min: {expected.Values.Sum():0.0000} kg, before {before.Values.Sum():0.0000} kg");
        // The first minute is exact. Past it the ground thins only when something turns up, and the chance of a find was
        // not linear in the luck, so an hour comes out 0.2% under.
        foreach (var (r, kg) in before) Assert.Equal(kg, expected[r], kg * (minutes == 1 ? 1e-9 : 0.005));
    }

    /// The forecast as it stood with a luck rolled for each search, averaged over the rolls, on fresh ground with no
    /// focus: the yield the ground's own find chance has to keep. Frozen on purpose: it pins
    /// the yields the roll's removal kept, so it does not follow ExpectedForage.
    static Dictionary<Resource, double> MeanOverTheOldLuck(ForagePool def, int minutes)
    {
        (double Pct, double Factor)[] luck = [(0.15, 0.5), (0.60, 1.0), (0.20, 1.5), (0.04, 2.0), (0.01, 3.0)];
        var kg = new Dictionary<Resource, double>();
        double hours = 0;
        for (int m = 0; m < minutes; m++)
        {
            double d = def.Density / (1 + 2 * hours), findsPct = 0;
            foreach (var (pct, factor) in luck)
            {
                double nonePct = 1;
                foreach (var item in def.Items)
                {
                    double chance = d * item.Abundance * factor / 60;
                    kg[item.Resource] = kg.GetValueOrDefault(item.Resource) + pct * chance * (item.MinKg + item.MaxKg) / 2;
                    nonePct *= chance >= 1 ? 0 : 1 - chance;
                }
                findsPct += pct * (1 - nonePct);
            }
            hours += findsPct / 60;
        }
        return kg;
    }

    [Fact]
    public void ASearch_CutIntoSteps_IsToldOnce()
    {
        var w = WithPools(Forage);
        var events = new List<WorldEvent>();
        for (int i = 0; i < 6; i++) events.AddRange(Sim.Step(w, new Gather(P, 0), 10, more: i < 5).Events);
        var gathered = Assert.Single(events.OfType<Gathered>());
        Assert.NotNull(gathered.Density);
    }

    // ---- keep walking ----

    [Fact]
    public void KeepWalking_EndsOnItsOwn_AfterItsFiveMinutes()
    {
        var w = WithPools(Forage);
        var r = Sim.Step(w, new WalkAbout(P), 60);
        Assert.Equal(Work.WalkAboutMinutes, r.MinutesElapsed);
        Assert.Equal(StepOutcome.Finished, r.Outcome);
    }

    // ---- discoveries that lay real things ----

    [Fact]
    public void FindingACarcassFind_LaysTheCarcass_AndThePoolIsNoLongerListed()
    {
        var w = WithPools(Forage, new CarcassFind("Frozen Hare", Species.Hare, 0, 0.01));
        Sim.Step(w, new Gather(P, 0), 30);
        var c = Assert.Single(w.Tiles[Camp(w)].Carcasses!);
        Assert.Equal("Hare", c.Animal);
        Assert.DoesNotContain(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature.Kind == LocationFeatureKind.Pool && f.LocationFeature.Index == 1);
        // A finder who comes after (here, the same person with the find forgotten) finds what is left, not a second carcass.
        Memory.Of(w.Agent(P)).Discovered.Clear();
        Sim.Step(w, new Gather(P, 0), 30);
        Assert.Single(w.Tiles[Camp(w)].Carcasses!);
    }

    [Fact]
    public void FindingAPileFind_PutsWhatItHoldsOnTheTile()
    {
        var w = WithPools(Forage, new PileFind("Hidden Cache", [new StockItem(Resource.PineBranch, 1, 2.5)], [Items.Make("fire_striker")], 0.01));
        Sim.Step(w, new Gather(P, 0), 30);
        var pile = w.Tiles[Camp(w)].Pile!;
        Assert.Equal(2.5, Items.Have(pile, Resource.PineBranch), 6);
        Assert.Single(pile.Gear);
    }

    [Fact]
    public void TheOldEventDiscoveries_AreRealFinds_InTheirOldTerrains()
    {
        var finds = Content.Tables.Discoveries;
        foreach (var (terrain, id) in new[] { (Terrain.Plain, "FrozenSmallGame"), (Terrain.Forest, "KillSite"), (Terrain.Hills, "HiddenCache"),
            (Terrain.Forest, "OldCampsite"), (Terrain.Forest, "SquirrelCache"), (Terrain.Hills, "WaterSource"), (Terrain.Plain, "BoneScatter") })
            Assert.Contains(finds.Terrains[terrain], d => d.Find == id);
        Assert.Contains(Content.ById["bear_cave"].All.OfType<SiteFind>(), f => f.Find == "BearCache");
    }

    [Fact]
    public void TheMushroomPatch_TakesTheOldEventsDraws()
    {
        var d = Content.Tables.Discoveries;
        Assert.DoesNotContain(d.Terrains.Values.SelectMany(x => x), x => x.WaitsFor?.Contains("mushroom_patch") == true);
        foreach (var (terrain, chance, hours) in new[] { (Terrain.Forest, 0.03, 2.0), (Terrain.Marsh, 0.02, 2.5) })
        {
            var draw = Assert.Single(d.Terrains[terrain], x => x.Find == "MushroomPatch");
            Assert.Equal((chance, hours), (draw.SpawnChance, draw.ExpectedHours));
        }
    }

    [Fact]
    public void AMushroomPatch_GivesPolyporeAmadouAndChaga_EachRegrowingSlowly()
    {
        Resource[] fungi = [Resource.BirchPolypore, Resource.Amadou, Resource.Chaga];
        var patch = (StockPool)Pools.Make(Content.Tables.Discoveries.Finds["MushroomPatch"], Rng.ForSystem(1, "mushrooms"), 0);
        var w = WithPools(Forage, patch);
        w.Minute = 9 * 60;
        TestKit.ClearResources(Items.Pack(w, P));
        var id = new PoolId(Camp(w), 1);
        Memory.Of(w.Agent(P)).Discovered.Add(id);

        var r = Sim.Step(w, new Gather(P, 1), 2 * 60);
        Assert.NotNull(r.Reason); // picked clean
        Assert.All(fungi, f => Assert.True(Items.Have(Items.Pack(w, P), f) > 0, $"no {f}"));
        Assert.False(Pools.HasStock(w, id));

        double berryHours = Content.Tables.Discoveries.Finds["BerryBush"].Items!.Single().RespawnHoursPerUnit!.Value;
        Assert.All(patch.Items, i => Assert.True(i.RespawnHoursPerUnit > berryHours, $"{i.Resource} regrows as fast as berries"));
        w.Minute += (long)Math.Ceiling(patch.Items.Max(i => i.RespawnHoursPerUnit) * 60 / SlowClock.Factor);
        Assert.All(Pools.UnitsNow(w, id), u => Assert.True(u >= 1));
    }

    [Fact]
    public void EveryFindHasItsFoundLine_AndTheLineNeverRerolls()
    {
        var w = WithPools(Forage, new StockPool("Bush", "Pick berries", StockKind.Harvest, 5, [new StockItem(Resource.Berries, 5, 0.4, 168)], 0.5, Found: ["a", "b", "c"]));
        var id = new PoolId(Camp(w), 1);
        Assert.Equal(Pools.FoundLine(w, id), Pools.FoundLine(w, id));
        Assert.Contains(Pools.FoundLine(w, id), new[] { "a", "b", "c" });
        Assert.All(Content.Tables.Discoveries.Finds.Values, f => Assert.NotEmpty(f.Found!));
    }

    // ---- search effort and the ground's word ----

    [Fact]
    public void SearchEffort_RisesWithSearching_AndWalkingSearchesAQuarterAsHard()
    {
        var w = WithPools(Forage);
        var bands = Content.Tables.Foraging.SearchBands.Select(b => b.Word).ToList();
        int Band() => bands.IndexOf(Pools.SearchEffort(w, P, Camp(w)));
        Assert.Equal(0, Band());
        int last = 0;
        for (int i = 0; i < 12; i++)
        {
            Sim.Step(w, new Gather(P, 0), 30);
            Assert.True(Band() >= last);
            last = Band();
        }
        Assert.Equal(bands.Count - 1, last);

        var walker = TestWorlds.Bare(17);
        walker.FixedWeather = Mild;
        var from = walker.Agent(P).Tile;
        var go = Verbs.At(walker, P).Walk.First(v => v.Allowed);
        var r = Sim.Step(walker, go.Activity, go.Minutes);
        double walked = Memory.Of(walker.Agent(P)).Places[from].SearchedHours;
        Assert.True(walked > 0);
        double perMinute = Body.Perception(walker.Agent(P).Body) / 60.0;
        Assert.True(walked <= r.MinutesElapsed * perMinute * Traversal.TravelSearchPct + 1e-9);
    }

    [Fact]
    public void TheGroundsWord_RisesWithDensity_AndLabelsForageOnceForagedHere()
    {
        var words = Content.Tables.Foraging.Quality.Select(q => q.Word).ToList();
        int last = int.MaxValue;
        foreach (var d in new[] { 0.0, 0.3, 0.5, 0.9, 1.3, 2.1, 3.5 })
        {
            int at = words.IndexOf(Pools.QualityWord(d));
            Assert.True(at <= last);
            last = at;
        }
        var w = WithPools(Forage);
        string Label() => Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature.Kind == LocationFeatureKind.Pool)
            .Menu.Single(v => v.Activity == new Gather(P, 0)).Label;
        Assert.Equal("Forage", Label());
        Sim.Step(w, new Gather(P, 0), 30);
        Assert.Equal($"Forage ({Pools.QualityWord(Pools.ForageDensity(w, ForageId(w)))})", Label());
    }

    [Fact]
    public void ForagingIsNeverRefused_OnSparseGround()
    {
        var w = WithPools(new ForagePool("forage", 0.05, Pools.MixedForest));
        Assert.Null(Sim.Refusal(w, new Gather(P, 0)));
    }

    // ---- tutorials ----

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1440, false)]
    [InlineData(10 * 1440, 10 * 1440, true)]
    [InlineData(10 * 1440, 11 * 1440, false)]
    public void TheDayOneFuelTutorial_ShowsOnThePlayersFirstDay_WheneverTheirGameBegan(int began, int now, bool shows)
    {
        var w = WithPools(Forage);
        (w.PlayerBeganMinute, w.Minute) = (began, now);
        var shown = Sim.Step(w, new Gather(P, 0, ForageFocus.Fuel), 30).Events.OfType<TutorialShown>();
        Assert.Equal(shows, shown.Any(t => t.Tutorial == Tutorial.DayOneFuel));
    }

    [Fact]
    public void ATutorial_ShowsOnce_AndRemembersAcrossASave()
    {
        var w = WithPools(Forage);
        var first = Sim.Step(w, new Gather(P, 0, ForageFocus.Fuel), 30).Events.OfType<TutorialShown>().ToList();
        Assert.Contains(first, t => t.Tutorial == Tutorial.DayOneFuel);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        loaded.PoolCache = new() { [Camp(loaded)] = [Forage] };
        Assert.DoesNotContain(Sim.Step(loaded, new Gather(P, 0, ForageFocus.Fuel), 30).Events.OfType<TutorialShown>(), t => t.Tutorial == Tutorial.DayOneFuel);
        Assert.All(Enum.GetValues<Tutorial>(), t => Assert.False(string.IsNullOrWhiteSpace(Tutorials.Text(t, 3))));
    }

    // ---- darkness and held work ----

    [Fact]
    public void ForagingInTheDarkWithoutLight_FindsLessThanByDay()
    {
        double Haul(int hour)
        {
            double kg = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var w = WithPools(Forage);
                w.Rngs[StreamName.Of("work", P)] = Rng.ForSystem(seed, "work");
                while (Weather.MinuteOfDay(w.Minute) / 60 != hour) w.Minute++;
                double before = Items.CarriedKg(w.Agent(P));
                Sim.Step(w, new Gather(P, 0), 30);
                kg += Items.CarriedKg(w.Agent(P)) - before;
            }
            return kg;
        }
        Assert.True(Haul(1) < Haul(11));
    }

    [Fact]
    public void HeldWork_IsEndedByFinish_WithWhatItGathered()
    {
        var w = WithPools(Forage);
        var r = Sim.Step(w, new Gather(P, 0), 20, more: true);
        Assert.DoesNotContain(r.Events, e => e is Gathered);
        Assert.NotNull(Sim.WorkUnderWay(w, P));
        var ended = Sim.Finish(w, P);
        Assert.Single(ended.OfType<Gathered>());
        Assert.Null(Sim.WorkUnderWay(w, P));
        Assert.Empty(Sim.Finish(w, P));
    }

    [Fact]
    public void TimeSpentOnNothing_EndsHeldWork_SoALaterSearchIsANewOne()
    {
        var w = WithPools(Forage);
        Sim.Step(w, new Gather(P, 0), 20, more: true);
        Assert.Single(Sim.Advance(w, 5).OfType<Gathered>());
        Assert.Null(Sim.WorkUnderWay(w, P));
    }

    [Fact]
    public void AnotherActivity_EndsHeldWork_AsIfItHadStopped()
    {
        var w = WithPools(Forage);
        Sim.Step(w, new Gather(P, 0), 20, more: true);
        var r = Sim.Step(w, new Wait(P), 1);
        Assert.Single(r.Events.OfType<Gathered>());
        Assert.Null(Sim.WorkUnderWay(w, P));
    }

    // ---- the species renamed ----

    [Fact]
    public void TheHareAndTheSabreTooth_HaveTheirWords()
    {
        Assert.Equal("hare", Names.Of(Species.Hare));
        Assert.Equal("sabre-tooth", Names.Of(Species.SaberTooth));
    }
}
