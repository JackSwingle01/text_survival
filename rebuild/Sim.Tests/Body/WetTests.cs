namespace Survival.Tests;

/// Fuel and hides get wet and dry (#435; spec 2026-11-30-item-effects.md, "Wet"): rain and wet snow through a thing's
/// roof, wet ground under it, nothing in a pack; wet tinder takes no spark, wet fuel burns cooler, a wet hide is not
/// worked; everything dries by the body's rule, slowly even in the cold.
public class WetTests
{
    static readonly AgentId P = AgentId.Player;

    /// The player at camp under a pinned sky, with an empty pack.
    static World Under(WeatherCondition sky, double tempC, double precipitationPct = 0, double windLevel = 0)
    {
        var w = TestWorlds.FreshPlayer(TestWorlds.Bare(17));
        w.FixedWeather = new WeatherSample(0, sky, tempC, windLevel, precipitationPct, 1, WindDirection.North);
        w.Minute = 3 * 60; // nine in the morning
        TestKit.ClearResources(Pack(w));
        Pack(w).Gear.Clear();
        return w;
    }

    static Inventory Pack(World w) => Items.Pack(w, P);

    static TileId Camp(World w) => Map.Of(w).Camp;

    static HeldEffect[] WetAt(double level) => [new(EffectKind.Wet, level, false)];

    static double Wet(Inventory inv, Resource r) => Wetness.Of(inv, r);

    // ---- what wets a thing ----

    [Fact]
    public void TinderOnAPileInTheRain_GetsWet_TheSameTinderInAPackStaysDry_AndThePileLineSaysHowWet()
    {
        var w = Under(WeatherCondition.Rainy, tempC: 5, precipitationPct: 0.8);
        var pile = Items.PileAt(w, Camp(w));
        TestKit.Give(pile, Resource.Tinder, 0.1);
        TestKit.Give(Pack(w), Resource.Tinder, 0.1);
        Sim.Advance(w, 2 * 60);
        Assert.True(Conditions.Blocked(new(Wet(pile, Resource.Tinder)), ItemUse.Spark), $"{Wet(pile, Resource.Tinder)}");
        Assert.Equal(0, Wet(Pack(w), Resource.Tinder));
        Assert.Matches(@", \d+% wet$", Names.Held(pile, Resource.Tinder));
    }

    /// The racks' rule: a roof at least Exposure.DryRoofLevel keeps rain off what is under it.
    [Fact]
    public void TinderOnAPileUnderARoof_StaysDryInTheRain()
    {
        var w = Under(WeatherCondition.Rainy, tempC: 5, precipitationPct: 0.8);
        w.Shelters.Remove(Camp(w)); // the camp's own, too open to keep rain off
        Shelters.Place(w, Camp(w), new ShelterDef("Lean-to", ShelterKind.LeanTo, Insulation: 0.3, Overhead: 0.8, Wind: 0.5,
            InsulationCap: 0.3, OverheadCap: 0.8, WindCap: 0.5));
        var pile = Items.PileAt(w, Camp(w));
        TestKit.Give(pile, Resource.Tinder, 0.1);
        Sim.Advance(w, 60);
        Assert.Equal(0, Wet(pile, Resource.Tinder));
    }

    [Fact]
    public void SnowFallingInAFrost_WetsNothing_ButSnowInAThaw_Does()
    {
        var frost = Under(WeatherCondition.LightSnow, tempC: -10, precipitationPct: 0.8);
        var thaw = Under(WeatherCondition.LightSnow, tempC: 0.5, precipitationPct: 0.8);
        foreach (var w in new[] { frost, thaw }) TestKit.GivePieces(Items.PileAt(w, Camp(w)), Resource.Stick, 1);
        Sim.Advance(frost, 60);
        Sim.Advance(thaw, 60);
        Assert.Equal(0, Wet(frost.Tiles[Camp(frost)].Pile!, Resource.Stick));
        Assert.True(Wet(thaw.Tiles[Camp(thaw)].Pile!, Resource.Stick) > 0);
    }

    [Fact]
    public void APileOnWetGround_GetsWet_TheSameThingsInAHungCache_DontButInAStonePit_Do()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: 5);
        var camp = Camp(w);
        TestKit.EditGround(w, camp, (g, _) =>
        {
            g.Layers[0].FrozenFractionPct = 0;
            g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = 0.05 });
        });
        Assert.True(Ground.Within(w, camp).StandingLiquidM > 0);
        var hung = Caches.Place(w, camp, CacheKind.TreeHung);
        var pit = Caches.Place(w, camp, CacheKind.StonePit);
        TestKit.GivePieces(Items.PileAt(w, camp), Resource.Stick, 2);
        TestKit.GivePieces(w.Caches[hung].Contents, Resource.Stick, 2);
        TestKit.GivePieces(w.Caches[pit].Contents, Resource.Stick, 2);
        Sim.Advance(w, 60);
        Assert.True(Wet(w.Tiles[camp].Pile!, Resource.Stick) > 0.1, $"{Wet(w.Tiles[camp].Pile!, Resource.Stick)}");
        Assert.Equal(0, Wet(w.Caches[hung].Contents, Resource.Stick));
        Assert.True(Wet(w.Caches[pit].Contents, Resource.Stick) > 0.1);
    }

    [Fact]
    public void AWetHideInAProjectOnATile_DriesLikeOneOnAPile()
    {
        var w = Under(WeatherCondition.Clear, tempC: 10);
        var camp = Camp(w);
        var project = new TileProject { Recipe = "snow_shelter" };
        Items.AddPiece(project.Materials, Resource.Hide, 1.5, WetAt(0.6));
        w.Projects[camp] = project;
        var pile = Items.PileAt(w, camp);
        Items.AddPiece(pile, Resource.Hide, 1.5, WetAt(0.6));
        Sim.Advance(w, 6 * 60);
        Assert.True(Wet(pile, Resource.Hide) < 0.6, $"{Wet(pile, Resource.Hide)}");
        Assert.Equal(Wet(pile, Resource.Hide), Wet(project.Materials, Resource.Hide), 6);
    }

    [Fact]
    public void AWetHideInAProjectInAPack_Dries()
    {
        var w = Under(WeatherCondition.Clear, tempC: 10);
        var project = new MakeProject { Recipe = "stone_club" };
        Items.AddPiece(project.Materials, Resource.Hide, 1.5, WetAt(0.6));
        (Pack(w).Projects ??= []).Add(project);
        Sim.Advance(w, 6 * 60);
        Assert.True(Wet(project.Materials, Resource.Hide) < 0.6, $"{Wet(project.Materials, Resource.Hide)}");
    }

    [Fact]
    public void ThingsThatDontGetWet_StayDry()
    {
        var w = Under(WeatherCondition.Rainy, tempC: 5, precipitationPct: 0.8);
        var pile = Items.PileAt(w, Camp(w));
        TestKit.GivePieces(pile, Resource.Stone, 1);
        Sim.Advance(w, 60);
        Assert.Equal(0, Wet(pile, Resource.Stone));
    }

    // ---- what wets a body ----

    /// The ground wets a body the same however it is held (#588); only bedding slept on keeps it off.
    [Fact]
    public void WetGround_SoaksStandingKneelingAndLyingAlike_AndLessAsleepOnBedding()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: 5);
        var camp = Camp(w);
        TestKit.EditGround(w, camp, (g, _) =>
        {
            g.Layers[0].FrozenFractionPct = 0;
            g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Water, ThicknessM = 0.05 });
        });
        var me = w.Agent(P);
        Assert.Equal(camp, me.Tile);
        Assert.NotNull(Shelters.BeddingOn(w, camp));
        double WetAfterAMinute(Activity a) =>
            Body.Process(me.Body, Sim.Surroundings(w, me, a), 1).Effects.Where(e => e.Kind == EffectKind.Wet).Sum(e => e.Severity);

        double standing = WetAfterAMinute(new Wait(P));
        Assert.True(standing > 0);
        Assert.Equal(standing, WetAfterAMinute(new Drink(P)), 9); // kneeling
        Assert.Equal(standing, WetAfterAMinute(new Rest(P)), 9); // lying awake
        Assert.True(WetAfterAMinute(new Sleep(P)) < standing * 0.5, "asleep on the camp's bedding");
    }

    // ---- drying ----

    [Fact]
    public void BelowFreezingWithNoFire_AWetThingAndAWetBody_BothDry_Slowly()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: -10);
        var pile = Items.PileAt(w, Camp(w));
        Items.AddKg(pile, Resource.Tinder, 0.1, WetAt(0.6));
        var body = w.Agent(P).Body;
        Effects.Add(body, EffectKind.Wet, 0.6);
        Sim.Advance(w, 6 * 60);
        double thing = Wet(pile, Resource.Tinder), bodyWet = Effects.Severity(body, EffectKind.Wet);
        Assert.InRange(thing, 0.4, 0.6 - 1e-6);
        Assert.InRange(bodyWet, 0.4, 0.6 - 1e-6);
    }

    [Fact]
    public void DryingNeverStops_AndIsSlowerTheColder()
    {
        double last = double.PositiveInfinity;
        for (double airF = 32; airF >= -60; airF -= 4)
        {
            double perHour = Wetness.DryingPerHour(fireF: 0, airF, windLevel: 0, falling: false);
            Assert.True(perHour > 0 && perHour < last, $"{airF} °F: {perHour}");
            last = perHour;
        }
        // Above freezing the warm air dries faster than the floor, and a fire faster again.
        Assert.True(Wetness.DryingPerHour(0, 50, 0, false) > Wetness.DryingPerHour(0, 32, 0, false));
        Assert.True(Wetness.DryingPerHour(10, 0, 0, false) > Wetness.DryingPerHour(0, 50, 0, false));
    }

    [Fact]
    public void WetTinderInAPack_DriesBesideAFire()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: -5);
        MakeTests.Burning(w);
        Items.AddKg(Pack(w), Resource.Tinder, 0.1, WetAt(0.8));
        Sim.Advance(w, 60);
        Assert.True(Wet(Pack(w), Resource.Tinder) < 0.5, $"{Wet(Pack(w), Resource.Tinder)}");
    }

    // ---- what wet does ----

    [Fact]
    public void WetTinder_WontLight_AndSaysWhy_OnceDried_ItLights()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: 10, windLevel: 0.2);
        Pack(w).Gear.Add(Items.Make("fire_striker"));
        Items.AddKg(Pack(w), Resource.Tinder, 0.1, WetAt(0.8));
        var strike = new StartFire(P, ToolType.FireStriker, Resource.Tinder, Verbs.TinderKg, 0);
        var refused = Sim.Refusal(w, strike);
        Assert.NotNull(refused);
        Assert.Contains("too wet", refused.Reason);
        Sim.Advance(w, 16 * 60);
        Assert.False(Conditions.Blocked(new(Wet(Pack(w), Resource.Tinder)), ItemUse.Spark), $"{Wet(Pack(w), Resource.Tinder)}");
        Assert.Null(Sim.Refusal(w, strike));
    }

    [Fact]
    public void AStrike_TakesTheDryTinder_OverASurerWetOne()
    {
        var pack = new Inventory();
        Items.AddKg(pack, Resource.BirchBark, 0.1, WetAt(0.9));
        TestKit.Give(pack, Resource.Tinder, 0.1);
        Assert.Equal(Resource.Tinder, Fire.TinderToStrike(pack));
    }

    [Fact]
    public void AWetLog_GivesLessHeat_ThanADryOne()
    {
        double HeatAfterALog(double wet)
        {
            var w = Under(WeatherCondition.Cloudy, tempC: -5);
            MakeTests.Burning(w, birchKg: 3);
            Items.AddPiece(Pack(w), Resource.OakFirewood, 3, wet > 0 ? WetAt(wet) : null);
            Assert.Null(Sim.Refusal(w, new AddFuel(P, Resource.OakFirewood, 3)));
            Sim.Step(w, new AddFuel(P, Resource.OakFirewood, 3), 1);
            Sim.Advance(w, 20);
            return Fire.HeatOutputF(w.Fires[Fire.PitAt(w, Camp(w))!.Value], 0);
        }
        double dry = HeatAfterALog(0), wet = HeatAfterALog(1);
        Assert.True(wet < dry, $"wet {wet} against dry {dry}");
    }

    [Fact]
    public void AWetLog_CatchesSlower_ThanADryOne()
    {
        double CaughtKg(double wet)
        {
            var w = Under(WeatherCondition.Cloudy, tempC: -5);
            MakeTests.Burning(w, birchKg: 3);
            var f = w.Fires[Fire.PitAt(w, Camp(w))!.Value];
            Sim.Advance(w, 15);
            Fire.AddFuel(f, Resource.OakFirewood, 3, wet);
            Sim.Advance(w, 5);
            return f.BurningKg.GetValueOrDefault(Resource.OakFirewood);
        }
        double dry = CaughtKg(0), wet = CaughtKg(1);
        Assert.True(dry > 0 && wet < dry, $"wet {wet} against dry {dry}");
    }

    [Fact]
    public void AWetHide_CantBeScraped_UntilItDries()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: 10, windLevel: 0.2);
        Pack(w).Gear.Add(Items.Make("flint_knife"));
        Items.AddPiece(Pack(w), Resource.Hide, 1.5, WetAt(0.6));
        var scrape = new Make(P, "scrape_hide");
        var refused = Sim.Refusal(w, scrape);
        Assert.NotNull(refused);
        Assert.Contains("too wet", refused.Reason);
        Sim.Advance(w, 16 * 60);
        Assert.False(Conditions.Blocked(new(Wet(Pack(w), Resource.Hide)), ItemUse.Handwork));
        Assert.Null(Sim.Refusal(w, scrape));
    }

    /// The rack is where a wet hide dries: it goes on, and cures only once it is dry enough.
    [Fact]
    public void AWetHide_OnTheRack_DoesNotCure_UntilItDries()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: -12);
        var rack = Stations.Build(w, Camp(w));
        Items.AddPiece(Pack(w), Resource.ScrapedHide, 2.4, WetAt(0.25));
        Assert.Null(Sim.Refusal(w, new PutOn(P, "cure_hide", rack)));
        Sim.Step(w, new PutOn(P, "cure_hide", rack), 1);
        var t = Assert.Single(w.Racks[rack].Work.Working);
        Sim.Advance(w, 2 * 60);
        Assert.True(Conditions.Blocked(Wetness.WaterOf(t.Put, t.Input), ItemUse.StationWork));
        Assert.Equal(0, t.DonePct);
        Sim.Advance(w, 12 * 60);
        Assert.False(Conditions.Blocked(Wetness.WaterOf(t.Put, t.Input), ItemUse.StationWork));
        Assert.True(t.DonePct > 0);
    }

    [Fact]
    public void ThePackLine_ReadsHowWet()
    {
        var inv = new Inventory();
        Items.AddKg(inv, Resource.Tinder, 0.1, WetAt(0.4));
        Assert.EndsWith(", 40% wet", Names.Held(inv, Resource.Tinder));
        Items.AddPiece(inv, Resource.Stick, 0.3, WetAt(0.2));
        Items.AddPiece(inv, Resource.Stick, 0.4, WetAt(0.7));
        Assert.EndsWith(", 20–70% wet", Names.Held(inv, Resource.Stick));
    }

    [Fact]
    public void ASavedAndLoadedWorld_KeepsWetFuelOnAFire_AndAWetPiece()
    {
        var w = Under(WeatherCondition.Cloudy, tempC: -5);
        MakeTests.Burning(w, birchKg: 3);
        Items.AddPiece(Pack(w), Resource.OakFirewood, 3, WetAt(0.7));
        Items.AddPiece(Pack(w), Resource.OakFirewood, 2, WetAt(0.5));
        Sim.Step(w, new AddFuel(P, Resource.OakFirewood, 2), 1);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Items.PiecesOf(Pack(w), Resource.OakFirewood), Items.PiecesOf(Items.Pack(loaded, P), Resource.OakFirewood));
        var pit = Fire.PitAt(w, Camp(w))!.Value;
        Assert.True(Fire.WetLevel(w.Fires[pit], Resource.OakFirewood) > 0);
        Assert.Equal(Fire.WetLevel(w.Fires[pit], Resource.OakFirewood), Fire.WetLevel(loaded.Fires[pit], Resource.OakFirewood));
    }

    /// Damp ground always leaves a trace, so wet is told past 10% and over below 5%, each once (#682).
    [Fact]
    public void Wet_IsToldOncePastTenPercent_AndOverOnceBelowFive()
    {
        var w = TestWorlds.Bare(17);
        var player = w.Agents[AgentId.Player];
        var events = new List<WorldEvent>();
        var rain = new SurvivalContext { AirTempF = 50, Precipitation = Precipitation.Rain, PrecipitationPct = 1.0, WindLevel = 0.2 };
        var dry = new SurvivalContext { AirTempF = 70, WindLevel = 0.5 };
        Effects.Set(player.Body, EffectKind.Wet, 0.08);
        for (int m = 0; m < 6 * 60; m++) { player.Body.CoreTempF = Body.BaseCoreTempF; Body.Tick(w, player, rain, events); }
        Assert.True(Effects.Severity(player.Body, EffectKind.Wet) > 0.1);
        Assert.Single(events.OfType<EffectStarted>(), e => e.Kind == EffectKind.Wet);
        Assert.DoesNotContain(events, e => e is EffectEnded { Kind: EffectKind.Wet });
        for (int m = 0; m < 48 * 60 && Effects.Has(player.Body, EffectKind.Wet); m++) { player.Body.CoreTempF = Body.BaseCoreTempF; Body.Tick(w, player, dry, events); }
        Assert.Single(events.OfType<EffectStarted>(), e => e.Kind == EffectKind.Wet);
        Assert.Single(events.OfType<EffectEnded>(), e => e.Kind == EffectKind.Wet);
    }
}
