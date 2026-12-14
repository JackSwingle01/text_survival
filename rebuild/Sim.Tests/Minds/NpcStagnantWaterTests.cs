using Survival;
using Survival.Tests;
using Xunit.Abstractions;
using static TestKit;

/// A person leaves Stagnant water alone until its water is at Nausea.StagnantDrunkFrom, as a cook leaves raw meat for the
/// fire until its food is at eatenRawFrom: it goes for fresh water, and never stocks camp from a still source.
public class NpcStagnantWaterTests(ITestOutputHelper output)
{
    static Agent Alone(World w, TileId at)
    {
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, at));
        ClearResources(npc.Mind.Pack);
        return npc;
    }

    static void Thirst(Agent npc, Priority want) =>
        npc.Body.HydrationMl = Body.MaxHydrationMl * (want == Priority.Critical ? Priorities.WaterCriticalPct - 0.05 : Priorities.WaterNeedPct - 0.1);

    static void StagnantWater(Inventory pack, double liters) =>
        Items.Add(pack, Resource.Water, liters, [new HeldEffect(EffectKind.Stagnant, 1, false)]);

    static TileId StillSite(World w)
    {
        var m = Map.Of(w);
        return Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.SiteAt(t)?.Water is { Stagnant: true } && !m.BesideRiver(t));
    }

    static World Summer()
    {
        var w = MakeTests.Noon(out _);
        while (Map.IsIceSeason(w.Minute)) w.Minute += 1440;
        return w;
    }

    [Theory]
    [InlineData(Priority.Need, false)]
    [InlineData(Priority.Critical, true)]
    public void StagnantWaterInThePack_IsDrunkOnlyAtCritical(Priority thirst, bool drinks)
    {
        var w = Summer();
        var npc = Alone(w, Map.Of(w).Camp);
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 2);
        Thirst(npc, thirst);
        Observe(w, npc);

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.Equal(drinks, first is Drink);
    }

    [Theory]
    [InlineData(Priority.Need, false)]
    [InlineData(Priority.Critical, true)]
    public void AtAStillSitesWater_ItDrinksThereOnlyAtCritical(Priority thirst, bool drinks)
    {
        var w = Summer();
        var npc = Alone(w, StillSite(w));
        Thirst(npc, thirst);
        Observe(w, npc);

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.Equal(drinks, first is Drink);
    }

    /// Thirsty a step from a still site's water it has seen: at Need it plans its drink elsewhere, at Critical there.
    [Theory]
    [InlineData(Priority.Need, false)]
    [InlineData(Priority.Critical, true)]
    public void ItPlansADrinkAtStillWaterOnlyAtCritical(Priority thirst, bool there)
    {
        var w = Summer();
        var m = Map.Of(w);
        var still = StillSite(w);
        var beside = MapGen.Neighbors(still).First(n => m.InBounds(n) && m.TerrainAt(n).IsPassable() && !Work.HasOpenWater(w, n)
            && Ground.Underfoot(w, n).DrinkableWaterM < Work.MinStandingWaterM);
        var npc = Alone(w, beside);
        Thirst(npc, thirst);
        Observe(w, npc);
        Assert.True(Memory.Of(npc).OpenWater(w, still), "it has not seen the still water");

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.Equal(there, npc.Mind.Steps.Any(s => s.Verb == StepVerb.Drink && s.At == still));
    }

    /// Stocking camp with a waterskin, a pool at camp and the fire fed for days: it draws from a fresh pool, never from a still one.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void StockingCamp_ItDrawsOnlyFromAFreshPool(bool stagnant, bool draws)
    {
        var w = Summer();
        var camp = Map.Of(w).Camp;
        (w.PoolCache ??= [])[camp] = [new StockPool("Pool", "Draw water", StockKind.Harvest, 1, [new StockItem(Resource.Water, 100, 1.0, 0.1)], 0, Stagnant: stagnant)];
        MakeTests.Burning(w, birchKg: 200);
        for (int i = 0; i < 100; i++) Items.AddPiece(Items.PileAt(w, camp), Resource.BirchFirewood, 2);
        TestKit.Give(Items.PileAt(w, camp), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 1);
        var npc = Alone(w, camp);
        TestKit.TopUp(npc.Body); // fed, and the food store full: the water store is its one Want
        MindOf(npc).TargetFatKg = npc.Body.FatKg;
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        Observe(w, npc);

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.Equal(draws, first is Gather { Pool: 0 });
    }

    /// Stocking camp from a fresh pool with Stagnant water in the skin: it leaves the pool, since the fill would turn Stagnant
    /// and could never go on the camp's water.
    [Fact]
    public void StockingCamp_ItFillsNoSkinHoldingStagnantWater()
    {
        var w = Summer();
        var camp = Map.Of(w).Camp;
        (w.PoolCache ??= [])[camp] = [new StockPool("Pool", "Draw water", StockKind.Harvest, 1, [new StockItem(Resource.Water, 100, 1.0, 0.1)], 0)];
        MakeTests.Burning(w, birchKg: 200);
        for (int i = 0; i < 100; i++) Items.AddPiece(Items.PileAt(w, camp), Resource.BirchFirewood, 2);
        var npc = Alone(w, camp);
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 0.5);
        Observe(w, npc);

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.False(first is Gather { Pool: 0 });
    }

    /// Beside the river with Stagnant water in the pack, a drink takes the river's and leaves the pack's.
    [Fact]
    public void ADrinkTakesFreshWaterHere_OverStagnantWaterCarried()
    {
        var w = Summer();
        var m = Map.Of(w);
        var npc = Alone(w, Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).First(m.BesideRiver));
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 2);
        Thirst(npc, Priority.Need);
        Assert.Equal(0, Work.DrinkStagnant(w, npc, npc.Mind.Pack));

        Assert.Equal(Work.Drank, Sim.Step(w, new Drink(npc.Id, 1), Work.DrinkMinutes).Stop);
        Assert.Equal(2, Items.Have(npc.Mind.Pack, Resource.Water), 9);
    }
    /// At a fire with melted snow waiting and Stagnant water in the pack, at Need: the drink takes the fire's water and leaves the pack's.
    [Fact]
    public void ADrinkTakesTheFiresMeltedWater_OverStagnantWaterCarried()
    {
        var w = MakeTests.Noon(out _, tempC: -5);
        var camp = Map.Of(w).Camp;
        Assert.False(Work.CanDrinkHere(w, camp));
        MakeTests.Burning(w);
        var pit = Fire.PitAt(w, camp)!.Value;
        var ready = new Inventory();
        Items.Add(ready, Resource.Water, 3);
        w.Stations[pit] = new StationState { Ready = ready };
        var npc = Alone(w, camp);
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 2);
        Thirst(npc, Priority.Need);
        Observe(w, npc);

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.IsType<Drink>(first);
        Assert.Equal(Work.Drank, Sim.Step(w, first, Work.DrinkMinutes).Stop);
        Assert.Equal(2, Items.Have(npc.Mind.Pack, Resource.Water), 9);
        Assert.True(Items.Have(w.Stations[pit].Ready, Resource.Water) < 3);
    }

    /// At Need with snow, a fire and Stagnant water in the pack: it melts snow and drinks the melt, never mixing the melt with
    /// Stagnant water in the pack, and drinks well before its thirst reaches Critical.
    [Fact]
    public void WithStagnantWaterCarried_ItMeltsSnowAndDrinksTheMelt()
    {
        var w = MakeTests.Noon(out _, tempC: -5);
        var camp = Map.Of(w).Camp;
        Assert.False(Work.CanDrinkHere(w, camp));
        TestKit.SnowOn(w, camp);
        MakeTests.Burning(w, birchKg: 6);
        var npc = Alone(w, camp);
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 2);
        Thirst(npc, Priority.Need);

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 90);
        output.WriteLine(string.Join("\n", log.Where(e => e is Drank or TransformationFinished or Moved or PickedUp or PutOnPile)));
        Assert.Contains(log.OfType<Drank>(), e => e.Who == npc.Id);
        Assert.True(npc.Body.HydrationMl > Body.MaxHydrationMl * Priorities.WaterCriticalPct);
        double stagnant = Effects.Severity(Items.AmountEffectsOf(npc.Mind.Pack, Resource.Water), EffectKind.Stagnant);
        Assert.True(stagnant == 0 || stagnant == 1 && Items.Have(npc.Mind.Pack, Resource.Water) <= 2 + 1e-9, $"melted water went into the Stagnant pack: {stagnant}");
    }

    /// At camp with its thirst met and the camp short of water, stocking camp: the Stagnant water it carries stays in the pack,
    /// and the camp's water is never made Stagnant by it.
    [Fact]
    public void StockingCamp_ItNeverUnloadsStagnantWaterOntoTheCampsWater()
    {
        var w = Summer();
        var camp = Map.Of(w).Camp;
        var pile = Items.PileAt(w, camp);
        Items.Add(pile, Resource.Water, 0.5);
        var npc = Alone(w, camp);
        npc.Mind.Pack.Gear.Add(Items.Make("waterskin"));
        StagnantWater(npc.Mind.Pack, 2);
        Observe(w, npc);
        Assert.True(Items.Have(pile, Resource.Water) < Npc.WaterStockL, "the camp is not short of water");

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 60);
        output.WriteLine(string.Join("\n", log.Where(e => e is Drank or Moved or PickedUp or PutOnPile)));
        Assert.Equal(0, Effects.Severity(Items.AmountEffectsOf(pile, Resource.Water), EffectKind.Stagnant), 9);
        Assert.Equal(0.5, Items.Have(pile, Resource.Water), 9);
        Assert.Equal(2, Items.Have(npc.Mind.Pack, Resource.Water), 9);
        Assert.Equal(1, Effects.Severity(Items.AmountEffectsOf(npc.Mind.Pack, Resource.Water), EffectKind.Stagnant), 9);
    }
}
