namespace Survival.Tests;

/// Anything that holds water freezes by the rule food does: wood, tinder and hides, by how wet they are.
public class FrozenWaterTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly StandingExposure Frost = new(0, 0, 0, Precipitation.None, 1);
    static readonly StandingExposure Mild = Frost with { AirF = 50 };
    static readonly StandingExposure ByAFire = Frost with { AirF = 20, FireHeatF = 60, AirHeatF = 8 };

    static ItemWater After(ItemWater water, StandingExposure e, int minutes, Resource r = Resource.Stick, double kg = 0.3)
    {
        for (int m = 0; m < minutes; m++) water = Wetness.ItemNext(water, e, 1, r, kg);
        return water;
    }

    static HeldEffect[] Held(double wet, double frozen) => Wetness.HeldEffectsOf(new ItemWater(wet, frozen))!;

    [Fact]
    public void WetWood_FreezesInTheCold_AndThawsInTheWarm_ALogSlowerThanAStick()
    {
        var stick = After(new(0.6), Frost, 30);
        var log = After(new(0.6), Frost, 30, Resource.PineBranch, 2.5);
        Assert.True(stick.FrozenLevel > log.FrozenLevel && log.FrozenLevel > 0, $"{stick} {log}");
        Assert.Equal(1, After(new(0.6), Frost, 24 * 60).FrozenLevel);
        Assert.Equal(0, After(new(0.6, 1), Mild, 6 * 60).FrozenLevel);
    }

    [Fact]
    public void ADryThing_HoldsNothingToFreeze() => Assert.Equal(0, After(new(0.05), Frost, 24 * 60).FrozenLevel);

    [Fact]
    public void FrozenWood_InMildAir_DriesLate_ForItThawsFirst()
    {
        var thawed = After(new(0.8), Mild, 60);
        var frozen = After(new(0.8, 1), Mild, 60);
        Assert.True(frozen.WetLevel > thawed.WetLevel, $"{frozen} {thawed}");
    }

    [Fact]
    public void AFiresOwnHeat_ThawsWhatIsBesideIt_ThoughTheAirIsBelowFreezing() =>
        Assert.Equal(0, After(new(0.3, 1), ByAFire, 3 * 60).FrozenLevel);

    [Fact]
    public void FrozenWood_GoesOnAFireAsWetterWood_ByTheHeatItsMeltingTakes()
    {
        Assert.Equal(0.5, Wetness.FuelLevel(new(0.5)));
        Assert.Equal(0.5 * (1 + ItemEffects.Freezing.MeltHeatPct), Wetness.FuelLevel(new(0.5, 1)), 9);
        Assert.Equal(0, Wetness.FuelLevel(default));
    }

    [Fact]
    public void DampTinder_TakesASpark_UntilItFreezes()
    {
        var w = MakeTests.Noon(out var pack, -18);
        pack.Gear.Add(Items.Make("fire_striker"));
        Items.AddKg(pack, Resource.Tinder, 0.2, Held(0.25, 0));
        var strike = new StartFire(P, ToolType.FireStriker, Resource.Tinder, Verbs.TinderKg, 0);
        Assert.Null(Sim.Refusal(w, strike));
        Sim.Advance(w, 60);
        Assert.Equal("the tinder is frozen: thaw it or dry it", Sim.Refusal(w, strike)?.Reason);
    }

    [Fact]
    public void WhatIsForagedInAFrost_IsAsFrozenAsTheGroundItLayOn()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        var found = Enumerable.Range(0, 8).Select(day => { w.Minute = 150 * 1440 + day * 1440; return Ground.FoundWater(w, camp, Resource.Stick, 0.3); }).ToList();
        Assert.Contains(found, f => f.FrozenLevel == 1);
        Assert.All(found, f => Assert.True(f.FrozenLevel == 0 || ItemEffects.Freezes(Resource.Stick, f.WetLevel), $"{f}"));
    }

    [Fact]
    public void BerriesForagedInAFrost_ComeUpFrozen_AndInTheSummerWarmDoNot()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        double At(int day) { w.Minute = day * 1440; return Ground.FoundWater(w, camp, Resource.Berries, 0.3).FrozenLevel; }
        Assert.Contains(Enumerable.Range(0, 5).Select(At), f => f == 0);
        Assert.Contains(Enumerable.Range(150, 5).Select(At), f => f == 1);
    }

    [Fact]
    public void Berries_Freeze_AndCostTheTimeAndHeatFrozenFoodDoes()
    {
        var w = MakeTests.Noon(out var pack, -18);
        TestKit.Give(pack, Resource.Berries, 0.3);
        Sim.Advance(w, 3 * 60);
        Assert.Equal(0.3, ItemEffects.FrozenKg(pack, Resource.Berries), 6);
    }

    [Fact]
    public void AFrozenHide_CannotBeScraped_ThoughItIsDryEnough()
    {
        var w = MakeTests.Noon(out var pack, -18);
        pack.Gear.Add(Items.Make("flint_knife"));
        Items.AddPiece(pack, Resource.Hide, 1.5, Held(0.15, 1));
        Assert.Equal("the hide is frozen stiff: thaw it", Sim.Refusal(w, new Make(P, "scrape_hide"))?.Reason);
        TestKit.ClearResources(pack);
        Items.AddPiece(pack, Resource.Hide, 1.5, Held(0.15, 0));
        Assert.Null(Sim.Refusal(w, new Make(P, "scrape_hide")));
    }
}
