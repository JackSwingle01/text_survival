namespace Survival.Tests;

/// Ported from text_survival.Tests/Environments/HeatSourceFeatureTests.cs, plus the world-level wiring.
public class FireTests
{
    const double AmbientF = 32.0;
    static readonly AgentId P = AgentId.Player;

    static FireState Lit(double kg = 0, Resource? fuel = null, PitType pit = PitType.Open)
    {
        var f = new FireState { Tile = new TileId(0, 0), Pit = pit };
        if (kg > 0 && fuel is Resource type) { Fire.AddFuel(f, type, kg); Fire.IgniteAll(f); }
        return f;
    }

    static List<WorldEvent> Burn(FireState f, int minutes)
    {
        var events = new List<WorldEvent>();
        for (int i = 1; i <= minutes; i++) Fire.Tick(f, new FireId(0), i, events, windLevel: 0);
        return events;
    }

    // ---- temperature ----

    [Fact]
    public void ColdFire_HasZeroTemperature() => Assert.Equal(0.0, Fire.TemperatureF(Lit()));

    [Fact]
    public void ActiveFire_HasRealisticTemperature()
    {
        var f = Lit(3.0, Resource.Stick);
        Burn(f, 15);
        double t = Fire.TemperatureF(f);
        Assert.InRange(t, 1, 999);
    }

    [Fact]
    public void Hardwood_BurnsHotterThanTinder()
    {
        var tinder = Lit(3.0, Resource.Tinder);
        var oak = Lit(4.0, Resource.Stick);
        Burn(oak, 10);
        Assert.True(Fire.AddFuel(oak, Resource.OakBranch, 5.0) > 0, "kindling fire should be hot enough for oak");
        Burn(tinder, 10);
        Burn(oak, 30);
        Assert.True(Fire.TemperatureF(oak) > Fire.TemperatureF(tinder));
    }

    [Fact]
    public void SmallFire_IsCoolerThanIdeal()
    {
        var small = Lit(0.5, Resource.Stick);
        var ideal = Lit(3.0, Resource.Stick);
        Burn(small, 15); Burn(ideal, 15);
        Assert.True(Fire.TemperatureF(small) < Fire.TemperatureF(ideal));
    }

    [Fact]
    public void LargeFire_IsHotterThanIdeal()
    {
        var ideal = Lit(3.0, Resource.Stick);
        var large = Lit(9.0, Resource.Stick);
        Burn(ideal, 15); Burn(large, 15);
        Assert.True(Fire.TemperatureF(large) > Fire.TemperatureF(ideal));
    }

    [Fact]
    public void LowFuel_IsCooler()
    {
        var full = Lit(6.0, Resource.Stick);
        var low = Lit(2.0, Resource.Stick);
        Burn(full, 15); Burn(low, 15);
        Assert.True(Fire.TemperatureF(low) < Fire.TemperatureF(full));
    }

    // ---- embers ----

    [Fact]
    public void FuelDepleted_TransitionsToEmbers()
    {
        var f = Lit(1.0, Resource.Tinder);
        var events = Burn(f, 25); // tinder 3kg/h x 0.9 small-fire factor: ~22 min
        Assert.False(Fire.IsActive(f));
        Assert.True(f.HasEmbers);
        Assert.Equal(0.0, Fire.BurningKg(f));
        Assert.Equal(FirePhase.Embers, Fire.Phase(f));
        Assert.IsType<FireBurnedToEmbers>(Assert.Single(events));
    }

    [Fact]
    public void Embers_AreCoolerThanActiveFire_ButWarm()
    {
        var f = Lit(3.0, Resource.Stick);
        Burn(f, 15);
        double active = Fire.TemperatureF(f);
        Burn(f, 110);
        Burn(f, 15);
        Assert.True(f.HasEmbers);
        Assert.InRange(Fire.TemperatureF(f), double.Epsilon, active - double.Epsilon);
    }

    [Fact]
    public void Embers_DecayThenDie_AndLeaveCharcoal()
    {
        var f = Lit(3.0, Resource.Stick);
        while (!f.HasEmbers) Burn(f, 1);
        double before = f.EmberHoursRemaining;
        Burn(f, 5);
        Assert.True(f.EmberHoursRemaining < before);

        var events = Burn(f, 30);
        Assert.False(f.HasEmbers);
        Assert.Equal(0.0, f.EmberHoursRemaining);
        Assert.Equal(FirePhase.Cold, Fire.Phase(f));
        Assert.IsType<FireDied>(Assert.Single(events));
        Assert.Equal(3.0 * 0.04, f.CharcoalKg, 2); // 4% of what burned
        Assert.Equal(f.CharcoalKg, Fire.CollectCharcoal(f));
        Assert.Equal(0.0, f.CharcoalKg);
    }

    [Fact]
    public void AddFuel_ToEmbers_Relights()
    {
        var f = Lit(1.0, Resource.Tinder);
        Burn(f, 25);
        Assert.True(f.HasEmbers);
        Fire.AddFuel(f, Resource.Stick, 2.0);
        Assert.True(Fire.IsActive(f));
        Assert.False(f.HasEmbers);
    }

    // ---- heat ----

    [Fact]
    public void ColdFire_GivesNoHeat() => Assert.Equal(0.0, Fire.HeatOutputF(Lit(), AmbientF));

    [Fact]
    public void ActiveFire_GivesHeat_AndBiggerGivesMore()
    {
        var small = Lit(1.0, Resource.Stick);
        var large = Lit(5.0, Resource.Stick);
        Burn(small, 15); Burn(large, 15);
        Assert.True(Fire.HeatOutputF(small, AmbientF) > 0);
        Assert.True(Fire.HeatOutputF(large, AmbientF) > Fire.HeatOutputF(small, AmbientF));
    }

    // ---- consumption ----

    [Fact]
    public void ConsumesFuelOverTime()
    {
        var f = Lit(3.0, Resource.Stick);
        double before = Fire.BurningKg(f);
        Burn(f, 30);
        Assert.InRange(Fire.BurningKg(f), double.Epsilon, before - double.Epsilon);
    }

    /// The forecast is kept while the fire burns untouched, and is what a fresh forecast says minute by minute.
    [Fact]
    public void BurnForecast_FollowsTheFiresOwnMinutes()
    {
        FireState Laid() { var f = Lit(2.0, Resource.Stick, PitType.Stone); Fire.AddFuel(f, Resource.OakBranch, 3); return f; }
        var kept = Laid();
        int before = Fire.MinutesItWillBurn(kept, windLevel: 0);
        Burn(kept, 90);
        var fresh = Laid();
        Burn(fresh, 90);
        Assert.Equal(before - 90, Fire.MinutesItWillBurn(kept, windLevel: 0));
        Assert.Equal(Fire.MinutesItWillBurn(fresh, windLevel: 0), Fire.MinutesItWillBurn(kept, windLevel: 0));
    }

    [Fact]
    public void BurnForecast_FuelPutOn_IsForecastAfresh()
    {
        var f = Lit(2.0, Resource.Stick);
        int before = Fire.MinutesItWillBurn(f, windLevel: 0);
        Fire.AddFuel(f, Resource.Stick, 1);
        Assert.True(Fire.MinutesItWillBurn(f, windLevel: 0) > before);
    }

    [Fact]
    public void StonePit_BurnsSlowerThanOpen()
    {
        var open = Lit(3.0, Resource.Stick);
        var stone = Lit(3.0, Resource.Stick, PitType.Stone);
        Burn(open, 30); Burn(stone, 30);
        Assert.True(Fire.BurningKg(stone) > Fire.BurningKg(open));
    }

    // ---- fuel gating ----

    [Fact]
    public void Hardwood_NeedsAHotFire()
    {
        var f = Lit(0.5, Resource.Tinder);
        Assert.False(Fire.CanAddFuel(f, Resource.OakBranch));
        Assert.Equal(0.0, Fire.AddFuel(f, Resource.OakBranch, 1.0));
        Assert.True(Fire.CanAddFuel(f, Resource.Stick));
    }

    [Fact]
    public void AddFuel_IsCappedByPitCapacity()
    {
        var f = Lit(10.0, Resource.Stick);
        Assert.Equal(2.0, Fire.AddFuel(f, Resource.Stick, 5.0), 6);
        Assert.False(Fire.CanAddFuel(f, Resource.Stick));
    }

    [Fact]
    public void UnburnedFuel_CatchesOverTime()
    {
        var f = Lit(2.0, Resource.Stick);
        Burn(f, 10);
        Fire.AddFuel(f, Resource.PineBranch, 3.0);
        Assert.Equal(FirePhase.Building, Fire.Phase(f));
        double unburned = Fire.UnburnedKg(f);
        Burn(f, 10);
        Assert.True(Fire.UnburnedKg(f) < unburned);
    }

    [Fact]
    public void StartChance_MatchesOldTable()
    {
        Assert.Equal(0.35 + 0.30, Fire.StartOdds(ToolType.HandDrill, Resource.BirchBark).TotalPct, 9); // birch bark +30% (#144)
        Assert.Equal(0.95, Fire.StartOdds(ToolType.FireStriker, Resource.BirchBark).TotalPct);
        Assert.Equal(0.05, Fire.StartOdds(ToolType.HandDrill, Resource.Tinder, dexterityPct: 0).TotalPct);
    }

    // ---- world wiring ----

    static World LitCamp(int seed = 1)
    {
        var world = TestWorlds.Bare(seed);
        TestKit.Supply(world);
        // Striker with birch bark is 95%; retry so the test never depends on one roll.
        for (int i = 0; i < 20 && Fire.PitAt(world, Map.Of(world).Camp) == null; i++)
            Sim.Step(world, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 1.0), 1);
        Assert.NotNull(Fire.PitAt(world, Map.Of(world).Camp));
        return world;
    }

    /// A strike's tinder is a whole piece: a pit with no room for one is refused, and one with room for no more keeps the kindling in the pack.
    [Fact]
    public void StartFire_KeepsTheKindlingAPitHasNoRoomFor_AndNeedsRoomForTheTinder()
    {
        var world = TestWorlds.Bare(1);
        TestKit.Supply(world);
        var pit = new FireState { Tile = Map.Of(world).Camp, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, Fire.MaxFuelKg(PitType.Open) - 0.06); // cold, and nearly full
        world.Fires[new FireId(world.NextFireId++)] = pit;
        var pack = Items.Pack(world, P);
        double kindling = Items.Have(pack, Resource.Stick), bark = 0;
        for (int i = 0; i < 20 && !Fire.IsActive(pit); i++)
        {
            bark = Items.Have(pack, Resource.BirchBark);
            Sim.Step(world, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 1.0), 1);
        }
        Assert.True(Fire.IsActive(pit));
        Assert.Equal(bark - 0.05, Items.Have(pack, Resource.BirchBark), 9);
        Assert.Equal(kindling, Items.Have(pack, Resource.Stick), 9);     // none of it fit
        var brim = new FireState { Tile = pit.Tile, Pit = PitType.Open };
        Fire.AddFuel(brim, Resource.Stick, Fire.MaxFuelKg(PitType.Open) - 0.03);
        world.Fires[world.Fires.Single().Key] = brim;
        Assert.Equal("the fire has no room for a whole curl of birch bark", Sim.Refusal(world, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 0))?.Reason);
    }

    [Fact]
    public void StartFire_ThenAddFuel_ThenTheFireWarmsTheTile()
    {
        var world = LitCamp();
        var r = Sim.Step(world, new AddFuel(P, Resource.Stick, 2.0), 15);
        Assert.Null(r.Reason);
        Assert.Contains(r.Events, e => e is FuelAdded { Fuel: Resource.Stick });
        Assert.True(TestKit.WarmthFor(world, P).PitHeatF > 0);
        Assert.True(Fire.HasLight(world, P));
        world.Agent(P).Tile = new TileId(0, 0);
        Assert.Equal(default, TestKit.WarmthFor(world, P));
    }

    [Fact]
    public void AddFuel_RefusesBoneOnASmallFire_AndNoFireAtAll()
    {
        var world = LitCamp();
        Assert.Equal("the fire is not hot enough for bone", Sim.Step(world, new AddFuel(P, Resource.Bone, 1), 1).Reason);
        var empty = TestWorlds.Bare(1);
        Assert.Equal("no fire here", Sim.Step(empty, new AddFuel(P, Resource.Stick, 1), 1).Reason);
    }

    [Fact]
    public void UnattendedFire_BurnsOutWhileNobodyIsNear_WithEventsInTheMinuteTheyHappen()
    {
        var world = LitCamp();
        var id = Fire.PitAt(world, Map.Of(world).Camp)!.Value;
        int burns = Fire.MinutesItWillBurn(world, world.Fires[id]);
        long lit = world.Minute;
        world.Agent(P).Tile = new TileId(0, 0); // walk away: nobody is near the fire

        var events = Sim.Step(world, new Wait(P), 180).Events;

        var embers = Assert.Single(events.OfType<FireBurnedToEmbers>());
        var died = Assert.Single(events.OfType<FireDied>());
        Assert.Equal(lit + burns, embers.Minute);
        Assert.True(embers.Minute < died.Minute && died.Minute < world.Minute);
        Assert.Equal(FirePhase.Cold, Fire.Phase(world.Fires[id]));
    }

    [Fact]
    public void WetFuel_DriesInTheForecast_AsInTheBurn()
    {
        var f = Lit(3.0, Resource.Stick);
        Burn(f, 10);
        Assert.True(Fire.AddFuel(f, Resource.OakBranch, 3.0, wetLevel: 0.8) > 0);
        int burns = Fire.MinutesItWillBurn(f, windLevel: 0);

        var embers = Assert.Single(Burn(f, burns + 60).OfType<FireBurnedToEmbers>());

        Assert.Equal(burns, embers.Minute);
    }

    [Fact]
    public void Torch_LightsFromFire_WarmsItsCarrier_AndBurnsOutInAnHour()
    {
        var world = LitCamp();
        Sim.Step(world, new AddFuel(P, Resource.Stick, 2.0), 5);
        Assert.Equal(0.0, TestKit.WarmthFor(world, P).TorchHeatF);
        Assert.Null(Sim.Step(world, new LightTorch(P), 1).Reason);
        // A fresh torch adds 5°F to its carrier only, not to the tile. (One minute burned since lighting.)
        Assert.Equal(3.0 + 2.0 * 59 / 60, TestKit.WarmthFor(world, P).TorchHeatF, 6);

        world.Agent(P).Tile = new TileId(0, 0);
        Assert.True(Fire.HasLight(world, P));
        var r = Sim.Step(world, new Wait(P), 61);
        Assert.Contains(r.Events, e => e is FireDied);
        Assert.False(Fire.HasLight(world, P));
        Assert.DoesNotContain(world.Fires.Values, f => f.CarriedBy == P);
        Assert.Equal("no flame to light a torch from", Sim.Step(world, new LightTorch(P), 1).Reason);
    }

    /// A resin torch is its own kind and burns about twice as long; it gives a torch's heat, fading over its last hour.
    [Fact]
    public void AResinTorch_BurnsTwiceAsLongAsATorch()
    {
        var world = LitCamp();
        Sim.Step(world, new AddFuel(P, Resource.Stick, 2.0), 5);
        var pack = Items.Pack(world, P);
        pack.Gear.RemoveAll(g => g.Kind == "torch");
        pack.Gear.Add(Items.Make("resin_torch"));
        Assert.Null(Sim.Step(world, new LightTorch(P), 1).Reason);
        Assert.DoesNotContain(pack.Gear, g => g.Kind == "resin_torch");
        Assert.Equal(5.0, TestKit.WarmthFor(world, P).TorchHeatF, 6);

        world.Agent(P).Tile = new TileId(0, 0);
        Assert.DoesNotContain(Sim.Step(world, new Wait(P), 61).Events, e => e is FireDied);
        Assert.True(Fire.HasLight(world, P));
        Assert.Equal(3.0 + 2.0 * 58 / 60, TestKit.WarmthFor(world, P).TorchHeatF, 6); // 58 minutes left of 120
        Assert.Contains(Sim.Step(world, new Wait(P), 60).Events, e => e is FireDied);
        Assert.False(Fire.HasLight(world, P));
    }

    [Fact]
    public void FireState_SurvivesSaveRoundTrip_AndIsDeterministic()
    {
        static string Play()
        {
            var world = LitCamp(9);
            Sim.Step(world, new AddFuel(P, Resource.Stick, 3.0), 20);
            Sim.Step(world, new AddFuel(P, Resource.PineBranch, 2.0), 30);
            Sim.Step(world, new LightTorch(P), 10);
            return Save.ToJson(world);
        }
        string json = Play();
        Assert.Equal(json, Play());
        Assert.Equal(json, Save.ToJson(TestWorlds.Load(json)));
    }
}
