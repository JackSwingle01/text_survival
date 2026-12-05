namespace Survival.Tests;

/// Sim.Feels: the air the person feels doing this here, now, as its shares (#445): the air, the place's own
/// cold, the wind, the sun, rain or snow, the shelter (when the activity keeps them still in it), the fire, a
/// torch, bedding asleep. The same Exposure.At the body lives by, read without changing anything.
public class FeelsTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Cold = new(0, WeatherCondition.Cloudy, -15, 0.5, 0, 0.8, WindDirection.North);

    static World ColdCamp(out TileId camp)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Cold;
        camp = Map.Of(w).Camp;
        return w;
    }

    static double BodyGets(World w, Activity a)
    {
        var s = Sim.Surroundings(w, w.Agent(P), a);
        return s.AirTempF + s.FireBonusF + s.TorchHeatF;
    }

    /// The felt air is still air: in it, with no fire or torch, the body would lose the heat it loses here.
    static void LosesTheSameInStillAir(World w, Activity a, double feltF)
    {
        var body = w.Agent(P).Body;
        var here = Sim.Surroundings(w, w.Agent(P), a);
        var still = here with { AirTempF = feltF, WindLevel = 0, FireBonusF = 0, TorchHeatF = 0 };
        Assert.Equal(Body.CalculateHeatBalance(body, here).SensibleLossKcalPerHour, Body.CalculateHeatBalance(body, still).SensibleLossKcalPerHour, 6);
    }

    static World WindyPlain(double windLevel, out TileId plain)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Cold with { WindLevel = windLevel };
        var m = Map.Of(w);
        plain = (from x in Enumerable.Range(0, m.Width)
                 from y in Enumerable.Range(0, m.Height)
                 let t = new TileId(x, y)
                 where m.TerrainAt(t) == Terrain.Plain && m.SiteAt(t) == null && m.CaveAt(t) == Cave.None
                 select t).First();
        w.Agent(P).Tile = plain;
        return w;
    }

    static double WindShareF(World w)
    {
        var f = Sim.Feels(w, P, new Wait(P));
        return f.FeltF - BodyGets(w, new Wait(P));
    }

    [Theory]
    [InlineData("wait")]
    [InlineData("sleep")]
    [InlineData("walk")]
    public void TheFeltAir_IsWhatTheBodyLivesBy_AndItsTermsAddUp(string what)
    {
        var w = ColdCamp(out _);
        TestKit.Supply(w);
        Sim.Step(w, new Wait(P), 1);
        Activity a = what switch { "wait" => new Wait(P), "sleep" => new Sleep(P), _ => new Travel(P, Direction.East) };
        string before = Save.ToJson(w);
        var f = Sim.Feels(w, P, a);
        Assert.Equal(before, Save.ToJson(w));
        LosesTheSameInStillAir(w, a, f.FeltF);
        Assert.Equal(f.FeltF, f.Terms.Sum(t => t.DeltaF), 9);
        Assert.Equal("Air", f.Terms[0].Factor);
    }

    /// On a world nothing has stepped yet, feeling the air observes nothing: the save is unchanged.
    [Fact]
    public void Feeling_OnAFreshWorld_WritesNothing()
    {
        var w = TestWorlds.Bare(17);
        string before = Save.ToJson(w);
        Sim.Feels(w, P, new Wait(P));
        Sim.Feels(w, P, new Sleep(P));
        Assert.Equal(before, Save.ToJson(w));
    }

    /// At camp the overhang keeps a still body out of the wind; walking out of it, it does not.
    [Fact]
    public void KeepingStillInTheShelter_FeelsWarmer_ThanWalkingOut()
    {
        var w = ColdCamp(out _);
        Sim.Step(w, new Wait(P), 1);
        var still = Sim.Feels(w, P, new Wait(P));
        var walking = Sim.Feels(w, P, new Travel(P, Direction.East));
        Assert.Contains(still.Terms, t => t.Factor == "Shelter" && t.DeltaF > 0);
        Assert.DoesNotContain(walking.Terms, t => t.Factor == "Shelter");
        Assert.True(still.FeltF > walking.FeltF);
    }

    [Fact]
    public void ABurningFire_IsATerm()
    {
        var w = ColdCamp(out var camp);
        TestKit.Supply(w);
        Sim.Step(w, new Wait(P), 1);
        var light = Verbs.At(w, P).Tile.Single(v => v.Activity is StartFire);
        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++) Sim.Step(w, light.Activity, 1);
        Sim.Step(w, new AddFuel(P, Resource.BirchBranch, 1), 1);
        Sim.Step(w, new Wait(P), 20);
        Assert.Contains(Sim.Feels(w, P, new Wait(P)).Terms, t => t.Factor == "Fire" && t.DeltaF > 1);
    }

    /// The fire's share is the heat the body takes: its radiant heat fades from the setpoint and is gone at a sweat
    /// (Body's fire heat), so a body that warm feels only the fire's warming of the air (#769).
    [Fact]
    public void TheFiresShare_IsOnlyTheHeatTheBodyTakes()
    {
        var w = ColdCamp(out var camp);
        TestKit.Supply(w);
        Sim.Step(w, new Wait(P), 1);
        var light = Verbs.At(w, P).Tile.Single(v => v.Activity is StartFire);
        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++) Sim.Step(w, light.Activity, 1);
        Sim.Step(w, new AddFuel(P, Resource.BirchBranch, 1), 1);
        Sim.Step(w, new Wait(P), 20);
        double FireShare(double coreF)
        {
            w.Agent(P).Body.CoreTempF = coreF;
            var feeling = Sim.Feels(w, P, new Wait(P));
            return feeling.Terms.Where(t => t.Factor == "Fire").Sum(t => t.DeltaF) - feeling.Exposure.Warmth.AirHeatF;
        }
        Assert.True(FireShare(Body.BaseCoreTempF) > 1, $"radiant share at the setpoint {FireShare(Body.BaseCoreTempF):F1} F");
        Assert.True(FireShare(Body.SweatingThresholdF - 0.2) < FireShare(Body.BaseCoreTempF));
        Assert.Equal(0, FireShare(Body.SweatingThresholdF), 9);
    }

    /// The wind's share is this body's: the same wind takes less from a body in warmer clothes (#444).
    [Fact]
    public void WarmerClothing_ShrinksTheWindsShare()
    {
        var w = WindyPlain(0.5, out _);
        double light = WindShareF(w);
        w.Agent(P).Body.Worn.AddRange(Items.StartingClothes());
        Assert.True(w.Agent(P).Body.ClothingClo > 2);
        double warm = WindShareF(w);
        Assert.True(light < -5, $"the wind's share in light clothes {light:F1} F");
        Assert.True(warm > light + 2, $"warm clothes {warm:F1} F vs light {light:F1} F");
    }

    /// In a calm there is no wind to feel: the felt air is what the body gets, and there is no Wind share.
    [Fact]
    public void InACalm_TheWindHasNoShare()
    {
        var w = WindyPlain(0, out _);
        var f = Sim.Feels(w, P, new Wait(P));
        Assert.Equal(BodyGets(w, new Wait(P)), f.FeltF, 9);
        Assert.DoesNotContain(f.Terms, t => t.Factor == "Wind");
    }

    static readonly string[] Order = ["Air", "Place", "Wind", "Sun", "Rain", "Snow", "Shelter", "Fire", "Torch", "Bedding"];

    /// Property: whatever the sky, the tile and the activity, the shares come in their order, each that is shown
    /// moves the felt air, and they add up to it.
    [Fact]
    public void TheShares_AddUpToTheFeltAir_AndEachMovesIt()
    {
        var conditions = Enum.GetValues<WeatherCondition>();
        var r = new Random(445);
        var m = Map.Of(TestWorlds.Bare(17));
        for (int i = 0; i < 60; i++)
        {
            var w = TestWorlds.Bare(17);
            w.FixedWeather = new WeatherSample(0, conditions[r.Next(conditions.Length)], r.Next(-40, 15), r.NextDouble() * 1.2,
                r.NextDouble() < 0.3 ? 0 : r.NextDouble(), r.NextDouble(), WindDirection.North);
            w.Minute = r.Next(0, 24 * 60);
            w.Agent(P).Tile = i % 3 == 0 ? Map.Of(w).Camp : new TileId(r.Next(m.Width), r.Next(m.Height));
            Activity a = (i % 4) switch { 0 => new Wait(P), 1 => new Sleep(P), 2 => new Travel(P, Direction.East), _ => new Rest(P) };
            var f = Sim.Feels(w, P, a);
            string where = $"case {i}: {w.FixedWeather} at {w.Agent(P).Tile}, {a.GetType().Name}: {string.Join(", ", f.Terms)}";
            Assert.Equal(f.FeltF, f.Terms.Sum(t => t.DeltaF), 9);
            // Less the body's wind, the felt air is the air, fire and torch heat the body lives by this minute.
            Assert.Equal(BodyGets(w, a), f.FeltF - f.Terms.Where(t => t.Factor == "Wind").Sum(t => t.DeltaF), 6);
            Assert.Equal("Air", f.Terms[0].Factor);
            Assert.All(f.Terms.Skip(1), t => Assert.True(t.DeltaF != 0, where));
            var idx = f.Terms.Select(t => Array.IndexOf(Order, t.Factor)).ToList();
            Assert.True(idx.All(x => x >= 0) && idx.SequenceEqual(idx.Order()) && idx.Distinct().Count() == idx.Count, where);
        }
    }

    /// On a tile with its own cold (a pass stage, the Wind Gap) the Place share is that difference.
    [Fact]
    public void OnATileWithItsOwnCold_ThePlaceShare_IsIt()
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Cold;
        var m = Map.Of(w);
        var site = (from x in Enumerable.Range(0, m.Width)
                    from y in Enumerable.Range(0, m.Height)
                    let t = new TileId(x, y)
                    where Map.TemperatureDeltaF(m, t) != 0
                    select t).First();
        w.Agent(P).Tile = site;
        var f = Sim.Feels(w, P, new Wait(P));
        Assert.Equal(Map.TemperatureDeltaF(m, site), f.Terms.Single(t => t.Factor == "Place").DeltaF, 9);
        Assert.Equal(Cold.TemperatureF, f.Terms[0].DeltaF, 9);
    }

    /// The sun and what falls are each their own share, the falling one named by what falls.
    [Theory]
    [InlineData(WeatherCondition.Clear, 0.0, "Sun", 1)]
    [InlineData(WeatherCondition.LightSnow, 0.6, "Snow", -1)]
    [InlineData(WeatherCondition.Blizzard, 0.9, "Snow", -1)]
    [InlineData(WeatherCondition.Rainy, 0.6, "Rain", -1)]
    public void TheSun_AndRainOrSnow_AreTheirOwnShares(WeatherCondition sky, double precipitationPct, string share, int sign)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = new WeatherSample(0, sky, sky == WeatherCondition.Rainy ? 5 : -10, 0, precipitationPct, sky == WeatherCondition.Clear ? 0 : 1, WindDirection.North);
        w.Minute = 3 * 60; // noon
        var m = Map.Of(w);
        w.Agent(P).Tile = (from x in Enumerable.Range(0, m.Width)
                           from y in Enumerable.Range(0, m.Height)
                           let t = new TileId(x, y)
                           where m.TerrainAt(t) == Terrain.Plain && m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && Map.OverheadCover(m, t) == 0
                           select t).First();
        var f = Sim.Feels(w, P, new Wait(P));
        Assert.Equal(sign, Math.Sign(f.Terms.Single(t => t.Factor == share).DeltaF));
        Assert.DoesNotContain(f.Terms, t => t.Factor == "Place");
    }
}
