namespace Survival.Tests;

/// Light is a level from full dark to full day (Weather.LightLevel): the season's sun, dimmed by cloud, raised by a flame.
/// Work reads it as a modifying condition, slower and riskier in dim light, refused only in the dark with no flame.
public class LightTests
{
    static readonly AgentId P = AgentId.Player;
    const int Jan15 = 15, Apr15 = 105, Jul2 = 183, Sep23 = 266, Dec21 = 355; // days of the year
    static readonly long[] Midnights = [.. new[] { Jan15, Jul2, Apr15, Sep23, Dec21 }.Select(Midnight)];

    static long Midnight(int dayOfYear) => Weather.MinuteOn(dayOfYear) - Weather.MinuteOfDay(Weather.MinuteOn(dayOfYear));

    static World Sky(double cloudPct)
    {
        var w = TestWorlds.FreshPlayer(TestWorlds.Bare(17));
        w.FixedWeather = new WeatherSample(0, cloudPct > 0.5 ? WeatherCondition.Cloudy : WeatherCondition.Clear, 5, 0.1, 0, cloudPct, WindDirection.North);
        return w;
    }

    static TileId Camp(World w) => Map.Of(w).Camp;

    static void LightAPit(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = Camp(w), BurningKg = { [Resource.BirchBranch] = 5 } };

    static void CarryATorch(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = Camp(w), CarriedBy = P, TorchMinutesLeft = 60 };

    static double LightAt(World w, long minute) { w.Minute = minute; return Weather.LightLevel(w, Camp(w)); }

    // ---- properties ----

    [Fact]
    public void Light_IsAlwaysBetweenDarkAndDay()
    {
        foreach (double cloud in new[] { 0, 0.5, 1 })
            foreach (bool flame in new[] { false, true })
            {
                var w = Sky(cloud);
                if (flame) LightAPit(w);
                for (long m = 0; m < 365 * 1440; m += 37)
                {
                    double light = LightAt(w, m);
                    Assert.InRange(light, 0, 1);
                }
            }
    }

    /// No cliff: under a steady sky the light moves by a small amount a minute, at season changes too.
    [Fact]
    public void Daylight_ChangesByABoundedAmountEachMinute()
    {
        foreach (double cloud in new[] { 0, 1 })
        {
            var w = Sky(cloud);
            double previous = Weather.DaylightLevel(w, 0);
            for (long m = 1; m < 365 * 1440; m++)
            {
                double now = Weather.DaylightLevel(w, m);
                Assert.True(Math.Abs(now - previous) <= 0.02, $"light jumped {previous:0.000} → {now:0.000} at minute {m}");
                previous = now;
            }
        }
    }

    [Fact]
    public void AFlame_NeverMakesItDarker()
    {
        var dark = Sky(0.5);
        var lit = Sky(0.5);
        LightAPit(lit);
        for (long m = 0; m < 365 * 1440; m += 13)
            Assert.True(LightAt(lit, m) >= LightAt(dark, m), $"a fire darkened minute {m}");
    }

    [Fact]
    public void HeavierCloud_NeverMakesItBrighter()
    {
        var thin = Sky(0.2);
        var thick = Sky(0.9);
        for (long m = 0; m < 365 * 1440; m += 13)
            Assert.True(LightAt(thick, m) <= LightAt(thin, m), $"cloud brightened minute {m}");
    }

    [Fact]
    public void Light_RisesThroughDawn_AndFallsThroughDusk()
    {
        var w = Sky(0);
        foreach (long midnight in Midnights)
        {
            for (int m = 1; m <= 12 * 60; m++)
                Assert.True(Weather.DaylightLevel(w, midnight + m) >= Weather.DaylightLevel(w, midnight + m - 1), $"fell at dawn, minute {m}");
            for (int m = 12 * 60 + 1; m < 1440; m++)
                Assert.True(Weather.DaylightLevel(w, midnight + m) <= Weather.DaylightLevel(w, midnight + m - 1), $"rose at dusk, minute {m}");
            Assert.Equal(0, Weather.DaylightLevel(w, midnight));
            Assert.Equal(1, Weather.DaylightLevel(w, midnight + 12 * 60));
        }
    }

    // ---- worked examples ----

    static (int From, int To) WorkLight(long midnight)
    {
        var w = Sky(0);
        var minutes = Enumerable.Range(0, 1440).Where(m => !Work.TooDarkToWork(SetMinute(w, midnight + m), w.Agent(P))).ToList();
        return (minutes.First(), minutes.Last() + 1);
    }

    static World SetMinute(World w, long minute) { w.Minute = minute; return w; }

    [Theory]
    [InlineData(Jan15, 7, 17)]
    [InlineData(Jul2, 3, 21)]
    [InlineData(Apr15, 4, 20)]
    public void UnderAClearSky_WorkLight_FollowsTheSeason(int dayOfYear, int fromHour, int toHour)
    {
        var (from, to) = WorkLight(Midnight(dayOfYear));
        Assert.InRange(from, fromHour * 60, fromHour * 60 + 45);
        Assert.InRange(to, toHour * 60 - 45, toHour * 60);
    }

    // ---- work reads it ----

    [Fact]
    public void TheSameWork_TakesLongerAndGoesWrongMoreOften_AtDuskThanAtNoon()
    {
        var w = Sky(0);
        var r = Recipes.Get("crude_edge");
        var pack = Items.Pack(w, P);
        double FailurePct() => Making.Odds(w, w.Agent(P), r).Outcomes.Where(o => o.Outcome.FailureLike).Sum(o => o.Odds.TotalPct);

        w.Minute = Midnight(Jan15) + 12 * 60;
        double noonRate = Making.WorkPerMinute(w, w.Agent(P), pack, r), noonFailure = FailurePct();
        w.Minute = Midnight(Jan15) + 16 * 60 + 25;
        Assert.False(Work.TooDarkToWork(w, w.Agent(P)));
        Assert.True(Making.WorkPerMinute(w, w.Agent(P), pack, r) < noonRate * 0.9);
        Assert.True(FailurePct() > noonFailure * 1.1);
    }

    [Fact]
    public void Work_IsRefusedInTheDark_AndAllowedWithATorchOrBesideAFire()
    {
        World Night()
        {
            var w = Sky(0);
            w.Minute = Midnight(Jan15) + 23 * 60;
            TestKit.Give(Items.Pack(w, P), Resource.Stone, 0.3);
            return w;
        }
        var dark = Night();
        Assert.Equal(Work.TooDark, Sim.Refusal(dark, new Make(P, "crude_edge"))?.Reason);

        var fire = Night();
        LightAPit(fire);
        Assert.Null(Sim.Refusal(fire, new Make(P, "crude_edge")));

        var torch = Night();
        CarryATorch(torch);
        Assert.Null(Sim.Refusal(torch, new Make(P, "crude_edge")));
    }

    static double NightLight(Action<World, TileId> light, int tilesOff)
    {
        var w = NoticingTests.Plain();
        w.Minute = 15 * 60;
        light(w, NoticingTests.Centre);
        return Weather.LightLevel(w, NoticingTests.East(tilesOff));
    }

    static void Pit(World w, TileId at, double kg) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = at, BurningKg = { [Resource.BirchBranch] = kg } };

    static void Embers(World w, TileId at) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = at, HasEmbers = true, EmberDurationHours = 2, EmberHoursRemaining = 2, EmberStartTempF = 800 };

    static void Torch(World w, TileId at) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = at, CarriedBy = NoticingTests.Person(w, at).Id, TorchMinutesLeft = 60 };

    /// The ticket's numbers: an ordinary campfire gives full sight within a tile and nothing by about four, a torch
    /// about half that; embers light nothing, their own tile included.
    [Fact]
    public void AFlame_LightsTheTilesAroundIt_FallingOffWithDistance()
    {
        double At(int tiles, double kg = 2) => NightLight((w, t) => Pit(w, t, kg), tiles);
        Assert.Equal(1, Weather.SeeingPct(At(1)));
        Assert.InRange(Weather.SeeingPct(At(2)), 0.4, 0.8);
        Assert.InRange(Weather.SeeingPct(At(3)), 0.1, 0.4);
        Assert.Equal(0, At(4));

        double Torchlit(int tiles) => NightLight(Torch, tiles);
        Assert.Equal(1, Weather.SeeingPct(Torchlit(0)));
        Assert.InRange(Weather.SeeingPct(Torchlit(1)), 0.4, 0.9);
        Assert.Equal(0, Torchlit(2));

        Assert.Equal(0, NightLight(Embers, 0));
        Assert.Equal(0, NightLight(Embers, 1));
    }

    [Fact]
    public void ABiggerFire_ReachesFurther()
    {
        double[] sizes = [0.3, 1, 2, 5, 10];
        for (int tiles = 1; tiles <= 8; tiles++)
            for (int i = 1; i < sizes.Length; i++)
                Assert.True(NightLight((w, t) => Pit(w, t, sizes[i]), tiles) >= NightLight((w, t) => Pit(w, t, sizes[i - 1]), tiles), $"{sizes[i]} kg, {tiles} tiles off");
        Assert.True(NightLight((w, t) => Pit(w, t, 10), 5) > 0);
    }

    /// Rock stops a fire's light: the tile past a mountain stays dark, and the one beside it does not.
    [Fact]
    public void AFlame_ThrowsNoLightThroughRock()
    {
        var w = NoticingTests.Plain(shape: t => t[NoticingTests.East(1).X, NoticingTests.East(1).Y] = Terrain.Mountain);
        w.Minute = 15 * 60;
        Pit(w, NoticingTests.Centre, 5);
        Assert.Equal(0, Weather.LightLevel(w, NoticingTests.East(2)));
        Assert.True(Weather.LightLevel(w, NoticingTests.East(-2)) > 0);
    }

    [Fact]
    public void Work_GoesOnByAFireBeside_SlowerTheFartherOff_UntilItIsTooFar()
    {
        double Pace(int tiles)
        {
            var w = NoticingTests.Plain();
            w.Minute = 15 * 60;
            Pit(w, NoticingTests.Centre, 2);
            var me = NoticingTests.Person(w, NoticingTests.East(tiles));
            return Work.TooDarkToWork(w, me) ? double.PositiveInfinity : Work.LightTimeFactor(w, me.Tile);
        }
        Assert.Equal(1, Pace(1));
        Assert.True(Pace(2) > Pace(1) && Pace(3) > Pace(2));
        Assert.Equal(double.PositiveInfinity, Pace(4));
    }

    /// A forecast of the dark is the minute the dark comes: under the season's sun, whatever the sky.
    [Theory]
    [InlineData(0.0)]
    [InlineData(1.0)]
    public void TheDarkForecast_IsTheMinuteItGoesDark(double cloud)
    {
        var w = Sky(cloud);
        foreach (long midnight in Midnights)
            for (int m = 0; m < 1440; m += 11)
            {
                long now = midnight + m;
                int untilDark = Weather.MinutesUntilDark(w, now), untilLight = Weather.MinutesUntilDaylight(w, now);
                Assert.True(Weather.IsDarkOut(w, now + untilDark));
                Assert.True(untilDark == 0 || !Weather.IsDarkOut(w, now + untilDark - 1));
                Assert.False(Weather.IsDarkOut(w, now + untilLight));
                Assert.True(untilLight == 0 || Weather.IsDarkOut(w, now + untilLight - 1));
            }
    }
}
