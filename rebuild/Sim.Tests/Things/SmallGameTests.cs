using Survival;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// Small game on the land and Hunt small game (#693; spec 2026-12-04-small-game-and-snares): the ground's content,
/// what a hunt leaves, the one stock every taker draws down, and when each kind is about.
public class SmallGameTests
{
    static readonly AgentId P = AgentId.Player;

    // ---- content ----

    static IEnumerable<(string Where, double Density, IReadOnlyList<SmallGameEntry> Animals)> Mixes()
    {
        foreach (var t in Enum.GetValues<Terrain>())
            if (t.Row().SmallGame is { } g) yield return ($"terrain {t}", g.Density, g.Animals);
        foreach (var l in Content.Tables.Locations)
            foreach (var g in l.All.OfType<SiteSmallGame>()) yield return ($"site {l.Id}", g.Density, g.Animals);
    }

    [Fact]
    public void EveryLandTerrain_HasASmallGameDensity()
    {
        foreach (var t in Enum.GetValues<Terrain>().Where(t => t.IsPassable() && t != Terrain.Water))
            Assert.True(t.Row().SmallGame is { Density: > 0 }, $"{t} has no small game");
    }

    [Fact]
    public void EveryMix_NamesOnlySmallGame_WithWeightsAboveZero()
    {
        foreach (var (where, density, animals) in Mixes())
        {
            Assert.True(density > 0 && animals.Count > 0, where);
            Assert.All(animals, a => Assert.True(a.Weight > 0 && SpeciesTable.Of(a.Animal).IsSmallGame, $"{where}: {a.Animal} {a.Weight}"));
        }
    }

    [Fact]
    public void NoSite_NamesAnAgentSpecies()
    {
        foreach (var l in Content.Tables.Locations)
            foreach (var g in l.All.OfType<SiteSmallGame>())
                Assert.All(g.Animals, a => Assert.True(SpeciesTable.Of(a.Animal).IsSmallGame, $"{l.Id} names {a.Animal}, which lives as an agent"));
    }

    [Fact]
    public void EverySmallGameSpecies_HasActivityHours()
    {
        var w = ConservationWorlds.Bare(-5);
        var small = Enum.GetValues<Species>().Where(s => SpeciesTable.Of(s).IsSmallGame).ToList();
        Assert.Equal([Species.Hare, Species.Ptarmigan, Species.GroundSquirrel], small);
        foreach (var s in small)
        {
            var day = Enumerable.Range(0, 24).Select(h => Fauna.ActivityPct(w, s, h * 60L)).ToList();
            Assert.True(day.Max() >= 0.99 && day.Min() < day.Max(), $"{s}: {string.Join(", ", day)}");
        }
    }

    // ---- the hunt ----

    /// The bare world with the player on the land richest in this kind, holding a spear, at the given time of day.
    static World HuntingGround(Species kind, int minuteOfDay, out SmallGameMix ground)
    {
        var w = ConservationWorlds.Bare(-5);
        var m = Map.Of(w);
        TileId best = default;
        double most = 0;
        SmallGameMix? richest = null;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                if (SmallGame.GroundAt(w, new TileId(x, y)) is { } g && g.Animals.Any(a => a.Animal == kind) && g.Density > most)
                    (best, most, richest) = (new TileId(x, y), g.Density, g);
        ground = richest!;
        w.Agent(P).Tile = best;
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("wooden_spear"));
        w.Minute = Clock(minuteOfDay);
        return w;
    }

    static long Clock(int minuteOfDay) => ((minuteOfDay - Weather.MinuteOfDay(0)) % 1440 + 1440) % 1440;

    static void CarryATorch(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = w.Agent(P).Tile, CarriedBy = P, TorchMinutesLeft = 600 };

    /// Hunts an hour at a time, waiting out what refuses it, until something is taken.
    static SmallGameTaken HuntUntilACatch(World w, AgentId who)
    {
        for (int hour = 0; hour < 24 * 14; hour++)
        {
            var hunt = new HuntSmallGame(who);
            var r = Sim.Refusal(w, hunt) == null ? Sim.Step(w, hunt, 60) : Sim.Step(w, new Wait(who), 60);
            if (r.Events.OfType<SmallGameTaken>().FirstOrDefault() is { } taken) return taken;
        }
        throw new Xunit.Sdk.XunitException("two weeks' hunting took nothing");
    }

    [Fact]
    public void ACatch_LeavesAWholeCarcass_OfAKindFromTheMix_AndLowersTheStock()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out var ground);
        var tile = w.Agent(P).Tile;
        Assert.Equal(1, SmallGame.StockPct(w, tile));
        var taken = HuntUntilACatch(w, P);
        var carcass = Carcasses.Find(w, tile, taken.Carcass)!;
        Assert.Contains(taken.Species, ground.Animals.Select(a => a.Animal));
        Assert.Equal(taken.Species.ToString(), carcass.Animal);
        Assert.False(Carcasses.IsButchered(carcass));
        Assert.Empty(carcass.Pending);
        Assert.True(carcass.Remaining[Resource.RawMeat] > 0);
        Assert.Equal(P, carcass.Cause?.Who);
        Assert.True(SmallGame.StockPct(w, tile) < 1);
    }

    [Fact]
    public void AStockLowered_ByOneHunter_IsLowerForTheNext()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        w.Minute += 100 * 1440L; // October: out of the breeding season, so nothing regrows between the catches
        var tile = w.Agent(P).Tile;
        HuntUntilACatch(w, Npc.Spawn(w, tile));
        double stock = SmallGame.StockPct(w, tile);
        Assert.True(stock < 1);
        double lowered = SmallGame.HuntForecast(w, w.Agent(P), 60).Kcal;
        var state = w.Tiles[tile];
        var left = state.SmallGame;
        state.SmallGame = null;
        Assert.True(lowered < SmallGame.HuntForecast(w, w.Agent(P), 60).Kcal, "the player's hunt here pays less for the NPC's catch");
        state.SmallGame = left;
        HuntUntilACatch(w, P);
        Assert.True(SmallGame.StockPct(w, tile) < stock, "the player's catch comes off what the NPC left");
    }

    [Fact]
    public void TheStock_RegrowsInTheBreedingSeason_AndNotOutsideIt()
    {
        // July is in the breeding season; October is not.
        foreach (var (startDay, regrows) in new[] { (0, true), (100, false) })
        {
            var w = HuntingGround(Species.Hare, 5 * 60, out _);
            w.Minute += startDay * 1440L;
            var tile = w.Agent(P).Tile;
            HuntUntilACatch(w, P);
            double after = SmallGame.StockPct(w, tile);
            w.Minute += 7 * 1440;
            if (regrows) Assert.True(SmallGame.StockPct(w, tile) > after, "a week of summer regrows it");
            else Assert.Equal(after, SmallGame.StockPct(w, tile), 9);
        }
    }

    [Fact]
    public void Hunting_IsRefusedInTheDark_AndAllowedByTorchlight()
    {
        var w = HuntingGround(Species.Hare, 0, out _);
        var refused = Sim.Refusal(w, new HuntSmallGame(P));
        Assert.Equal(Work.Dark, refused);
        Assert.Equal(new MissingState(Lack.Light), refused!.Missing);
        CarryATorch(w);
        Assert.Null(Sim.Refusal(w, new HuntSmallGame(P)));
    }

    [Fact]
    public void AtMidnight_NoGroundSquirrelIsTaken()
    {
        var w = HuntingGround(Species.GroundSquirrel, 0, out var ground);
        Assert.Contains(ground.Animals, a => a.Animal == Species.Hare); // something is about at night, so the night is not empty for want of game
        var taken = new List<Species>();
        for (int night = 0; night < 200 && taken.Count < 3; night++)
        {
            w.Minute = Clock(0) + night * 1440L;
            w.Tiles.GetValueOrDefault(w.Agent(P).Tile)?.SmallGame = null;
            CarryATorch(w);
            TestKit.TopUp(w.Agent(P).Body); // a hunter kept fed and rested, night after night
            var r = Sim.Step(w, new HuntSmallGame(P), 90);
            taken.AddRange(r.Events.OfType<SmallGameTaken>().Select(e => e.Species));
        }
        Assert.NotEmpty(taken);
        Assert.DoesNotContain(Species.GroundSquirrel, taken);
    }
    // ---- what the hunter learns ----

    static SmallGameSeen? Remembered(World w, TileId tile) => Memories.Of(w.Agent(P)).Places.GetValueOrDefault(tile)?.SmallGame;

    [Fact]
    public void AHunt_TeachesTheGroundsSmallGame_WithTheMinute_AndNothingBefore()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out var ground);
        var tile = w.Agent(P).Tile;
        Sim.Step(w, new Wait(P), 5);
        Assert.Null(Remembered(w, tile));
        Memories.Of(w.Agent(P)).Places.Remove(tile); // as at a game's start, before the first minute's receipt makes it
        long before = w.Minute;
        Sim.Step(w, new HuntSmallGame(P), 1);
        var seen = Remembered(w, tile) ?? throw new Xunit.Sdk.XunitException("a minute's hunt taught nothing");
        Assert.InRange(seen.Minute, before, w.Minute);
        Assert.Equal(ground.Density * SmallGame.StockPct(w, tile), seen.Density, 9);
    }

    [Fact]
    public void TheRememberedGround_HoldsAgainstADropMadeOutOfSight_UntilTheyHuntThereAgain()
    {
        var w = HuntingGround(Species.Hare, 12 * 60, out var ground);
        w.Minute += 100 * 1440L; // October, by day: nothing regrows
        var tile = w.Agent(P).Tile;
        Sim.Step(w, new HuntSmallGame(P), 1);
        var before = Remembered(w, tile)!.Value;
        string word = Pools.QualityWord(before.Density);
        var away = Map.Of(w).Camp;
        w.Agent(P).Tile = away;
        for (int i = 0; i < 25; i++) SmallGame.Take(w, tile, ground);
        Sim.Step(w, new Wait(P), 30);
        Assert.NotEqual(word, Pools.QualityWord(ground.Density * SmallGame.StockPct(w, tile)));
        Assert.Equal(before, Remembered(w, tile));
        w.Agent(P).Tile = tile;
        Sim.Step(w, new Wait(P), 5);
        Assert.Equal(before, Remembered(w, tile));
        Sim.Step(w, new HuntSmallGame(P), 1);
        Assert.Equal(ground.Density * SmallGame.StockPct(w, tile), Remembered(w, tile)!.Value.Density, 9);
    }

    // ---- the discoveries that waited on small game (#695) ----

    static readonly ForagePool Forage = new("forage", 1.0, Pools.MixedForest);

    static World WithPools(params PoolDef[] pools)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
        w.PoolCache = new() { [Map.Of(w).Camp] = pools };
        return w;
    }

    [Fact]
    public void ASmallGameFind_RaisesItsTilesDensity_IsFoundBySearching_AndOffersNothingToGather()
    {
        var plain = WithPools(Forage);
        var w = WithPools(Forage, new SmallGameFind("Game Trail", 1.5, 0.01));
        var camp = Map.Of(w).Camp;
        Assert.True(SmallGame.GroundAt(w, camp)!.Density > SmallGame.GroundAt(plain, camp)!.Density);

        var id = new PoolId(camp, 1);
        Assert.False(Pools.Knows(w, P, id));
        Sim.Step(w, new Gather(P, 0), 30);
        Assert.True(Pools.Knows(w, P, id));
        var listed = Assert.Single(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature == new LocationFeature(LocationFeatureKind.Pool, camp, 1));
        Assert.Empty(listed.Verbs);
        Assert.NotNull(Sim.Refusal(w, new Gather(P, 1)));
    }

    static readonly Terrain[] HotspotTerrains = [Terrain.Forest, Terrain.Clearing, Terrain.Plain, Terrain.Hills, Terrain.Rock];

    [Fact]
    public void TheFiveSmallGameDiscoveries_AreFinds_AndTheMarshsWaterfowlStillWaits()
    {
        var d = Content.Tables.Discoveries;
        foreach (var terrain in HotspotTerrains)
            Assert.Single(d.Terrains[terrain], x => x.Find is { } f && d.Finds[f].SmallGameFactor != null);
        Assert.Contains(d.Terrains[Terrain.Marsh], x => x.WaitsFor == "small game: marsh waterfowl");
        Assert.DoesNotContain(d.Terrains.Values.SelectMany(x => x), x => x.WaitsFor?.StartsWith("small game") == true && x.WaitsFor != "small game: marsh waterfowl");
    }

    [Fact]
    public void OnTheMap_EachTerrainsSmallGameFind_RaisesItsTile_AboveTheGroundsOwn()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var seen = new HashSet<Terrain>();
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                if (!Pools.At(w, t).OfType<SmallGameFind>().Any()) continue;
                Assert.True(SmallGame.GroundAt(w, t)!.Density > SmallGame.BaseAt(w.Seed, m, t)!.Density, $"{t}");
                seen.Add(m.TerrainAt(t));
            }
        Assert.Equal(HotspotTerrains.Order(), seen.Order());
    }

    [Fact]
    public void OnTheMap_EveryFrozenSmallGameFind_IsOfAKindInItsTilesMix()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        string name = Content.Tables.Discoveries.Finds["FrozenSmallGame"].Name;
        int found = 0;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                foreach (var f in Pools.At(w, t).OfType<CarcassFind>().Where(f => f.Name == name))
                {
                    Assert.Contains(SmallGame.BaseAt(w.Seed, m, t)!.Animals, a => a.Animal == f.Animal);
                    found++;
                }
            }
        Assert.True(found > 0);
    }

    [Fact]
    public void AFrozenSmallGameFind_IsOfAKindInTheTilesMix_NeverAHareWhereNoneIs()
    {
        var def = Content.Tables.Discoveries.Finds["FrozenSmallGame"];
        IReadOnlyList<SmallGameEntry> noHare = [new(Species.Ptarmigan, 0.5), new(Species.GroundSquirrel, 0.5)];
        var kinds = Enumerable.Range(0, 200).Select(i => Assert.IsType<CarcassFind>(Pools.Make(def, Rng.ForSystem(i, "frozen"), 1, noHare)).Animal).ToHashSet();
        Assert.Equal([Species.Ptarmigan, Species.GroundSquirrel], kinds.Order());
    }
}
