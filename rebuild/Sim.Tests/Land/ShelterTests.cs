namespace Survival.Tests;

/// Shelters, bedding and building them. Temperature goldens are the old Location.GetTemperatureBreakdown
/// with the old camp Overhang (tmp harness p4b/oldshelter).
public class ShelterTests
{
    static readonly AgentId P = AgentId.Player;
    const int Digits = 9;
    static readonly WeatherSample Calm = new(0, WeatherCondition.Clear, -10, 3 / 20.1, 0, 0.3, WindDirection.North);
    static readonly WeatherSample Snowy = new(0, WeatherCondition.LightSnow, -20, 0.6, 0.5, 0.9, WindDirection.North);
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
    static readonly ShelterCover Overhang = new(0.55, 0.3, 0.4);

    static World At(WeatherSample sky)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = sky;
        return w;
    }

    /// An ordinary open tile: not camp, a cave, a pass stage or beside a river.
    static TileId Open(World w)
    {
        var m = Map.Of(w);
        return (from x in Enumerable.Range(0, m.Width)
                from y in Enumerable.Range(0, m.Height)
                let t = new TileId(x, y)
                where m.TerrainAt(t) == Terrain.Plain && t != m.Camp && m.CaveAt(t) == Cave.None && m.StageAt(t) == null && !m.BesideRiver(t)
                select t).First();
    }

    static void LightCampFire(World w)
    {
        var f = new FireState { Tile = Map.Of(w).Camp, Pit = PitType.Open };
        Fire.AddFuel(f, Resource.BirchBark, 0.05);
        Fire.AddFuel(f, Resource.Stick, 1.0);
        Fire.IgniteAll(f);
        Fire.AddFuel(f, Resource.BirchBranch, 3.0);
        var events = new List<WorldEvent>();
        for (int i = 1; i <= 30; i++) Fire.Tick(f, new FireId(0), i, events);
        w.Fires[new FireId(w.NextFireId++)] = f;
    }

    // ---- the old temperature step ----

    [Theory]
    [InlineData("calm", 30.53625944553523, 19.419973477794883)]
    // The snowy sky's air holds no wind chill, which the old step's did. The calm sky had no chill: still the old step.
    [InlineData("snowy", 15.6853543137474, -4.7625253800729865)]
    public void ShelterStep_MatchesOld(string sky, double oldIdleF, double oldMovingF)
    {
        var w = At(sky == "calm" ? Calm : Snowy);
        var camp = Map.Of(w).Camp;
        var s = Weather.At(w, 0);
        // The old game never read wind coverage: with none, the port is the old step exactly.
        Assert.Equal(oldIdleF, Exposure.At(w, camp, Cover.In(Overhang with { WindLevel = 0 })).AirBeforeFireF, Digits);
        Assert.Equal(oldMovingF, Exposure.At(w, camp, Cover.In(default)).AirBeforeFireF, Digits);
        Assert.Equal(oldMovingF, Exposure.Walking(w, camp, s).AirF, Digits);
    }

    /// Wind coverage cuts the wind that reaches you: the old step on a tile whose wind factor is the
    /// camp's 0.4 times what the walls let through. Moving forfeits the shelter (old IsStationary).
    [Theory]
    // The bark and kindling burn first, so the camp fire (bark, kindling, birch, 30 min) has a little more birch burning.
    [InlineData("calm", 30.617350893324215, 19.419973477794883, 112.19672113057332)]
    // The snowy air holds no wind chill, and the fire warms it without one.
    [InlineData("snowy", 16.319943683555618, -4.7625253800729865, 97.46248519128963)]
    public void CampOverhang_ThroughSurroundings_MatchesOldWithWindCoverageRead(string sky, double idleF, double movingF, double effectiveF)
    {
        var w = At(sky == "calm" ? Calm : Snowy);
        Assert.NotNull(Shelters.At(w, Map.Of(w).Camp));
        Assert.Equal(idleF, Sim.Surroundings(w, w.Agent(P), new Wait(P)).AirTempF, Digits);
        Assert.Equal(movingF, Sim.Surroundings(w, w.Agent(P), new Travel(P, Direction.North)).AirTempF, Digits);
        LightCampFire(w);
        var ctx = Sim.Surroundings(w, w.Agent(P), new Wait(P));
        Assert.Equal(effectiveF, ctx.AirTempF + ctx.FireBonusF, Digits);
    }

    [Fact]
    public void ShelterStep_NeverCoolsAWarmDay()
    {
        var s = Mild with { TemperatureC = 25 };
        Assert.Equal(77, Exposure.ShelterStep(77, s, 0.9, s.WindLevel, 0).AirF, Digits);
    }

    /// old game: wind coverage was improved with materials and shown, and nothing read it (bug, fixed).
    /// Walls cut the wind as a fire pit's do: the chill, and the wind through your clothes (drying by a
    /// fire is the exception: see ShelterWalls_DoNotSlowDryingByAFire). Sealed in a snow shelter, the body has next to no wind; walking out, it has the sky's.
    [Fact]
    public void WindCoverage_SealedSnowShelter_LeavesTheBodyNoWind()
    {
        var w = At(Snowy);
        var tile = Open(w);
        w.Agent(P).Tile = tile;
        Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter, Wind: 1.0, WindCap: 1.0));
        Assert.True(Sim.Surroundings(w, w.Agent(P), new Wait(P)).WindLevel < 0.01);
        // Tile wind reaches the body (decision 2026-11-21): the open plain's 1.2.
        Assert.Equal(0.6 * 1.2, Sim.Surroundings(w, w.Agent(P), new Travel(P, Direction.North)).WindLevel, Digits);

        var camp = Map.Of(w).Camp;
        w.Agent(P).Tile = camp;
        // Tile wind reaches the body (decision 2026-11-21): the camp's 0.4.
        Assert.Equal(0.6 * 0.4 * (1 - Overhang.WindLevel), Sim.Surroundings(w, w.Agent(P), new Wait(P)).WindLevel, Digits);
        var s = Weather.At(w, 0);
        Assert.True(Exposure.At(w, camp, Cover.In(Overhang)).AirBeforeFireF > Exposure.At(w, camp, Cover.In(Overhang with { WindLevel = 0 })).AirBeforeFireF);
    }

    /// Old game parity: drying at a fire read the wind less the pit's walls (old SurvivalContext
    /// CalculateEffectiveWindSpeed into SurvivalProcessor's drying), never a shelter's walls; the tile's own wind reaches it as it reaches the body. With no
    /// fire, ambient drying reads the sheltered wind, so walls slow it.
    [Fact]
    public void ShelterWalls_DoNotSlowDryingByAFire_ButSlowAmbientDrying()
    {
        // Ten minutes from soaked: part dried, so the rate shows (a fire dries soaked clothing in about an hour).
        static double WetAfter(SurvivalContext ctx)
        {
            var b = BodyState.BaselineHuman();
            Effects.Set(b, EffectKind.Wet, 1.0);
            double wet = Body.Process(b, ctx, 10).Effects.Single(e => e.Kind == EffectKind.Wet).Severity;
            Assert.InRange(wet, 0.01, 0.999);
            return wet;
        }
        var w = At(Calm with { TemperatureC = 8 }); // above freezing, so ambient drying runs too
        var camp = Map.Of(w).Camp;
        Assert.NotNull(Shelters.At(w, camp));
        double openWind = Weather.At(w, w.Minute).WindLevel;
        double campWind = openWind * Map.WindFactor(Map.Of(w), camp); // the wind at the camp tile, no walls

        // No fire: the walls cut the drying wind.
        var still = Sim.Surroundings(w, w.Agent(P), new Wait(P));
        Assert.True(still.FireBonusF == 0 && still.WindLevel < campWind - 1e-6);
        Assert.True(WetAfter(still) > WetAfter(still with { WindLevel = campWind }) + 1e-6, "walls should slow ambient drying");

        // By a fire: the walls cut the chill (WindLevel) and not the drying.
        LightCampFire(w);
        var byFire = Sim.Surroundings(w, w.Agent(P), new Wait(P));
        var warmth = TestKit.WarmthFor(w, P, Shelters.CoverNow(w, camp, stationary: true));
        Assert.True(byFire.FireBonusF > 0);
        // Tile wind reaches the body (decision 2026-11-21): the camp lets 0.4 of it through.
        Assert.Equal(campWind * (1 - warmth.WindProtectionLevel), byFire.FireDryingWindLevel!.Value, Digits);
        Assert.True(byFire.WindLevel < byFire.FireDryingWindLevel.Value - 1e-6);
        Assert.Equal(WetAfter(byFire with { WindLevel = byFire.FireDryingWindLevel.Value }), WetAfter(byFire), Digits);
    }

    /// The open-wind drying is a pit's (review): a torch in hand dries in the wind the shelter leaves,
    /// and beside a pit the drying wind stays the open one when its heat is withheld because you sweat.
    [Fact]
    public void DryingWind_IsThePitsOnly_AndSteadyAcrossSweating()
    {
        static double WetAfter(SurvivalContext ctx, double coreF)
        {
            var b = BodyState.BaselineHuman();
            b.CoreTempF = coreF;
            Effects.Set(b, EffectKind.Wet, 1.0);
            return Body.Process(b, ctx, 10).Effects.Single(e => e.Kind == EffectKind.Wet).Severity;
        }
        var sheltered = new SurvivalContext { AirTempF = 46, WindLevel = 0.05, FireDryingWindLevel = 0.6 };

        // A torch in a shelter: the shelter's wind, not the open wind.
        var torch = sheltered with { TorchHeatF = 15 };
        Assert.Equal(WetAfter(torch with { FireDryingWindLevel = null }, Body.BaseCoreTempF), WetAfter(torch, Body.BaseCoreTempF), Digits);

        // Beside a pit, too hot to take its heat: still the open wind past the pit's walls.
        var pit = sheltered with { FireBonusF = 20 };
        double hotF = Body.SweatingThresholdF + 0.5;
        Assert.True(WetAfter(pit, hotF) < WetAfter(pit with { FireDryingWindLevel = null }, hotF) - 1e-6,
            "sweating beside a pit, the drying wind fell back to the shelter's");
    }

    /// Old SurvivalContext: a roof over someone keeping still, else the sky's own cover. The ground
    /// under it still gets the rain (Ground reads Map.OverheadCover only).
    [Fact]
    public void Roof_KeepsTheRainOffAStillPerson_NotTheGround()
    {
        var w = At(Snowy);
        var tile = Open(w);
        w.Agent(P).Tile = tile;
        Shelters.Place(w, tile, new ShelterDef("Rock Overhang", ShelterKind.RockOverhang));
        Assert.Equal(0.7, Sim.Surroundings(w, w.Agent(P), new Wait(P)).OverheadCoverLevel, Digits);
        Assert.Equal(0.0, Sim.Surroundings(w, w.Agent(P), new Travel(P, Direction.North)).OverheadCoverLevel, Digits);
        Assert.Equal(0.0, Map.OverheadCover(Map.Of(w), tile));
    }

    /// old game: the fire's heat a shelter held in was air, so a sheltered sleeper by a big fire could
    /// not shift away from it and sweated out every litre (bug, fixed): it is withheld with the
    /// radiant heat once the body sweats.
    [Fact]
    public void ShelterHeldFireHeat_IsWithheldFromASweatingBody()
    {
        var w = At(Calm);
        LightCampFire(w);
        var warmth = TestKit.WarmthFor(w, P, Overhang);
        Assert.True(warmth.ShelterHeatF > 10);
        var ctx = Sim.Surroundings(w, w.Agent(P), new Sleep(P));
        double open = Exposure.At(w, Map.Of(w).Camp, Cover.In(Overhang)).AirBeforeFireF + warmth.AirHeatF;
        Assert.Equal(open, ctx.AirTempF, Digits);
        Assert.Equal(warmth.PitHeatF * 2 + warmth.ShelterHeatF, ctx.FireBonusF, Digits);
    }

    // ---- bedding ----

    [Fact]
    public void CampBedding_SleepsAtFullQuality_AndKeepsTheGroundOff()
    {
        var w = At(Mild);
        var sleep = Sim.Surroundings(w, w.Agent(P), new Sleep(P));
        Assert.Equal(1.0, sleep.BeddingQualityPct);
        Assert.Equal(0.9, sleep.GroundProtectionLevel, Digits); // old 0.5 + quality * 0.4
        Assert.Equal(0.0, Sim.Surroundings(w, w.Agent(P), new Wait(P)).GroundProtectionLevel); // awake
        w.Agent(P).Tile = Open(w);
        sleep = Sim.Surroundings(w, w.Agent(P), new Sleep(P));
        Assert.Equal(SurvivalContext.NoBeddingQualityPct, sleep.BeddingQualityPct);
        Assert.Equal(0.0, sleep.GroundProtectionLevel);
    }

    [Fact]
    public void BetterBedding_HealsSleepFaster()
    {
        double Healed(double quality)
        {
            var w = At(Mild);
            var body = w.Agent(P).Body;
            Body.Damage(body, new DamageInfo(10, DamageType.Blunt, BodyTarget.LeftLeg), w.Rng("test"));
            double Condition() => body.Regions.Sum(r => r.Layers.Sum(l => l.Condition));
            double before = Condition();
            var ctx = Sim.Surroundings(w, w.Agent(P), new Sleep(P)) with { BeddingQualityPct = quality };
            for (int i = 0; i < 10; i++) Body.Update(body, ctx, w.Rng("test"));
            return Condition() - before;
        }
        Assert.True(Healed(1.0) > Healed(SurvivalContext.NoBeddingQualityPct));
    }

    /// old game: WarmthBonus was authored ("applied during sleep") and never read (bug, fixed).
    [Fact]
    public void SleepingBag_WarmsTheSleeper()
    {
        var w = At(Mild);
        Shelters.PlaceBedding(w, Map.Of(w).Camp, BeddingKind.SleepingBag, new Cause(P, "test"));
        double awake = Sim.Surroundings(w, w.Agent(P), new Rest(P)).AirTempF;
        Assert.Equal(awake + 5, Sim.Surroundings(w, w.Agent(P), new Sleep(P)).AirTempF, Digits);
    }

    /// A bed no better than the one there is refused, and costs nothing.
    [Fact]
    public void Bedding_NoBetterThanTheOneThere_IsRefused()
    {
        var w = At(Mild);
        var camp = Map.Of(w).Camp;
        var r = Sim.Step(w, new Make(P, "padded_bedding"), 60);
        Assert.Equal(0, r.MinutesElapsed);
        Assert.Contains("as good as", r.InterruptedReason);
        Assert.Equal(BeddingKind.Camp, w.Beddings[camp].Kind);
        Assert.Empty(w.Projects);
        // A sleeping bag is as good to sleep on and warmer: it replaces the sleeping area.
        TestKit.GivePieces(Items.Pack(w, P), Resource.CuredHide, 4);
        TestKit.GivePieces(Items.Pack(w, P), Resource.Sinew, 6);
        Items.Pack(w, P).Gear.Add(Items.Make("bone_needle")); // sewn (#151)
        Assert.Null(Sim.Refusal(w, new Make(P, "sleeping_bag")));
    }

    /// Bedding is the tile's one bedding location feature, with who made it and a sign (#600): the camp's
    /// was left there; a sleeping bag sewn over it replaces it, made by the sewer.
    [Fact]
    public void MadeBedding_IsTheTilesOneBeddingFeature_WithItsMakerAndASign()
    {
        var w = At(Mild);
        var camp = Map.Of(w).Camp;
        var bed = Assert.Single(LocationFeatures.At(w, camp), f => f.Kind == LocationFeatureKind.Bedding);
        Assert.Contains(Signs.At(w, camp), s => s.Kind == SignKind.Bedding && s.LocationFeature == bed && s.Cause == new Cause(null, Items.StartingCampCause));

        var pack = Items.Pack(w, P);
        TestKit.GivePieces(pack, Resource.CuredHide, 4);
        TestKit.GivePieces(pack, Resource.Sinew, 6);
        pack.Gear.Add(Items.Make("bone_needle"));
        w.Minute = 3 * 60;
        for (int i = 0; i < 10 && w.Beddings[camp].Kind != BeddingKind.SleepingBag; i++) Sim.Step(w, new Make(P, "sleeping_bag"), 60);

        var bag = Assert.Single(LocationFeatures.At(w, camp), f => f.Kind == LocationFeatureKind.Bedding);
        Assert.False(LocationFeatures.Exists(w, bed));
        Assert.Equal("Sleeping bag", Shelters.Bedding(w, bag).Name);
        var sign = Assert.Single(Signs.At(w, camp), s => s.Kind == SignKind.Bedding);
        Assert.Equal((bag, (AgentId?)P), (sign.LocationFeature, sign.Cause?.Who));
    }

    /// old game: new bedding went in behind the old and GetFeature found the old one, so crafting a
    /// better bed at camp did nothing (bug, fixed).
    [Fact]
    public void NewBedding_ReplacesTheOld()
    {
        var w = At(Mild);
        Shelters.PlaceBedding(w, Map.Of(w).Camp, BeddingKind.Makeshift, new Cause(P, "test"));
        Shelters.PlaceBedding(w, Map.Of(w).Camp, BeddingKind.Padded, new Cause(P, "test"));
        Assert.Equal(0.8, Shelters.BeddingOn(w, Map.Of(w).Camp)!.QualityPct);
        Assert.Single(LocationFeatures.At(w, Map.Of(w).Camp), f => f.Kind == LocationFeatureKind.Bedding);
        // Its kind is its feature's index: one of the same kind cannot stand in for it.
        Assert.Throws<InvalidOperationException>(() => Shelters.PlaceBedding(w, Map.Of(w).Camp, BeddingKind.Padded, new Cause(P, "test")));
    }

    // ---- building ----

    static World Builder(out TileId tile)
    {
        var w = TestWorlds.FreshPlayer(At(Mild));
        tile = Open(w);
        w.Agent(P).Tile = tile;
        return w;
    }

    [Fact]
    public void LeanTo_TakesItsBranchesAndHalfAnHour()
    {
        var w = Builder(out var tile);
        var pack = Items.Pack(w, P);
        TestKit.Give(pack, Resource.PineBranch, 14);
        int branches = Items.Count(pack, Resource.PineBranch);
        var r = Sim.Step(w, new Make(P, "lean_to"), 120);
        Assert.Equal(Shelters.BuiltReason, r.Stop);
        Assert.Equal(30, r.MinutesElapsed);
        Assert.Contains(r.Events, e => e is Built { Recipe: "lean_to" });
        Assert.Equal(branches - 6, Items.Count(pack, Resource.PineBranch)); // six branches, whatever they weigh
        var s = Shelters.At(w, tile)!;
        Assert.Equal((0.15, 0.25, 0.20), (s.InsulationLevel, s.OverheadLevel, s.WindLevel));
        Assert.Contains("already a shelter", Sim.Step(w, new Make(P, "snow_shelter"), 10).InterruptedReason);
    }

    /// Resuming a half-built snow shelter checks its shovel and the frost again, and so does every
    /// minute of the work.
    [Fact]
    public void SnowShelter_Resumed_StillNeedsItsShovel()
    {
        var w = At(Snowy);
        var tile = Open(w);
        w.Agent(P).Tile = tile;
        var shovel = Items.Make("bone_shovel");
        Items.Pack(w, P).Gear.Add(shovel);
        Assert.Null(Sim.Step(w, new Make(P, "snow_shelter"), 10).InterruptedReason);
        Items.Pack(w, P).Gear.Remove(shovel);
        double done = w.Projects[tile].MinutesDone;
        var r = Sim.Step(w, new Make(P, "snow_shelter"), 30);
        Assert.Equal((0, "you need something for digging"), (r.MinutesElapsed, r.InterruptedReason));
        Assert.Equal(done, w.Projects[tile].MinutesDone);
        // Lost mid-work, the same reason stops it.
        Assert.Equal("you need something for digging", Making.Minute(w, w.Agent(P), new Make(P, "snow_shelter"), [])?.Words);
        Assert.Equal(done, w.Projects[tile].MinutesDone);
    }

    [Fact]
    public void SnowShelter_Resumed_InAThaw_IsRefused()
    {
        var w = Builder(out var tile); // 41 °F
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        w.Projects[tile] = new TileProject { Recipe = "snow_shelter", MinutesDone = 60 };
        var r = Sim.Step(w, new Make(P, "snow_shelter"), 30);
        Assert.Equal((0, "too warm to build in snow"), (r.MinutesElapsed, r.InterruptedReason));
        Assert.Equal("too warm to build in snow", Making.Minute(w, w.Agent(P), new Make(P, "snow_shelter"), [])?.Words);
        Assert.Equal(60, w.Projects[tile].MinutesDone);
    }

    [Fact]
    public void Build_Refusals_CostNothing()
    {
        var w = Builder(out _);
        var r = Sim.Step(w, new Make(P, "lean_to"), 30);
        Assert.Equal(0, r.MinutesElapsed);
        Assert.Contains("you need", r.InterruptedReason);
        Assert.Equal("you need something for digging", Sim.Step(w, new Make(P, "snow_shelter"), 30).InterruptedReason);
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        Assert.Equal("too warm to build in snow", Sim.Step(w, new Make(P, "snow_shelter"), 30).InterruptedReason);
        Assert.Equal("you have no tent", Sim.Step(w, new Make(P, "tent"), 10).InterruptedReason);
    }

    /// Work left off is picked up again, and anything else waits for it.
    [Fact]
    public void Project_PersistsAcrossSteps_AndBlocksAnotherBuild()
    {
        var w = Builder(out var tile);
        TestKit.GivePieces(Items.Pack(w, P), Resource.PineBranch, 6);
        TestKit.GivePieces(Items.Pack(w, P), Resource.Rope, 2);
        Assert.Null(Sim.Step(w, new Make(P, "lean_to"), 10).InterruptedReason);
        TestKit.GivePieces(Items.Pack(w, P), Resource.BirchBranch, 12);
        Assert.Contains("half-built", Sim.Step(w, new Make(P, "branch_hut"), 10).InterruptedReason);
        Assert.Equal(12, Items.Count(Items.Pack(w, P), Resource.BirchBranch));
        var r = Sim.Step(w, new Make(P, "lean_to"), 60);
        Assert.Equal((Shelters.BuiltReason, 20), (r.Stop, r.MinutesElapsed));
        Assert.Empty(w.Projects);
    }

    /// One improve verb a stat, its material chosen among the carried materials that build shelter.
    [Fact]
    public void Improve_IsOneVerbAStat_WithTheMaterialsAsChoices()
    {
        var w = Builder(out _);
        TestKit.GivePieces(Items.Pack(w, P), Resource.PineBranch, 6);
        Sim.Step(w, new Make(P, "lean_to"), 30);
        foreach (var r in Shelters.Materials.Where(m => m.Value.Shelter).Select(m => m.Key).Take(2)) TestKit.Give(Items.Pack(w, P), r, 1);
        var improve = Verbs.At(w, P).All.Where(v => v.Activity is ImproveShelter).ToList();
        Assert.Equal(Enum.GetValues<ShelterStat>().Length, improve.Count);
        Assert.All(improve, v => Assert.True(v.Variants!.Count >= 2, v.Label));
    }

    static string BuildAndImprove(int chunk, bool reload = false)
    {
        var w = Builder(out _);
        TestKit.GivePieces(Items.Pack(w, P), Resource.PineBranch, 6);
        TestKit.Give(Items.Pack(w, P), Resource.Hide, 3);
        foreach (var (a, total) in new (Activity, int)[] { (new Make(P, "lean_to"), 30), (new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide), 50) })
            for (int done = 0; done < total; done += chunk)
            {
                Sim.Step(w, a, Math.Min(chunk, total - done));
                if (reload) w = TestWorlds.Load(Save.ToJson(w));
            }
        return Save.ToJson(w);
    }

    [Fact]
    public void BuildAndImprove_SameWorld_HoweverTheStepsAreCut_AndThroughASave()
    {
        string whole = BuildAndImprove(80);
        Assert.Equal(whole, BuildAndImprove(1));
        Assert.Equal(whole, BuildAndImprove(7, reload: true));
    }

    /// Building and improving stop the minute the body can no longer do them, as gathering does, not only at the start.
    [Fact]
    public void ABuildOrImprovementUnderWay_StopsTheMinuteTheArmsAreLost()
    {
        var build = Builder(out _);
        TestKit.GivePieces(Items.Pack(build, P), Resource.PineBranch, 6);
        Activity lean = new Make(P, "lean_to");
        Sim.Step(build, lean, 5);
        CrippledVerbsTests.Armless(build.Agent(P).Body);
        var built = Making.Minute(build, build.Agent(P), lean, []);
        Assert.Equal(StopKind.Interrupted, built?.Kind);
        Assert.Contains("arm", built!.Words);

        var improve = Builder(out var tile);
        Shelters.Place(improve, tile, new ShelterDef("Frame", ShelterKind.LeanTo));
        TestKit.Give(Items.Pack(improve, P), Resource.Hide, 5);
        Activity hide = new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide);
        Sim.Step(improve, hide, 5);
        CrippledVerbsTests.Armless(improve.Agent(P).Body);
        var improved = Shelters.Minute(improve, improve.Agent(P), hide, []);
        Assert.Equal(StopKind.Interrupted, improved?.Kind);
        Assert.Contains("arm", improved!.Words);
    }

    /// Old Improve: 0.05 x effectiveness x the room under the cap, per piece, ten minutes a piece.
    [Fact]
    public void Improve_UsesAPieceInTenMinutes_WithDiminishingReturns()
    {
        var w = Builder(out var tile);
        var s = Shelters.Place(w, tile, new ShelterDef("Frame", ShelterKind.LeanTo));
        TestKit.Give(Items.Pack(w, P), Resource.Hide, 5);
        Sim.Step(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide), 10);
        Assert.Equal(4, Items.Have(Items.Pack(w, P), Resource.Hide), Digits);
        // Ten tenths of a piece come close to the old one-piece gain 0.05 * 0.9 * (1 - 0.15/0.5) = 0.0315.
        Assert.InRange(s.InsulationLevel - 0.15, 0.030, 0.0315);
        s.InsulationLevel = s.InsulationCap;
        Assert.Contains("can't be improved", Sim.Step(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide), 10).InterruptedReason);
        Assert.Contains("no use", Sim.Step(w, new ImproveShelter(P, ShelterStat.Wind, Resource.Berries), 10).InterruptedReason);
    }

    /// A piece left part-worked goes into the stat it was being worked into, whatever is improved next (#142 review).
    [Fact]
    public void APartWorkedPiece_GoesIntoTheStatItWasFor_WhenTheWorkTurnsElsewhere()
    {
        var w = Builder(out var tile);
        var s = Shelters.Place(w, tile, new ShelterDef("Frame", ShelterKind.LeanTo));
        TestKit.Give(Items.Pack(w, P), Resource.Hide, 1);
        TestKit.Give(Items.Pack(w, P), Resource.Stone, 0.3);
        Sim.Step(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide), 5);
        Assert.Equal((Resource.Hide, ShelterStat.Insulation), (s.WorkingPiece, s.WorkingPieceStat));
        double halfWay = s.InsulationLevel, overhead = s.OverheadLevel;
        w = TestWorlds.Load(Save.ToJson(w)); // the piece and its stat are saved
        s = Shelters.At(w, tile)!;
        // The same hide turned to another stat: its rest goes where it was going, and with no second hide the work is refused.
        Assert.Contains("no hide", Sim.Step(w, new ImproveShelter(P, ShelterStat.Overhead, Resource.Hide), 1).InterruptedReason);
        Sim.Step(w, new ImproveShelter(P, ShelterStat.Wind, Resource.Stone), 1);
        Assert.True(s.InsulationLevel > halfWay, "the rest of the hide did not reach insulation");
        Assert.Equal(overhead, s.OverheadLevel);
        Assert.Equal((Resource.Stone, ShelterStat.Wind), (s.WorkingPiece, s.WorkingPieceStat));
    }

    /// old game: the pitched tent's item was [JsonIgnore], so after a load it could never be packed (bug, fixed).
    [Fact]
    public void Tent_PitchesAndPacks_ThroughASave()
    {
        var w = Builder(out var tile);
        Items.Pack(w, P).Gear.Add(Items.Make("hide_tent"));
        var r = Sim.Step(w, new Make(P, "tent"), 60);
        Assert.Equal((Shelters.BuiltReason, 10), (r.Stop, r.MinutesElapsed));
        Assert.DoesNotContain(Items.Pack(w, P).Gear, g => g.Kind == "hide_tent");
        Assert.Equal(0.9, Shelters.At(w, tile)!.OverheadLevel);
        w = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Shelters.Packed, Sim.Step(w, new PackTent(P), 5).Stop);
        Assert.Null(Shelters.At(w, tile));
        Assert.Contains(Items.Pack(w, P).Gear, g => g.Kind == "hide_tent");
        Assert.Contains("no tent", Sim.Step(w, new PackTent(P), 5).InterruptedReason);
    }

    /// old game: packing gave back the tent as it was first pitched, so work put into it was lost (bug, fixed).
    [Fact]
    public void Tent_KeepsItsImprovements_WhenPackedAndPitchedAgain()
    {
        var w = Builder(out var tile);
        Items.Pack(w, P).Gear.Add(Items.Make("hide_tent"));
        Sim.Step(w, new Make(P, "tent"), 10);
        TestKit.Give(Items.Pack(w, P), Resource.Hide, 2);
        Sim.Step(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.Hide), 10);
        var improved = Shelters.At(w, tile)!;
        double insulation = improved.InsulationLevel;
        Assert.True(insulation > 0.5);
        Sim.Step(w, new PackTent(P), 1);
        w = TestWorlds.Load(Save.ToJson(w)); // packed through a save too
        w.Agent(P).Tile = tile;
        Assert.Equal(Shelters.BuiltReason, Sim.Step(w, new Make(P, "tent"), 10).Stop);
        var again = Shelters.At(w, tile)!;
        Assert.Equal((insulation, 0.9, 0.7), (again.InsulationLevel, again.OverheadLevel, again.WindLevel));
        Assert.Equal((0.6, 0.95, 0.8), (again.InsulationCap, again.OverheadCap, again.WindCap));
    }

    // ---- snow ----

    /// The clock run on with only the melt stepping (Shelters.Melt), as Scheduler.Minute steps it.
    static List<WorldEvent> MeltFor(World w, int minutes)
    {
        var events = new List<WorldEvent>();
        for (int i = 0; i < minutes; i++)
        {
            w.Minute++;
            Shelters.Melt(w, events);
        }
        return events;
    }

    /// The world's minutes melt it at the top of each hour, and only then; a refusal at the shelter writes
    /// nothing, so being turned away leaves the save as it was. Left long enough it comes down, on the hour.
    [Fact]
    public void SnowShelter_MeltsAtTheTopOfEachHour_AndBeingTurnedAwayWritesNothing()
    {
        World Thaw(bool look)
        {
            var w = At(Mild with { TemperatureC = 2 });
            var tile = Open(w);
            var camp = Map.Of(w).Camp;
            var s = Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
            for (int i = 0; i < 600; i++)
            {
                double before = s.InsulationLevel;
                Sim.Advance(w, 1); // the player waits at camp, away from the snow
                Assert.True(w.Minute % 60 == 0 || s.InsulationLevel == before, $"melted at minute {w.Minute}");
                if (!look) continue;
                w.Agent(P).Tile = tile; // and is turned away at the shelter, every way there is
                Assert.Equal(0, Sim.Step(w, new PackTent(P), 1).MinutesElapsed);
                Assert.Equal(0, Sim.Step(w, new ImproveShelter(P, ShelterStat.Wind, Resource.Hide), 1).MinutesElapsed);
                Assert.Equal(0, Sim.Step(w, new Make(P, "lean_to"), 1).MinutesElapsed);
                Assert.NotNull(Shelters.At(w, tile));
                w.Agent(P).Tile = camp;
            }
            return w;
        }
        var a = Thaw(look: true);
        Assert.Equal(Save.ToJson(a), Save.ToJson(Thaw(look: false)));
        Assert.Equal(0.6 - 10 * 0.01 * (35.6 - 32), Shelters.At(a, Open(a))!.InsulationLevel, Digits);

        var gone = Assert.Single(MeltFor(a, 3 * 24 * 60).OfType<ShelterCollapsed>());
        Assert.Equal(0, gone.Minute % 60);
        Assert.Null(Shelters.At(a, Open(a)));
    }

    /// Placed part-way through an hour, it melts from the next whole hour: the part-hour costs nothing.
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(59, 2)]
    public void SnowShelter_PlacedPartWayThroughAnHour_MeltsFromTheNextWholeOne(int intoTheHour, int hoursMelted)
    {
        var w = At(Mild with { TemperatureC = 2 });
        var tile = Open(w);
        w.Minute = 60 + intoTheHour;
        var s = Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
        MeltFor(w, 4 * 60 - (int)w.Minute);
        Assert.Equal(0.6 - hoursMelted * 0.01 * (35.6 - 32), s.InsulationLevel, Digits);
    }

    /// Snow melts at the air that reaches it: a gale at 37 °F strips a person's heat (in the body, not the air) but
    /// thaws snow all the same.
    [Fact]
    public void SnowShelter_MeltsInAWindyThaw()
    {
        var w = At(new(0, WeatherCondition.Cloudy, 3, 0.6, 0, 0.9, WindDirection.North));
        var tile = Open(w);
        var s = Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
        MeltFor(w, 10 * 60);
        Assert.Same(s, Shelters.At(w, tile));
        Assert.Equal(0.6 - 10 * 0.01 * (37.4 - 32), s.InsulationLevel, Digits);
    }

    [Fact]
    public void SnowShelter_HoldsBelowFreezing()
    {
        var w = At(Snowy);
        var tile = Open(w);
        var s = Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
        MeltFor(w, 24 * 60);
        Assert.Same(s, Shelters.At(w, tile));
        Assert.Equal(0.6, s.InsulationLevel);
    }

    [Fact]
    public void SnowShelter_IsDugWithAShovel_InTheCold()
    {
        var w = TestWorlds.FreshPlayer(At(Snowy));
        var tile = Open(w);
        w.Agent(P).Tile = tile;
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        w.Agent(P).Body.CoreTempF = 98.6;
        var r = Sim.Step(w, new Make(P, "snow_shelter"), 200);
        // The cold has reached the hands, and dexterity slows building.
        // The wind cools the hands: the build is done in 69 minutes, before the fingers in thin handwraps frostbite
        // (FrostbiteTests holds frostbite in long exposure).
        var body = w.Agent(P).Body;
        Assert.True(Body.Share(body, Species.Human, Faculty.Dexterity) < 1);
        Assert.Equal((Shelters.BuiltReason, 69), (r.Stop, r.MinutesElapsed));
        Assert.Equal(ShelterKind.SnowShelter, Shelters.At(w, tile)!.Kind);
    }

    // ---- shelter finds and the tile they stand on ----

    /// A tile in the valley holding a hidden shelter find (seed 17), with the player on it in daylight.
    static (World W, TileId Tile, int Pool) FindTile(WeatherSample sky)
    {
        var w = At(sky);
        var m = Map.Of(w);
        var tile = (from x in Enumerable.Range(0, m.Width)
                    from y in Enumerable.Range(0, m.Height)
                    let t = new TileId(x, y)
                    where m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !w.Shelters.ContainsKey(t)
                        && Pools.At(w, t).Any(p => p is ShelterFind)
                    select t).First();
        w.Agent(P).Tile = tile;
        w.Minute = 3 * 60;
        int pool = Pools.At(w, tile).ToList().FindIndex(p => p is ShelterFind);
        return (w, tile, pool);
    }

    static string FindName(World w, TileId tile, int pool) => ((ShelterFind)Pools.At(w, tile)[pool]).Shelter.Name;

    /// old game (and the rebuild until now): a find placed under a half-built frame stranded it - the
    /// frame could not be resumed ("already a shelter"), and nothing else could be built there, ever;
    /// found by someone else mid-build, the frame's completion threw. The frame is finished; the find
    /// waits while it is being built, and once the frame stands for good it is only discovered: a
    /// waiting entry behind a shelter that never comes down waited forever (third review).
    [Fact]
    public void Find_UnderAHalfBuiltFrame_Waits_AndTheFrameIsFinished()
    {
        var (w, tile, pool) = FindTile(Mild);
        TestKit.GivePieces(Items.Pack(w, P), Resource.PineBranch, 6);
        Assert.Null(Sim.Step(w, new Make(P, "lean_to"), 10).InterruptedReason);
        var events = new List<WorldEvent>();
        Pools.Search(w, w.Agent(P), 1000, events);
        Assert.Contains(events, e => e is PoolDiscovered d && d.Pool == new PoolId(tile, pool));
        Assert.Null(Shelters.At(w, tile));
        Assert.Equal(pool, w.WaitingShelters[tile]); // while the frame is going up
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Kind == "shelter find" && f.Text.Contains("waiting"));
        var r = Sim.Step(w, new Make(P, "lean_to"), 60);
        Assert.Equal(Shelters.BuiltReason, r.Stop);
        Assert.Equal(ShelterKind.LeanTo, Shelters.At(w, tile)!.Kind);
        Assert.Empty(w.WaitingShelters);
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Kind == "shelter find" && f.Text.EndsWith("the Lean-to stands in its place"));
        // And the tile is not shut to other work: a camp is made beside the frame.
        Assert.Equal(Shelters.BuiltReason, Sim.Step(w, new Make(P, "make_camp"), 60).Stop);
    }

    /// Found under a pitched tent, the find stands as soon as the tent is packed.
    [Fact]
    public void Find_UnderATent_StandsWhenTheTentIsPacked()
    {
        var (w, tile, pool) = FindTile(Mild);
        Items.Pack(w, P).Gear.Add(Items.Make("hide_tent"));
        Assert.Equal(Shelters.BuiltReason, Sim.Step(w, new Make(P, "tent"), 30).Stop);
        Pools.Search(w, w.Agent(P), 1000, []);
        Assert.Equal("Hide Tent", Shelters.At(w, tile)!.Name);
        Sim.Step(w, new PackTent(P), 1);
        Assert.Equal(FindName(w, tile, pool), Shelters.At(w, tile)!.Name);
        Assert.Empty(w.WaitingShelters);
    }

    /// Found beside a snow shelter, it stands in the minute the snow melts away.
    [Fact]
    public void Find_UnderASnowShelter_StandsWhenItMelts()
    {
        var (w, tile, pool) = FindTile(Mild); // 41 °F: about eleven hours of melt
        Shelters.Place(w, tile, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
        Pools.Search(w, w.Agent(P), 1000, []);
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Text.Contains("waiting"));
        Assert.Single(MeltFor(w, 24 * 60).OfType<ShelterCollapsed>());
        Assert.Equal(FindName(w, tile, pool), Shelters.At(w, tile)!.Name);
        Assert.Empty(w.WaitingShelters);
    }

    /// A find someone has found is not reported hidden, though another shelter stands on its tile.
    [Fact]
    public void Find_FoundWhileAnotherStands_IsNotReportedHidden()
    {
        var (w, tile, _) = FindTile(Mild);
        Shelters.Place(w, tile, new ShelterDef("Lean-to", ShelterKind.LeanTo));
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Text.EndsWith("hidden"));
        Pools.Search(w, w.Agent(P), 1000, []);
        Assert.DoesNotContain(Report.Finds(w), f => f.Tile == tile && f.Text.EndsWith("hidden"));
    }

    /// Third review: a second person finding a find that already stands added a waiting entry for
    /// it, which stood it again (throwing "already has a shelter") once the tile came free. A find
    /// knows itself by its pool, not its name.
    [Fact]
    public void Find_FoundAgainByASecondPerson_AddsNothing()
    {
        var (w, tile, pool) = FindTile(Mild);
        Pools.Search(w, w.Agent(P), 1000, []);
        var standing = Shelters.At(w, tile)!;
        Assert.Equal(pool, standing.FromFind);
        var npc = Npc.Spawn(w, tile);
        string before = System.Text.Json.JsonSerializer.Serialize(w.Shelters) + System.Text.Json.JsonSerializer.Serialize(w.WaitingShelters);
        Pools.Search(w, w.Agent(npc), 1000, []);
        Assert.Contains(new PoolId(tile, pool), Memory.Of(w.Agent(npc)).Discovered);
        Assert.Empty(w.WaitingShelters);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(w.Shelters) + System.Text.Json.JsonSerializer.Serialize(w.WaitingShelters));
        Assert.DoesNotContain(Report.Finds(w), f => f.Tile == tile && f.Kind == "shelter find");
    }

    /// Behind a shelter that stands for good (natural, or a finished frame) a find is only
    /// discovered: there is nothing for it to wait for. Behind a tent or snow it waits.
    [Theory]
    [InlineData(ShelterKind.RockOverhang, false)]
    [InlineData(ShelterKind.LeanTo, false)]
    [InlineData(ShelterKind.SnowShelter, true)]
    public void Find_WaitsOnlyBehindAShelterThatWillGo(ShelterKind kind, bool waits)
    {
        var (w, tile, pool) = FindTile(Mild);
        Shelters.Place(w, tile, new ShelterDef("In the way", kind));
        Pools.Search(w, w.Agent(P), 1000, []);
        Assert.Equal(waits, w.WaitingShelters.ContainsKey(tile));
        Assert.Equal("In the way", Shelters.At(w, tile)!.Name);
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Kind == "shelter find"
            && f.Text.EndsWith(waits ? "waiting for the tile" : "the In the way stands in its place"));
    }

    /// The report tells a waiting find from the standing shelter by its pool, not its name: a find named
    /// like the tent in its way stays in the report while it waits.
    [Fact]
    public void Report_KnowsAWaitingFindByItsPool_NotItsName()
    {
        var (w, tile, pool) = FindTile(Mild);
        Shelters.Place(w, tile, new ShelterDef(FindName(w, tile, pool), ShelterKind.SnowShelter)); // same name, another shelter
        Pools.Search(w, w.Agent(P), 1000, []);
        Assert.Equal(pool, w.WaitingShelters[tile]);
        Assert.Contains(Report.Finds(w), f => f.Tile == tile && f.Kind == "shelter find" && f.Text.EndsWith("waiting for the tile"));
    }

    /// The frost a snow shelter needs is the tile's surface air, the air that melts one: in the cold
    /// of the pass a regional thaw still leaves snow to dig, and a shelter there does not melt.
    [Fact]
    public void SnowShelter_Frost_IsTheTilesAir_AsMeltIs()
    {
        var w = At(new WeatherSample(0, WeatherCondition.Cloudy, 2, 0.1, 0, 0.8, WindDirection.North)); // 35.6 °F
        var m = Map.Of(w);
        var proper = m.PassStageIndex.Single(s => s.Value == 2).Key; // 15 °F colder
        Assert.True(Exposure.Surface(w, proper, 0).AirTemperatureF <= 32);
        w.Agent(P).Tile = proper;
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        Assert.Null(Sim.Refusal(w, new Make(P, "snow_shelter")));
        var s = Shelters.Place(w, proper, new ShelterDef("Snow shelter", ShelterKind.SnowShelter));
        MeltFor(w, 24 * 60);
        Assert.Same(s, Shelters.At(w, proper));
        Assert.Equal(0.6, s.InsulationLevel);

        w.Agent(P).Tile = Open(w); // open ground at the regional air: a thaw
        Assert.Equal("too warm to build in snow", Sim.Refusal(w, new Make(P, "snow_shelter"))?.Reason);
    }

    /// Old DiscoveryFeatureFactory rolled overhangs past the RockOverhang kind's caps (0.40), so the
    /// first repair or improvement clamped a good one down. A find's caps are at least its levels.
    [Fact]
    public void RockOverhangFind_IsNeverClampedDownByWork()
    {
        var finds = new List<ShelterDef>();
        for (int seed = 0; seed < 6 && finds.Count < 5; seed++)
        {
            var w = TestWorlds.Bare(seed);
            var m = Map.Of(w);
            for (int x = 0; x < m.Width; x++)
                for (int y = 0; y < m.Height; y++)
                    foreach (var p in Pools.At(w, new TileId(x, y)))
                        if (p is ShelterFind { Shelter: { Kind: ShelterKind.RockOverhang } def } && (def.Insulation > 0.4 || def.Wind > 0.4)) finds.Add(def);
        }
        Assert.NotEmpty(finds);
        foreach (var def in finds)
        {
            var w = At(Mild);
            var tile = Open(w);
            var s = Shelters.Place(w, tile, def);
            Shelters.Repair(s, 0);
            Assert.Equal((def.Insulation!.Value, def.Wind!.Value), (s.InsulationLevel, s.WindLevel));
            Assert.True(Shelters.Improve(s, ShelterStat.Wind, Resource.PineBranch, 1) >= 0);
        }
    }

    /// A shelter is never put down above its own caps.
    [Fact]
    public void Place_RefusesLevelsAboveTheirCaps()
    {
        var w = At(Mild);
        Assert.Throws<ArgumentException>(() => Shelters.Place(w, Open(w), new ShelterDef("Rock Overhang", ShelterKind.RockOverhang, Insulation: 0.5)));
    }
}
