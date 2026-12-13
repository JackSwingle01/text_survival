using Survival;
using Xunit.Abstractions;
using static TestKit;

/// Plans and steps (spec 2026-12-06 plans-and-steps): a plan's steps are chosen once, walked to and done as chosen, and
/// the plan is made again only on news. One test for each loop the NPC bench traced, and for each rule. Each world is a
/// strip of plain with no forage, no player and no animals but those placed.
public class NpcPlanTests(ITestOutputHelper output)
{
    static readonly WeatherSample Cold = new(0, WeatherCondition.Clear, -25, 0.1, 0, 0.2, WindDirection.North);

    /// A strip at nine in the morning with no small game: nothing to hunt.
    internal static World Strip(WeatherSample? sky = null, int rows = 3, params TileId[] water)
    {
        var w = PlannerTests.Strip(sky, rows, water);
        w.Minute = 9 * 60;
        for (int x = 0; x < PlannerTests.Width; x++)
            for (int y = 1; y <= rows; y++) NoSmallGame(w, new TileId(x, y));
        return w;
    }

    /// With tonight's fire's wood and tinder at camp, so no fire is wanted yet.
    internal static Agent Person(World w, TileId at, TileId camp)
    {
        var npc = w.Agent(Npc.Spawn(w, at, camp));
        var pack = MindOf(npc).Pack;
        ClearResources(pack);
        Give(pack, Resource.Tinder, 0.3);
        Give(Items.PileAt(w, camp), Resource.OakBranch, 40);
        Give(Items.PileAt(w, camp), Resource.Stick, 10);
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.OakBranch] = 40, [Resource.Stick] = 10 } };
        return npc;
    }

    /// A pile it remembers as it is.
    internal static void Pile(World w, Agent npc, TileId at, Resource r, double kg)
    {
        Give(Items.PileAt(w, at), r, kg);
        Memory.Of(npc).Places[at] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [r] = kg } };
    }

    /// Lives the world on a minute at a time; each decision made, once.
    static List<Decision> Live(World w, Agent npc, int minutes, Func<bool>? until = null)
    {
        var decisions = new List<Decision>();
        for (int i = 0; i < minutes && Sim.IsAlive(npc) && until?.Invoke() != true; i++)
        {
            Sim.Advance(w, 1);
            if (MindOf(npc).LastDecision is { } d && (decisions.Count == 0 || !ReferenceEquals(decisions[^1], d))) decisions.Add(d);
        }
        return decisions;
    }

    /// Carrying food home with nothing at Need it can act on, it tops up at a pile on the way: company's Need, skipped as it knows none
    /// of its kind, shuts no gate.
    [Fact]
    public void GoingHome_LonelyAndKnowingNoneOfItsKind_ItStillTopsUpOnTheWay()
    {
        var w = Strip();
        var (camp, pile, at) = (new TileId(5, 2), new TileId(9, 2), new TileId(13, 2));
        var npc = Person(w, at, camp);
        Pile(w, npc, pile, Resource.Stick, 5);
        npc.Body.CompanyPct = 0.1;
        npc.Body.CaloriesKcal = Body.CaloriesCapacityKcal(npc.Body);
        npc.Body.FatKg = MindOf(npc).TargetFatKg;
        npc.Body.HydrationMl = Body.MaxHydrationMlOf(npc.Body);
        Give(MindOf(npc).Pack, Resource.DriedMeat, 2);
        Give(Items.PileAt(w, camp), Resource.Water, 20);
        Memory.Of(npc).Places[camp].Pile = new(Items.KgByResource(Items.PileAt(w, camp)));
        Minds.Decide(w, npc, []);
        Assert.Equal(Priority.Need, MindOf(npc).DecidedPriorities!.Value[Goal.Company]);
        Assert.True(MindOf(npc).Steps.Exists(s => s.Verb == StepVerb.TopUp && s.At == pile), $"{MindOf(npc).LastDecision}: {string.Join(", ", MindOf(npc).Steps)}");
    }

    /// Hungry at camp, with berries on a pile eight tiles east: setting out is decided at camp, and no decision is made on
    /// the tiles between, only the quick checks.
    [Fact]
    public void AWalkOfSeveralTiles_MakesNoDecisionOnTheWay()
    {
        var w = Strip();
        var (camp, berries) = (new TileId(5, 2), new TileId(13, 2));
        var npc = Person(w, camp, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, berries, Resource.Berries, 2);
        var onTheWay = new List<(long Minute, TileId At)>();
        Decision? last = null;
        for (int i = 0; i < 6 * 60 && npc.Tile != berries; i++)
        {
            Sim.Advance(w, 1);
            if (MindOf(npc).LastDecision is { } d && !ReferenceEquals(d, last) && npc.Tile != camp && npc.Tile != berries) onTheWay.Add((d.Minute, npc.Tile));
            last = MindOf(npc).LastDecision;
        }
        output.WriteLine(string.Join("\n", onTheWay));
        Assert.Equal(berries, npc.Tile);
        Assert.Empty(onTheWay);
    }

    /// The way to a step is found once, when it sets out, and walked while each next tile is open. A wolf come beside the
    /// way ahead closes it: the walk goes round, never into the wolf's reach. The way is the one to the berries, taken up
    /// on their row once any guess at small game on the way has given out; the wolf comes two rows off it, with room to
    /// walk round on either side.
    [Fact]
    public void AWayAheadAPredatorComesBeside_IsWalkedRound()
    {
        var w = Strip(rows: 7);
        var (camp, berries) = (new TileId(3, 2), new TileId(15, 2));
        var npc = Person(w, camp, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, berries, Resource.Berries, 2);
        Live(w, npc, 3 * 60, until: () => PlanTarget(npc) == berries && npc.Tile.Y == berries.Y && berries.X - npc.Tile.X > 4);
        var route = MindOf(npc).Route;
        var target = route[^1];
        Assert.Equal(berries, target);
        var ahead = route[route.IndexOf(npc.Tile) + 3];
        var wolf = PlannerTests.Animal(w, Species.Wolf, new TileId(ahead.X, ahead.Y + 2));
        output.WriteLine($"at {npc.Tile} to {target}; the wolf at {wolf.Tile}, beside {ahead}");
        for (int i = 0; i < 6 * 60 && npc.Tile != target; i++)
        {
            Sim.Advance(w, 1);
            Assert.True(MapGen.Manhattan(npc.Tile, wolf.Tile) > 2, $"minute {w.Minute}: at {npc.Tile}, the wolf at {wolf.Tile}");
        }
        Assert.Equal(target, npc.Tile);
    }

    /// Hungry, with berries on a pile three tiles east: on arrival it picks them up, the verb the step was chosen for.
    [Fact]
    public void OnArrival_TheStepsVerbIsDone()
    {
        var w = Strip();
        var (camp, berries) = (new TileId(5, 2), new TileId(8, 2));
        var npc = Person(w, camp, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, berries, Resource.Berries, 2);
        Live(w, npc, 6 * 60, until: () => npc.Tile == berries);
        Assert.Equal(berries, npc.Tile);
        var (act, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Resource.Berries, Assert.IsType<PickUp>(act).Resource);
    }

    /// Arrived at a pile someone has taken while its memory still holds it, it marks the pile a failed source and plans
    /// again: the next plan takes the farther pile, and with berries back on the near one, still not that one.
    [Fact]
    public void AFailedSource_IsNotChosenAgainTheSameDay()
    {
        var w = Strip();
        var (camp, start, near, far) = (new TileId(2, 2), new TileId(3, 2), new TileId(6, 2), new TileId(12, 2));
        var npc = Person(w, start, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, near, Resource.Berries, 2);
        Pile(w, npc, far, Resource.Berries, 2);
        var mind = MindOf(npc);
        Minds.Decide(w, npc, []);
        Assert.Equal(near, TargetOf(npc));
        // There, the pile is gone but not yet taken in (its memory says berries): the pick-up finds none.
        npc.Tile = near;
        mind.Memory.LookedFrom = near;
        Memory.Of(npc).Places[near].VisitedMinute = w.Minute;
        ClearResources(Items.PileAt(w, near));
        Minds.Decide(w, npc, []);
        output.WriteLine($"{mind.Plan}; {string.Join(", ", mind.Steps)}; failed {string.Join(", ", mind.FailedSources)}");
        Assert.Contains(mind.FailedSources, f => f.At == near && f.Verb == StepVerb.PickUp);
        Assert.Equal(far, TargetOf(npc));
        // Back where it started, the berries back on the near pile and in its memory: the plan made again passes it over.
        Pile(w, npc, near, Resource.Berries, 2);
        (npc.Tile, mind.Plan) = (start, null);
        mind.Steps.Clear();
        Minds.Decide(w, npc, []);
        Assert.Equal(far, TargetOf(npc));
    }

    /// A gather worked out having brought some, short of its forecast, is done, not failed: its source is not marked, even
    /// as the plan's last step.
    [Fact]
    public void AGatherShortOfItsForecast_IsDone_NotFailed()
    {
        var w = Strip();
        var (camp, here) = (new TileId(2, 2), new TileId(6, 2));
        var npc = Person(w, here, camp);
        npc.Body.CaloriesKcal = 0;
        var mind = MindOf(npc);
        Give(mind.Pack, Resource.Stick, 0.5);
        mind.Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        mind.Steps.Add(new PlanStep(StepVerb.Gather, here, DueMinute: w.Minute + 600, Kg: 2, WorkMinutes: 0, CarryKg: 2, Fetches: [Resource.Stick]));
        Minds.Decide(w, npc, []);
        output.WriteLine($"{mind.Plan}; {string.Join(", ", mind.Steps)}; failed {string.Join(", ", mind.FailedSources)}");
        Assert.Empty(mind.FailedSources);
    }

    /// Walking to berries at Need, its rest goes Critical: a Critical over a lower plan cuts in on the way, at the next tile.
    [Fact]
    public void ACritical_CutsIntoALowerPlan_OnTheWay()
    {
        var w = Strip();
        var (camp, berries) = (new TileId(5, 2), new TileId(25, 2));
        var npc = Person(w, camp, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, berries, Resource.Berries, 2);
        Live(w, npc, 6 * 60, until: () => npc.Tile.X >= 8);
        var mind = MindOf(npc);
        Assert.Equal(Goal.Food, mind.Plan?.Goal);
        npc.Body.SleepDebtMinutes = SleepDebt.CollapseOnsetMinutes(SpeciesTable.Of(npc.Species)) + 60;
        var from = npc.Tile;
        Live(w, npc, 60, until: () => mind.Plan?.Goal != Goal.Food);
        output.WriteLine($"{mind.Plan}; at {npc.Tile} from {from}");
        Assert.NotEqual(Goal.Food, mind.Plan?.Goal);
        Assert.True(MapGen.Manhattan(npc.Tile, from) <= 1, $"walked on from {from} to {npc.Tile}");
    }

    /// Starving, walking to berries at Critical, its water goes Critical too (water ranks above food): nothing cuts into a
    /// Critical plan, and it walks on to the berries.
    [Fact]
    public void NothingCutsIntoACriticalPlan()
    {
        var w = Strip();
        var (camp, berries) = (new TileId(5, 2), new TileId(15, 2));
        var npc = Person(w, camp, camp);
        npc.Body.CaloriesKcal = 0;
        npc.Body.MuscleKg = (Priorities.StarvingMuscleOfFreshPct - 0.01) * SpeciesTable.FreshMuscleKg(Species.Human, npc.Body);
        Pile(w, npc, berries, Resource.Berries, 2);
        var mind = MindOf(npc);
        Live(w, npc, 6 * 60, until: () => npc.Tile.X >= 7);
        Assert.Equal((Goal.Food, Priority.Critical), (mind.Plan?.Goal, mind.Plan?.Priority));
        npc.Body.HydrationMl = (Priorities.WaterCriticalPct - 0.01) * Body.MaxHydrationMl;
        Live(w, npc, 6 * 60, until: () =>
        {
            Assert.True(mind.Plan?.Goal == Goal.Food, $"{mind.LastDecision}; {mind.Plan}; at {npc.Tile}");
            return npc.Tile == berries;
        });
        Assert.Equal(berries, npc.Tile);
    }

    /// A plan at Want walking on, its water goes Need: a Need waits for the step's end, then the worse priority ends the plan.
    [Fact]
    public void ANeed_WaitsForTheStepsEnd()
    {
        var (camp, to, water) = (new TileId(5, 2), new TileId(9, 2), new TileId(20, 2));
        var w = Strip(water: [water]);
        var npc = Person(w, camp, camp);
        Memory.Of(npc).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        var mind = MindOf(npc);
        mind.Plan = new Plan(Goal.Food, Priority.Want, w.Minute, 600);
        mind.Steps.Add(new PlanStep(StepVerb.Go, to, w.Minute + 600));
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Live(w, npc, 6 * 60, until: () =>
        {
            if (npc.Tile != to && npc.Tile != camp) Assert.Equal(Goal.Food, mind.Plan?.Goal);
            return npc.Tile == to;
        });
        Assert.Equal(to, npc.Tile);
        Live(w, npc, 2);
        Assert.Equal(Goal.Water, mind.Plan?.Goal);
    }

    /// A step past its time limit fails: its source is marked and the plan is made again, with fresh time limits.
    [Fact]
    public void AStepPastItsTimeLimit_EndsThePlan()
    {
        var w = Strip();
        var (camp, start, near, far) = (new TileId(2, 2), new TileId(3, 2), new TileId(6, 2), new TileId(12, 2));
        var npc = Person(w, start, camp);
        npc.Body.CaloriesKcal = 0;
        Pile(w, npc, near, Resource.Berries, 2);
        Pile(w, npc, far, Resource.Berries, 2);
        var mind = MindOf(npc);
        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; {mind.Plan}; {string.Join(", ", mind.Steps)}");
        Assert.Equal(near, TargetOf(npc));
        mind.Steps[0] = mind.Steps[0] with { DueMinute = w.Minute - 1 };
        Minds.Decide(w, npc, []);
        Assert.Contains(mind.FailedSources, f => f.At == near);
        Assert.Equal(far, TargetOf(npc));
        Assert.All(mind.Steps, s => Assert.True(s.DueMinute >= w.Minute, $"{s}"));
    }

    /// Seed 5's loop: Critical by a fire burning low away from camp, with sticks on a pile a tile east. It fetches them and
    /// comes back to the fire it has; it never makes a fire where the sticks were.
    [Fact]
    public void ACriticalNpc_FetchingFuelATileAway_ComesBackToItsFire()
    {
        var w = Strip(sky: Cold);
        var (camp, here, sticks) = (new TileId(30, 2), new TileId(5, 2), new TileId(6, 2));
        var npc = Person(w, here, camp);
        var pit = new FireState { Tile = here, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 0.3);
        Fire.IgniteAll(pit);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Pile(w, npc, sticks, Resource.Stick, 10);
        npc.Body.CoreTempF = Priorities.HypothermiaCoreF - 0.1;
        bool wentForSticks = false;
        for (int i = 0; i < 120 && !(wentForSticks && npc.Tile == here); i++)
        {
            Sim.Advance(w, 1);
            wentForSticks |= npc.Tile == sticks;
            output.WriteLine($"{w.Minute} at {npc.Tile} core {npc.Body.CoreTempF:F1} {Sim.ActivityOf(npc)} plan {MindOf(npc).Plan} steps {string.Join(", ", MindOf(npc).Steps)}");
        }
        output.WriteLine($"at {npc.Tile}, core {npc.Body.CoreTempF:F1}, fires at {string.Join(", ", w.Fires.Values.Select(f => f.Tile))}");
        Assert.True(wentForSticks, "it never went for the sticks");
        Assert.Equal(here, npc.Tile);
        Assert.All(w.Fires.Values, f => Assert.Equal(here, f.Tile));
    }

    /// Seed 505's loop: thirsty in a corridor with a wolf two tiles each way, no tile it can reach is out of reach of both.
    /// It takes no step (a step that gains nothing) and drinks where it stands.
    [Fact]
    public void HemmedInBesideAPredator_ItTakesNoStep_AndDrinks()
    {
        var w = Strip(rows: 1);
        var (camp, here) = (new TileId(30, 1), new TileId(10, 1));
        var npc = Person(w, here, camp);
        Give(MindOf(npc).Pack, Resource.Water, 1);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        PlannerTests.Animal(w, Species.Wolf, new TileId(8, 1));
        PlannerTests.Animal(w, Species.Wolf, new TileId(12, 1));
        var (act, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{act}; {string.Join(", ", MindOf(npc).Steps)}");
        Assert.IsType<Drink>(act);
    }

    /// Seed 202's loop: Critical with thirst, walking to water a wolf has come beside. It flees with its plan kept under the
    /// flee, the plan then ends on a threat where it was going, and no plan made while the wolf is there goes back to that
    /// water: no plan chooses a tile in a predator's reach, at any priority.
    [Fact]
    public void WaterItFled_IsNotChosenWhileThePredatorIsThere()
    {
        var (near, far) = (new TileId(9, 2), new TileId(16, 2));
        var w = Strip(water: [near, far]);
        var (camp, start) = (new TileId(4, 2), new TileId(5, 2));
        var npc = Person(w, start, camp);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        foreach (var t in new[] { near, far }) Memory.Of(npc).Places[t] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        var mind = MindOf(npc);
        Minds.Decide(w, npc, []);
        var bank = Assert.IsType<TileId>(TargetOf(npc));
        Assert.True(MapGen.Manhattan(bank, near) <= 1, $"goes to {bank}");
        npc.Tile = new TileId(bank.X - 1, bank.Y);
        PlannerTests.Animal(w, Species.Wolf, new TileId(bank.X, bank.Y - 1));
        Minds.Decide(w, npc, []);
        output.WriteLine($"{mind.Plan}; {string.Join(", ", mind.Steps)}; failed {string.Join(", ", mind.FailedSources)}");
        Assert.Equal(StepVerb.Flee, mind.Steps[0].Verb);
        var kept = mind.Plan;
        Assert.NotNull(kept);
        for (int i = 0; i < 30; i++)
        {
            Sim.Advance(w, 1);
            if (!ReferenceEquals(mind.Plan, kept)) Assert.NotEqual(bank, TargetOf(npc));
        }
        Assert.NotSame(kept, mind.Plan);
    }

    /// A wolf beside it: it flees to the nearest tile out of the wolf's reach, several tiles off, walking away and on until
    /// it is there, not one tile at a time.
    [Fact]
    public void AFlee_WalksSeveralTiles_ToATileOutOfReach()
    {
        var w = Strip();
        var (camp, here, wolf) = (new TileId(30, 2), new TileId(10, 2), new TileId(9, 2));
        var npc = Person(w, here, camp);
        PlannerTests.Animal(w, Species.Wolf, wolf);
        var (act, _) = Minds.Decide(w, npc, []);
        var flee = Assert.Single(MindOf(npc).Steps, s => s.Verb == StepVerb.Flee);
        output.WriteLine($"{act}; flee to {flee.At}");
        Assert.True(MapGen.Manhattan(flee.At, wolf) > 2, $"{flee.At} is in the wolf's reach");
        Assert.True(MapGen.Manhattan(flee.At, here) >= 2, $"{flee.At} is a tile away");
        Assert.True(MapGen.Manhattan(Map.Step(here, Assert.IsType<Travel>(act).Dir), wolf) > MapGen.Manhattan(here, wolf), $"{act} goes nearer the wolf");
    }

    /// The flee detour: walking to water, a wolf comes up behind it. It runs on the flee pushed over its plan, which waits under
    /// it, and once out of the wolf's reach the flee is ticked off and it walks on to the same water by the same plan and steps.
    [Fact]
    public void AFlee_OnTheWay_ResumesThePlanWithItsSteps()
    {
        var water = new TileId(24, 2);
        var w = Strip(water: [water]);
        var (camp, here) = (new TileId(30, 2), new TileId(10, 2));
        var npc = Person(w, here, camp);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Memory.Of(npc).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        var mind = MindOf(npc);
        Minds.Decide(w, npc, []);
        var (plan, steps) = (mind.Plan, mind.Steps.ToList());
        Assert.NotNull(plan);
        Assert.True(steps.Count > 0 && steps.All(s => s.At.X > here.X), string.Join(", ", steps));

        PlannerTests.Animal(w, Species.Wolf, new TileId(here.X - 1, here.Y));
        TestKit.Observe(w, npc);
        var (act, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{act}; {string.Join(", ", mind.Steps)}");
        Assert.Equal(Minds.Stage.Detour, mind.DecidedBy);
        Assert.Equal(StepVerb.Flee, mind.Steps[0].Verb);
        Assert.Equal(steps, mind.Steps.Skip(1));
        Assert.Same(plan, mind.Plan);

        npc.Tile = mind.Steps[0].At;
        (act, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{act}; {string.Join(", ", mind.Steps)}");
        Assert.Equal(Direction.East, Assert.IsType<Travel>(act).Dir);
        Assert.Equal(Minds.Stage.InForce, mind.DecidedBy);
        Assert.Equal(steps, mind.Steps);
        Assert.Same(plan, mind.Plan);
    }

    /// Thirsty with no water it knows of: it explores, and never walks back to explore from a tile it has stood on.
    [Fact]
    public void Explore_NeverReturnsToAnEdgeItStoodOn()
    {
        var w = Strip();
        var camp = new TileId(20, 2);
        var npc = Person(w, camp, camp);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Memory.Of(npc).Explored = null;
        var stood = new HashSet<TileId>();
        int explored = 0;
        for (int i = 0; i < 8 * 60 && Sim.IsAlive(npc); i++)
        {
            stood.Add(npc.Tile);
            Sim.Advance(w, 1);
            if (MindOf(npc).Steps is [{ Verb: StepVerb.Explore } head, ..])
            {
                explored++;
                Assert.False(stood.Contains(head.At) && head.At != npc.Tile, $"minute {w.Minute}: explores toward {head.At}, stood on before");
            }
        }
        output.WriteLine($"explore steps held {explored} minutes; stood on {stood.Count} tiles");
        Assert.True(explored > 0, "it never explored");
    }
}
