namespace Survival.Tests;

/// Water drawn or drunk from a still source can bring nausea; running water, melted snow and ice never do.
public class StagnantWaterTests
{
    static readonly AgentId P = AgentId.Player;

    static StockPool Source(bool stagnant) =>
        new("Pool", "Draw water", StockKind.Harvest, 1, [new StockItem(Resource.Water, 100, 1.0, 0.1)], 0, Stagnant: stagnant);

    /// The player at camp with a waterskin, a source to draw from beside them, on a day in the season given.
    static World AtASource(bool stagnant, bool iceSeason, out Inventory pack)
    {
        var w = MakeTests.Noon(out pack);
        while (Map.IsIceSeason(w.Minute) != iceSeason) w.Minute += 1440;
        (w.PoolCache ??= [])[Map.Of(w).Camp] = [Source(stagnant)];
        pack.Gear.Add(Items.Make("waterskin"));
        return w;
    }

    static double StagnantOf(Inventory pack) => Effects.Severity(Items.AmountEffectsOf(pack, Resource.Water), EffectKind.Stagnant);

    /// Drinks a litre from the pack this many times, thirsty and well each time; how many brought nausea on.
    static int SickDrinks(World w, Inventory pack, int drinks)
    {
        int sick = 0;
        var body = w.Agent(P).Body;
        var drawn = Items.AmountEffectsOf(pack, Resource.Water);
        for (int i = 0; i < drinks; i++)
        {
            Effects.Set(body, EffectKind.Nauseous, 0);
            body.HydrationMl = 1000;
            if (Items.Have(pack, Resource.Water) < 1) Items.Add(pack, Resource.Water, 1, drawn);
            Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P, 1), Work.DrinkMinutes).Stop);
            if (Effects.Has(body, EffectKind.Nauseous)) sick++;
        }
        return sick;
    }

    [Fact]
    public void WaterDrawnFromAStillSource_InTheWarmSeason_IsStagnant_AndMixesByWeight()
    {
        var w = AtASource(stagnant: true, iceSeason: false, out var pack);
        TestKit.Give(pack, Resource.Water, 1);
        Sim.Step(w, new Gather(P, 0), 1);
        Assert.Equal(2, Items.Have(pack, Resource.Water), 9);
        Assert.Equal(0.5, StagnantOf(pack), 9);
        Assert.Equal("2 L water, 50% stagnant", Names.Held(pack, Resource.Water));
    }

    [Fact]
    public void WaterDrawnAsIce_OrFromRunningWater_IsNotStagnant()
    {
        var w = AtASource(stagnant: true, iceSeason: true, out var pack);
        Sim.Step(w, new Gather(P, 0), 2);
        Assert.True(Items.Have(pack, Resource.Water) > 0);
        Assert.Equal(0, StagnantOf(pack));

        w = AtASource(stagnant: false, iceSeason: false, out pack);
        Sim.Step(w, new Gather(P, 0), 2);
        Assert.True(Items.Have(pack, Resource.Water) > 0);
        Assert.Equal(0, StagnantOf(pack));
    }

    [Fact]
    public void DrinkingStagnantWater_SometimesBringsNausea_AndCleanWaterNever()
    {
        var w = AtASource(stagnant: true, iceSeason: false, out var pack);
        Sim.Step(w, new Gather(P, 0), 4);
        Assert.Equal(1, StagnantOf(pack), 9);
        int sick = SickDrinks(w, pack, 200);
        Assert.InRange(sick, 5, 50); // about one litre in ten

        w = AtASource(stagnant: false, iceSeason: false, out pack);
        Sim.Step(w, new Gather(P, 0), 4);
        Assert.Equal(0, SickDrinks(w, pack, 200));
    }

    [Fact]
    public void ADrinksChance_RisesWithItsLitres_AndHowStagnantItIs()
    {
        double perLiter = Content.Tables.Effects[EffectKind.Nauseous].Nausea!.StagnantChancePerLiter;
        Assert.Equal(perLiter, Nausea.DrinkChance(1, 1), 9);
        Assert.Equal(1 - Math.Pow(1 - perLiter, 2), Nausea.DrinkChance(1, 2), 9);
        Assert.True(Nausea.DrinkChance(0.5, 1) < Nausea.DrinkChance(1, 1));
        Assert.Equal(0, Nausea.DrinkChance(0, 1));
    }

    [Fact]
    public void DrinkingFromTheRiver_OrTheFiresMeltedSnow_NeverBringsNausea()
    {
        var w = MakeTests.Noon(out _);
        while (Map.IsIceSeason(w.Minute)) w.Minute += 1440;
        var m = Map.Of(w);
        var body = w.Agent(P).Body;
        w.Agent(P).Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).First(m.BesideRiver);
        for (int i = 0; i < 200; i++)
        {
            body.HydrationMl = 1000;
            Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P, 1), Work.DrinkMinutes).Stop);
            Assert.False(Effects.Has(body, EffectKind.Nauseous));
        }

        w = MakeTests.Noon(out _);
        MakeTests.Burning(w);
        var pit = Fire.PitAt(w, Map.Of(w).Camp)!.Value;
        body = w.Agent(P).Body;
        for (int i = 0; i < 200; i++)
        {
            var ready = new Inventory();
            Items.Add(ready, Resource.Water, 1);
            w.Stations[pit] = new StationState { Ready = ready };
            body.HydrationMl = 1000;
            Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P, 1), Work.DrinkMinutes).Stop);
            Assert.False(Effects.Has(body, EffectKind.Nauseous));
        }
    }

    /// Drinks a litre where they stand, with nothing in the pack, this many times; how many brought nausea on.
    static int SickDrinksHere(World w, AgentId who, int drinks)
    {
        int sick = 0;
        var body = w.Agent(who).Body;
        for (int i = 0; i < drinks; i++)
        {
            Effects.Set(body, EffectKind.Nauseous, 0);
            body.HydrationMl = 1000;
            var r = Sim.Step(w, new Drink(who, 1), Work.DrinkMinutes);
            Assert.True(r.Stop == Work.Drank, $"{r}: {Sim.Refusal(w, new Drink(who, 1))?.Reason}");
            if (Effects.Has(body, EffectKind.Nauseous)) sick++;
        }
        return sick;
    }

    [Fact]
    public void DrinkingFromAStillSitesOpenWater_SometimesBringsNausea()
    {
        var w = MakeTests.Noon(out _);
        var m = Map.Of(w);
        w.Agent(P).Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.SiteAt(t)?.Water is { Stagnant: true } && !m.BesideRiver(t));
        while (Map.IsIceSeason(w.Minute)) w.Minute += 1440;
        Assert.InRange(SickDrinksHere(w, P, 200), 5, 50);
    }

    /// After two days' rain on the plain, the pond standing there is a puddle: still water.
    [Fact]
    public void DrinkingARainPuddle_SometimesBringsNausea()
    {
        var w = PlannerTests.Strip(sky: new WeatherSample(0, WeatherCondition.Rainy, 12, 0.1, 0.8, 0.8, WindDirection.North));
        Sim.Advance(w, 2 * 1440);
        var at = new TileId(20, 1);
        Assert.True(Ground.Underfoot(w, at).DrinkableWaterM >= Work.MinStandingWaterM, "no pond stood on the plain");
        var npc = w.Agent(Npc.Spawn(w, at));
        TestKit.Remove(Items.PackOf(npc)!, Resource.Water);
        Assert.InRange(SickDrinksHere(w, npc.Id, 200), 5, 50);
    }

    [Fact]
    public void HeatClearsStagnant_AndOnlyHeat()
    {
        HeldEffect[] stagnant = [new(EffectKind.Stagnant, 1, false)];
        Assert.Null(ItemEffects.MadeFrom(stagnant, Resource.Water, heated: true));
        Assert.Equal(stagnant, ItemEffects.MadeFrom(stagnant, Resource.Water, heated: false));
    }

    /// Which sources are still is content: the finds, the sites' water and stocks, and the ground's substrates say so.
    [Fact]
    public void WhichSourcesAreStagnant_IsContent()
    {
        var finds = Content.Tables.Discoveries;
        Assert.True(finds.Details["puddle"].Stagnant);
        Assert.True(finds.Details["forest_puddle"].Stagnant);
        Assert.True(finds.Finds["MarshWater"].Stagnant);
        Assert.False(finds.Finds["WaterSource"].Stagnant);
        Assert.False(finds.Finds["HiddenSpring"].Stagnant);
        Assert.False(finds.Finds["IceSource"].Stagnant);

        var waters = Content.Locations.SelectMany(l => l.All.OfType<SiteWater>()).ToList();
        Assert.Contains(waters, x => x.Name == "Beaver Pond" && x.Stagnant);
        Assert.Contains(waters, x => x.Name == "Rapids" && !x.Stagnant);
        Assert.Contains(waters, x => x.Name == "Spring" && !x.Stagnant);

        Assert.True(SubstrateProfile.For(Terrain.Marsh).Stagnant);
        Assert.False(SubstrateProfile.For(Terrain.Water).Stagnant);
    }
}
