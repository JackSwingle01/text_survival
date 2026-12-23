namespace Survival.Tests;

/// What the sun, wind and rain do to things lying out: wood on the ground, a fire in the open, the sky a forecast expects.
public class SunAndWetTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly Surface Dry = new(0, 0, 0, 0, 0, 0, 0, 0, false, 0);
    static readonly StandingExposure Still = new(60, 0, 0, Precipitation.None, 1);
    static readonly StandingExposure Rain = Still with { Falling = Precipitation.Rain, FallingPct = 0.8 };
    static readonly LitterWet Soaked = new(1, 1);

    static LitterWet Lying(LitterWet from, Surface ground, StandingExposure sky, int minutes)
    {
        for (int m = 0; m < minutes; m += 15) from = from.Next(ground, sky, 15);
        return from;
    }

    [Fact]
    public void Wood_DriesFasterInTheSun_AndInTheWind()
    {
        double Left(StandingExposure sky) => Lying(Soaked, Dry, sky, 120).StickLevel;
        Assert.True(Left(Still with { SunF = 12 }) < Left(Still));
        Assert.True(Left(Still with { WindLevel = 0.5 }) < Left(Still));
    }

    [Fact]
    public void ALog_WetsAndDriesSlowerThanAStick()
    {
        var rained = Lying(default, Dry, Rain, 60);
        Assert.True(rained.LogLevel < rained.StickLevel, $"{rained}");
        var dried = Lying(Soaked, Dry, Still, 120);
        Assert.True(dried.LogLevel > dried.StickLevel, $"{dried}");
    }

    [Fact]
    public void WoodOnDampSoil_DrawsUpItsDampness_AndNoMore()
    {
        var cold = new StandingExposure(-40, 0, 0, Precipitation.None, 1);
        var lain = Lying(default, Dry with { DampnessLevel = 0.6 }, cold, 5 * 1440);
        Assert.InRange(lain.StickLevel, 0.4, 0.6);
    }

    [Fact]
    public void SnowOverWood_KeepsTheRainAndSunOff_ButClingsToWhatIsDugOut()
    {
        var buried = Dry with { SnowDepthM = 0.2 };
        Assert.Equal(0, Lying(default, buried, Rain with { AirF = 20 }, 240).StickLevel);
        Assert.Equal(Lying(Soaked, buried, Still with { AirF = 20 }, 240), Lying(Soaked, buried, Still with { AirF = 20, SunF = 12, WindLevel = 0.8 }, 240));
        Assert.Equal(0, default(LitterWet).Found(Resource.Stick, Wetness.StickKg, Dry).WetLevel);
        Assert.True(default(LitterWet).Found(Resource.Stick, Wetness.StickKg, buried).WetLevel > 0);
    }

    [Fact]
    public void WhatIsForaged_IsAsWetAsTheGroundItLayOn()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        var levels = new List<double>();
        for (int hour = 0; hour < 10 * 24; hour += 6)
        {
            w.Minute = hour * 60;
            levels.Add(Ground.FoundWater(w, camp, Resource.Stick, 0.3).WetLevel);
        }
        Assert.True(levels.Max() - levels.Min() > 0.3, string.Join(" ", levels.Select(l => l.ToString("0.00"))));
        Assert.Equal(0, Ground.FoundWater(w, camp, Resource.Stone, 0.3).WetLevel);
    }

    [Fact]
    public void ThinCover_KeepsOffLittleRain_AndARoofAll()
    {
        Assert.Equal(0, Exposure.RainCoverLevel(0));
        Assert.Equal(1, Exposure.RainCoverLevel(1));
        Assert.True(Exposure.RainCoverLevel(0.6) < 0.6);
    }

    [Fact]
    public void AFire_BurnsOutSoonerInTheWind_AndAPitsWallsKeepSomeOfItOff()
    {
        static FireState Pit(PitType pit) => new() { Tile = default, Pit = pit, BurningKg = { [Resource.BirchBranch] = 3 } };
        Assert.True(Fire.MinutesItWillBurn(Pit(PitType.Open), 0.8) < Fire.MinutesItWillBurn(Pit(PitType.Open), windLevel: 0));
        var w = TestWorlds.Bare(17);
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, 5, 0.8, 0, 0, WindDirection.North);
        var camp = Map.Of(w).Camp;
        Assert.True(Fire.WindLevelAt(w, camp, PitType.Stone) < Fire.WindLevelAt(w, camp, PitType.Open));
    }

    [Fact]
    public void TheSkyAhead_KeepsTheFront_AndCoolsIntoTheNight()
    {
        var w = TestWorlds.Bare(17);
        w.Minute = 6 * 60; // 15:00
        var now = Weather.At(w, w.Minute);
        var night = Weather.Ahead(w, w.Minute + 12 * 60);
        Assert.Equal(now, Weather.Ahead(w, w.Minute));
        Assert.Equal((now.Condition, now.WindLevel, now.CloudCoverPct), (night.Condition, night.WindLevel, night.CloudCoverPct));
        Assert.True(night.TemperatureC < now.TemperatureC);
        Assert.Equal(0, night.SunlightLevel);
    }

    /// An evening's sleep is forecast through the cold before dawn, not at the evening's air.
    [Fact]
    public void ALongSleepOutdoors_IsForecastColder_ThanTheEveningAirAlone()
    {
        const long Evening = 10 * 60; // 19:00
        var sky = Weather.At(TestWorlds.Bare(17), Evening);
        double Slept(WeatherSample? pinned)
        {
            var w = TestWorlds.Bare(17);
            Shelters.Remove(w, Map.Of(w).Camp);
            w.FixedWeather = pinned;
            w.Minute = Evening;
            return Sim.CoreAfterF(w, P, [(Activities.HoldOf<Sleep>(), Map.Of(w).Camp, 8 * 60)]);
        }
        Assert.True(Slept(null) < Slept(sky), $"{Slept(null)} against {Slept(sky)}");
    }

    /// Dusk reaches the wood dimmer than the plain, but night comes to both in the same minute.
    [Fact]
    public void TheForestIsDimmer_ButNoSoonerDark()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        TileId Of(Terrain t) => Enumerable.Range(0, m.Width * m.Height).Select(i => new TileId(i % m.Width, i / m.Width))
            .First(p => m.TerrainAt(p) == t && m.CaveAt(p) == Cave.None && m.StageAt(p) == null);
        TileId forest = Of(Terrain.Forest), plain = Of(Terrain.Plain);
        bool dimmer = false;
        for (long minute = 0; minute < 1440; minute++)
        {
            double under = Weather.SkyLightLevel(w, forest, minute), open = Weather.SkyLightLevel(w, plain, minute);
            Assert.Equal(Weather.IsDark(open), Weather.IsDark(under));
            dimmer |= under < open - 0.1;
        }
        Assert.True(dimmer);
    }
}
