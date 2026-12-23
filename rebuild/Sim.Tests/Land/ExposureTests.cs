namespace Survival.Tests;

/// One exposure calculation, by the decision 2026-11-21-effects-for-bodies-and-things and
/// emergent-world-design §3.4: the wind at a body is regional x tile x (1 - pit walls) x (1 - shelter),
/// and convection, clothing and drying read that one value. Old game: the tile's wind factor reached the wind chill and nothing else. Rebuild (#444): no wind chill.
public class ExposureTests
{
    static readonly AgentId P = AgentId.Player;
    const int Digits = 12;
    /// A snowy wind at night (no sun): what a person waiting out in it feels.
    static readonly WeatherSample SnowyWind = new(0, WeatherCondition.LightSnow, -10, 0.6, 0.5, 0.9, WindDirection.North);

    /// Seed 13 has a Wind Gap (its 2.5 is the windiest place there is).
    const int Seed = 13;

    static World Night(WeatherSample sky)
    {
        var w = TestWorlds.Bare(Seed);
        w.FixedWeather = sky;
        w.Minute = 960; // Jul 2 01:00
        return w;
    }

    static TileId Find(World w, Func<GeneratedMap, TileId, bool> pick)
    {
        var m = Map.Of(w);
        return (from x in Enumerable.Range(0, m.Width)
                from y in Enumerable.Range(0, m.Height)
                let t = new TileId(x, y)
                where pick(m, t)
                select t).First();
    }

    /// An ordinary tile of this terrain: not camp, a cave, a named site or beside a river.
    static TileId Ordinary(World w, Terrain terrain) => Find(w, (m, t) =>
        m.TerrainAt(t) == terrain && t != m.Camp && m.CaveAt(t) == Cave.None && m.SiteAt(t) == null && !m.BesideRiver(t));

    static TileId WindGap(World w) => Find(w, (m, t) => m.SiteAt(t)?.Name == "Wind Gap");

    static SurvivalContext Waiting(World w, TileId at)
    {
        w.Agent(P).Tile = at;
        return Sim.Surroundings(w, w.Agent(P), new Wait(P));
    }

    // ---- the body's wind follows the tile (fails on the old wiring: every tile gave the sky's 0.6) ----

    [Fact]
    public void DenseForest_CalmsTheBodysWind_BelowTheOpenValley()
    {
        var w = Night(SnowyWind);
        double forest = Waiting(w, Ordinary(w, Terrain.Forest)).WindLevel, plain = Waiting(w, Ordinary(w, Terrain.Plain)).WindLevel;
        Assert.True(forest < plain - 0.1, $"forest {forest:F3} vs open plain {plain:F3}");
        Assert.Equal(0.6 * 0.3, forest, Digits);
    }

    [Fact]
    public void WindGap_RaisesTheBodysWind_AboveTheOpenValley()
    {
        var w = Night(SnowyWind);
        double gap = Waiting(w, WindGap(w)).WindLevel, plain = Waiting(w, Ordinary(w, Terrain.Plain)).WindLevel;
        Assert.True(gap > plain + 0.1, $"Wind Gap {gap:F3} vs open plain {plain:F3}");
        Assert.Equal(0.6 * 2.5, gap, Digits);
    }

    /// The convection the wind drives follows it: the same body loses heat faster through the same
    /// clothes in the Wind Gap's wind than in the forest's, the air held equal.
    [Fact]
    public void ConvectiveLoss_FollowsTheTilesWind()
    {
        var w = Night(SnowyWind);
        var body = w.Agent(P).Body;
        var forest = Waiting(w, Ordinary(w, Terrain.Forest));
        var gap = Waiting(w, WindGap(w)) with { AirTempF = forest.AirTempF };
        Assert.True(Body.TotalThermalResistance(body, forest) > Body.TotalThermalResistance(body, gap) + 0.01);
        Assert.True(TestKit.TemperatureChangeFPerHour(body, gap) < TestKit.TemperatureChangeFPerHour(body, forest) - 0.1);
    }

    /// Wind is counted once: the body's air holds none of it, whatever the tile's wind: the air is no wind chill,
    /// and only the convection reads the wind. No sun at night and no precipitation, so the air
    /// is the sky's with the place's own cold.
    [Theory]
    [InlineData("forest")]
    [InlineData("plain")]
    [InlineData("wind gap")]
    [InlineData("camp")]
    public void TheBodysAir_HoldsNoWind(string place)
    {
        var w = Night(SnowyWind with { Rolled = WeatherCondition.Cloudy, PrecipitationPct = 0 });
        var m = Map.Of(w);
        var tile = place switch
        {
            "forest" => Ordinary(w, Terrain.Forest),
            "plain" => Ordinary(w, Terrain.Plain),
            "wind gap" => WindGap(w),
            _ => m.Camp,
        };
        Shelters.Remove(w, m.Camp); // the camp's overhang is the shelter step's, not this
        var ctx = Waiting(w, tile);
        double skyF = Weather.At(w, w.Minute).TemperatureF + Map.TemperatureDeltaF(m, tile);
        Assert.True(ctx.WindLevel > 0.1);
        Assert.Equal(skyF, ctx.AirTempF, Digits);
    }

    /// BOD-19 kept: a shelter's wind cover cuts the one wind at the body, so a body behind a windbreak loses less heat
    /// than the same body in the open, though the windbreak keeps no warmth in.
    [Fact]
    public void ASheltered_Body_InWind_LosesLessHeat_ThanTheSameBodyInTheOpen()
    {
        var w = Night(SnowyWind with { Rolled = WeatherCondition.Cloudy, PrecipitationPct = 0 });
        var plain = Ordinary(w, Terrain.Plain);
        var open = Waiting(w, plain);
        Shelters.Place(w, plain, new ShelterDef("Windbreak", ShelterKind.FallenTree, Insulation: 0, Overhead: 0, Wind: 0.7, InsulationCap: 0, OverheadCap: 0, WindCap: 0.7));
        var sheltered = Waiting(w, plain);
        var body = w.Agent(P).Body;
        Assert.True(sheltered.WindLevel < open.WindLevel - 0.1, $"sheltered wind {sheltered.WindLevel:F3} vs open {open.WindLevel:F3}");
        Assert.Equal(open.AirTempF, sheltered.AirTempF, Digits);
        double loss(SurvivalContext c) => Body.CalculateHeatBalance(body, c).SensibleLossKcalPerHour;
        Assert.True(loss(sheltered) < loss(open) * 0.9, $"sheltered {loss(sheltered):F0} vs open {loss(open):F0} kcal/h");
    }

    /// A sealed snow shelter in the windiest place there is still leaves the body no wind.
    [Fact]
    public void SealedSnowShelter_InTheWindGap_LeavesTheBodyNoWind()
    {
        var w = Night(SnowyWind);
        var gap = WindGap(w);
        Shelters.Place(w, gap, new ShelterDef("Snow shelter", ShelterKind.SnowShelter, Wind: 1.0, WindCap: 1.0));
        Assert.True(Waiting(w, gap).WindLevel < 0.01);
    }

    // ---- what Exposure.At holds ----

    [Fact]
    public void Exposure_AtABody_IsWhatTheBodyReads()
    {
        var w = Night(SnowyWind);
        var tile = WindGap(w);
        w.Agent(P).Tile = tile;
        var e = Exposure.At(w, tile, Cover.Open(P), 0);
        var ctx = Sim.Surroundings(w, w.Agent(P), new Wait(P));
        Assert.Equal(e.AirF, ctx.AirTempF);
        Assert.Equal(e.WindLevel, ctx.WindLevel);
        Assert.Equal(e.FireDryingWindLevel, ctx.FireDryingWindLevel);
        Assert.Equal(e.OverheadCoverLevel, ctx.OverheadCoverLevel);
        Assert.Equal(e.GroundWettingPctPerMinute, ctx.GroundWettingPctPerMinute);
        // The ground and a carcass feel the air itself; a body's adds the falling snow, and no wind. The Wind Gap is
        // 8 °F colder than the sky.
        Assert.Equal(SnowyWind.TemperatureF - 8, e.SurfaceAirF, Digits);
        Assert.Equal(Exposure.Surface(w, tile, w.Minute).AirTemperatureF, e.SurfaceAirF);
        Assert.Equal(Exposure.WeatheredAirF(Weather.At(w, w.Minute), 0, -8), e.AirF, Digits);
    }

    /// Drying beside a fire reads the tile's wind past the pit's walls, without the shelter's.
    [Fact]
    public void FireDryingWind_OmitsTheShelterOnly()
    {
        var w = Night(SnowyWind);
        var tile = Ordinary(w, Terrain.Plain);
        var cover = new ShelterCover(0.3, 0.3, 0.5);
        var e = Exposure.At(w, tile, Cover.In(cover));
        Assert.Equal(0.6 * 1.2 * (1 - 0.5), e.WindLevel, Digits);
        Assert.Equal(0.6 * 1.2, e.FireDryingWindLevel, Digits);
    }

    [Fact]
    public void WornCover_IsNamed_ButNotBuiltYet()
    {
        var w = Night(SnowyWind);
        Assert.Throws<NotSupportedException>(() => Exposure.At(w, w.Agent(P).Tile, Cover.Worn(P)));
    }

    // ---- where the wind factor is exactly 1, nothing changed ----

    /// Captured from the old wiring (f0223c0) on an ordinary Rock tile (wind factor 1), bit for bit: no
    /// shelter, with and without an open pit burning beside you. Where the tile lets the whole wind
    /// through, tile wind reaching the body changes nothing.
    [Theory]
    // Departures from the old wiring: a level set this minute is read before it fades, so Shivering's heat counts in
    // full, paid from metabolism; the air holds no wind chill and the wind is in the body's heat loss alone; wet clothing
    // dries a little in any weather, slower the colder; and a body at rest burns 1.3 times its basal rate.
    [InlineData(false, 11.525, 0.6, 0.6, 0, -3.0495932036103586, 92.65602997139402, 0.34656650722646626)]
    // As above, and the bark and kindling burn first, so a little more birch burns at minute 30.
    [InlineData(true, 23.160755608696206, 0.6, 0.6, 57.317789580245353, 0.95548852835102882, 98.519351264731824, 0.11664348591732639)]
    public void FactorOneTile_IsBitForBitThePinnedWiring(bool fire, double airF, double wind, double dryingWind, double fireBonusF,
        double rateFPerHour, double coreAfter4hF, double wetAfter4h)
    {
        var w = Night(SnowyWind);
        var rock = Ordinary(w, Terrain.Rock);
        Assert.Equal(1.0, Map.WindFactor(Map.Of(w), rock));
        w.Agent(P).Tile = rock;
        w.Agent(P).Members[0] = TestKit.OldBaselineHuman(); // the old wiring's body
        if (fire)
        {
            var f = new FireState { Tile = rock, Pit = PitType.Open };
            Fire.AddFuel(f, Resource.BirchBark, 0.05);
            Fire.AddFuel(f, Resource.Stick, 1.0);
            Fire.IgniteAll(f);
            Fire.AddFuel(f, Resource.BirchBranch, 3.0);
            var events = new List<WorldEvent>();
            for (int i = 1; i <= 30; i++) Fire.Tick(f, new FireId(0), i, events, windLevel: 0);
            w.Fires[new FireId(w.NextFireId++)] = f;
        }
        var ctx = Sim.Surroundings(w, w.Agent(P), new Wait(P));
        Assert.Equal(airF, ctx.AirTempF);
        Assert.Equal(wind, ctx.WindLevel);
        Assert.Equal(dryingWind, ctx.FireDryingWindLevel);
        Assert.Equal(fireBonusF, ctx.FireBonusF);
        Assert.Equal(rateFPerHour, TestKit.TemperatureChangeFPerHour(w.Agent(P).Body, ctx));
        Sim.Step(w, new Wait(P), 240);
        Assert.Equal(coreAfter4hF, w.Agent(P).Body.CoreTempF);
        Assert.Equal(wetAfter4h, Effects.Severity(w.Agent(P).Body, EffectKind.Wet));
    }
}
