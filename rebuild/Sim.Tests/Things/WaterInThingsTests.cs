namespace Survival.Tests;

/// Every thing's water by one rule: what it is made of and what it has soaked up, freezing alike in both.
public class WaterInThingsTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly StandingExposure Frost = new(0, 0, 0, Precipitation.None, 1);
    static readonly StandingExposure Rain = new(50, 0, 0, Precipitation.Rain, 1, FallingPct: 1);

    static ItemWater After(ItemWater water, StandingExposure e, int minutes, Resource r, double kg)
    {
        for (int m = 0; m < minutes; m++) water = Wetness.ItemNext(water, e, 1, r, kg);
        return water;
    }

    [Theory]
    [InlineData(Resource.Usnea)]
    [InlineData(Resource.Amadou)]
    [InlineData(Resource.Chaga)]
    [InlineData(Resource.SphagnumMoss)]
    [InlineData(Resource.PlantFiber)]
    [InlineData(Resource.Feather)]
    [InlineData(Resource.Tinder)]
    public void WhatSoaksUpWater_WetsInTheRain_AndFreezesOnceWet(Resource r)
    {
        double kg = Items.Resources[r].MinPieceKg;
        Assert.Equal(0, After(default, Frost, 24 * 60, r, kg).FrozenLevel);
        var wet = After(default, Rain, 60, r, kg);
        Assert.True(wet.WetLevel > 0.2, $"{wet}");
        Assert.Equal(1, After(wet, Frost, 60 * 6, r, kg).FrozenLevel);
    }

    [Theory]
    [InlineData(Resource.Stone)]
    [InlineData(Resource.Honey)]
    [InlineData(Resource.Tallow)]
    public void WhatHoldsNoWater_NeitherWetsNorFreezes(Resource r)
    {
        Assert.Equal(default, After(default, Rain, 60, r, 0.1));
        Assert.Equal(default, After(default, Frost, 24 * 60, r, 0.1));
    }

    [Fact]
    public void TheMoreWaterAThingHolds_TheSlowerItFreezes()
    {
        double Frozen(Resource r, double wet) => After(new(wet), Frost, 10, r, 0.1).FrozenLevel;
        Assert.True(Frozen(Resource.RawFat, 0) > Frozen(Resource.RawMeat, 0));
        Assert.True(Frozen(Resource.RawMeat, 0) > Frozen(Resource.Berries, 0));
        Assert.True(Frozen(Resource.PlantFiber, 0.5) > Frozen(Resource.SphagnumMoss, 0.5));
    }

    [Fact]
    public void AFrozenTea_TakesTheTimeAndHeatFrozenFoodDoes()
    {
        var w = MakeTests.Noon(out var pack, -18);
        Effects.Set(w.Agent(P).Body, EffectKind.Pain, 0.9);
        Items.AddPiece(pack, Resource.WillowBarkTea, 0.3, [new(EffectKind.Frozen, 1, false)]);
        int minutes = Work.DraughtMinutes + (int)Math.Ceiling(ItemEffects.Freezing.EatMinutesPerKg * 0.3);
        Assert.Equal(minutes, Work.DraughtMinutesFor(pack, Resource.WillowBarkTea));
        double kcal = w.Agent(P).Body.CaloriesKcal;
        Assert.Equal(minutes, Sim.Step(w, new UseRemedy(P, Resource.WillowBarkTea), 60).MinutesElapsed);
        Assert.True(kcal - w.Agent(P).Body.CaloriesKcal >= ItemEffects.Freezing.EatKcalPerKg * 0.3);
    }

    [Theory]
    [InlineData(Resource.DriedMeat)]
    [InlineData(Resource.CuredHide)]
    public void WhatDriesWhileFrozen_ComesOffTheRackThawed_WithNoWaterLeftToBeIce(Resource made)
    {
        Assert.Null(ItemEffects.MadeFrom([new(EffectKind.Frozen, 1, false)], made, heated: false));
        Assert.NotNull(ItemEffects.MadeFrom(Wetness.Effects(new(0.6, 1)), made, heated: false));
    }

    /// decisions/2026-12-22-anything-holding-water-freezes.md
    [Fact]
    public void CarriedWater_DoesNotFreezeYet() => Assert.Equal(default, After(default, Frost, 12 * 60, Resource.Water, 1));

    [Fact]
    public void Moss_FoundInAThawedBog_ComesUpWet_AndAStoneDoesNot()
    {
        var litter = new LitterWet(0.8, 0.5);
        var ground = new Surface();
        Assert.Equal(0.8, litter.Found(Resource.SphagnumMoss, 0.1, ground).WetLevel, 6);
        Assert.Equal(0, litter.Found(Resource.Berries, 0.1, ground).WetLevel);
        Assert.Equal(0.4, (litter with { MoistFrozenLevel = 0.4 }).Found(Resource.Berries, 0.1, ground).FrozenLevel, 6);
    }

    static World WithABlade(out Inventory pack, double stickWet, double stickFrozen = 0)
    {
        var w = MakeTests.Noon(out pack, -18);
        pack.Gear.Add(Items.Make("flint_knife"));
        Items.AddPiece(pack, Resource.Stick, 0.3, Wetness.Effects(new(stickWet, stickFrozen)));
        return w;
    }

    [Fact]
    public void ADampFrozenStick_ShavesToDryTinder()
    {
        var w = WithABlade(out var pack, 0.4, 1);
        int before = Items.Count(pack, Resource.Tinder);
        Sim.Step(w, new Make(P, "shaved_tinder"), Verbs.UntilDoneMinutes);
        var shaved = Items.PiecesOf(pack, Resource.Tinder).ToList();
        Assert.Equal(before + 2, shaved.Count);
        Assert.All(shaved, p => Assert.True(Wetness.TakesASpark(Wetness.WaterOf(p))));
        Assert.Equal(0, Items.Count(pack, Resource.Stick));
    }

    [Fact]
    public void ASoakedStick_IsWetToItsHeart_AndADrierOneIsShavedFirst()
    {
        var w = WithABlade(out var pack, 0.9);
        Assert.Equal("the stick is wet to its heart: let it dry", Sim.Refusal(w, new Make(P, "shaved_tinder"))?.Reason);
        Items.AddPiece(pack, Resource.Stick, 0.4);
        Assert.Null(Sim.Refusal(w, new Make(P, "shaved_tinder")));
    }
}
