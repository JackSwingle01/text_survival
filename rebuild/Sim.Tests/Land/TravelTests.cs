namespace Survival.Tests;

/// Walking between tiles. Minutes and risks pinned from old TravelProcessor.PreviewCrossing on
/// the old seed-17 map, which the rebuild's map reproduces tile for tile.
public class TravelTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly GeneratedMap Seed17 = TestWorlds.Map(17);

    static readonly WeatherSample Calm = new(0, WeatherCondition.Clear, -10, 0, 0, 0, WindDirection.North);
    static readonly WeatherSample Blizzard = new(0, WeatherCondition.Blizzard, -10, 0.8, 0.7, 1, WindDirection.North);
    static readonly WeatherSample LightSnow = new(0, WeatherCondition.LightSnow, -10, 0.2, 0.2, 1, WindDirection.North);

    /// A seed-17 world with the player placed at a tile and the sky pinned. Shares one generated map.
    static World At(int x, int y, WeatherSample? sky = null, string? travelRngSeed = null)
    {
        var world = new World { Seed = 17, GeneratedMap = Seed17, FixedWeather = sky ?? Calm };
        world.Agents[P] = new Agent { Id = P, Tile = new TileId(x, y) };
        if (travelRngSeed != null) world.Rngs[StreamName.Of("travel", P)] = Rng.ForSystem(17, travelRngSeed);
        return world;
    }

    /// January, when the river is ice: the old game's never thawed. These tiles keep their ground as
    /// generated, as at minute 0 under a pinned sky, so only the ice differs.
    static World InJanuary(World world, params TileId[] tiles)
    {
        world.Minute = TestKit.JanuaryMinute;
        foreach (var t in tiles)
        {
            var ground = Ground.Baseline(Ground.Substrate(Seed17, t));
            ground.LastUpdatedMinute = world.Minute;
            Ground.SetClassState(world, t, ground);
        }
        return world;
    }

    // from, to, sky, old minutes, old risk: the footing curve on the tile walked onto.
    public static readonly TheoryData<int, int, int, int, string, int, double> OldCrossings = new()
    {
        { 2, 33, 2, 34, "calm", 7, 0.018951265351475146 },     // Forest -> Rock
        { 2, 51, 2, 52, "calm", 5, 0 },                         // Plain -> Plain: the 5-minute floor, no risk
        { 26, 2, 26, 3, "calm", 8, 0.05705633641617645 },      // Marsh beside a river -> Forest beside a river
        { 7, 42, 8, 42, "calm", 5, 0.0009565070511121593 },     // camp -> Forest
        { 211, 43, 212, 43, "calm", 22, 0.5 },                 // Rock -> The Pass Proper
        { 222, 43, 223, 43, "calm", 10, 0.018951265351475146 }, // Rock -> Far Side
        { 2, 33, 2, 34, "blizzard", 8, 0.03475897330008071 },  // Forest -> Rock
        { 26, 2, 26, 3, "blizzard", 9, 0.10464840406743224 },  // Marsh beside a river -> Forest beside a river
        { 211, 43, 212, 43, "blizzard", 29, 0.5 },
        { 222, 43, 223, 43, "blizzard", 11, 0.03475897330008071 },
        { 2, 33, 2, 34, "lightsnow", 7, 0.027709714362850982 }, // Forest -> Rock
        { 222, 43, 223, 43, "lightsnow", 10, 0.027709714362850982 },
    };

    [Theory, MemberData(nameof(OldCrossings))]
    public void CrossingMinutes_MatchOld_AndRisk_IsAQuarterOfOld(int ax, int ay, int bx, int by, string sky, int minutes, double risk)
    {
        var s = (sky switch { "blizzard" => Blizzard, "lightsnow" => LightSnow, _ => Calm }) with { Minute = TestKit.JanuaryMinute };
        TileId a = new(ax, ay), b = new(bx, by);
        var world = InJanuary(At(ax, ay, s), a, b);
        var body = TestKit.OldBaselineHuman(); // the old game's traveller
        Assert.Equal(minutes, Traversal.CrossingMinutes(world, body, a, b, s));
        // The old risk read only the legs; bad legs now read speed's share of a fresh body, which the old traveller's build is short of.
        var fresh = SpeciesTable.Average(Species.Human);
        double now = Traversal.InjuryRiskPct(world, b, fresh, s);
        if (risk == 0) Assert.Equal(0, now);
        else Assert.Equal(AccidentsAgainstOld, now / risk, 12);
    }

    /// Travel accidents happen at a quarter of the old game's rate on every terrain.
    const double AccidentsAgainstOld = 0.25;

    /// A December afternoon of falling snow on seed 5: deep snow over puddles that froze in autumn.
    static World SnowyDecemberAfternoon()
    {
        const int december15 = 349, afternoonMinuteOfDay = 15 * 60;
        var world = TestWorlds.Bare(5);
        long first = Weather.MinuteOn(december15);
        long afternoon = first + afternoonMinuteOfDay - Weather.MinuteOfDay(first);
        world.Minute = Enumerable.Range(0, 60).Select(d => afternoon + d * 1440L)
            .First(t => Weather.At(world, t) is { Condition: WeatherCondition.LightSnow or WeatherCondition.HeavySnow, TemperatureF: < 25 });
        return world;
    }

    [Fact]
    public void ACrossingInDecemberSnow_IsTreacherousOnlyWhereTheGroundIs()
    {
        var world = SnowyDecemberAfternoon();
        var m = Map.Of(world);
        var me = world.Agent(P);
        bool Open(TileId t) => m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && t != m.Camp && m.TerrainAt(t).Row().Passable
            && Map.Blocked(m, t, Map.Step(t, Direction.North)) == null;
        var valley = Enumerable.Range(30, m.Height - 35).SelectMany(y => Enumerable.Range(5, m.Width - 10).Select(x => new TileId(x, y))).Where(Open).ToList();

        var plain = valley.First(t => m.TerrainAt(t) == Terrain.Plain && m.TerrainAt(Map.Step(t, Direction.North)) == Terrain.Plain
            && Ground.Underfoot(world, t) is { Iced: true, SnowDepthM: > 0.3 });
        bool Treacherous() => Trip.Risk(world, P, Direction.North).TotalPct > Content.Tables.Footing.TreacherousAbovePct;
        me.Tile = plain;
        Assert.False(Treacherous(), $"risk {Trip.Risk(world, P, Direction.North).TotalPct:P2} on buried ice");

        me.Tile = valley.First(t => m.TerrainAt(t) == Terrain.Rock && m.TerrainAt(Map.Step(t, Direction.North)) == Terrain.Rock);
        Assert.True(Treacherous(), "rock is treacherous");

        bool Gentle(TileId t) => Map.TravelHazardLevel(m, t, world.Minute) <= 0.1 && Ground.Underfoot(world, t).SnowDepthM > 0.3;
        var gentle = valley.Where(t => Gentle(t) && Gentle(Map.Step(t, Direction.North))).ToList();
        Assert.True(gentle.Count > 500, $"only {gentle.Count} gentle snowy crossings");
        var risky = gentle.Where(t => { me.Tile = t; return Treacherous(); }).ToList();
        Assert.True(risky.Count == 0, $"{risky.Count} of {gentle.Count} gentle snowy crossings risk an injury worth weighing, first {risky.FirstOrDefault()}");
    }

    [Fact]
    public void InjuryRisk_RisesWithImpairedMovement()
    {
        TileId forestOnRiver = new(26, 3); // effective hazard 0.45 while the river is ice
        var world = InJanuary(At(2, 33), forestOnRiver, new TileId(2, 33));
        var body = world.Agent(P).Body;
        double healthy = Traversal.InjuryRiskPct(world, forestOnRiver, body, Calm);
        Body.Damage(body, new DamageInfo(0.6, DamageType.Blunt, BodyTarget.LeftLeg), world.Rng("body"));
        double speedPct = SpeciesTable.SpeedPct(Species.Human, body); // the baseline man is the fresh body
        Assert.True(speedPct < 1);
        Assert.Equal(Math.Pow(0.45 * (1 + (1 - speedPct) * 0.3), Math.E) / 2 * AccidentsAgainstOld, Traversal.InjuryRiskPct(world, forestOnRiver, body, Calm), 12);
        Assert.True(Traversal.InjuryRiskPct(world, forestOnRiver, body, Calm) > healthy);
        Assert.False(Traversal.InjuryRiskPct(world, new TileId(2, 33), body, Calm) > Content.Tables.Footing.TreacherousAbovePct, "easy ground stays easy on a limp");
    }

    [Fact]
    public void Travel_ArrivesOnTheLastMinute_AndLivesEveryMinute()
    {
        var world = At(2, 51);
        double kcal = world.Agent(P).Body.CaloriesKcal;
        var r = Sim.Step(world, new Travel(P, Direction.South), 600);

        Assert.Equal((Traversal.Arrived, 5), (r.Stop, r.MinutesElapsed));
        Assert.Equal(5, world.Minute);
        Assert.Equal(new TileId(2, 52), world.Agent(P).Tile);
        Assert.Null(world.Agent(P).Crossing);
        var moved = Assert.Single(r.Events.OfType<Moved>());
        Assert.Equal((new TileId(2, 51), new TileId(2, 52), 5L), (moved.From, moved.To, moved.Minute));

        // Walking burns more than waiting the same minutes.
        var waited = At(2, 51);
        Sim.Step(waited, new Wait(P), 5);
        Assert.True(kcal - world.Agent(P).Body.CaloriesKcal > kcal - waited.Agent(P).Body.CaloriesKcal);
    }

    [Fact]
    public void Travel_StaysOnTheOriginUntilTheCrossingCompletes_AndCanBeContinued()
    {
        var world = At(2, 33);
        var r = Sim.Step(world, new Travel(P, Direction.South), 4);
        Assert.Equal((null, 4), (r.Reason, r.MinutesElapsed));
        Assert.Equal(new TileId(2, 33), world.Agent(P).Tile);
        Assert.Equal(4, world.Agent(P).Crossing!.ElapsedMinutes);

        r = Sim.Step(world, new Travel(P, Direction.South), 600);
        // 6 in all for the species' average man; 7 for the old game's heavier traveller.
        Assert.Equal((Traversal.Arrived, 2), (r.Stop, r.MinutesElapsed));
        Assert.Equal(new TileId(2, 34), world.Agent(P).Tile);
    }

    [Fact]
    public void AnotherActivity_AbandonsAHalfCrossing()
    {
        var world = At(2, 33);
        Sim.Step(world, new Travel(P, Direction.South), 4);
        Sim.Step(world, new Wait(P), 1);
        Assert.Null(world.Agent(P).Crossing);
        Assert.Equal(new TileId(2, 33), world.Agent(P).Tile);
        Assert.Equal((Traversal.Arrived, 6), Done(Sim.Step(world, new Travel(P, Direction.South), 600))); // old 75 kg traveller: 7

        static (StopReason?, int) Done(StepResult r) => (r.Stop, r.MinutesElapsed);
    }

    [Fact]
    public void ACrossingStartedElsewhere_IsNotResumed()
    {
        var world = At(2, 33);
        Sim.Step(world, new Travel(P, Direction.South), 4);
        var agent = world.Agent(P);
        // Something else moved the agent: the half-walk belonged to another tile.
        TileId elsewhere = new(2, 51), beyond = new(2, 52);
        agent.Tile = elsewhere;
        var r = Sim.Step(world, new Travel(P, Direction.South), 600);
        int fresh = Traversal.CrossingMinutes(world, agent.Body, elsewhere, beyond, Calm);
        Assert.Equal((Traversal.Arrived, fresh), (r.Stop, r.MinutesElapsed));
        Assert.Equal(beyond, agent.Tile);
        Assert.Equal((elsewhere, beyond), (Assert.Single(r.Events.OfType<Moved>()).From, agent.Tile));
    }

    /// The old game's InjuryVariant.HasIce read the destination's river even for the origin's injury.
    /// The one roll is the tile walked onto's, and draws from that tile's pools.
    [Fact]
    public void ACrossingsInjury_ComesFromThePoolsOfTheTileWalkedOnto()
    {
        var m = Seed17;
        // A river tile beside a dry one whose pools hold sharp hazards; river pools are blunt only.
        var (river, dry, dir) = (from x in Enumerable.Range(0, m.Width)
                                 from y in Enumerable.Range(0, m.Height)
                                 let t = new TileId(x, y)
                                 where m.BesideRiver(t) && m.CaveAt(t) == Cave.None && t != m.Camp
                                 from d in Enum.GetValues<Direction>()
                                 let n = Map.Step(t, d)
                                 where m.InBounds(n) && Map.Blocked(m, t, n) == null && !m.BesideRiver(n) && m.StageAt(n) == null
                                     && n != m.Camp && m.CaveAt(n) == Cave.None && Map.TerrainHazardLevel(m, n) < 0.5
                                 select (t, n, d)).First();
        var opposite = (Direction)(((int)dir + 2) % 4);
        foreach (var (from, to, way) in new[] { (river, dry, dir), (dry, river, opposite) })
        {
            var world = InJanuary(At(from.X, from.Y), from, to);
            var hits = new List<Injured>();
            for (int i = 0; i < 200; i++)
            {
                var agent = world.Agent(P);
                agent.Tile = from;
                agent.Members[0] = TestKit.OldBaselineHuman();
                agent.Crossing = new Crossing { From = from, Dir = way, Covered = Crossing.Whole - 1, RiskPct = 1 };
                var events = new List<WorldEvent>();
                Traversal.Advance(world, agent, events);
                hits.AddRange(events.OfType<Injured>());
            }
            Assert.Equal(200, hits.Count);
            Assert.All(hits, h => Assert.Equal(to, h.Tile));
            if (to == river) Assert.All(hits, h => Assert.Equal(DamageType.Blunt, h.Type)); // ice slips and stumbles, never the dry tile's sharp hazards
            else Assert.Contains(hits, h => h.Type == DamageType.Sharp);
        }
    }

    /// The fall names itself on the event and on the injury it leaves, so the body screen can say what did it.
    [Fact]
    public void ACrossingsInjury_CarriesItsCause_OnTheEventAndTheInjury()
    {
        var m = Seed17;
        var (from, to, dir) = (from x in Enumerable.Range(0, m.Width)
                               from y in Enumerable.Range(0, m.Height)
                               let t = new TileId(x, y)
                               where !m.BesideRiver(t) && m.CaveAt(t) == Cave.None && t != m.Camp
                               from d in Enum.GetValues<Direction>()
                               let n = Map.Step(t, d)
                               where m.InBounds(n) && Map.Blocked(m, t, n) == null && !m.BesideRiver(n) && m.StageAt(n) == null
                                   && n != m.Camp && m.CaveAt(n) == Cave.None && Map.TerrainHazardLevel(m, n) >= 0.5 && Map.TerrainHazardLevel(m, n) < 0.7
                               select (t, n, d)).First();
        var world = InJanuary(At(from.X, from.Y), from, to);
        var causes = new HashSet<string>();
        for (int i = 0; i < 60; i++)
        {
            var agent = world.Agent(P);
            agent.Tile = from;
            agent.Members[0] = TestKit.OldBaselineHuman();
            agent.Crossing = new Crossing { From = from, Dir = dir, Covered = Crossing.Whole - 1, RiskPct = 1 };
            var events = new List<WorldEvent>();
            Traversal.Advance(world, agent, events);
            var hurt = Assert.Single(events.OfType<Injured>());
            var by = Assert.NotNull(hurt.By);
            causes.Add(by.What);
            if (hurt.Kind is not InjuryKind kind) continue; // clothing took it all
            var injury = Assert.Single(agent.Body.Regions.Single(r => r.Name == hurt.Region).Injuries);
            Assert.Equal((kind, hurt.Site, (Cause?)by, (long?)world.Minute), (injury.Kind, injury.Site, injury.By, injury.Dealt));
        }
        // Rough ground's pools: a fall on rock, a wrench, a fall on sharp rock.
        Assert.Equal(["a fall on rock", "a fall on sharp rock", "a wrench"], causes.Order());
    }

    /// Hills are not treacherous: their fall chance sits just under the line. Rock's is over it.
    [Fact]
    public void Hills_AreNotTreacherous_RockIs()
    {
        TileId Bare(Terrain t) => Enumerable.Range(0, Seed17.Width).SelectMany(x => Enumerable.Range(0, Seed17.Height).Select(y => new TileId(x, y)))
            .First(p => Seed17.TerrainAt(p) == t && Seed17.SiteAt(p) == null && Seed17.CaveAt(p) == Cave.None && !Seed17.BesideRiver(p) && p != Seed17.Camp);
        var (hills, rock) = (Bare(Terrain.Hills), Bare(Terrain.Rock));
        var world = At(hills.X, hills.Y);
        Assert.False(TestKit.IsTreacherous(world, hills));
        Assert.True(TestKit.IsTreacherous(world, rock));
    }

    [Fact]
    public void ImpassableMove_IsRefusedAtNoCost()
    {
        var m = Seed17;
        var (tile, dir) = (from x in Enumerable.Range(0, m.Width)
                           from y in Enumerable.Range(0, m.Height)
                           let t = new TileId(x, y)
                           where m.TerrainAt(t).IsPassable()
                           from d in Enum.GetValues<Direction>()
                           where m.InBounds(Map.Step(t, d)) && m.TerrainAt(Map.Step(t, d)) == Terrain.Mountain
                           select (t, d)).First();
        var world = At(tile.X, tile.Y);
        string before = Save.ToJson(world);
        var r = Sim.Step(world, new Travel(P, dir), 60);
        Assert.Equal(("mountains block the way", 0), (r.Reason, r.MinutesElapsed));
        Assert.Empty(r.Events);
        Assert.Equal(before, Save.ToJson(world));
    }

    [Fact]
    public void Travel_IsRefusedWhenTheBodyCannotWalk()
    {
        var world = At(2, 51);
        var body = world.Agent(P).Body;
        foreach (var leg in body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(body, layer, 0);
        Assert.Equal(0, Body.Speed(body));
        Assert.True(Body.IsAlive(body));
        var r = Sim.Step(world, new Travel(P, Direction.South), 60);
        Assert.Equal((Traversal.CannotWalkPrefix + "no working leg", 0), (r.Reason, r.MinutesElapsed));
    }

    /// A walker bled nearly white and still bleeding, setting out on the 22-minute crossing onto The Pass Proper.
    static World Failing()
    {
        var world = At(211, 43);
        var body = world.Agent(P).Body;
        body.BloodPct = 0.55; // circulation fails at 0.5, a few minutes' bleeding away
        Assert.True(Body.Speed(body) > 0);
        Bleeding.Add(body, 1.0);
        return world;
    }

    /// Found by ActionSequenceTests: being too lame to go on was checked only when a step started, so a walker
    /// worn down mid-crossing finished it in one long step but was stopped short when the minutes were
    /// cut up. Now every minute asks. Lost blood takes speed to zero only as it takes the
    /// head, so this walker bleeds out: the walk stops at the same minute, on the origin.
    [Fact]
    public void WornDownMidCrossing_StopsAtTheSameMinute_HoweverStepped()
    {
        var whole = Failing();
        var walk = new Travel(P, Direction.East);
        var r = Sim.Step(whole, walk, 600);
        Assert.Equal(StopReason.Died, r.Stop);
        Assert.InRange(r.MinutesElapsed, 1, 21); // stopped part way across, not refused at the start
        Assert.Equal(new TileId(211, 43), whole.Agent(P).Tile);

        var chunked = Failing();
        StopReason? reason = null;
        while (reason == null) reason = Sim.Step(chunked, walk, 7).Stop;
        Assert.Equal(StopReason.Died, reason);
        Assert.Equal(Save.ToJson(whole), Save.ToJson(chunked));
    }

    /// Rock -> The Pass Proper: the crossing rolls once, for the tile walked onto, so about an eighth of
    /// crossings hurt, not the quarter that a roll on leaving and another on entering would give.
    [Fact]
    public void ACrossingRollsOnce_ForTheTileWalkedOnto()
    {
        const int Trials = 400;
        int injured = 0;
        for (int i = 0; i < Trials; i++)
        {
            var world = At(211, 43, travelRngSeed: $"trial{i}");
            var r = Sim.Step(world, new Travel(P, Direction.East), 600);
            var hurt = r.Events.OfType<Injured>().ToList();
            Assert.True(hurt.Count <= 1);
            if (hurt.Count == 0) continue;
            injured++;
            Assert.Equal(new TileId(212, 43), hurt[0].Tile);
            Assert.True(world.Agent(P).Body.Regions.Any(reg => reg.Condition < 1), "injury left no damage");
        }
        Assert.InRange(injured / (double)Trials, 0.08, 0.17);
    }

    [Fact]
    public void ReachingTheFarSide_CrossesThePass()
    {
        var world = At(222, 43);
        var r = Sim.Step(world, new Travel(P, Direction.East), 600);
        Assert.Equal(Traversal.CrossedThePassReason, r.Stop);
        Assert.Equal(Seed17.Exit, world.Agent(P).Tile);
        Assert.IsType<CrossedThePass>(r.Events[^1]);
    }

    // ---- saves and determinism ----

    /// A day on foot from camp, with a night's sleep: walk a fixed pattern of headings, taking the first open one, resting between legs.
    static List<Activity> Route(World world)
    {
        var m = Map.Of(world);
        var tile = world.Agent(P).Tile;
        var plan = new List<Activity>();
        Direction[] pattern = [Direction.East, Direction.East, Direction.North, Direction.East, Direction.South, Direction.East];
        for (int leg = 0; leg < 130; leg++)
        {
            var dir = Enumerable.Range(0, 4).Select(k => (Direction)(((int)pattern[leg % pattern.Length] + k) % 4))
                .First(d => Map.Blocked(m, tile, Map.Step(tile, d)) == null);
            tile = Map.Step(tile, dir);
            plan.Add(new Travel(P, dir));
            if (leg == 59) plan.Add(new Sleep(P));
            else if (leg % 10 == 9) plan.Add(new Rest(P));
        }
        return plan;
    }

    static string RunRoute(int seed, int? saveAtStep = null, int splitMinutes = 3)
    {
        var world = TestWorlds.New(seed);
        world.FixedWeather = Calm with { TemperatureC = 5 }; // walking all day, not freezing to death
        int step = 0;
        foreach (var activity in Route(world))
        {
            if (!Body.IsAlive(world.Agent(P).Body)) break;
            int budget = activity switch { Rest => 60, Sleep => 480, _ => 600 };
            if (step++ == saveAtStep && activity is Travel)
            {
                Sim.Step(world, activity, splitMinutes); // part way across, then save and load mid-crossing
                Assert.NotNull(world.Agent(P).Crossing);
                world = Save.FromJson(Save.ToJson(world));
            }
            Sim.Step(world, activity, budget);
        }
        Assert.True(world.Minute >= 24 * 60, $"route lasted only {world.Minute} minutes");
        return Save.ToJson(world);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ADayOfTravel_IsDeterministic()
    {
        Assert.Equal(RunRoute(17), RunRoute(17));
        Assert.NotEqual(RunRoute(17), RunRoute(18));
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void SaveLoadMidCrossing_GivesTheSameWorldAsAStraightRun()
    {
        string straight = RunRoute(17);
        Assert.Equal(straight, RunRoute(17, saveAtStep: 7));
        Assert.Equal(straight, RunRoute(17, saveAtStep: 30, splitMinutes: 1));
        Assert.True(straight.Length < 1_000_000);
    }

    // ---- open water ----

    /// Seed 17's first unnamed lake tile with land west and east of it.
    internal static (TileId West, TileId Lake, TileId East) LakeBetweenLand(GeneratedMap m)
    {
        bool Land(TileId t) => m.InBounds(t) && m.TerrainAt(t).IsPassable() && m.TerrainAt(t) != Terrain.Water && m.CaveAt(t) == Cave.None
            && m.SiteAt(t) == null && t != m.Camp;
        for (int y = 3; y < m.Height - 3; y++)
            for (int x = 3; x < m.Width - 3; x++)
            {
                var (lake, w, e) = (new TileId(x, y), new TileId(x - 1, y), new TileId(x + 1, y));
                if (m.TerrainAt(lake) == Terrain.Water && m.SiteAt(lake) == null && m.CaveAt(lake) == Cave.None
                    && Land(w) && Land(e) && Map.Blocked(m, w, lake) == null && Map.Blocked(m, lake, e) == null)
                    return (w, lake, e);
            }
        throw new InvalidOperationException("seed 17 has no lake tile between land");
    }

    /// In July a lake is a foot of water to wade: slower than its ice, and it soaks you on the way through.
    /// In January it is ice, with no water on it to wade or to soak you.
    [Fact]
    public void ALake_IsWadedInJuly_AndWalkedOnAsIceInJanuary()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var (west, lake, east) = LakeBetweenLand(m);
        var me = w.Agent(P);
        me.Tile = west;
        me.Crossing = null;
        var onto = new Travel(P, Direction.East);
        Assert.False(Map.IsFrozen(m, lake, w.Minute));
        Assert.Null(Verbs.At(w, P).Walk.Single(v => v.Activity == new Travel(P, Direction.East)).Refused);
        Assert.Equal(new SeenSurface(0, false, 0, Ground.MaxStandingWaterDepthM, false), SeenSurface.Of(Ground.Underfoot(w, lake)));
        Assert.True(Trip.Time(w, P, Direction.East).GroundMinutes > 0, "wading is slower than the walk");
        // The wading starts on the walk in: a crossing lives its entry minutes on the tile walked into.
        double dry = Effects.Severity(me.Body, EffectKind.Wet);
        Assert.Equal(Traversal.Arrived, Sim.Step(w, onto, 600).Stop);
        Assert.Equal(lake, me.Tile);
        Assert.True(Effects.Severity(me.Body, EffectKind.Wet) > dry + 0.1, $"waded in at {Effects.Severity(me.Body, EffectKind.Wet):F2} wet, from {dry:F2}");
        Assert.Equal(Traversal.Arrived, Sim.Step(w, onto, 600).Stop);
        Assert.Equal(east, me.Tile);
        Assert.True(Effects.Severity(me.Body, EffectKind.Wet) > dry + 0.1, $"waded out at {Effects.Severity(me.Body, EffectKind.Wet):F2} wet, from {dry:F2}");

        w.Minute = TestKit.JanuaryMinute;
        Assert.True(Map.IsFrozen(m, lake, w.Minute));
        Assert.Equal(0, Ground.Underfoot(w, lake).WaterDepthM);
        Assert.Equal(0, Ground.Underfoot(w, lake).ContactWettingRate(0));
    }

    /// A shore drinks from the open lake beside it in July; in January the lake is ice and the shore is dry.
    [Fact]
    public void AShore_HasWaterToDrinkInJuly_NotInJanuary()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var shore = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.TerrainAt(t) is Terrain.Forest or Terrain.Plain && m.SiteAt(t) == null && !m.BesideRiver(t) && m.CaveAt(t) == Cave.None
                && Enum.GetValues<Direction>().Any(d => Map.Step(t, d) is var n && m.InBounds(n) && m.TerrainAt(n) == Terrain.Water && Map.Blocked(m, t, n) == null));
        Assert.True(Work.HasOpenWater(w, shore));
        w.Minute = TestKit.JanuaryMinute;
        Assert.False(Work.HasOpenWater(w, shore));
    }

    /// Lakes and rivers freeze over and break up on the days terrain.json names, every year alike.
    [Fact]
    public void WaterIsIce_FromFreezeUpToBreakUp()
    {
        var m = TestWorlds.Map(17);
        var lake = LakeBetweenLand(m).Lake;
        var ice = Content.Tables.WaterIce;
        // The first game day on or past each day of the year after 1 July; the game day before it falls short of it.
        long MinuteOf(int dayOfYear) => Weather.MinuteOn(dayOfYear);
        long DayBefore(int dayOfYear) => Weather.MinuteOn(dayOfYear) - 1440;
        Assert.False(Map.IsFrozen(m, lake, DayBefore(ice.FreezeDay)));
        Assert.True(Map.IsFrozen(m, lake, MinuteOf(ice.FreezeDay)));
        Assert.True(Map.IsFrozen(m, lake, MinuteOf(1)));
        Assert.True(Map.IsFrozen(m, lake, DayBefore(ice.ThawDay)));
        Assert.False(Map.IsFrozen(m, lake, MinuteOf(ice.ThawDay)));
        Assert.True(Map.IsFrozen(m, lake, MinuteOf(ice.FreezeDay) + SlowClock.DaysPerYear * 1440L));
        Assert.Throws<ArgumentException>(() => Map.IsFrozen(m, m.Camp, 0)); // no water there to freeze
    }
}
