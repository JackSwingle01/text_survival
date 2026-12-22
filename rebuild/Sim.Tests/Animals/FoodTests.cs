using Survival;
using Xunit;

/// Animals find food through the shared planner and starve from their bodies (spec 2026-11-22-animal-life,
/// "Grazing", "Cohesion and crowding", "Bodies"): driven through the world on PlannerTests' strip, read from
/// where animals went, what their bodies did and who died of what.
public class FoodTests
{
    static TileId T(int x, int y = 1) => new(x, y);

    static double KcalHeld(BodyState b) => b.CaloriesKcal + b.FatKg * Body.KcalPerKgFat + b.MuscleKg * Body.KcalPerKgMuscle;

    /// Grass and shrub, half an average tile's intake each, and berries on every tile of the strip: what grazers, browsers
    /// and bears eat. A caribou, eating both fields, has an average tile's intake.
    internal static World Pasture(params TileId[] water)
    {
        var w = PlannerTests.Strip(water: water);
        var pool = new ForagePool("pasture", 1.0, [new(Resource.Usnea, 1, 0.1, 0.2), new(Resource.Tinder, 1, 0.1, 0.2), new(Resource.Berries, 1, 0.1, 0.2)], HalfAndHalf);
        foreach (var t in w.PoolCache!.Keys.ToList()) w.PoolCache[t] = [pool];
        return w;
    }

    static readonly PastureShares HalfAndHalf = new(0.5, 0.5);

    static Agent Hungry(World w, Species species, TileId at)
    {
        var a = PlannerTests.Animal(w, species, at);
        a.Body.CaloriesKcal = 0;
        return a;
    }

    /// Sated, its fat at what its kind carries and its stomach full: food is None, as for a person, and it makes no plan for food
    /// at a priority; a snack is the idle tier's, at none.
    [Theory]
    [InlineData(Species.Caribou)]
    [InlineData(Species.Wolf)]
    [InlineData(Species.Bear)]
    public void ASatedAnimal_FoodIsNone_AndItPlansNoFood(Species species)
    {
        var w = Pasture();
        var a = PlannerTests.Animal(w, species, T(20));
        a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        a.Body.FatKg = a.Mind.FatUsedToKg(a.Body, a.Species) + 0.5; // its weight carries its fat: a little over the target it moves to
        Assert.Equal(Priority.None, Priorities.FoodPriority(a, seeingTo: false));
        Minds.Decide(w, a, []);
        Assert.Equal(Priority.None, a.Mind.LastDecision!.Ranked.Where(x => x.Goal == Goal.Food).Select(x => x.Priority).FirstOrDefault());
        Assert.False(a.Mind.Plan is { Goal.Kind: GoalKind.Food, Priority: > Priority.None }, $"{a.Mind.Plan}");
    }

    [Fact]
    public void AnAnimal_OnATileWithNothingItsDietEats_GetsNothingThere()
    {
        var w = PlannerTests.Strip();
        var caribou = Hungry(w, Species.Caribou, T(20));
        double held = KcalHeld(caribou.Body);
        Sim.Advance(w, 120);
        Assert.True(KcalHeld(caribou.Body) < held, $"kcal held {held:F0} -> {KcalHeld(caribou.Body):F0} on bare ground");
        Assert.Equal(0, caribou.Body.CaloriesKcal);
    }

    /// A hare is a herbivore: it browses shrub where that grows, and finds nothing on bare ground.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHare_Grazes_OnlyWhereWhatItGrazesGrows(bool pasture)
    {
        var w = pasture ? Pasture() : PlannerTests.Strip();
        var hare = Hungry(w, Species.Hare, T(20));
        Assert.Equal(Diet.Herbivore, Fauna.DietOf(Species.Hare));
        Assert.Equal(pasture, Fauna.GrazeHere(w, hare) != null);
        double most = 0; // a hare's few bites grow back within minutes
        for (int i = 0; i < 30; i++)
        {
            Sim.Advance(w, 1);
            most = Math.Max(most, Pools.GrazedLevel(w, new PoolId(T(20), 0), Survival.Pasture.Shrub));
        }
        Assert.Equal(pasture, hare.Body.CaloriesKcal > 0);
        Assert.Equal(pasture, most > 0);
        Assert.Equal(0, Pools.GrazedLevel(w, new PoolId(T(20), 0), Survival.Pasture.Grass));
    }

    static void GrazeDown(World w, TileId tile, double level)
    {
        foreach (var field in Enum.GetValues<Pasture>()) Pools.SetGrazed(w, new PoolId(tile, 0), field, level);
    }

    /// A forage table's pasture on a tile of density 1, on a strip with no other forage.
    static World TwoTables(TileId a, string tableA, TileId b, string tableB)
    {
        var w = PlannerTests.Strip();
        foreach (var t in w.PoolCache!.Keys.ToList()) w.PoolCache[t] = [];
        foreach (var (at, name) in new[] { (a, tableA), (b, tableB) })
        {
            var table = Content.Tables.Forage[name];
            w.PoolCache[at] = [new ForagePool("forage", 1.0, table.Items, table.Pasture)];
        }
        return w;
    }

    /// A herd over any tile's capacity, so each one's grazing is its rate x capacity / load: what it gets reads the capacity.
    static Agent Crowd(World w, Species species, TileId at, int count)
    {
        var first = Hungry(w, species, at);
        for (int i = 1; i < count; i++) Hungry(w, species, at);
        return first;
    }

    /// Ground of one density under open land's table and under forest's: a crowd of grass grazers gets more on the open
    /// one, a crowd of browsers more in the forest, each by the ratio of its field's pasture in the two tables.
    /// One crowd on one tile, its table swapped, so the bodies weighing on it are the same.
    [Theory]
    [InlineData(Species.Mammoth, 10, Survival.Pasture.Grass, "Open", "MixedForest")]
    [InlineData(Species.Megaloceros, 30, Survival.Pasture.Shrub, "MixedForest", "Open")]
    public void AGrazersCapacity_IsItsFieldsPasture_HigherWhereItsTableHoldsMore(Species species, int count, Pasture field, string richer, string poorer)
    {
        var w = TwoTables(T(10), richer, T(30), poorer);
        var crowd = Crowd(w, species, T(10), count);
        double onRicher = Fauna.GrazeHere(w, crowd)!.Value.PerMinute;
        w.PoolCache![T(10)] = w.PoolCache[T(30)];
        double onPoorer = Fauna.GrazeHere(w, crowd)!.Value.PerMinute;
        Assert.True(onRicher < SpeciesTable.Of(species).GrazeKcalPerMinute, $"{count} {species} are under the {richer} tile's capacity");
        Assert.True(onRicher > onPoorer, $"{species} gets {onRicher:F2} on {richer}, {onPoorer:F2} on {poorer}");
        Assert.Equal(Content.Tables.Forage[richer].Pasture[field] / Content.Tables.Forage[poorer].Pasture[field], onRicher / onPoorer, 9);
    }

    /// Mammoths grazing a forest tile's grass take it down, and a crowd of grass grazers there gets less; the shrub is
    /// untouched, and a crowd of browsers there gets what it did. A person's items there are not grazed.
    [Fact]
    public void GrazingGrass_LowersTheTilesGrassCapacity_AndLeavesItsShrub()
    {
        var w = TwoTables(T(20), "MixedForest", T(40), "Open");
        var mammoth = Crowd(w, Species.Mammoth, T(20), 10);
        var deer = Crowd(w, Species.Megaloceros, T(20), 30);
        double grassBefore = Fauna.GrazeHere(w, mammoth)!.Value.PerMinute, shrubBefore = Fauna.GrazeHere(w, deer)!.Value.PerMinute;
        var pool = new LocationFeature(LocationFeatureKind.Pool, T(20), 0);
        for (int i = 0; i < 600; i++) Fauna.FeedMinute(w, mammoth, pool, []);
        var id = new PoolId(T(20), 0);
        Assert.True(Pools.GrazedLevel(w, id, Survival.Pasture.Grass) > 0, "the grass was not grazed");
        Assert.Equal(0, Pools.GrazedLevel(w, id, Survival.Pasture.Shrub));
        Assert.All(Content.Tables.Forage["MixedForest"].Items, i => Assert.Equal(0, Pools.GrazedLevel(w, id, i.Resource)));
        Assert.True(Fauna.GrazeHere(w, mammoth)!.Value.PerMinute < grassBefore, "the grass grazers get what they did");
        Assert.Equal(shrubBefore, Fauna.GrazeHere(w, deer)!.Value.PerMinute, 9);
    }

    /// A grass grazer on a forest tile eats its grass as the world steps it: the meal's food names a forest item, but
    /// the gut and the grazing ask only what it grazes.
    [Fact]
    public void AGrassGrazer_OnAForestTile_GrazesItsGrass()
    {
        var w = TwoTables(T(20), "MixedForest", T(40), "Open");
        var bison = Hungry(w, Species.Bison, T(20));
        Sim.Advance(w, 30);
        Assert.True(bison.Body.CaloriesKcal > 0, "it never ate");
        Assert.True(Pools.GrazedLevel(w, new PoolId(bison.Tile, 0), Survival.Pasture.Grass) > 0);
    }

    /// A pair of hungry caribou on a pasture tile: grazed down, going on beats staying; fresh, staying does.
    [Theory]
    [InlineData(0.9, true)]
    [InlineData(0.0, false)]
    public void AHerd_LeavesATile_OnceItIsGrazedDown(double grazed, bool leaves)
    {
        var w = Pasture();
        GrazeDown(w, T(20), grazed);
        var herd = new[] { Hungry(w, Species.Caribou, T(20)), Hungry(w, Species.Caribou, T(20)) };
        bool left = false;
        for (int i = 0; i < 120; i++)
        {
            Sim.Advance(w, 1);
            left |= herd.All(a => a.Tile != T(20));
        }
        Assert.Equal(leaves, left);
        Assert.All(herd, a => Assert.True(a.Body.CaloriesKcal > 0, "it never ate"));
    }

    /// A pair of caribou grazing while food is only a Want, never planning for it: grazed down, the planner's weighing
    /// takes them onto fresh ground beside it; fresh, or thinned by less than the stay bias (Planner.StayFactor), it keeps them where they are (#397).
    [Theory]
    [InlineData(0.9, true)]
    [InlineData(0.1, false)]
    [InlineData(0.0, false)]
    public void AHerdGrazing_WhileFoodIsNoNeed_LeavesATile_OnceItIsGrazedDown(double grazed, bool leaves)
    {
        var w = Pasture();
        GrazeDown(w, T(20), grazed);
        var herd = new[] { PlannerTests.Animal(w, Species.Caribou, T(20)), PlannerTests.Animal(w, Species.Caribou, T(20)) };
        foreach (var a in herd) a.Body.CaloriesKcal = 0.4 * Body.CaloriesCapacityKcal(a.Body);
        bool left = false;
        for (int i = 0; i < 60; i++)
        {
            Sim.Advance(w, 1);
            Assert.All(herd, a => Assert.True(Priorities.FoodPriority(a, seeingTo: false) < Priority.Need, "food became a Need"));
            Assert.All(herd, a => Assert.True(a.Mind.Plan is null or { Priority: Priority.Want }, $"a plan above Want: {a.Mind.Plan}"));
            left |= herd.All(a => a.Tile != T(20));
        }
        Assert.Equal(leaves, left);
        Assert.True(herd[0].Tile == herd[1].Tile, $"the herd split: {herd[0].Tile} and {herd[1].Tile}");
    }

    /// An omnivore grazing while food is only a Want weighs its ground as a herbivore does: off berries grazed down, it moves on.
    [Theory]
    [InlineData(Species.Bear, 0.9, true)]
    [InlineData(Species.Fox, 0.9, true)]
    [InlineData(Species.Raven, 0.9, true)]
    [InlineData(Species.Fox, 0.0, false)]
    public void AnOmnivoreGrazing_WhileFoodIsNoNeed_LeavesATile_OnceItIsGrazedDown(Species species, double grazed, bool leaves)
    {
        var w = Pasture();
        Pools.SetGrazed(w, new PoolId(T(20), 0), Resource.Berries, grazed);
        var animal = PlannerTests.Animal(w, species, T(20));
        animal.Body.CaloriesKcal = 0.4 * Body.CaloriesCapacityKcal(animal.Body);
        bool left = false;
        for (int i = 0; i < 60; i++)
        {
            Sim.Advance(w, 1);
            Assert.True(Priorities.FoodPriority(animal, seeingTo: false) < Priority.Need, "food became a Need");
            Assert.True(animal.Mind.Plan is null or { Priority: Priority.Want or Priority.None }, $"a plan above Want: {animal.Mind.Plan}");
            left |= animal.Tile != T(20);
        }
        Assert.Equal(leaves, left);
    }

    /// Two caribou beside a lake on bare ground, one leaner: nothing to eat, so both starve from their bodies, the leaner first.
    [Fact]
    public void StarvingAnimals_DieFromTheirBodies_TheLeanestFirst()
    {
        var w = PlannerTests.Strip(water: [T(20, 2)]);
        Agent Lean(double muscleKg)
        {
            var a = Hungry(w, Species.Caribou, T(20));
            a.Body.MuscleKg = Body.LethalMuscleOfFreshPct * SpeciesTable.FreshMuscleKg(Species.Caribou, a.Body) + muscleKg;
            a.Body.FatKg = 0.01 * a.Body.WeightKg;
            return a;
        }
        var leaner = Lean(0.5);
        var other = Lean(1.5);
        var deaths = new List<AgentId>();
        for (int hour = 0; hour < 20 * 24 && deaths.Count < 2; hour++)
            deaths.AddRange(Sim.Advance(w, 60).OfType<Killed>().Select(k => k.Agent));
        Assert.Equal([leaner.Id, other.Id], deaths);
        var causes = w.Tiles.Values.SelectMany(t => t.Carcasses ?? []).Select(c => c.Cause?.What).ToList();
        Assert.Equal(["starvation", "starvation"], causes);
    }

    /// A hungry wolf goes to a carcass it can see; parched at it (Critical cuts into the meal), it goes to drink and comes back
    /// to its kill.
    [Fact]
    public void AWolf_GoesToACarcassItSees_AndComesBackToItAfterDrinking()
    {
        var w = PlannerTests.Strip(water: [T(4, 2)]);
        Combat.LeaveCarcass(w, T(12), Species.Caribou, SpeciesTable.Average(Species.Caribou), new Cause(null, "a test"));
        var wolf = Hungry(w, Species.Wolf, T(18));
        wolf.Body.FatKg *= 0.7;
        bool fed = false, drank = false, back = false, thirsty = false;
        for (int i = 0; i < 12 * 60; i++)
        {
            double kcal = wolf.Body.CaloriesKcal;
            Sim.Advance(w, 1);
            if (wolf.Body.CaloriesKcal > kcal && wolf.Tile == T(12)) { fed = true; back |= drank; }
            if (fed && !thirsty) (thirsty, wolf.Body.HydrationMl) = (true, (Priorities.WaterCriticalPct - 0.01) * Body.MaxHydrationMlOf(wolf.Body));
            if (fed && wolf.Tile.X <= 5) drank = true;
        }
        Assert.True(fed, "it never fed at the carcass");
        Assert.True(drank, "it never went to drink");
        Assert.True(back, "it never came back to its kill");
    }

    /// What a minute's grazing pays the animal where it stands, read from its body: kcal held after, less before, plus its burn.
    static double AteInAMinute(World w, Agent a)
    {
        double before = KcalHeld(a.Body), burn = Fauna.BurnKcalPerMinute(a.Body);
        Sim.Advance(w, 1);
        return KcalHeld(a.Body) - before + burn;
    }

    /// Five hungry caribou on a fresh tile that holds twenty: company below capacity costs nothing, so each eats its full rate.
    [Fact]
    public void FiveCaribou_OnAFreshTileForTwenty_AllEatAtTheFullRate()
    {
        var w = Pasture();
        var herd = Enumerable.Range(0, 5).Select(_ => Hungry(w, Species.Caribou, T(20))).ToList();
        double full = SpeciesTable.Of(Species.Caribou).GrazeKcalPerMinute;
        Assert.All(herd, a => Assert.Equal(full, Fauna.GrazeHere(w, a)!.Value.PerMinute, 9));
        double before = herd.Sum(a => KcalHeld(a.Body)), burn = herd.Sum(a => Fauna.BurnKcalPerMinute(a.Body));
        Sim.Advance(w, 1);
        Assert.All(herd, a => Assert.Equal(T(20), a.Tile));
        Assert.Equal(5 * full, herd.Sum(a => KcalHeld(a.Body)) - before + burn, 1);
    }

    /// Four mammoths and a caribou on one fresh tile: together they load it past its twenty caribou, and each loses the same
    /// share of its own rate, so a mammoth still eats about seven times what the caribou does (by intake, not by head).
    [Fact]
    public void MammothsAndACaribou_ShareATile_ByIntake_NotByHead()
    {
        var w = Pasture();
        foreach (var t in w.PoolCache!.Keys.Where(t => t != T(20)).ToList()) w.PoolCache[t] = []; // nowhere better to go
        w.PoolCache[T(20)] = [new ForagePool("grassland", 1.0, [new(Resource.Tinder, 1, 0.1, 0.2)], new PastureShares(1, 0))]; // grass, what both eat
        var mammoth = Hungry(w, Species.Mammoth, T(20));
        for (int i = 0; i < 3; i++) Hungry(w, Species.Mammoth, T(20));
        var caribou = Hungry(w, Species.Caribou, T(20));
        double m = Fauna.GrazeHere(w, mammoth)!.Value.PerMinute, c = Fauna.GrazeHere(w, caribou)!.Value.PerMinute;
        double mFull = SpeciesTable.Of(Species.Mammoth).GrazeKcalPerMinute, cFull = SpeciesTable.Of(Species.Caribou).GrazeKcalPerMinute;
        Assert.True(c < cFull, $"the caribou eats {c:F2}, its full rate: the tile is not over capacity");
        Assert.Equal(m / mFull, c / cFull, 9);
        Assert.Equal(m, AteInAMinute(w, mammoth), 2);
    }

    /// A mammoth and a caribou, each alone on fresh pasture: each kcal eaten grazes its tile down by the same amount, so the
    /// mammoth thins its tile by what it eats (about seven caribou's), not by its mass (about forty-five) (#83, 2026-11-24).
    [Fact]
    public void ATile_IsGrazedDown_ByWhatIsEaten_NotByTheEatersMass()
    {
        var w = Pasture();
        var mammoth = Hungry(w, Species.Mammoth, T(30));
        var caribou = Hungry(w, Species.Caribou, T(5));
        double mKcal = Fauna.GrazeHere(w, mammoth)!.Value.PerMinute, cKcal = Fauna.GrazeHere(w, caribou)!.Value.PerMinute;
        Sim.Advance(w, 1);
        Assert.Equal((T(30), T(5)), (mammoth.Tile, caribou.Tile));
        double Grazed(Agent a) => Fauna.Grazes(a.Species).Sum(r => Pools.GrazedLevel(w, new PoolId(a.Tile, 0), r));
        Assert.Equal(Grazed(mammoth) / mKcal, Grazed(caribou) / cKcal, 9);
        Assert.True(Grazed(mammoth) / Grazed(caribou) < 10, "the mammoth grazed its tile down by its mass");
    }

    /// A bear and a caribou, each alone on fresh pasture: an omnivore grazes its tile down by what it eats, as a herbivore
    /// does, with no faster stripping of its own (the old game's 5x diet multiplier, dropped).
    [Fact]
    public void AnOmnivore_GrazesATileDown_ByWhatItEats_AsAHerbivoreDoes()
    {
        var w = Pasture();
        var bear = Hungry(w, Species.Bear, T(30));
        var caribou = Hungry(w, Species.Caribou, T(5));
        double bKcal = Fauna.GrazeHere(w, bear)!.Value.PerMinute, cKcal = Fauna.GrazeHere(w, caribou)!.Value.PerMinute;
        Sim.Advance(w, 1);
        Assert.Equal((T(30), T(5)), (bear.Tile, caribou.Tile));
        double Grazed(Agent a) => Fauna.Grazes(a.Species).Sum(r => Pools.GrazedLevel(w, new PoolId(a.Tile, 0), r));
        Assert.True(Grazed(bear) > 0, "the bear grazed nothing");
        Assert.Equal(Grazed(bear) / bKcal, Grazed(caribou) / cKcal, 9);
    }

    /// A hungry caribou on bare ground between a near pasture with no kin and a farther one with kin on the tile beside it:
    /// kin within one tile spare it the cohesion cost, so it goes to the farther one (decision on #83, 2026-11-24).
    [Fact]
    public void ACaribou_NextToATileWithKin_PaysNoCohesionCostThere()
    {
        var w = PlannerTests.Strip();
        var pool = new ForagePool("pasture", 1.0, [new(Resource.Usnea, 1, 0.1, 0.2)], HalfAndHalf);
        w.PoolCache![T(13)] = [pool];
        w.PoolCache[T(18)] = [pool];
        foreach (var _ in Enumerable.Range(0, 2)) PlannerTests.Animal(w, Species.Caribou, T(18, 2)); // fed, on bare ground beside it
        var caribou = Hungry(w, Species.Caribou, T(10));
        Sim.Advance(w, 1);
        Assert.Equal(T(18), TestKit.PlanTarget(caribou));
    }
}
