namespace Survival.Tests;

/// Exact outputs of the old game (HeatSourceFeature, SurvivalProcessor.Process, Location.GetTemperature
/// plus SurvivalContext), captured by running the old code on the same inputs. A port drift shows here first.
public class GoldenTests
{
    const int Digits = 6;

    // Old HeatSourceFeature(Stone): 0.05 kg birch bark + 1 kg kindling lit, 3 kg pine at minute 8,
    // 4 kg birch at 40, 3 kg oak at 90. (minute, temp °F, burning kg, unburned kg, charcoal kg, phase)
    // rebuild: shared burn (2026-11-21). The fire burns at the old total rate, but shares it by table
    // rate times mass, so the bark and kindling go first and the logs after (old game: every fuel lost
    // the same fraction of itself, bug, fixed). Old → new:
    //   5:   416.66666666666663, 0.9490683229813667, 0 → 416.87113450156596, 0.9491438760539646, 0
    //   30:  756.0231788394849, 3.27360739715723, 0.1958767244131627 → 757.5941471958663, 3.2821297603885746, 0.18912503347923437
    //   60:  886.2632512310101, 6.281187668023725, 0.6445010260952623 → 888.0666394361875, 6.294850290814674, 0.6347994162345516
    //   120: 940.6311507693083, 8.924865237309938, 0 → 943.5819087525198, 8.935254359678337, 0
    //   300: 940.6311507693083, 6.1430269918750895, 0 → 953.0003797064531, 6.216577564083412, 0
    //   600: 726.8513437762837, 1.9768867460954702, 0 → 887.3577484492382, 2.342137603911451, 0 (charcoal 0, phases unchanged)
    // rebuild: band-edge burn (2026-11-21). A minute that takes the fire past a size band burns at the
    // bigger band's rate only until the edge (old game: the whole minute, bug, fixed). Old → new:
    //   5:   unchanged
    //   30:  757.5941471958663, 3.2821297603885746, 0.18912503347923437 → 757.5815096435953, 3.282887785144797, 0.1889991716284747
    //   60:  888.0666394361875, 6.294850290814674, 0.6347994162345516 → 888.0540851111089, 6.295997606837286, 0.6345753917175222
    //   120: 943.5819087525198, 8.935254359678337, 0 → 943.5683102419817, 8.93614248807991, 0
    //   300: 953.0003797064531, 6.216577564083412, 0 → 952.9843436857757, 6.218203347864815, 0
    //   600: 887.3577484492382, 2.342137603911451, 0 → 887.3372468675285, 2.343926721274938, 0 (charcoal 0, phases unchanged)
    public static readonly TheoryData<int, double, double, double, double, string> FireTrajectory = new()
    {
        { 5, 416.87113450156596, 0.9491438760539646, 0, 0, "Dying" },
        { 30, 757.5815096435953, 3.282887785144797, 0.1889991716284747, 0, "Steady" },
        { 60, 888.0540851111089, 6.295997606837286, 0.6345753917175222, 0, "Roaring" },
        { 120, 943.5683102419817, 8.93614248807991, 0, 0, "Roaring" },
        { 300, 952.9843436857757, 6.218203347864815, 0, 0, "Roaring" },
        { 600, 887.3372468675285, 2.343926721274938, 0, 0, "Steady" },
    };

    [Theory, MemberData(nameof(FireTrajectory))]
    public void Fire_MatchesOldTrajectory(int minute, double tempF, double burningKg, double unburnedKg, double charcoalKg, string phase)
    {
        var f = new FireState { Tile = new TileId(0, 0), Pit = PitType.Stone };
        Fire.AddFuel(f, Resource.BirchBark, 0.05);
        Fire.AddFuel(f, Resource.Stick, 1.0);
        Fire.IgniteAll(f);
        var events = new List<WorldEvent>();
        for (int m = 1; m <= minute; m++)
        {
            if (m == 8) Fire.AddFuel(f, Resource.PineBranch, 3.0);
            if (m == 40) Fire.AddFuel(f, Resource.BirchBranch, 4.0);
            if (m == 90) Fire.AddFuel(f, Resource.OakBranch, 3.0);
            Fire.Tick(f, new FireId(0), m, events);
        }
        Assert.Equal(tempF, Fire.TemperatureF(f), Digits);
        Assert.Equal(burningKg, Fire.BurningKg(f), Digits);
        Assert.Equal(unburnedKg, Fire.UnburnedKg(f), Digits);
        Assert.Equal(charcoalKg, f.CharcoalKg, Digits);
        Assert.Equal(phase, Fire.Phase(f).ToString());
    }

    // Old SurvivalProcessor.Process(body, ctx, 1 minute) on a baseline human. Inputs, then
    // (core °F delta, hydration ml delta, calories kcal delta, clothing buffer delta, wetness after).
    public static readonly TheoryData<string, double[], bool, double[]> ProcessCases = new()
    {
        // inputs: air °F, wind level, fire bonus °F, clo, clothing kg, core °F, wetness, buffer, activity
        // rebuild: wind counted once (#444): with no wind chill in the air, the wind's convection and its push
        // through clothing are re-fitted (WindTests), so each case in wind loses more through the skin than the old
        // body did. Old → new: cold still buffer -0.002842431173303718 → -0.0037304187803896944; cold windy wet core
        // -0.08163594656564706 → -0.10595655616856976; fire core 0.006476081815057685 → 0.004363822618970226, buffer
        // 0.05716905191153173 → 0.0571758982369591; asleep by fire buffer 0.05537288381732882 → 0.05513098534061815;
        // hypothermic core -0.10163625859982049 → -0.13463513754967263. Still air (sweating) is the old body's.
        // rebuild: the drying floor (#435): wet clothing dries a little in any weather, slower the colder. Old → new
        // wetness: cold windy wet 0.6 → 0.5998198947535582; hypothermic 0.2 → 0.19991705679440186.
        { "cold still", [14, 0.15, 0, 2.0, 3.0, 98.6, 0, 0.3, 1.0], false,
            [0, -1.7361111111111112, -1.2131944444444445, -0.0037304187803896944, 0] },
        { "cold windy wet", [0, 0.6, 0, 1.0, 3.0, 97.5, 0.6, 0.0, 1.0], false,
            [-0.10595655616856976, -1.7361111111111112, -1.2131944444444445, 0, 0.5998198947535582] },
        { "fire", [14, 0.1, 50, 2.0, 3.0, 98.0, 0.4, 0.2, 1.0], false,
            [0.004363822618970226, -1.7361111111111112, -1.2131944444444445, 0.0571758982369591, 0.374389367816092] },
        { "asleep by fire", [14, 0.1, 50, 2.0, 3.0, 98.0, 0, 0.5, 0.5], true,
            [0, -1.2152777777777777, -0.6065972222222222, 0.05513098534061815, 0] },
        { "sweating", [80, 0, 0, 3.0, 3.0, 100.2, 0.1, 0.9, 1.8], false,
            [-0.012851099448932833, -6.736111111111123, -2.1837500000000003, 0, 0.09335344827586207] },
        { "hypothermic", [-20, 0.5, 0, 0.5, 1.0, 93.0, 0.2, 0.0, 1.0], false,
            [-0.13463513754967263, -1.7361111111111112, -1.2131944444444445, 0, 0.19991705679440186] },
    };

    [Theory, MemberData(nameof(ProcessCases))]
    public void BodyProcess_MatchesOld(string name, double[] input, bool sleeping, double[] expected)
    {
        var b = TestKit.OldBaselineHuman();
        b.CoreTempF = input[5];
        b.ClothingHeatBufferPct = input[7];
        if (input[6] > 0) Effects.Set(b, EffectKind.Wet, input[6]);
        var ctx = new SurvivalContext
        {
            AirTempF = input[0],
            WindLevel = input[1],
            FireBonusF = input[2],
            ClothingClo = input[3],
            ClothingWeightKg = input[4],
            ActivityFactor = input[8],
            IsSleeping = sleeping,
        };
        var d = Body.Process(b, ctx, 1, Rng.ForSystem(1, "golden"));
        Assert.True(Math.Abs(expected[0] - d.CoreTempDeltaF) < 1e-6, $"{name}: core {d.CoreTempDeltaF} vs old {expected[0]}");
        Assert.True(Math.Abs(expected[1] - d.HydrationDeltaMl) < 1e-6, $"{name}: hydration {d.HydrationDeltaMl} vs old {expected[1]}");
        Assert.True(Math.Abs(expected[2] - d.CaloriesDeltaKcal) < 1e-6, $"{name}: calories {d.CaloriesDeltaKcal} vs old {expected[2]}");
        Assert.True(Math.Abs(expected[3] - d.ClothingHeatBufferDeltaPct) < 1e-6, $"{name}: buffer {d.ClothingHeatBufferDeltaPct} vs old {expected[3]}");
        double wet = d.Effects.FirstOrDefault(e => e.Kind == EffectKind.Wet).Severity;
        Assert.True(Math.Abs(expected[4] - wet) < 1e-6, $"{name}: wetness {wet} vs old {expected[4]}");
    }

    /// Old effective temperature at a fire, through the whole old path: Location.GetTemperatureBreakdown
    /// on an exposed tile (NWS wind chill, sun, then the pit's heat at 40% for open air), then SurvivalContext
    /// adding the pit again at FireProximity 2 against that warmed air. Open pit, bark + kindling + 3 kg birch,
    /// 30 minutes of burning, -10°C clear, wind 0.149, cloud 0.3, at 09:00 July 1 (world minute 0). Captured from the old code.
    [Fact]
    public void EffectiveHeatOnAnExposedTile_MatchesOld()
    {
        // rebuild: shared burn (2026-11-21): the bark and kindling go first, so a little more birch is left
        // at minute 30. Old → new: warmed 23.338787015679152 → 23.446292304447, effective 80.10868677678457
        // → 80.74295357905072 (the exposed air does not involve the fire).
        // rebuild: wind counted once (#444): the exposed air holds no wind chill, and the fire warms it from there (its
        // constants unchanged). Old → new: exposed 11.814825831857966 → 21.742819253992693, warmed 23.446292304447 →
        // 33.22736122787278, effective 80.74295357905072 → 89.80027169639317.
        const double ExposedF = 21.742819253992693, WarmedAirF = 33.22736122787278, EffectiveF = 89.80027169639317;
        var world = TestWorlds.New(1);
        world.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, -10, 3 / 20.1, 0, 0.3, WindDirection.North);
        var f = new FireState { Tile = Map.Of(world).Camp, Pit = PitType.Open };
        Fire.AddFuel(f, Resource.BirchBark, 0.05);
        Fire.AddFuel(f, Resource.Stick, 1.0);
        Fire.IgniteAll(f);
        Fire.AddFuel(f, Resource.BirchBranch, 3.0);
        var events = new List<WorldEvent>();
        for (int m = 1; m <= 30; m++) Fire.Tick(f, new FireId(0), m, events);
        world.Fires[new FireId(world.NextFireId++)] = f;

        // An exposed tile: WeatheredAirF's defaults. (The camp tile's own air is the next test.)
        var w = TestKit.WarmthFor(world, AgentId.Player);
        var sky = Weather.At(world, world.Minute);
        double airF = Exposure.WeatheredAirF(sky);
        Assert.Equal(ExposedF, airF, Digits);
        double warmedF = airF + Fire.HeatOutputF(f, airF) * 0.4; // open air carries 60% of the heat away
        Assert.Equal(WarmedAirF, warmedF, Digits);
        Assert.Equal(EffectiveF, warmedF + 2.0 * Fire.HeatOutputF(f, warmedF), Digits);
    }

    /// The same fire and sky at the camp tile itself (old Location with WindFactor 0.4 and
    /// OverheadCoverLevel 0.3, no shelter), and the open air there and at The Pass Proper (wind 2,
    /// -15 °F). Captured from the old Location.GetTemperatureBreakdown (tmp harness p2fix/oldcamp).
    [Fact]
    public void EffectiveHeatAtTheCampTile_MatchesOld()
    {
        // rebuild: wind counted once (#444): the Pass Proper's air holds no wind chill. Old → new: -11.959482811492297 →
        // 6.7428192539926934. Camp's wind (under 3 mph) was below the old chill's, so camp is still the old air.
        const double OldCampAirF = 19.419973477794883, PassProperAirF = 6.7428192539926934;
        // rebuild: shared burn (2026-11-21), as above. Old → new: warmed 30.831756883269172 → 30.93889127534193,
        // effective 87.04904100027493 → 87.68113722097718 (the open air does not involve the fire).
        const double CampWarmedAirF = 30.93889127534193, CampEffectiveF = 87.68113722097718;
        var world = TestWorlds.New(1);
        world.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, -10, 3 / 20.1, 0, 0.3, WindDirection.North);
        var m = Map.Of(world);
        Shelters.Remove(world, m.Camp); // this pins the open tile; the sheltered camp is ShelterTests'
        var sky = Weather.At(world, 0);
        Assert.Equal(OldCampAirF, Exposure.Walking(world, m.Camp, sky).AirF, Digits);
        var pass = m.PassStageIndex.Single(kv => Map.PassStages[kv.Value].Name == "The Pass Proper").Key;
        Assert.Equal(PassProperAirF, Exposure.Walking(world, pass, sky).AirF, Digits);

        var f = new FireState { Tile = m.Camp, Pit = PitType.Open };
        Fire.AddFuel(f, Resource.BirchBark, 0.05);
        Fire.AddFuel(f, Resource.Stick, 1.0);
        Fire.IgniteAll(f);
        Fire.AddFuel(f, Resource.BirchBranch, 3.0);
        var events = new List<WorldEvent>();
        for (int i = 1; i <= 30; i++) Fire.Tick(f, new FireId(0), i, events);
        world.Fires[new FireId(world.NextFireId++)] = f;
        var ctx = Sim.Surroundings(world, world.Agent(AgentId.Player), new Wait(AgentId.Player));
        Assert.Equal(CampWarmedAirF, ctx.AirTempF, Digits);
        Assert.Equal(CampEffectiveF, ctx.AirTempF + ctx.FireBonusF, Digits);
    }
}
