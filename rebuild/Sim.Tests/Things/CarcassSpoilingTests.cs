namespace Survival.Tests;

/// A carcass rots by the meat's own rule, stepped every world minute (#430; spec 2026-11-30-item-effects.md, "Stepping",
/// "Spoiling"): its Spoiling and its staging hours follow the reference model of the lazy clock it replaced (CarcassRot).
public class CarcassSpoilingTests
{
    static readonly AgentId P = AgentId.Player;

    static double F(double c) => c * 9 / 5 + 32;

    /// The camp's shelter, which a carcass lying in it is under.
    static double Insulation(World w, TileId tile) => Shelters.CoverNow(w, tile, stationary: true).InsulationLevel;

    static Carcass Hare(World w) =>
        Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);

    /// Each of the air's bands: hard frost, frost, below freezing (each freezing it, which holds the rot), a thaw, warm.
    [Theory, InlineData(-25), InlineData(-12), InlineData(-5), InlineData(5), InlineData(15)]
    public void UnderSteadyAir_ACarcasssSpoilingAndHours_AreTheReferenceCurve(double tempC)
    {
        var w = KillChainTests.Bare(tempC);
        var c = KillChainTests.Caribou(w, Map.Of(w).Camp);
        const int Hours = 30;
        double expected = CarcassRot.SteadyHours(F(tempC), Carcasses.TotalRemainingKg(c), Hours, Insulation(w, Map.Of(w).Camp));
        Sim.Advance(w, Hours * 60);
        // By day the sun holds its freezing back a little, so it rots a little longer than in that air alone.
        Assert.InRange(c.EffectiveHours, expected - 1e-6, tempC < 0 ? expected * 1.04 : expected + 1e-6);
        Assert.Equal(CarcassRot.Level(c.EffectiveHours), CarcassRot.Spoiling(c), 6);
    }

    [Fact]
    public void MeatAndFatCut_StartAtTheirCarcasssSpoiling_AndHideAtNone()
    {
        var w = KillChainTests.Bare(5);
        var c = Hare(w);
        Sim.Advance(w, 12 * 60);
        double spoiling = CarcassRot.Spoiling(c);
        Assert.InRange(spoiling, 0.45, 0.55);
        Carcasses.Cut(c, 1e6, hasCuttingTool: true, handsImpaired: false, ButcherMode.Careful);
        var ready = Carcasses.TakeReady(c);
        foreach (var r in new[] { Resource.RawMeat, Resource.RawFat })
        {
            var pieces = Items.PiecesOf(ready, r).ToList();
            Assert.NotEmpty(pieces);
            Assert.All(pieces, p => Assert.Equal(spoiling, p.Severity(EffectKind.Spoiling), 9));
        }
        Assert.All(Items.PiecesOf(ready, Resource.Hide), p => Assert.Equal(0, p.Severity(EffectKind.Spoiling)));
    }

    /// Cut pieces waiting on the carcass for want of room are still on it, and spoil with it until they are taken.
    [Fact]
    public void MeatWaitingOnTheCarcass_SpoilsWithIt()
    {
        var w = KillChainTests.Bare(5);
        var c = Hare(w);
        Carcasses.Cut(c, 1e6, true, false, ButcherMode.Careful);
        Carcasses.PutBack(c, Carcasses.TakeReady(c)); // no room: all of it back
        Sim.Advance(w, 6 * 60);
        Assert.All(Items.PiecesOf(Carcasses.TakeReady(c), Resource.RawMeat),
            p => Assert.Equal(CarcassRot.Spoiling(c), p.Severity(EffectKind.Spoiling), 9));
        Assert.True(CarcassRot.Spoiling(c) > 0.2);
    }

    [Fact]
    public void TheCarcassLine_ShowsHowSpoiledItIs_AndNothingWhileFresh()
    {
        var w = KillChainTests.Bare(5);
        var c = Hare(w);
        LocationFeatureVerbs Line() => Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature.Kind == LocationFeatureKind.Carcass);
        Assert.Empty(Line().Conditions);
        Sim.Advance(w, 8 * 60);
        var spoiled = Assert.Single(Line().Conditions);
        Assert.Equal($"{(int)Math.Round(CarcassRot.Spoiling(c) * 100)}% spoiled", spoiled.Name);
        Assert.Equal("35% spoiled", spoiled.Name); // 8 h at a thaw: 0.2 + 4 × 0.0375
        Assert.False(spoiled.Blocking);
    }

    /// A carcass rots only through the minute's step: moving the clock without living the minutes ages nothing.
    [Fact]
    public void ACarcass_RotsOnlyAsTheWorldSteps()
    {
        var w = KillChainTests.Bare(5);
        var c = Hare(w);
        w.Minute += 600;
        Assert.Equal(0, c.EffectiveHours);
        Assert.Equal(0, CarcassRot.Spoiling(c));
    }

    /// The seed's own weather, which changes within the hour: stepped minute by minute, a carcass's hours stay within two
    /// warm hours or a percent of the old clock's, which read each clock hour's air at its top, and its Spoiling with them.
    /// The clock's hours stand still by how frozen the carcass is, Frozen moving each minute by the hour's air.
    [Theory, InlineData(17), InlineData(3)]
    [Trait("Category", TestCategories.LongRun)]
    public void InRealWeather_HoursAndSpoiling_MatchTheHourlyReference(int seed)
    {
        var w = TestWorlds.Bare(seed);
        var tile = Map.Of(w).Camp;
        var c = Carcasses.Create(w, tile, "Caribou", BodyState.Create(BodyKind.Quadruped, 120, 0.15, 0.6), w.Minute);
        double delta = Map.TemperatureDeltaF(Map.Of(w), tile), reference = 0, frozen = 0, kg = Carcasses.TotalRemainingKg(c), insulation = Insulation(w, tile);
        foreach (int days in new[] { 1, 9 })
        {
            long from = w.Minute;
            Sim.Advance(w, days * 1440);
            for (long m = from; m < w.Minute; m++)
            {
                double airF = Exposure.SiteAirF(Weather.At(w, m / 60 * 60), delta);
                double next = Math.Clamp(frozen + CarcassRot.FrozenPerHour(airF, kg, insulation) / 60, 0, 1);
                reference += CarcassRot.Factor(airF) * (1 - (frozen + next) / 2) / 60;
                frozen = next;
            }
            // The reference reads the air alone; the sun, which holds freezing back by day, is worth up to three hundredths.
            double slack = Math.Max(2 * CarcassRot.Factor(100), reference * 0.03);
            Assert.InRange(c.EffectiveHours, reference - slack, reference + slack);
            Assert.Equal(CarcassRot.Level(reference), CarcassRot.Spoiling(c), 0.1);
        }
    }
}
