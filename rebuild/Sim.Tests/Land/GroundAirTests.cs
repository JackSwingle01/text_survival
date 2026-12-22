namespace Survival.Tests;

/// The air over the ground: filled by what the ground gives off, cleared by wind, and what everything dries into.
public class GroundAirTests
{
    static readonly SubstrateProfile Loam = SubstrateProfile.Shore;
    static readonly double HalfFullAt50F = GroundAir.CapacityM(50) / 2;

    static GroundClassState Wet() => Ground.Baseline(Loam, 0);

    static double Humidity(GroundClassState g, double airF) => GroundAir.HumidityLevel(g.AirWaterM!.Value, airF);

    static GroundClassState After(GroundClassState g, int hours, double airF, double wind, double sun = 0)
    {
        Ground.Advance(g, Loam, hours * 60, TestKit.GroundSky(airF, wind, sun, 0, 0, HalfFullAt50F));
        return g;
    }

    [Fact]
    public void WarmAir_HoldsAboutTwiceTheWater_ForEvery20F() =>
        Assert.InRange(GroundAir.CapacityM(70) / GroundAir.CapacityM(50), 1.8, 2.2);

    [Fact]
    public void AirOverWetGround_IsDamperOutOfTheWind()
    {
        double calm = Humidity(After(Wet(), 6, 50, 0.05), 50), windy = Humidity(After(Wet(), 6, 50, 0.4), 50);
        Assert.True(calm > windy + 0.05, $"calm {calm:P0}, windy {windy:P0}");
        Assert.True(windy > 0.5, $"windy {windy:P0} against the wider air's 50%");
    }

    [Fact]
    public void DampAir_TakesUpLess_SoItsGroundStaysWetLonger()
    {
        double Lost(double widerWaterM)
        {
            var g = Wet();
            Ground.Advance(g, Loam, 600, TestKit.GroundSky(50, 0.1, 0.3, 0, 0, widerWaterM));
            return g.WaterEvaporatedM;
        }
        Assert.True(Lost(GroundAir.CapacityM(50) * 0.95) < Lost(HalfFullAt50F) / 2);
    }

    [Fact]
    public void AirThatCoolsPastFull_LeavesItsWaterOnTheGround()
    {
        var g = After(Wet(), 1, 50, 0.1);
        double added = g.WaterAddedM;
        After(g, 6, 25, 0.1);
        Assert.True(g.WaterAddedM > added);
        Assert.Equal(GroundAir.CapacityM(25), g.AirWaterM!.Value, 12);
        Assert.Equal(g.WaterAddedM, Ground.StoredWaterM(g, Loam) + g.WaterDrainedM + g.WaterEvaporatedM + g.WaterOverflowedM, 9);
    }

    [Fact]
    public void ANight_FillsTheWiderAir_ThatADayLeftHalfEmpty()
    {
        var noon = new WeatherSample(0, WeatherCondition.Clear, 18, 0, 0, 0, WindDirection.North, SwingC: 8);
        var night = noon with { TemperatureC = 2, SwingC = -8 };
        Assert.Equal(noon.AirWaterM, night.AirWaterM, 12);
        Assert.True(GroundAir.HumidityLevel(noon.AirWaterM, noon.TemperatureF) < 0.4);
        Assert.True(GroundAir.HumidityLevel(night.AirWaterM, night.TemperatureF) > 0.8);
    }

    [Fact]
    public void ThingsDryFasterOnThePlain_ThanInTheForest_AndAFireDriesAlikeInEither()
    {
        double damp = Wetness.DryingPerHour(0, 60, 0.1, false, 0.4), dry = Wetness.DryingPerHour(0, 60, 0.1, false, 1.2);
        Assert.Equal(3, dry / damp, 9);
        Assert.Equal(Wetness.DryingPerHour(40, 60, 0.1, false, 0.4), Wetness.DryingPerHour(40, 60, 0.1, false, 1.2));
    }

    [Fact]
    public void InSummerDaylight_AForestsAirIsDamperThanThePlains()
    {
        double forest = 0, plain = 0;
        foreach (int seed in new[] { 1, 2, 3, 4 })
        {
            var w = TestWorlds.Bare(seed);
            var m = Map.Of(w);
            TileId First(Terrain terrain) => Enumerable.Range(0, m.Width * m.Height).Select(i => new TileId(i % m.Width, i / m.Width))
                .First(t => m.TerrainAt(t) == terrain && m.SiteAt(t) == null && m.CaveAt(t) == Cave.None);
            var (trees, open) = (First(Terrain.Forest), First(Terrain.Plain));
            for (int day = 0; day < 6; day++)
            {
                w.Minute = day * 1440 + 5 * 60;
                forest += Exposure.Standing(w, trees, w.Minute, null, default).AirDryingFactor;
                plain += Exposure.Standing(w, open, w.Minute, null, default).AirDryingFactor;
            }
        }
        Assert.True(forest < 0.9 * plain, $"forest {forest}, plain {plain}");
    }

    [Fact]
    public void DampAir_NeverSlowsWhatAFireWarms_NorTakesTheBlameWhenARackIsQuick()
    {
        double added = Wetness.DryingPerHour(0, 60, 0, false, 0.2, fireAirF: 10) - Wetness.DryingPerHour(0, 60, 0, false, 0.2);
        Assert.Equal(Wetness.DryingPerHour(0, 70, 0, false) - Wetness.DryingPerHour(0, 60, 0, false), added, 9);
        var mistyNightByAFire = new StandingExposure(40, 40, 0, Precipitation.None, 0.04, AirHeatF: 10);
        Assert.True(Stations.DryingFactor(mistyNightByAFire) > 1);
        Assert.Null(Stations.SlowedBy(mistyNightByAFire));
        Assert.Equal(Sped.FireBeside, Stations.SpedBy(mistyNightByAFire));
    }
}
