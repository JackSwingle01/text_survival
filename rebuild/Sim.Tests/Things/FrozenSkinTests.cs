namespace Survival.Tests;

/// Carried water freezes as food does; what is liquid is drunk, poured and washed with first, and only its ice costs.
public class FrozenSkinTests
{
    static readonly AgentId P = AgentId.Player;

    static World With(double liters, double frozen, out Inventory pack, double tempC = -18)
    {
        var w = MakeTests.Noon(out pack, tempC);
        pack.Amounts.Remove(Resource.Water);
        while (Items.WaterCapacityL(pack) < 4) pack.Gear.Add(Items.Make("waterskin"));
        Items.Add(pack, Resource.Water, liters, frozen > 0 ? [new(EffectKind.Frozen, frozen, false)] : null);
        w.Agent(P).Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        return w;
    }

    static double Frozen(Inventory inv) => Effects.Severity(Items.AmountEffectsOf(inv, Resource.Water), EffectKind.Frozen);

    static double HoursToFreeze(double liters, double airF)
    {
        var e = new StandingExposure(airF, 0, 0, Precipitation.None, 1);
        int minutes = 0;
        for (var water = default(ItemWater); water.FrozenLevel < 1; minutes++) water = Wetness.ItemNext(water, e, 1, Resource.Water, liters);
        return minutes / 60.0;
    }

    [Theory]
    [InlineData(1, 20, 6)]
    [InlineData(4, 20, 15)]
    [InlineData(1, 8, 3)]
    [InlineData(4, 8, 7.6)]
    public void AFullSkin_HoldsOutLongerThanALitre(double liters, double airF, double hours) =>
        Assert.InRange(HoursToFreeze(liters, airF), hours * 0.95, hours * 1.05);

    [Fact]
    public void InTheCold_ThePacksWaterFreezes_AndBesideAFireItThaws()
    {
        var w = With(1, 0, out var pack);
        Sim.Advance(w, 60);
        double frozen = Frozen(pack);
        Assert.InRange(frozen, 0.1, 0.9);
        var pit = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 3);
        Fire.AddFuel(pit, Resource.PineBranch, 6);
        Fire.IgniteAll(pit);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Sim.Step(w, new Wait(P), 90);
        Assert.True(Frozen(pack) < frozen, $"{Frozen(pack)} from {frozen}");
    }

    [Fact]
    public void WhatIsLiquid_IsDrunkFirst_AndOnlyTheIceCostsTimeAndHeat()
    {
        var w = With(1, 0.6, out var pack, tempC: 0);
        var body = w.Agent(P).Body;
        var first = Sim.Step(w, new Drink(P), 60);
        Assert.Equal(0.4, first.Events.OfType<Drank>().Single().Liters, 3);
        Assert.Equal(Work.DrinkMinutes, first.MinutesElapsed);
        Assert.InRange(Frozen(pack), 0.98, 1);

        double kcal = body.CaloriesKcal;
        int forecast = Work.DrinkMinutesFor(w, w.Agent(P), new Drink(P));
        Assert.Equal(forecast, Verbs.At(w, P).Tile.Single(v => v.Activity is Drink).Minutes);
        var ice = Sim.Step(w, new Drink(P), 60);
        Assert.Equal(0.6, ice.Events.OfType<Drank>().Single().Liters, 3);
        Assert.Equal(forecast, ice.MinutesElapsed);
        Assert.InRange(forecast, Work.DrinkMinutes + 11, Work.DrinkMinutes + 12);
        Assert.True(kcal - body.CaloriesKcal >= ItemEffects.Freezing.EatKcalPerKg * 0.58);
    }

    [Fact]
    public void ASkinOfIce_IsNotWashedWithOrPouredOut_ButCanBeDrunk()
    {
        var w = With(1, 1, out _);
        Assert.Equal(Work.WaterFrozen, Sim.Refusal(w, new Wash(P))?.Reason);
        Assert.Equal(Work.WaterFrozen, Sim.Refusal(w, new PourOut(P, 1))?.Reason);
        Assert.Null(Sim.Refusal(w, new Drink(P)));
    }

    [Fact]
    public void PouringOut_LeavesTheIce()
    {
        var w = With(2, 0.25, out var pack);
        Sim.Step(w, new PourOut(P, 2), 1);
        Assert.Equal(0.5, Items.Have(pack, Resource.Water), 2);
        Assert.InRange(Frozen(pack), 0.99, 1);
    }

    [Fact]
    public void WaterPouredOnIce_IsAsFrozenAsTheTwoMixed()
    {
        With(1, 1, out var pack);
        Items.Add(pack, Resource.Water, 3);
        Assert.Equal(0.25, Frozen(pack), 6);
    }

    [Fact]
    public void WithASkinOfIce_TheOpenWaterHereIsDrunk()
    {
        var w = With(1, 1, out var pack);
        var m = Map.Of(w);
        w.Agent(P).Tile = Enumerable.Range(0, m.Width * m.Height).Select(i => new TileId(i % m.Width, i / m.Width)).First(t => Work.HasOpenWater(w, t));
        Assert.Equal(Work.DrinksFrom.Here, Work.DrinkTakes(w, w.Agent(P), pack, 1)?.From);
        pack.Amounts.Remove(Resource.Water);
        pack.AmountEffects = null;
        Items.Add(pack, Resource.Water, 1);
        Assert.Equal(Work.DrinksFrom.Pack, Work.DrinkTakes(w, w.Agent(P), pack, 1)?.From);
    }

    [Fact]
    public void MeltLeftAtADeadFire_Freezes()
    {
        var w = With(1, 0, out _);
        var id = new FireId(w.NextFireId++);
        w.Fires[id] = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open };
        var s = w.Stations[id] = new StationState();
        Items.Add(s.Ready, Resource.Water, 1);
        Sim.Advance(w, 60);
        Assert.True(Frozen(s.Ready) > 0.1);
    }
}
