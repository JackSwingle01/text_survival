using System.Diagnostics;
using System.Globalization;

namespace Survival.Tests;

/// Ground surface. The state-level tests are the old GroundSurfaceTests; the goldens are the old
/// GroundSurface driven through scripted weather (harness referencing text_survival.csproj).
public class GroundTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly SubstrateProfile Loam = TestKit.Loam;

    static GroundClassState Fresh(SubstrateProfile sub, double frozen = 0) => Ground.Baseline(sub, frozen);

    static SurfaceWeather Snowing(double temperatureF = 15, double weMPerMinute = 5e-3 / 60) => TestKit.GroundSky(temperatureF, 0.2, 0, weMPerMinute, 0);
    static SurfaceWeather Raining(double temperatureF = 40, double mPerMinute = 10e-3 / 60) => TestKit.GroundSky(temperatureF, 0.1, 0, 0, mPerMinute);

    /// Water in equals water held plus water gone, to a micrometre. (Not exact: displaced water
    /// under the 1e-9 m negligible threshold is dropped, as in the old game; ~1e-9 m a step at worst.)
    static void AssertConserved(GroundClassState s, SubstrateProfile sub)
    {
        double accounted = Ground.StoredWaterM(s, sub) + s.WaterDrainedM + s.WaterEvaporatedM + s.WaterOverflowedM;
        Assert.True(Math.Abs(s.WaterAddedM - accounted) < 1e-6, $"added {s.WaterAddedM:R}, accounted {accounted:R}");
    }

    static void AssertSane(GroundClassState s, SubstrateProfile sub)
    {
        Assert.True(new Ground.Column(s, sub).SnowDepthM >= 0);
        Assert.True(new Ground.Column(s, sub).StandingWaterDepthM >= 0);
        Assert.InRange(s.Layers[0].WaterSaturationPct, 0, 1);
        Assert.True(double.IsFinite(new Ground.Column(s, sub).SurfaceHeightM));
        Assert.True(double.IsFinite(new Ground.Column(s, sub).Surface.TraversalFactor));
        Assert.InRange(new Ground.Column(s, sub).Surface.HazardDelta, 0, 0.5);
        foreach (var l in s.Layers)
        {
            Assert.True(l.ThicknessM >= 0);
            Assert.InRange(l.CompactionPct, 0, 1);
            Assert.InRange(l.WaterSaturationPct, 0, 1);
            Assert.InRange(l.FrozenFractionPct, 0, 1);
        }
    }

    // ================= ported: old GroundSurfaceTests =================

    [Fact]
    public void Snowfall_AccumulatesAndDeepensTheGround()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 6, Snowing());
        Assert.InRange(new Ground.Column(s, Loam).SnowDepthM, 0.18, 0.31); // 3 cm water-equivalent as ~30 cm of snow, less settling
        Assert.True(new Ground.Column(s, Loam).SurfaceHeightM > 0.15);
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void WhiteoutWithoutSnowfall_LeavesNothingOnTheGround()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 12, TestKit.GroundSky(10, 1.0, 0, 0, 0));
        Assert.Equal(0, new Ground.Column(s, Loam).SnowDepthM, 9);
        AssertConserved(s, Loam);
    }

    [Fact]
    public void Compaction_ShrinksSnowWithoutLosingAnyOfIt()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 4, Snowing());
        double before = new Ground.Column(s, Loam).SnowDepthM, water = Ground.StoredWaterM(s, Loam);
        new Ground.Column(s, Loam).Compact(0.6);
        Assert.True(new Ground.Column(s, Loam).SnowDepthM < before * 0.6, "packed snow should be markedly shallower");
        Assert.Equal(water, Ground.StoredWaterM(s, Loam), 6);
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void Thaw_TurnsSnowIntoWetGroundAndThenPuddles()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 10, Snowing());
        double snow = new Ground.Column(s, Loam).SnowDepthM, dryness = s.Layers[0].WaterSaturationPct;
        Ground.Advance(s, Loam, 60 * 48, TestKit.GroundSky(50, 0.2, 0.6, 0, 0));
        Assert.True(new Ground.Column(s, Loam).SnowDepthM < snow, "snow should melt back");
        Assert.True(s.Layers[0].WaterSaturationPct > dryness, "meltwater should soak the ground");
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void ColdNight_GlazesStandingWaterWithoutDeletingIt()
    {
        var peat = TestKit.Peat;
        var s = Fresh(peat);
        new Ground.Column(s, peat).AddWater(0.05);
        Ground.Advance(s, peat, 60 * 10, TestKit.GroundSky(15, 0.1, 0, 0, 0));
        Assert.True(new Ground.Column(s, peat).Surface.HazardDelta > 0.1, "an iced-over surface should be slippery");
        Assert.True(new Ground.Column(s, peat).StandingWaterDepthM > 0.01, "the water is still there, it is just ice");
        Assert.True(new Ground.Column(s, peat).StandingLiquidDepthM < new Ground.Column(s, peat).StandingWaterDepthM);
        AssertConserved(s, peat);
        double glazed = new Ground.Column(s, peat).Surface.HazardDelta;
        Ground.Advance(s, peat, 60 * 24, TestKit.GroundSky(45, 0.1, 0.3, 0, 0));
        Assert.True(new Ground.Column(s, peat).Surface.HazardDelta < glazed * 0.5, "the ice should melt back to water");
        AssertConserved(s, peat);
    }

    /// The footing is the top of the ground: ice under a foot of snow is not underfoot, while a
    /// dusting over it hides it and leaves it slippery.
    [Fact]
    public void IceBuriedUnderSnow_IsNotUnderfoot()
    {
        var peat = TestKit.Peat;
        GroundClassState Glazed()
        {
            var g = Fresh(peat);
            new Ground.Column(g, peat).AddWater(0.05);
            Ground.Advance(g, peat, 60 * 10, TestKit.GroundSky(15, 0.1, 0, 0, 0));
            return g;
        }
        var buried = Glazed();
        Ground.Advance(buried, peat, 60 * 6, Snowing());
        Assert.True(new Ground.Column(buried, peat).SnowDepthM > 0.2, "deep snow over the pond");
        var snowOnly = Fresh(peat, frozen: 1);
        Ground.Advance(snowOnly, peat, 60 * 6, Snowing());
        Assert.Equal(new Ground.Column(snowOnly, peat).Surface.HazardDelta, new Ground.Column(buried, peat).Surface.HazardDelta, 12);

        var dusted = Glazed();
        Ground.Advance(dusted, peat, 30, Snowing());
        Assert.InRange(new Ground.Column(dusted, peat).SnowDepthM, 0.005, 0.05);
        Assert.True(new Ground.Column(dusted, peat).Surface.HazardDelta >= 0.35, "ice under a dusting is still slippery");
    }

    /// Pond ice is as slick as ice gets from a few millimetres thick; a film of frost on a puddle is
    /// slick in proportion to its thickness, not the whole slick-ice term.
    [Fact]
    public void PondIce_IsSlickInProportionToItsThickness()
    {
        var peat = TestKit.Peat;
        double IcedOver(double waterM)
        {
            var g = Fresh(peat, frozen: 1);
            new Ground.Column(g, peat).AddWater(waterM);
            Ground.Advance(g, peat, 60 * 24, TestKit.GroundSky(5, 0.1, 0, 0, 0));
            Assert.Equal(0, new Ground.Column(g, peat).SnowDepthM);
            return new Ground.Column(g, peat).Surface.HazardDelta;
        }
        double bare = new Ground.Column(Fresh(peat, frozen: 1), peat).Surface.HazardDelta;
        double SlickFor(double iceM) => 0.35 * iceM / 0.004;
        Assert.Equal(SlickFor(0.0004 * 1000 / 917.0), IcedOver(0.0004) - bare, 3);
        Assert.Equal(0.35, IcedOver(0.02) - bare, 3);
    }

    [Fact]
    public void Peat_PondsAtOnceWhilePermeableGroundSoaksItUp()
    {
        var peat = TestKit.Peat;
        var marsh = Fresh(peat);
        var loam = Fresh(Loam);
        Ground.Advance(marsh, peat, 120, Raining());
        Ground.Advance(loam, Loam, 120, Raining());
        Assert.True(new Ground.Column(marsh, peat).StandingWaterDepthM > 0.005);
        Assert.True(new Ground.Column(loam, Loam).StandingWaterDepthM < new Ground.Column(marsh, peat).StandingWaterDepthM * 0.2);
        AssertConserved(marsh, peat);
        AssertConserved(loam, Loam);
    }

    [Fact]
    public void InfiltrationFillsTheGroundBeforeAnythingOverflows()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 24, Raining());
        Assert.True(s.Layers[0].WaterSaturationPct > 0.5, "a day of rain should wet permeable ground through");
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void StandingLiquidNeverExceedsAFoot_AndTheOverflowIsAccountedFor()
    {
        var peat = TestKit.Peat;
        var s = Fresh(peat);
        new Ground.Column(s, peat).AddWater(2.0);
        Ground.Advance(s, peat, 30, TestKit.GroundSky(40, 0, 0, 0, 0));
        Assert.True(new Ground.Column(s, peat).StandingLiquidDepthM <= 0.3048 + 1e-6);
        Assert.True(s.WaterOverflowedM > 1.0, "the rest must be recorded leaving, not vanish");
        AssertConserved(s, peat);
    }

    [Fact]
    public void FrozenGroundCannotAbsorbAnExtraFullCapacity()
    {
        var s = Fresh(Loam, frozen: 1.0);
        double before = s.Layers[0].WaterSaturationPct;
        Ground.Advance(s, Loam, 60 * 6, Raining(temperatureF: 20));
        Assert.InRange(s.Layers[0].WaterSaturationPct, before, 1.0);
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void RepeatedDepositsAndPhaseCyclesKeepTheStackBounded()
    {
        var s = Fresh(Loam);
        for (int cycle = 0; cycle < 40; cycle++)
        {
            Ground.Advance(s, Loam, 120, Snowing(temperatureF: 12));
            Ground.Advance(s, Loam, 120, TestKit.GroundSky(42, 0.3, 0.5, 0, 0));
            Ground.Advance(s, Loam, 60, TestKit.GroundSky(18, 0.3, 0, 0, 0));
        }
        Assert.True(s.Layers.Count <= 5, $"layer stack grew to {s.Layers.Count}");
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void OneBatchAgreesWithManyShortSteps()
    {
        var w = Snowing(temperatureF: 25);
        var batched = Fresh(Loam);
        Ground.Advance(batched, Loam, 480, w);
        var stepped = Fresh(Loam);
        for (int i = 0; i < 480; i++) Ground.Advance(stepped, Loam, 1, w);
        Assert.InRange(new Ground.Column(batched, Loam).SnowDepthM, new Ground.Column(stepped, Loam).SnowDepthM * 0.98, new Ground.Column(stepped, Loam).SnowDepthM * 1.02);
        Assert.InRange(Ground.StoredWaterM(batched, Loam), Ground.StoredWaterM(stepped, Loam) * 0.98, Ground.StoredWaterM(stepped, Loam) * 1.02);
        AssertConserved(batched, Loam);
        AssertConserved(stepped, Loam);
    }

    [Fact]
    public void DryingAndDrainageAreAccountedFor()
    {
        var s = Fresh(Loam);
        Ground.Advance(s, Loam, 60 * 6, Raining());
        double wet = s.Layers[0].WaterSaturationPct;
        Ground.Advance(s, Loam, 60 * 24 * 10, TestKit.GroundSky(45, 0.5, 0.5, 0, 0));
        Assert.True(s.Layers[0].WaterSaturationPct < wet, "ground should dry out");
        Assert.True(s.WaterDrainedM + s.WaterEvaporatedM > 0);
        AssertConserved(s, Loam);
        AssertSane(s, Loam);
    }

    [Fact]
    public void DeepSnowSlowsTravelAndDeepWaterSlowsItFurther()
    {
        var bare = Fresh(Loam);
        var snowy = Fresh(Loam);
        Ground.Advance(snowy, Loam, 60 * 20, Snowing());
        Assert.InRange(new Ground.Column(bare, Loam).Surface.TraversalFactor, 1, 1.1);
        Assert.True(new Ground.Column(snowy, Loam).Surface.TraversalFactor > 1.5);
        var peat = TestKit.Peat;
        var flooded = Fresh(peat);
        new Ground.Column(flooded, peat).AddWater(0.3);
        Ground.Advance(flooded, peat, 1, TestKit.GroundSky(40, 0, 0, 0, 0));
        Assert.True(new Ground.Column(flooded, peat).Surface.TraversalFactor > 1.5);
    }

    [Fact]
    public void CrossingAFootOfWaterSoaksYouFarMoreThanWalkingOnDampGround()
    {
        var peat = TestKit.Peat;
        var flooded = Fresh(peat);
        new Ground.Column(flooded, peat).AddWater(0.3);
        Ground.Advance(flooded, peat, 1, TestKit.GroundSky(40, 0, 0, 0, 0));
        var damp = Fresh(Loam);
        Ground.Advance(damp, Loam, 60 * 6, Raining());
        double crossing = new Ground.Column(flooded, peat).Surface.ContactWettingRate(0) * 6;
        double onDamp = new Ground.Column(damp, Loam).Surface.ContactWettingRate(0) * 6;
        Assert.True(crossing > 0.4, $"a six-minute wade should soak you, got {crossing:F2}");
        Assert.True(crossing > onDamp * 5);
    }

    [Fact]
    public void FrozenGroundGivesLittleWaterHoweverSlipperyItIs()
    {
        var s = Fresh(Loam);
        new Ground.Column(s, Loam).AddWater(0.1);
        Ground.Advance(s, Loam, 60 * 72, TestKit.GroundSky(0, 0.2, 0, 0, 0));
        Assert.True(new Ground.Column(s, Loam).Surface.HazardDelta > 0.1, "still slippery");
        Assert.True(new Ground.Column(s, Loam).Surface.ContactWettingRate(0) < 0.02);
    }

    [Fact]
    public void BurialReducesNewSearchProgressToAFloorButNeverToNothing()
    {
        var s = Fresh(Loam);
        Assert.Equal(1, new Ground.Column(s, Loam).Surface.SearchFactor(0, 0.3), 6);
        Ground.Advance(s, Loam, 60 * 30, Snowing());
        Assert.True(new Ground.Column(s, Loam).SurfaceHeightM > 0.3);
        double flat = new Ground.Column(s, Loam).Surface.SearchFactor(0, 0.3), tall = new Ground.Column(s, Loam).Surface.SearchFactor(0, 1.5);
        Assert.Equal(0.1, flat, 3);
        Assert.True(tall > flat && tall < 1);
    }

    /// A marsh under a metre of dry snow: the water wets the boots that reach it, and the snow above it nothing.
    [Theory]
    [InlineData(0, 0.09, 0.1)]
    [InlineData(0.5, 0.49, 0.5)]
    [InlineData(1, 0.99, 1)]
    public void DeepSnow_SoaksYouOnlyAsFarAsItIsSlush(double slushLevel, double stillWetting, double soaked)
    {
        var s = new Surface(0.9, 0, slushLevel, 0, 0, 0.8, 0.036, 0, false, 0.9);
        Assert.True(s.ContactWettingRate(stillWetting) > 0);
        Assert.Equal(0, s.ContactWettingRate(soaked));
    }

    [Fact]
    public void ContactCeiling_StopsWettingOnceTheGroundHasSoakedYouAsFarAsItReaches()
    {
        var peat = TestKit.Peat;
        var s = Fresh(peat);
        new Ground.Column(s, peat).AddWater(0.05);
        // Shallower than 9 cm, wet ground reaches only into your boots: 10%.
        Assert.True(new Ground.Column(s, peat).Surface.ContactWettingRate(0.099) > 0);
        Assert.Equal(0, new Ground.Column(s, peat).Surface.ContactWettingRate(0.1));
    }

    [Fact]
    public void SettlingSnowFullOfIce_NeverGrowsItsSkeleton()
    {
        // A weathered top layer: sublimation shrank the skeleton round its refrozen meltwater
        // until the pores were full of ice. Settling it must not conjure ice to make room.
        var s = Fresh(Loam);
        s.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.004, CompactionPct = 0.53, WaterSaturationPct = 1, FrozenFractionPct = 1 });
        s.WaterAddedM = Ground.StoredWaterM(s, Loam);
        Ground.Advance(s, Loam, 15, TestKit.GroundSky(25, 0.3, 0, 0, 0));
        AssertConserved(s, Loam);
        Assert.Equal(0.53, s.Layers[^1].CompactionPct, 12); // its pores are full: it cannot pack any tighter
    }

    // ================= goldens: the old GroundSurface, scripted weather =================

    static string R(double d) => d.ToString("R", CultureInfo.InvariantCulture);

    /// The substrates the golden script runs, by the names its labels carry (the old harness's profile names).
    static readonly (string Name, SubstrateProfile Sub)[] GoldenSubstrates =
    [
        ("loam", TestKit.Loam), ("forestFloor", TestKit.ForestFloor), ("slope", TestKit.Slope),
        ("rock", SubstrateProfile.Rock), ("peat", TestKit.Peat), ("iceSheet", TestKit.IceSheet),
    ];

    static string Dump(string label, GroundClassState g, SubstrateProfile sub)
    {
        var layers = string.Join(";", g.Layers.Select(l => $"{l.Material}:{R(l.ThicknessM)}:{R(l.CompactionPct)}:{R(l.WaterSaturationPct)}:{R(l.FrozenFractionPct)}"));
        return $"{label}|{layers}|add={R(g.WaterAddedM)}|drn={R(g.WaterDrainedM)}|evp={R(g.WaterEvaporatedM)}|ovf={R(g.WaterOverflowedM)}"
            + $"|tf={R(new Ground.Column(g, sub).Surface.TraversalFactor)}|hd={R(new Ground.Column(g, sub).Surface.HazardDelta)}|sf={R(new Ground.Column(g, sub).Surface.SearchFactor(0, 0.3))}"
            + $"|cww={R(new Ground.Column(g, sub).Surface.ContactWettingRate(0))}";
    }

    /// Same script as the harness, line for line.
    static List<string> RunScript()
    {
        var lines = new List<string>();
        void Run(GroundClassState g, SubstrateProfile sub, int minutes, SurfaceWeather w, bool perMinute)
        {
            if (perMinute) for (int i = 0; i < minutes; i++) Ground.Advance(g, sub, 1, w);
            else Ground.Advance(g, sub, minutes, w);
        }
        var snow = TestKit.GroundSky(15, 0.2, 0, 0.005 / 60, 0);
        var thaw = TestKit.GroundSky(45, 0.3, 0.5, 0, 0);
        var freeze = TestKit.GroundSky(10, 0.4, 0, 0, 0);
        var rain = TestKit.GroundSky(40, 0.1, 0, 0, 0.010 / 60);
        var dry = TestKit.GroundSky(45, 0.5, 0.4, 0, 0);
        foreach (bool pm in new[] { false, true })
        {
            string mode = pm ? "pm" : "batch";
            var g = Ground.Baseline(Loam);
            Run(g, Loam, 2 * 1440, snow, pm); lines.Add(Dump($"{mode}-seq-snow", g, Loam));
            Run(g, Loam, 2 * 1440, thaw, pm); lines.Add(Dump($"{mode}-seq-thaw", g, Loam));
            Run(g, Loam, 1440, freeze, pm); lines.Add(Dump($"{mode}-seq-freeze", g, Loam));
            foreach (var (name, sub) in GoldenSubstrates)
            {
                var r = Ground.Baseline(sub, 0);
                Run(r, sub, 1440, rain, pm); lines.Add(Dump($"{mode}-rain-{name}", r, sub));
                Run(r, sub, 2 * 1440, dry, pm); lines.Add(Dump($"{mode}-dry-{name}", r, sub));
                Run(r, sub, 720, freeze, pm); lines.Add(Dump($"{mode}-frz-{name}", r, sub));
            }
        }
        var c = Ground.Baseline(Loam, 0);
        Ground.Advance(c, Loam, 240, snow); new Ground.Column(c, Loam).Compact(0.6); lines.Add(Dump("compact", c, Loam));
        var peat = TestKit.Peat;
        var p = Ground.Baseline(peat, 0);
        new Ground.Column(p, peat).AddWater(0.3); Ground.Advance(p, peat, 1, TestKit.GroundSky(40, 0, 0, 0, 0)); lines.Add(Dump("flooded", p, peat));
        Ground.Advance(p, peat, 600, TestKit.GroundSky(15, 0.1, 0, 0, 0)); lines.Add(Dump("glazed", p, peat));
        var s30 = Ground.Baseline(Loam);
        Ground.Advance(s30, Loam, 1800, snow);
        lines.Add($"search30|{R(new Ground.Column(s30, Loam).Surface.SearchFactor(0, 0.3))}|{R(new Ground.Column(s30, Loam).Surface.SearchFactor(0, 1.5))}|{R(new Ground.Column(s30, Loam).Surface.SearchFactor(0.2, 0.5))}");
        return lines;
    }

    /// Every number in a line, in order: layer fields and the named values.
    static double[] Numbers(string line) =>
        line.Split('|').Skip(1).SelectMany(f => f.Split(';')).SelectMany(f => f.Split(':', '='))
            .Select(t => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? (double?)v : null)
            .Where(v => v != null).Select(v => v!.Value).ToArray();

    [Fact]
    public void Golden_LayerStateAndQueriesAreAsRecorded()
    {
        var expected = Golden.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var actual = RunScript();
        Assert.Equal(expected.Length, actual.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            string label = expected[i].Split('|')[0];
            Assert.Equal(label, actual[i].Split('|')[0]);
            // Same layer stack, same materials.
            Assert.Equal(string.Join(",", expected[i].Split('|')[1].Split(';').Select(l => l.Split(':')[0])),
                         string.Join(",", actual[i].Split('|')[1].Split(';').Select(l => l.Split(':')[0])));
            var e = Numbers(expected[i]);
            var a = Numbers(actual[i]);
            Assert.Equal(e.Length, a.Length);
            for (int k = 0; k < e.Length; k++)
                Assert.True(Math.Abs(e[k] - a[k]) <= 1e-9 + 1e-9 * Math.Abs(e[k]), $"{label} value {k}: recorded {e[k]:R} now {a[k]:R}");
        }
    }

    [Fact]
    public void Golden_LedgerBalancesInEveryScriptedState()
    {
        foreach (var line in Golden.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(l => !l.StartsWith("search30")))
        {
            // Recompute the held water from the old layer fields and check the old ledger closes.
            string label = line.Split('|')[0];
            var sub = label.Contains("seq") || label == "compact" ? Loam
                : label is "flooded" or "glazed" ? TestKit.Peat
                : GoldenSubstrates.Single(s => label.EndsWith("-" + s.Name)).Sub;
            var fields = line.Split('|');
            var state = new GroundClassState
            {
                Layers = fields[1].Split(';').Select(l => l.Split(':')).Select(f => new SurfaceLayer
                {
                    Material = Enum.Parse<SurfaceMaterial>(f[0]),
                    ThicknessM = double.Parse(f[1], CultureInfo.InvariantCulture),
                    CompactionPct = double.Parse(f[2], CultureInfo.InvariantCulture),
                    WaterSaturationPct = double.Parse(f[3], CultureInfo.InvariantCulture),
                    FrozenFractionPct = double.Parse(f[4], CultureInfo.InvariantCulture),
                }).ToList(),
            };
            double Field(string name) => double.Parse(fields.Single(f => f.StartsWith(name + "=")).Split('=')[1], CultureInfo.InvariantCulture);
            Assert.Equal(Field("add"), Ground.StoredWaterM(state, sub) + Field("drn") + Field("evp") + Field("ovf"), 9);
        }
    }

    // ================= the world: weather in, lazy catch-up, wiring =================

    static readonly GeneratedMap Seed17 = TestWorlds.Map(17);

    static World World17(WeatherSample? sky = null, TileId? at = null)
    {
        var world = new World { Seed = 17, GeneratedMap = Seed17, FixedWeather = sky };
        world.Agents[P] = new Agent { Id = P, Tile = at ?? Seed17.Camp };
        return world;
    }

    static WeatherSample Sky(WeatherCondition cond, double c, double precip, double wind = 0.2, double cloud = 1) =>
        new(0, cond, c, wind, precip, cloud, WindDirection.North);

    static TileId First(Func<TileId, bool> pick)
    {
        for (int y = 0; y < Seed17.Height; y++)
            for (int x = 0; x < Seed17.Width; x++)
                if (pick(new TileId(x, y))) return new TileId(x, y);
        throw new InvalidOperationException("no such tile on seed 17");
    }

    static string Json(GroundClassState g) => System.Text.Json.JsonSerializer.Serialize(g);

    static TileId OpenTile(Terrain t) => First(p => Seed17.TerrainAt(p) == t && Seed17.CaveAt(p) == Cave.None
        && Seed17.StageAt(p) == null && p != Seed17.Camp && !Seed17.BesideRiver(p));

    [Fact]
    public void Substrate_FollowsTerrain_AndNamedPlacesKeepTheirOldGround()
    {
        Assert.Equal(TestKit.Peat, Ground.Substrate(Seed17, OpenTile(Terrain.Marsh)));
        Assert.Equal(TestKit.Loam, Ground.Substrate(Seed17, OpenTile(Terrain.Plain)));
        Assert.Equal(TestKit.IceSheet, Ground.Substrate(Seed17, OpenTile(Terrain.Water)));
        Assert.Equal(TestKit.ForestFloor, Ground.Substrate(Seed17, Seed17.Camp));
        Assert.Equal(SubstrateProfile.Rock, Ground.Substrate(Seed17, Seed17.Exit));
        Assert.Equal(SubstrateProfile.Rock, Ground.Substrate(Seed17, First(p => Seed17.CaveAt(p) == Cave.Floor)));
    }

    [Fact]
    public void SurfaceWeather_CanopyInterceptsOnce_WhiteoutDepositsNothing_PassIsColder()
    {
        var world = World17(Sky(WeatherCondition.HeavySnow, -5, 0.8));
        var sky = Weather.At(world, 0);
        var forest = OpenTile(Terrain.Forest);
        var plain = OpenTile(Terrain.Plain);
        Assert.Equal(sky.SnowfallWeMPerMinute * (1 - Exposure.RainCoverLevel(Map.OverheadCover(Seed17, forest))), Exposure.Surface(world, forest, 0).SnowfallWeMPerMinute, 15);
        Assert.Equal(sky.SnowfallWeMPerMinute, Exposure.Surface(world, plain, 0).SnowfallWeMPerMinute, 15);
        Assert.Equal(0, Exposure.Surface(world, First(p => Seed17.CaveAt(p) == Cave.Floor), 0).SnowfallWeMPerMinute);
        Assert.Equal(Math.Clamp(sky.WindLevel * 1.2, 0, 1), Exposure.Surface(world, plain, 0).WindLevel, 12);
        // The regional air plus the tile's cold, never the person-felt wind chill.
        var proper = Seed17.PassStageIndex.Single(s => s.Value == 2).Key;
        Assert.Equal(sky.TemperatureF - 15, Exposure.Surface(world, proper, 0).AirTemperatureF, 12);
        Assert.Equal(sky.TemperatureF, Exposure.Surface(world, plain, 0).AirTemperatureF, 12);

        world.FixedWeather = Sky(WeatherCondition.Whiteout, -10, 1, wind: 1);
        world.Minute = 1440;
        Assert.Equal(0, Ground.Underfoot(world, plain).SnowDepthM, 9);
    }

    [Fact]
    public void ReadingATile_StoresNothing_ItReadsItsClass()
    {
        var world = World17(); // seeded: the ground has lived the June pre-roll
        world.Minute = 3 * 1440;
        var tiles = new[] { Seed17.Camp, OpenTile(Terrain.Plain), OpenTile(Terrain.Marsh), OpenTile(Terrain.Forest) };
        foreach (var t in tiles)
        {
            Ground.At(world, t);
            Ground.Underfoot(world, t);
        }
        Assert.Empty(world.Tiles);
    }

    /// June's cold fronts leave frost in the soil: it opens thawing, and most of it is out by twenty days on.
    [Fact]
    public void SeededWorlds_OpenOnThawingGround()
    {
        static double Frozen(int seed, long minute)
        {
            var w = TestWorlds.Bare(seed);
            w.Minute = minute;
            return Ground.At(w, Map.Of(w).Camp).Layers[0].FrozenFractionPct;
        }
        var seeds = Enumerable.Range(1, 20).ToList();
        double opening = seeds.Average(s => Frozen(s, 0)), later = seeds.Average(s => Frozen(s, 20 * 1440));
        Assert.True(opening < 0.7, $"{opening:P0} frozen on July 1");
        Assert.True(later < opening / 1.5, $"{opening:P0} frozen on July 1, {later:P0} twenty days on");
    }

    [Fact]
    public void SeededWorld_OpensOnAMonthOfGround()
    {
        var world = World17(); // seeded: the ground has lived the June pre-roll
        var camp = Seed17.Camp;
        var ground = Ground.At(world, camp);
        Assert.Equal(0, ground.LastUpdatedMinute);
        AssertConserved(ground, Ground.Substrate(Seed17, camp));
    }

    [Fact]
    public void TheGround_IsTheSameHoweverOftenTheTileIsRead()
    {
        var tile = OpenTile(Terrain.Marsh);
        var often = World17();
        var once = World17();
        for (long m = 1; m <= 10 * 1440; m++) { often.Minute = m; if (m % 7 == 0) Ground.At(often, tile); }
        once.Minute = often.Minute; // 10 days is not a multiple of 7 minutes
        Assert.Equal(Json(Ground.At(once, tile)), Json(Ground.At(often, tile)));
    }

    /// Lazy 15-minute sub-steps against minute-by-minute stepping (the old foreground tile), on
    /// the seed's real weather. Measured: see the report; bounds here have ~2x headroom.
    [Theory]
    [InlineData(Terrain.Plain)]
    [InlineData(Terrain.Forest)]
    [InlineData(Terrain.Marsh)]
    [InlineData(Terrain.Hills)]
    [InlineData(Terrain.Rock)]
    public void LazySubSteps_StayCloseToPerMinuteStepping(Terrain terrain)
    {
        var tile = OpenTile(terrain);
        var world = World17();
        var sub = Ground.Substrate(Seed17, tile);
        var reference = Ground.Baseline(sub);
        double maxSnowM = 0, maxWaterM = 0, maxTf = 0, maxHd = 0, maxWet = 0, peakSnowM = 0;
        for (long m = 1 + Ground.HistoryStartMinute(world); m <= 60 * 1440; m++) // the lazy tile lives the pre-roll too
        {
            Ground.Advance(reference, sub, 1, Exposure.Surface(world, tile, m));
            if (m % 1440 != 0 || m <= 0) continue;
            world.Minute = m;
            var lazy = Ground.At(world, tile);
            peakSnowM = Math.Max(peakSnowM, new Ground.Column(reference, sub).SnowDepthM);
            maxSnowM = Math.Max(maxSnowM, Math.Abs(new Ground.Column(lazy, sub).SnowDepthM - new Ground.Column(reference, sub).SnowDepthM));
            maxWaterM = Math.Max(maxWaterM, Math.Abs(Ground.StoredWaterM(lazy, sub) - Ground.StoredWaterM(reference, sub)));
            maxTf = Math.Max(maxTf, Math.Abs(new Ground.Column(lazy, sub).Surface.TraversalFactor - new Ground.Column(reference, sub).Surface.TraversalFactor));
            maxHd = Math.Max(maxHd, Math.Abs(new Ground.Column(lazy, sub).Surface.HazardDelta - new Ground.Column(reference, sub).Surface.HazardDelta));
            maxWet = Math.Max(maxWet, Math.Abs(new Ground.Column(lazy, sub).Surface.ContactWettingRate(0) - new Ground.Column(reference, sub).Surface.ContactWettingRate(0)));
            AssertConserved(lazy, sub);
        }
        string report = $"{terrain}: peak snow {peakSnowM:F3} m; max |d| snow {maxSnowM:E2} m, water {maxWaterM:E2} m, tf {maxTf:E2}, hd {maxHd:E4}, wet {maxWet:E2}/min";
        Console.WriteLine(report);
        // Snow and water track to a few millimetres over two months. The derived queries carry
        // threshold effects (a crust forming a sub-step earlier flips hazard by its whole 0.1), so
        // they are bounded by what a threshold flip costs, not by the integration error.
        Assert.True(maxSnowM < 0.03 && maxWaterM < 0.01, report);
        // Hazard: at SnowFootingDepthM the footing flips between pond ice (up to 0.35) and snow with its crust (0.15).
        Assert.True(maxTf < 0.6 && maxHd <= 0.35 + 1e-9 && maxWet < 0.07, report);
    }

    [Fact]
    public void Snow_SlowsACrossing_ByTheSurfaceFactorOnBothSegments()
    {
        var from = new TileId(2, 51);
        var to = new TileId(2, 52); // plain -> plain, the 5-minute floor when bare
        var calm = Sky(WeatherCondition.Clear, -10, 0, wind: 0, cloud: 0);
        var snowy = World17(Sky(WeatherCondition.HeavySnow, -10, 1), from);
        var bare = World17(calm, from);
        snowy.Minute = bare.Minute = 2 * 1440;
        var body = snowy.Agent(P).Body;
        int snowMinutes = Traversal.CrossingMinutes(snowy, body, from, to, calm);
        int bareMinutes = Traversal.CrossingMinutes(bare, body, from, to, calm);
        Assert.True(snowMinutes > bareMinutes + 5, $"{bareMinutes} -> {snowMinutes}");
        double expected = Traversal.SegmentMinutes(Seed17, from, Body.Speed(body), calm) * (Ground.Underfoot(snowy, from).TraversalFactor - 1)
            + Traversal.SegmentMinutes(Seed17, to, Body.Speed(body), calm) * (Ground.Underfoot(snowy, to).TraversalFactor - 1);
        int unfloored = Traversal.SegmentMinutes(Seed17, from, Body.Speed(body), calm) + Traversal.SegmentMinutes(Seed17, to, Body.Speed(body), calm);
        Assert.InRange(snowMinutes - unfloored, expected - 1, expected + 1);
    }

    /// old game: TravelRunner walked GetTraversalMinutes, which left the surface excess out, so snow
    /// slowed the preview but not the walk (bug, fixed). The walk lasts what the crossing costs.
    [Fact]
    public void ACrossingOverSnow_TakesItsCrossingMinutes_SurfaceIncluded()
    {
        var from = new TileId(2, 51);
        var to = new TileId(2, 52);
        var world = World17(Sky(WeatherCondition.HeavySnow, -10, 1), from);
        world.Minute = 2 * 1440;
        var body = world.Agent(P).Body;
        var sky = Weather.At(world, world.Minute);
        int expected = Traversal.CrossingMinutes(world, body, from, to, sky);
        double excess = Traversal.SegmentMinutes(Seed17, from, Body.Speed(body), sky) * (Ground.Underfoot(world, from).TraversalFactor - 1);
        Assert.True(excess > 2, $"snow adds only {excess:F1} min");
        var r = Sim.Step(world, new Travel(P, Direction.South), 600);
        Assert.Equal((Traversal.Arrived, expected), (r.Stop, r.MinutesElapsed));
    }

    [Fact]
    public void IcedOverStandingWater_IsAFootingHazard_ButNotBesideAFrozenRiver()
    {
        var land = OpenTile(Terrain.Marsh);
        var river = First(p => Seed17.BesideRiver(p) && Seed17.TerrainAt(p) == Terrain.Marsh);
        var world = World17(Sky(WeatherCondition.Clear, -10, 0));
        foreach (var t in new[] { land, river })
        {
            var s = Ground.Baseline(Ground.Substrate(Seed17, t));
            new Ground.Column(s, Ground.Substrate(Seed17, t)).AddWater(0.08);
            Ground.SetClassState(world, t, s); // every marsh of its class floods with it
        }
        world.Minute = 12 * 60;
        double bare = Map.TravelHazardLevel(Seed17, land, world.Minute);
        Assert.True(Traversal.EffectiveHazardLevel(world, land) > bare + 0.1, "verglas should be a hazard");
        Assert.True(Traversal.SurfaceHazardDelta(world, river) > 0.1, "an open river has no ice of its own to own the hazard");
        world.Minute = TestKit.JanuaryMinute + 12 * 60;
        Assert.Equal(0, Traversal.SurfaceHazardDelta(world, river));
    }

    static double WetAfter(World world, Activity a, int minutes)
    {
        Sim.Step(world, a, minutes);
        return Effects.Severity(world.Agent(P).Body, EffectKind.Wet);
    }

    static World Flooded(TileId tile, WeatherSample sky, double waterM)
    {
        var world = World17(sky, tile);
        var sub = Ground.Substrate(Seed17, tile);
        var s = Ground.Baseline(sub, 0);
        new Ground.Column(s, sub).AddWater(waterM);
        Ground.SetClassState(world, tile, s);
        return world;
    }

    [Fact]
    public void StandingWater_WetsWhoeverStandsInIt_UnderARoofToo()
    {
        var sky = Sky(WeatherCondition.Cloudy, 5, 0);
        var marsh = OpenTile(Terrain.Marsh);
        double wading = WetAfter(Flooded(marsh, sky, 0.3), new Wait(P), 30);
        double dry = WetAfter(World17(sky, OpenTile(Terrain.Plain)), new Wait(P), 30);
        Assert.True(wading > 0.3, $"wading a flooded marsh should soak you, got {wading:F3}");
        Assert.True(dry < 0.05, $"dry ground, got {dry:F3}");

        // Asleep in it, as soaked as standing.
        double lying = WetAfter(Flooded(marsh, sky, 0.3), new Sleep(P), 30);
        Assert.True(lying > 0.3);

        // A cave roof keeps rain off, not the water off the floor.
        var cave = First(p => Seed17.CaveAt(p) == Cave.Floor);
        Assert.True(WetAfter(Flooded(cave, sky, 0.05), new Wait(P), 10) > 0.02);
    }

    [Fact]
    public void TheGround_CarriesOnTheSame_AcrossASaveAndLoad()
    {
        // Read directly: seed 17 opens in heavy snow, and an agent with no fire would not live the days.
        var world = TestWorlds.Bare(17);
        var tiles = Enumerable.Range(0, 5).Select(i => new TileId(Seed17.Camp.X + i, Seed17.Camp.Y)).ToList();
        world.Minute = 3 * 1440;
        foreach (var t in tiles) Ground.At(world, t); // warms the classes, which the save leaves out
        var loaded = TestWorlds.Load(Save.ToJson(world));
        world.Minute = loaded.Minute = 4 * 1440 + 7;
        Assert.Equal(tiles.Select(t => Json(Ground.At(world, t))), tiles.Select(t => Json(Ground.At(loaded, t))));
        Assert.Equal(Save.ToJson(world), Save.ToJson(loaded));
    }

    /// A class first read on day 30 simulates 30 days from its baseline. Must stay cheap, and
    /// reading a few hundred tiles must keep the save small (plan decision 1).
    [Fact]
    public void FirstReadOnDay30_IsCheap_AndThreeHundredTilesKeepTheSaveSmall()
    {
        var world = TestWorlds.Bare(17);
        world.Minute = 30 * 1440;
        var tiles = Enumerable.Range(0, 300).Select(i => new TileId(5 + i % 60, 30 + i / 60)).ToList();
        Ground.At(world, new TileId(4, 30)); // JIT and the weather timeline
        var watch = Stopwatch.StartNew();
        Ground.At(world, tiles[0]);
        double oneMs = watch.Elapsed.TotalMilliseconds;
        foreach (var t in tiles.Skip(1)) Ground.At(world, t);
        double allMs = watch.Elapsed.TotalMilliseconds;
        int bytes = Save.ToJson(world).Length;
        Console.WriteLine($"day-30 first read: one tile {oneMs:F2} ms, 300 tiles {allMs:F0} ms, save {bytes / 1024} KB");
        Assert.True(oneMs < 50, $"one tile took {oneMs:F2} ms");
        Assert.True(bytes < 1024 * 1024, $"save is {bytes} bytes");
    }

    [Fact]
    public void TheActingAgentsTile_IsReadEveryMinute_AndKeepsNoGround()
    {
        var world = TestWorlds.Bare(17);
        var watch = Stopwatch.StartNew();
        var result = Sim.Step(world, new Wait(P), 30 * 1440);
        Console.WriteLine($"wait: {result.MinutesElapsed} min ({result.Reason}) in {watch.ElapsedMilliseconds} ms, save {Save.ToJson(world).Length / 1024} KB");
        Assert.True(result.MinutesElapsed > 60, "the agent should live long enough to watch the ground");
        // The agent's own tile is read every minute it stands there, and reading stores nothing.
        Assert.DoesNotContain("\"Layers\"", Save.ToJson(world));
    }

    /// Output of the old-code harness (golden-ground/Program.cs), but for hd on the frozen ponds
    /// (batch-frz-peat, pm-frz-peat, glazed): pond ice is slick by its thickness, not its frozen share,
    /// and every one of them holds more than FullSlickIceM of ice.
    const string Golden = """
batch-seq-snow|Ground:0.3:0:0.3:1;Snow:0.3200368347101229:0.4711664154410838:0:0;Snow:0.3050954837537424:0.2960713170588954:0:0;Snow:0.4605999227064618:0.10912443340817318:0:0|add=0.27599999999999963|drn=0|evp=0.0002833326320667676|ovf=0|tf=6|hd=0.05|sf=0.09999999999999998|cww=0
batch-seq-thaw|Ground:0.3:0:0.8737414366314902:0.34335100456787454;Snow:0.3188865512965523:0.7415447818178829:0.09974202072531668:0|add=0.27599999999999963|drn=0.014542228947727573|evp=0.00150699282469701|ovf=1.214306433183765E-17|tf=1.6684964087026386|hd=0.05|sf=0.09999999999999998|cww=0.03944244861978893
batch-seq-freeze|Ground:0.3:0:0.7376137105497516:0.48484027272810654;Snow:0.29254988528288767:0.8274523649745551:0.1177931466685902:1|add=0.27599999999999963|drn=0.030877556077536193|evp=0.001672113986232735|ovf=1.214306433183765E-17|tf=1.5499430072679985|hd=0.15000000000000002|sf=0.12235034415133694|cww=0.0022799332677529167
batch-rain-loam|Ground:0.3:0:0.9922:0;Water:0.06710336245028144:0:1:0|add=0.2760000000000002|drn=0.07131063219140017|evp=0.0001631998337614906|ovf=0.01835880552455671|tf=1.3219931285516473|hd=0.024805|sf=0.7986899126491557|cww=0.05963588996022515
batch-dry-loam|Ground:0.3:0:0.46901168125793663:0|add=0.2760000000000002|drn=0.1847144085204525|evp=0.0015372991015353908|ovf=0.0334668906270593|tf=1.0586264601572422|hd=0.011725292031448417|sf=1|cww=0.00281407008754762
batch-frz-loam|Ground:0.3:0:0.45228769522477874:0.4468801652884914|add=0.2760000000000002|drn=0.1866398319841482|evp=0.0016187539618187858|ovf=0.0334668906270593|tf=1.0312711619030974|hd=0.006254232380619471|sf=1|cww=0.001501015771348673
batch-rain-forestFloor|Ground:0.35:0:0.9910000000000001:0;Water:0.03610145753612654:0:1:0|add=0.2951250000000002|drn=0.09848197463744691|evp=0.00011328047321298442|ovf=0.0043457873532142775|tf=1.2168059220031113|hd=0.022297500000000005|sf=0.8916956273916203|cww=0.034827166028901235
batch-dry-forestFloor|Ground:0.35:0:0.4436049325993369:0|add=0.2951250000000002|drn=0.21701518116012128|evp=0.0014873797409868845|ovf=0.00675466221449698|tf=1.0499055549174254|hd=0.009981110983485081|sf=1|cww=0.0026616295955960217
batch-frz-forestFloor|Ground:0.35:0:0.439418043818769:0.3504520890636984|add=0.2951250000000002|drn=0.21759316128277742|evp=0.0015688346012702795|ovf=0.00675466221449698|tf=1.0321100956438973|hd=0.006422019128779448|sf=1|cww=0.0017125384343411858
batch-rain-slope|Ground:0.2:0:0.9718749999999999:0;Water:0.008165470300289933:0:1:0|add=0.25200000000000017|drn=0.14055361462812532|evp=0.0001955005964693475|ovf=0.04477291447511528|tf=1.0728906249999999|hd=0.014578124999999997|sf=0.9755035890991302|cww=0.012363626240231945
batch-dry-slope|Ground:0.2:0:0.24449166259802976:0|add=0.25200000000000017|drn=0.18981369186493152|evp=0.0015695998642432478|ovf=0.04594720851494326|tf=1.0183368746948522|hd=0.0036673749389704463|sf=1|cww=0.0014669499755881788
batch-frz-slope|Ground:0.2:0:0.24371582033013275:1|add=0.25200000000000017|drn=0.18981369186493152|evp=0.001616150400317062|ovf=0.04594720851494326|tf=1|hd=0|sf=1|cww=0
batch-rain-rock|Ground:0.08:0:0.9595:0;Water:0.01194382189569531:0:1:0|add=0.24096000000000017|drn=0.031725107115857167|evp=0.00028359358567259365|ovf=0.18779627740277494|tf=1.0437183513374195|hd=0.0023987500000000003|sf=0.964168534312914|cww=0.01531205751655625
batch-dry-rock|Ground:0.08:0:0.029131378350137283:0|add=0.24096000000000017|drn=0.043762580192536385|evp=0.0016576928534464946|ovf=0.19526006572185586|tf=1.0003641422293768|hd=7.282844587534321E-05|sf=1|cww=0.0001747882701008237
batch-frz-rock|Ground:0.08:0:0.029131378350137283:1|add=0.24096000000000017|drn=0.043762580192536385|evp=0.0016576928534464946|ovf=0.19526006572185586|tf=1|hd=0|sf=1|cww=0
batch-rain-peat|Ground:0.5:0:0.9998875:0;Water:0.18022706603366664:0:1:0|add=0.4950000000000002|drn=0.00222915716842121|evp=0.00028359358567259365|ovf=0.012293933212237618|tf=1.841254719241079|hd=0.04999437500000001|sf=0.459318801899|cww=0.12
batch-dry-peat|Ground:0.5:0:0.9998875:0;Water:0.12827210158523994:0:1:0|add=0.4950000000000002|drn=0.008709157168421218|evp=0.0016642796822755844|ovf=0.05638821156406338|tf=1.6708026343928943|hd=0.04999437500000001|sf=0.6151836952442802|cww=0.10861700626819196
batch-frz-peat|Ground:0.5:0:0.9998875:0;Water:0.11858488798241149:0:1:0.20453034457137043|add=0.4950000000000002|drn=0.010329157168421256|evp=0.0017457345425589794|ovf=0.06437397030660838|tf=1.5594487698232018|hd=0.399994375|sf=0.6376594060723948|cww=0.0814638689859292
batch-rain-iceSheet|Ground:0.05:0:0:0|add=0.24000000000000016|drn=0|evp=0|ovf=0.24000000000000016|tf=1|hd=0|sf=1|cww=0
batch-dry-iceSheet|Ground:0.05:0:0:0|add=0.24000000000000016|drn=0|evp=0|ovf=0.24000000000000016|tf=1|hd=0|sf=1|cww=0
batch-frz-iceSheet|Ground:0.05:0:0:0|add=0.24000000000000016|drn=0|evp=0|ovf=0.24000000000000016|tf=1|hd=0|sf=1|cww=0
pm-seq-snow|Ground:0.3:0:0.3:1;Snow:0.3233209011251157:0.46884663677840416:0:0;Snow:0.31268514044980406:0.2912907945169837:0:0;Snow:0.4551077449590391:0.10465911786282463:0:0|add=0.2759999999999862|drn=0|evp=0.00023257140639472185|ovf=0|tf=6|hd=0.05|sf=0.09999999999999998|cww=0
pm-seq-thaw|Ground:0.3:0:0.8732790338295923:0.34353280953558457;Snow:0.3192690016510504:0.7407436841769804:0.10034650033407488:0|add=0.2759999999999862|drn=0.014195671488153054|evp=0.0017238888407124886|ovf=1.531638856543116E-16|tf=1.6700370551655324|hd=0.05|sf=0.09999999999999998|cww=0.039439674202977545
pm-seq-freeze|Ground:0.3:0:0.7374963625566974:0.4845244279746836;Snow:0.29289405637573523:0.8267802966783973:0.11858843382785603:1|add=0.276006932416974|drn=0.030496524457888426|evp=0.0018561428207620097|ovf=1.531638856543116E-16|tf=1.5511578605029803|hd=0.15000000000000002|sf=0.12131783087279424|cww=0.002280968156133022
pm-rain-loam|Ground:0.3:0:0.9994799999999999:0;Water:0.0672645151296562:0:1:0|add=0.27600000000000285|drn=0.07077962086807202|evp=0.00013724651194304576|ovf=0.01788101749032242|tf=1.3235392187070336|hd=0.024987|sf=0.7982064546110315|cww=0.059808492103724964
pm-dry-loam|Ground:0.3:0:0.46969172890773375:0|add=0.27600000000000285|drn=0.1844191518235457|evp=0.0020767154453731865|ovf=0.033141125262154035|tf=1.0587114661134667|hd=0.011742293222693344|sf=1|cww=0.0028181503734464024
pm-frz-loam|Ground:0.3:0:0.45254289603487796:0.44662815784080323|add=0.2760063722845748|drn=0.1864175493248597|evp=0.002142550173371616|ovf=0.033141125262154035|tf=1.0313030620043597|hd=0.006260612400871957|sf=1|cww=0.0015025469762092697
pm-rain-forestFloor|Ground:0.35:0:0.9994000000000001:0;Water:0.035892685967247775:0:1:0|add=0.2951250000000005|drn=0.09758393631925687|evp=9.386941025590956E-05|ovf=0.004149008303240645|tf=1.2172308999534391|hd=0.022486500000000003|sf=0.8923219420982567|cww=0.03471054877379822
pm-dry-forestFloor|Ground:0.35:0:0.4438164299672716:0|add=0.2951250000000005|drn=0.21658494408683882|evp=0.002033338343686057|ovf=0.0066056298496344566|tf=1.0499293483713181|hd=0.009985869674263612|sf=1|cww=0.00266289857980363
pm-frz-forestFloor|Ground:0.35:0:0.4395011569820689:0.3503858157871796|add=0.2951313722845725|drn=0.21720513713858378|evp=0.0020991730716844867|ovf=0.0066056298496344566|tf=1.0321194458747684|hd=0.0064238891749536925|sf=1|cww=0.0017130371133209847
pm-rain-slope|Ground:0.2:0:0.9981249999999999:0;Water:0.008920286473555184:0:1:0|add=0.2520000000000055|drn=0.13940886562803806|evp=0.00016300685968827854|ovf=0.04362034103871784|tf=1.074859375|hd=0.014971874999999999|sf=0.9732391405793345|cww=0.013124979178844146
pm-dry-slope|Ground:0.2:0:0.24137302877152386:0|add=0.2520000000000055|drn=0.190193392933343|evp=0.0021024757931183613|ovf=0.045221749547245435|tf=1.0181029771578642|hd=0.003620595431572858|sf=1|cww=0.0014482381726291433
pm-frz-slope|Ground:0.2:0:0.24083093299216674:1|add=0.25200637228457745|drn=0.190193392933343|evp=0.0021413738244517406|ovf=0.045221749547245435|tf=1|hd=0|sf=1|cww=0
pm-rain-rock|Ground:0.08:0:0.9973:0;Water:0.013917127699611554:0:1:0|add=0.24096000000000525|drn=0.031419984282672016|evp=0.00024062029450778633|ovf=0.18580818772320853|tf=1.0494495100860808|hd=0.0024932500000000002|sf=0.9582486169011654|cww=0.017117502159689244
pm-dry-rock|Ground:0.08:0:0:0|add=0.24096000000000525|drn=0.0439518020214072|evp=0.002147639459069756|ovf=0.19486055851952253|tf=1|hd=0|sf=1|cww=0
pm-frz-rock|Ground:0.08:0:0.0003234297268898305:1|add=0.2409631049253834|drn=0.0439518020214072|evp=0.002147639459069756|ovf=0.19486055851952253|tf=1|hd=0|sf=1|cww=0
pm-rain-peat|Ground:0.5:0:0.9999925000000001:0;Water:0.18038732992486603:0:1:0|add=0.4949999999999736|drn=0.00221311181328546|evp=0.00024062029450778633|ovf=0.012161187967346256|tf=1.8418191858394726|hd=0.049999625000000006|sf=0.45883801022540194|cww=0.12
pm-dry-peat|Ground:0.5:0:0.9999925000000001:0;Water:0.12793009869646388:0:1:0|add=0.4949999999999736|drn=0.008693111813285113|evp=0.0021804407304796616|ovf=0.05619859875980011|tf=1.6697156669990678|hd=0.049999625000000006|sf=0.6162097039106084|cww=0.1083440339571711
pm-frz-peat|Ground:0.5:0:0.9999925000000001:0;Water:0.11827567305224548:0:1:0.20506506007610045|add=0.4950063722845455|drn=0.010313111813285484|evp=0.0022462754584780913|ovf=0.06417356196060664|tf=1.558467035826929|hd=0.39999962499999997|sf=0.6385870508628928|cww=0.08121712704179643
pm-rain-iceSheet|Ground:0.05:0:0:0|add=0.24000000000000518|drn=0|evp=0|ovf=0.24000000000000518|tf=1|hd=0|sf=1|cww=0
pm-dry-iceSheet|Ground:0.05:0:0:0|add=0.24000000000000518|drn=0|evp=0|ovf=0.24000000000000518|tf=1|hd=0|sf=1|cww=0
pm-frz-iceSheet|Ground:0.05:0:0:0|add=0.24000310377526587|drn=0|evp=0|ovf=0.24000310377526587|tf=1|hd=0|sf=1|cww=0
compact|Ground:0.3:0:0.3:0.07688115180470048;Snow:0.05307185007282976:0.613977027310789:0:0|add=0.056000000000000015|drn=0|evp=2.405736645529978E-05|ovf=0|tf=1.0726652119018545|hd=0.05|sf=0.8407844497815107|cww=0.0016616139267515392
flooded|Ground:0.5:0:0.8501666583333334:0;Water:0.2999197608061493:0:1:0|add=0.5549999999999999|drn=2.4999999999997246E-09|evp=2.4419385067473073E-07|ovf=2.9995E-05|tf=2.1670435176261766|hd=0.04250833291666667|sf=0.10024071758155206|cww=0.12
glazed|Ground:0.5:0:0.9486391154217391:0;Water:0.25369007553473827:0:1:0.05037075247450985|add=0.5549999999999999|drn=0.00045826537347726476|evp=4.2552701876109704E-05|ovf=0.01621737176338613|tf=2.0194328425895147|hd=0.3974319557710869|sf=0.2354599135920773|cww=0.12
search30|0.09999999999999998|0.5139130350187939|0.09999999999999998
""";
}
