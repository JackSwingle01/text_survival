using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// The NPC mind's capabilities and orderings (Npc.cs): what it chooses, never how long it survives. The bench
/// (NpcBenchReport) reports survival and never gates.
public class NpcTests(ITestOutputHelper output)
{
    static (World World, AgentId Npc) AtCamp(int seed)
    {
        var w = TestWorlds.New(seed);
        return (w, NpcBench.Spawn(w, Map.Of(w).Camp));
    }

    /// A bare world with only the NPC in it, at camp, under a pinned sky.
    static (World World, Agent Npc) Alone(double tempC)
    {
        var w = ConservationWorlds.Bare(tempC);
        w.Agents.Remove(AgentId.Player);
        var npc = Npc.Spawn(w, Map.Of(w).Camp);
        return (w, w.Agent(npc));
    }


    static (Activity Activity, int Minutes) Decide(World w, Agent a) => Minds.Decide(w, a, []);

    static FireState Pit(World w, TileId tile, Resource fuel, double kg)
    {
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 1);
        Fire.IgniteAll(pit);
        Fire.AddFuel(pit, fuel, kg);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        return pit;
    }

    // ---- the ladder ----

    /// A run starts with one other at the camp, named by their birth; the bare world has no one.
    [Fact]
    public void ARunStartsWithACompanionAtTheCamp_NamedTheSameAfterASave()
    {
        var w = World.Start(17);
        var companion = Assert.Single(w.Agents.Values, a => TestKit.IsNpc(a));
        Assert.Equal(Map.Of(w).Camp, companion.Tile);
        string name = Names.Person(w, companion.Id);
        Assert.Contains(name, Content.Tables.PersonNames);
        Assert.Equal(name, Names.Person(TestWorlds.Load(Save.ToJson(w)), companion.Id));
        Assert.Equal(name, Cause.Describe(w, companion.Id));
        Assert.Contains(companion.Id, Memory.Of(w.Agent(AgentId.Player)).Sightings.Keys); // seen from the first minute
        Assert.DoesNotContain(TestWorlds.New(17).Agents.Values, a => TestKit.IsNpc(a));
    }

    /// Freezing beside a fire that is burning low, and parched with nothing to drink: warmth comes first, so it feeds
    /// the fire before it sees to water.
    /// A pile of mixed firewood at camp once had the NPC take one wood and put the other down, minute after minute,
    /// for hours: both are the fire's wants, so neither goes down to make room for the other.
    [Fact]
    public void AnNpcAtACampPile_DoesNotSwapItsFuelBackAndForth()
    {
        var w = TestWorlds.New(17);
        var pile = Items.PileAt(w, Map.Of(w).Camp);
        foreach (var (wood, kg) in new[] { (Resource.PineFirewood, 2.4), (Resource.PineFirewood, 2.6), (Resource.BirchFirewood, 2.0), (Resource.BirchFirewood, 2.2) })
            Items.AddPiece(pile, wood, kg);
        var npc = NpcBench.Spawn(w, Map.Of(w).Camp);
        var events = new List<WorldEvent>();
        for (int m = 0; m < 30; m++) events.AddRange(Sim.Advance(w, 1));
        Assert.True(events.OfType<PutOnPile>().Count(e => e.Who == npc) <= 2, $"{events.OfType<PutOnPile>().Count(e => e.Who == npc)} put-downs in half an hour");
    }

    [Fact]
    public void Freezing_WithAFireOnHand_TendsItBeforeFetchingWater()
    {
        var (w, npc) = Alone(-15);
        var camp = Map.Of(w).Camp;
        Pit(w, camp, Resource.Stick, 0.2);
        var pack = MindOf(npc).Pack;
        TestKit.Remove(pack, Resource.Water);
        TestKit.Give(pack, Resource.BirchBranch, 4);
        npc.Body.CoreTempF = 96.0;
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        var (a, _) = Decide(w, npc);
        output.WriteLine($"{a}");
        Assert.IsType<AddFuel>(a);
    }

    /// Water at Critical outranks a food plan at Want, with no water to hand: the plan gives way to the water.
    [Fact]
    public void ACommittedPlan_IsDropped_WhenAnotherStatReachesAWorsePriority()
    {
        var (w, npc) = Alone(5);
        var mind = MindOf(npc);
        mind.Plan = new Plan(Goal.Food, Priority.Want, w.Minute, 600);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        var (a, _) = Decide(w, npc);
        output.WriteLine($"{a}, plan {mind.Plan}");
        Assert.NotNull(mind.Plan);
        Assert.Equal((Goal.Water, Priority.Critical), (mind.Plan!.Goal, mind.Plan.Priority));
    }

    /// A plan whose own stat worsens is held at the worse priority.
    [Fact]
    public void APlansOwnStatWorsening_RaisesItsPriority()
    {
        var (w, npc) = Alone(5);
        var mind = MindOf(npc);
        mind.Plan = new Plan(Goal.Water, Priority.Want, w.Minute, 600);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        Decide(w, npc);
        Assert.Equal(Priority.Critical, mind.Plan?.Priority);
    }

    /// Out on a trip for food when thirst turns Critical, it gives the trip up for the water it carries.
    [Fact]
    public void OutForFood_ItAbandonsTheTrip_WhenItsThirstWorsens()
    {
        var (w, npc) = AtCamp(17);
        var a = w.Agent(npc);
        var mind = MindOf(a);
        var out1 = MapGen.Neighbors(mind.Camp!.Value).First(t => Map.Blocked(Map.Of(w), mind.Camp.Value, t) == null);
        a.Tile = out1;
        mind.Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        a.Body.HydrationMl = 0.12 * Body.MaxHydrationMl;
        var (act, _) = Decide(w, a);
        Assert.False(act is Gather { Focus: ForageFocus.Food } || mind.Plan?.Goal == Goal.Food, $"kept to the food trip: {act}");
        Assert.False(act is Gather { Focus: ForageFocus.Food }, $"kept foraging: {act}");
    }

    /// A plan outlives its forecast only so long: past its budget it is dropped and planned afresh.
    [Fact]
    public void APlanPastItsTimeBudget_IsPlannedAfresh()
    {
        var (w, npc) = Alone(5);
        var mind = MindOf(npc);
        var stale = new Plan(Goal.Food, Priority.Want, w.Minute - 500, 60);
        mind.Plan = stale;
        Decide(w, npc);
        Assert.True(mind.Plan == null || mind.Plan.StartedMinute == w.Minute, $"the stale plan ran on: {mind.Plan}");
    }

    // ---- the tree ----

    /// No tinder, and tinder to be found by foraging nearby: it gathers before it strikes, and strikes once it has
    /// what it went for, never walking back and forth between two places for one goal. A new goal, such as rest come
    /// due on arriving, may turn it back.
    [Fact]
    public void NoTinder_ItGathersThenLights_WithoutPingPonging()
    {
        var (w, npc) = Alone(-30); // cold enough that a working body still needs the fire
        var camp = Map.Of(w).Camp;
        var pack = MindOf(npc).Pack;
        foreach (var t in Fire.Tinders) TestKit.Remove(pack, t);
        TestKit.Give(Items.PileAt(w, camp), Resource.BirchBranch, 20);
        w.Minute = 9 * 60; // evening: a fire is wanted tonight
        var moves = new List<(TileId To, bool Worked, Goal? Goal)>(); // where it stepped, whether it did anything there before moving on, and for what goal
        bool lit = false;
        for (int step = 0; step < 60 && !lit; step++)
        {
            var (a, minutes) = Decide(w, npc);
            var goal = npc.Mind.Plan?.Goal;
            if (a is StartFire) { lit = true; break; }
            Assert.False(a is StartFire, "struck with no tinder");
            var r = Sim.Step(w, a, Math.Min(minutes, 60));
            if (r.Events.OfType<Moved>().LastOrDefault(m => m.Who == npc.Id) is { } moved) moves.Add((moved.To, false, goal));
            else if (moves.Count > 0) moves[^1] = moves[^1] with { Worked = true };
        }
        output.WriteLine($"moves: {string.Join(" ", moves.Select(m => m.To))}; tinder {Fire.Tinders.Sum(t => Items.Have(pack, t)):0.00}");
        Assert.True(lit, "it never came to light the fire");
        Assert.True(Fire.Tinders.Sum(t => Items.Have(pack, t)) >= Verbs.TinderKg);
        for (int i = 2; i < moves.Count; i++)
            Assert.False(moves[i].To == moves[i - 2].To && !moves[i - 1].Worked && moves[i].Goal == moves[i - 1].Goal, $"turned straight back at {moves[i - 1].To}");
    }

    /// Tinder burns up in minutes and is what lights the next fire: a fire already lit is never fed it.
    [Fact]
    public void TendingAFireShortOfTheNight_ItKeepsItsTinderForTheNextOne()
    {
        var (w, npc) = Alone(-30);
        var camp = Map.Of(w).Camp;
        var pack = MindOf(npc).Pack;
        foreach (var t in Fire.Tinders) TestKit.Remove(pack, t);
        TestKit.Give(pack, Resource.Tinder, 0.3);
        w.Minute = 12 * 60;
        npc.Body.CoreTempF = 95;
        Pit(w, camp, Resource.BirchFirewood, 3);
        for (int minutes = 0; minutes < 60;)
        {
            var (a, m) = Decide(w, npc);
            minutes += Sim.Step(w, a, Math.Min(m, 60)).MinutesElapsed;
        }
        double left = Items.Have(pack, Resource.Tinder) + (w.Tiles.GetValueOrDefault(camp)?.Pile is { } pile ? Items.Have(pile, Resource.Tinder) : 0);
        Assert.True(left >= 0.3 - 1e-6, $"{left} kg of tinder left");
    }

    /// Resting cold by a fire that burns down: it decides again as the flames die, not at its rest's end with its hands gone numb.
    [Fact]
    public void AsTheFireBesideItBurnsToEmbers_ItDecidesAgain()
    {
        var (w, npc) = Alone(-30);
        var camp = Map.Of(w).Camp;
        foreach (var r in Fire.Tinders.Append(Resource.Stick)) TestKit.Remove(MindOf(npc).Pack, r);
        w.Minute = 12 * 60;
        npc.Body.CoreTempF = 94;
        var pit = Pit(w, camp, Resource.Stick, 0.3);
        while (Fire.HoursItWillBurn(w, pit) > 10 / 60.0) Fire.Tick(pit, default, w.Minute, [], windLevel: 0);
        Sim.Advance(w, 2);
        var resting = Assert.IsType<Rest>(Sim.ActivityOf(npc));
        for (int i = 0; i < 20 && Fire.IsActive(pit); i++)
        {
            Assert.Same(resting, Sim.ActivityOf(npc));
            Sim.Advance(w, 1);
        }
        Assert.True(pit.HasEmbers);
        Assert.Null(npc.Doing);
    }

    /// Two sources alike but for the walk: it goes to the nearer.
    [Fact]
    public void OfTwoEqualSources_ItGoesToTheNearer()
    {
        var (w, npc) = Alone(5);
        var m = Map.Of(w);
        var camp = m.Camp;
        var forage = new ForagePool("forage", 1.0, Pools.MixedForest);
        var near = Enumerable.Range(1, 6).Select(d => new TileId(camp.X + d, camp.Y)).ToList();
        Assert.All(near, t => Assert.True(m.TerrainAt(t).IsPassable()));
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (m.InBounds(new TileId(camp.X + dx, camp.Y + dy))) w.PoolCache[new TileId(camp.X + dx, camp.Y + dy)] = [];
        w.PoolCache[near[1]] = [forage];
        w.PoolCache[near[4]] = [forage];
        TestKit.Give(Items.PileAt(w, camp), Resource.BirchBranch, 40); // warmth seen to: food is the Need, and its sources are the forage
        TestKit.Give(Items.PileAt(w, camp), Resource.Tinder, 1);
        npc.Body.CaloriesKcal = 0;
        var (a, _) = DecideAfterPacking(w, npc);
        output.WriteLine($"{a}");
        Assert.Equal(Direction.East, Assert.IsType<Travel>(a).Dir);
        Assert.Equal(Goal.Food, MindOf(npc).Plan?.Goal);
        Assert.Equal(near[1], TargetOf(npc));
    }

    // ---- water from the shared planner ----

    /// After two days' rain on the plain, a thirsty NPC with nothing in its pack drinks from the pond it stands in.
    [Fact]
    public void AfterRain_ItDrinksFromAnOpenPond()
    {
        var w = PlannerTests.Strip(sky: new WeatherSample(0, WeatherCondition.Rainy, 12, 0.1, 0.8, 0.8, WindDirection.North));
        Sim.Advance(w, 2 * 1440);
        var at = new TileId(20, 1);
        Assert.True(Ground.Underfoot(w, at).DrinkableWaterM >= Work.MinStandingWaterM, "no pond stood on the plain");
        var npc = w.Agent(Npc.Spawn(w, at));
        TestKit.Remove(MindOf(npc).Pack, Resource.Water);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        double before = npc.Body.HydrationPct;
        Sim.Advance(w, 60);
        Assert.True(npc.Body.HydrationPct > before + 0.2, $"hydration {before:F2} -> {npc.Body.HydrationPct:F2}");
    }

    /// Remembering a pond fourteen tiles east, out of sight, that the world does not hold, a thirsty NPC sets out for it:
    /// it acts on its memory, not on the world. It has seen the whole strip, mountains and all, so no frontier draws it.
    [Fact]
    public void AWrongMemoryOfAPond_IsWhatItActsOn()
    {
        var w = PlannerTests.Strip();
        var (start, camp, pond) = (new TileId(2, 2), new TileId(12, 2), new TileId(16, 2));
        var npc = w.Agent(Npc.Spawn(w, start, camp));
        var mind = MindOf(npc);
        TestKit.Remove(mind.Pack, Resource.Water);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        Assert.True(MapGen.Manhattan(start, pond) > Sight.OpenGroundTiles, "the pond is in sight");
        Assert.Equal(0, Ground.Underfoot(w, pond).DrinkableWaterM);
        var explored = ((Memory)mind.Memory).Explored = new GroundMemory(PlannerTests.Width, 5);
        for (int x = 0; x < PlannerTests.Width; x++)
            for (int y = 0; y <= 4; y++)
            {
                var t = new TileId(x, y);
                var s = SeenSurface.Of(Ground.Underfoot(w, t));
                explored.Remember(t, t == pond ? s with { WaterDepthM = 0.1, Iced = false } : s, w.Minute);
            }
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}, plan {mind.Plan}");
        Assert.Equal(Direction.East, Assert.IsType<Travel>(a).Dir);
        Assert.Equal(pond, TargetOf(npc));
    }

    // ---- the fire's work: cooking and melting are put on and taken (spec 2026-11-24 fire-and-rack-as-stations) ----

    /// A hungry NPC with raw meat beside a good fire puts it on, takes it cooked and eats it; it never eats it raw.
    [Fact]
    public void AnNpc_WithRawMeatAndAFire_EndsUpHavingEatenCookedMeat()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        Pit(w, camp, Resource.BirchFirewood, 6);
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        TestKit.Give(pack, Resource.Water, 2);
        Items.AddPiece(pack, Resource.RawMeat, 0.4);
        Items.AddPiece(pack, Resource.RawMeat, 0.4);
        npc.Body.CaloriesKcal = 0;
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 120);
        var ate = log.OfType<Ate>().Where(e => e.Who == npc.Id).ToList();
        output.WriteLine(string.Join("\n", ate));
        Assert.Contains(ate, e => e.Food == Resource.CookedMeat);
        Assert.DoesNotContain(ate, e => e.Food == Resource.RawMeat);
        Assert.Contains(log.OfType<TransformationFinished>(), e => e.SetBy == npc.Id && e.Made == Resource.CookedMeat);
    }

    /// Parched, with a fire and no open water: it sets snow melting at the fire, waits for it, takes the water and drinks there.

    /// A pack full to a hair's room (float dust) takes nothing off the pile: it makes room, then drinks the camp's water (#720's bench, seed 808).
    [Fact]
    public void ThirstyWithWaterOnThePile_AndAPackFullToAHair_ItMakesRoomAndDrinks()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        Assert.False(Work.CanDrinkHere(w, camp));
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        TestKit.Give(pack, Resource.Stone, Items.PackRoomKg(pack) - 1e-15);
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, 3);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 30);
        output.WriteLine(string.Join("\n", log.Where(e => e is Drank or PickedUp or PutOnPile).Take(20)));
        Assert.True(log.OfType<Drank>().Where(e => e.Who == npc.Id).Sum(e => e.Liters) >= 0.5);
    }
    [Fact]
    public void AnNpc_ShortOfWater_WithAFireAndNoOpenWater_EndsUpHavingDrunk()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        Assert.False(Work.CanDrinkHere(w, camp));
        TestKit.SnowOn(w, camp);
        Pit(w, camp, Resource.BirchFirewood, 6);
        var pack = MindOf(npc).Pack;
        TestKit.Remove(pack, Resource.Water);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 60);
        output.WriteLine(string.Join("\n", log.Where(e => e is Drank or TransformationFinished or Moved)));
        Assert.Contains(log.OfType<Drank>(), e => e.Who == npc.Id);
        Assert.Contains(log.OfType<TransformationFinished>(), e => e.SetBy == npc.Id && e.Made == Resource.Water);
        var drank = log.OfType<Drank>().First(e => e.Who == npc.Id);
        Assert.Equal(camp, drank.Tile);
        Assert.DoesNotContain(log.OfType<Moved>(), e => e.Who == npc.Id && e.Minute < drank.Minute);
    }

    /// Every place on an open fire cooking and no water: it waits by the fire for a place, rather than exploring for water.
    /// Thirsty at a snowless camp beside embers, with sticks in hand: it does not feed the fire for a melt that cannot be set (#664).
    [Fact]
    public void AnNpc_ShortOfWater_AtASnowlessCamp_DoesNotTendTheFireToMelt()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        Assert.False(Stations.SnowToMelt(w, camp));
        var f = new FireState { Tile = camp, Pit = PitType.Open, HasEmbers = true, EmberStartTempF = 400, EmberDurationHours = 2, EmberHoursRemaining = 2 };
        w.Fires[new FireId(w.NextFireId++)] = f;
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        TestKit.Give(pack, Resource.Stick, 2);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        var (a, _) = Decide(w, npc);
        Assert.IsNotType<AddFuel>(a);
        Assert.IsNotType<PutOn>(a);
    }

    [Fact]
    public void AnNpc_ShortOfWater_AtAFireFullOfMeat_WaitsForAPlace_ThenDrinks()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        TestKit.SnowOn(w, camp);
        Pit(w, camp, Resource.BirchFirewood, 6);
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        for (int i = 0; i < Fire.Room(PitType.Open); i++)
        {
            Items.AddPiece(pack, Resource.RawMeat, 0.4);
            Assert.NotEqual(StepOutcome.Refused, Sim.Step(w, new PutOn(npc.Id, "cook_meat"), 1).Outcome);
        }
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        var (a, _) = Decide(w, npc);
        Assert.IsType<Wait>(a);
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 60);
        var drank = log.OfType<Drank>().First(e => e.Who == npc.Id);
        Assert.DoesNotContain(log.OfType<Moved>(), e => e.Who == npc.Id && e.Minute < drank.Minute);
    }

    // ---- interrupts and danger ----

    /// A predator it has just seen next to it, and no fire to hold: it steps away from it.
    [Fact]
    public void APredatorSeenNextToIt_ItStepsAway()
    {
        var w = TestWorlds.New(17);
        var camp = Map.Of(w).Camp;
        var start = new TileId(camp.X + 1, camp.Y);
        var npc = Npc.Spawn(w, start, camp);
        var wolfTile = new TileId(start.X + 1, start.Y);
        Agents.SpawnGroup(w, Species.Wolf, wolfTile, 3);
        var (a, _) = Minds.Decide(w, w.Agent(npc), []);
        var travel = Assert.IsType<Travel>(a);
        Assert.True(MapGen.Manhattan(Map.Step(start, travel.Dir), wolfTile) > 1, $"ran {travel.Dir}, toward the wolves");
    }

    /// Away from camp and cold, it judges warmth by the core it will have on reaching camp, not the core it has now.
    [Fact]
    public void AwayInTheCold_ItJudgesWarmthByTheCoreItWillHaveAtCamp()
    {
        var w = TestWorlds.New(17);
        var camp = Map.Of(w).Camp;
        var npc = Npc.Spawn(w, new TileId(camp.X, camp.Y - 3), camp);
        var b = w.Agent(npc).Body;
        b.Worn.Clear();
        b.CoreTempF = 97.7;
        Minds.Decide(w, w.Agent(npc), []);
        Assert.Contains((Goal.Warmth, Priority.Want), MindOf(w.Agent(npc)).LastDecision!.Ranked);
    }

    // ---- a day lived on the scheduler ----

    /// A day and a night by a lit fire with a predator next door: it holds the fire and sleeps there.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void BesideALitFire_WithAPredatorNextDoor_ItSleeps()
    {
        var w = TestWorlds.New(17);
        var camp = Map.Of(w).Camp;
        var npc = Npc.Spawn(w, camp);
        var next = MapGen.Neighbors(camp).First(t => Map.Blocked(Map.Of(w), camp, t) == null);
        Agents.Spawn(w, Species.CaveBear, next);
        TestKit.Give(Items.PileAt(w, camp), Resource.BirchBranch, 40);
        Pit(w, camp, Resource.Stick, 3);
        bool slept = false;
        while (w.Minute < 1440 && Body.IsAlive(w.Agent(npc).Body))
        {
            Sim.Advance(w, 1);
            slept |= w.Agent(npc).Doing?.Activity is Sleep;
        }
        Assert.True(slept, "a day and a night by its fire and it never slept");
    }

    /// Memory is one entry per tile, however often it comes back.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void Memory_IsOnePlacePerTile()
    {
        var (w, npc) = AtCamp(17);
        var log = NpcDriver.Live(w, npc, 1440L);
        var mind = MindOf(w.Agent(npc));
        var stoodOn = log.OfType<Moved>().Where(m => m.Who == npc).Select(m => m.To).Append(Map.Of(w).Camp).ToHashSet();
        Assert.Equal(stoodOn.OrderBy(t => t), ((Memory)mind.Memory).Places.Where(p => p.Value.Visited).Select(p => p.Key));
    }

    /// An NPC asleep where it dropped from exhaustion sleeps it out, its mind not asked, then decides again.
    [Fact]
    public void AnNpcAsleepWhereItDropped_SleepsItOut_ThenDecidesAgain()
    {
        var (w, npc) = AtCamp(17);
        Sim.Advance(w, 60);
        var agent = w.Agent(npc);
        agent.Doing = null;
        agent.Body.SleepDebtMinutes = 16 * 60;
        Effects.Set(agent.Body, EffectKind.Asleep, 40 / 90.0);
        var events = new List<WorldEvent>();
        for (int m = 0; m < 40; m++)
        {
            events.AddRange(Sim.Advance(w, 1));
            Assert.True(agent.Doing is null or { Activity: Sleep }, $"minute {m}: {agent.Doing?.Activity}");
        }
        Assert.False(Body.IsAsleep(agent.Body));
        Assert.Equal(16 * 60 - 80, agent.Body.SleepDebtMinutes, 9); // a waking day's debt repays two minutes a minute
        Assert.DoesNotContain(events, e => e is PlanRefused r && r.Who == npc);
    }

    /// An NPC asleep with a waking activity still under way does not walk on asleep: it stops before any of it runs.
    [Fact]
    public void AnNpcAsleepMidActivity_StopsBeforeTheActivityRuns()
    {
        var (w, npc) = AtCamp(17);
        var agent = w.Agent(npc);
        var dir = Enum.GetValues<Direction>().First(d => Sim.Refusal(w, new Travel(npc, d)) == null);
        Sim.Start(w, new Travel(npc, dir), 600, [], out var doing);
        agent.Doing = doing;
        var tile = agent.Tile;
        agent.Body.SleepDebtMinutes = 48 * 60;
        Effects.Set(agent.Body, EffectKind.Asleep, 40 / 90.0);
        int elapsed = agent.Crossing!.ElapsedMinutes;
        var crossing = agent.Crossing;
        Sim.Advance(w, 1);
        Assert.Equal(tile, agent.Tile);
        Assert.Equal(elapsed, crossing.ElapsedMinutes);
        Assert.Null(agent.Doing);
    }

    /// Woken from an exhaustion sleep by a blow, it gets up and decides again.
    [Fact]
    public void AnNpcWokenByABlow_DecidesAgain()
    {
        var (w, npc) = AtCamp(17);
        Sim.Advance(w, 60);
        var agent = w.Agent(npc);
        agent.Doing = null;
        agent.Body.SleepDebtMinutes = 160;
        Effects.Set(agent.Body, EffectKind.Asleep, 60 / 90.0);
        Sim.Advance(w, 2);
        Body.Damage(agent.Body, new DamageInfo(0.3, DamageType.Blunt, BodyTarget.LeftArm), Rng.ForSystem(1, "test"));
        Sim.Advance(w, 2);
        Assert.False(Body.IsAsleep(agent.Body));
    }

    // ---- determinism ----

    [Trait("Category", TestCategories.Slow)]
    [Fact]
    public void SameSeed_SameWorld()
    {
        string Run(int seed) { var (w, npc) = AtCamp(seed); NpcDriver.Live(w, npc, 2 * 1440L); return Save.ToJson(w); }
        Assert.Equal(Run(17), Run(17));
        Assert.NotEqual(Run(17), Run(18));
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void SaveAndLoadMidRun_MatchesAStraightRun()
    {
        var (straight, npc) = AtCamp(17);
        NpcDriver.Live(straight, npc, 1440L + 437);
        NpcDriver.Live(straight, npc, 2 * 1440L);

        var (half, _) = AtCamp(17);
        NpcDriver.Live(half, npc, 1440L + 437);
        var resumed = Save.FromJson(Save.ToJson(half));
        Assert.Equal(Save.ToJson(half), Save.ToJson(resumed));
        NpcDriver.Live(resumed, npc, 2 * 1440L);
        Assert.Equal(Save.ToJson(straight), Save.ToJson(resumed));
    }

    // ---- the fat it is used to ----

    [Fact]
    public void TargetFat_AdaptsDownOverALeanWeek_NeverBelowTheFloor()
    {
        var body = BodyState.BaselineHuman();
        var mind = new Mind { Memory = new Memory(), TargetFatKg = body.FatKg };
        body.FatKg = 7.0;
        for (int m = 0; m < 7 * 1440; m++) Npc.AdaptTargetFat(mind, body);
        Assert.InRange(mind.TargetFatKg, 7.0, 7.3);
        body.FatKg = 5.0;
        for (int m = 0; m < 7 * 1440; m++) Npc.AdaptTargetFat(mind, body);
        Assert.Equal(Priorities.FatFloorKg(body), mind.TargetFatKg, 9);
    }

    [Fact]
    public void TargetFat_OverADay_MovesAThirdOfTheGapAtAThreeDayHalfLife()
    {
        var body = BodyState.BaselineHuman();
        body.FatKg = 7.5;
        var mind = new Mind { Memory = new Memory(), TargetFatKg = 8.0 };
        for (int m = 0; m < 1440; m++) Npc.AdaptTargetFat(mind, body);
        Assert.Equal(7.5 + 0.5 * Math.Pow(0.5, 1 / Npc.TargetFatHalfLifeDays), mind.TargetFatKg, 9);
    }
}
