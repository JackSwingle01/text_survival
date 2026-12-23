using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// GLOSSARY: Job. A goal someone asked for: picked on the ladder at Want under the person's own Critical and Need,
/// met at its line, then let go; held, unmet, into the next morning; and told at dusk with how far it has come.
public class JobTests
{
    /// A person at camp at first light, every need met and the camp's own stores full, so an asked job is its one Want; with
    /// stone to gather two tiles east.
    static (World World, Agent Person, TileId Sticks) Morning()
    {
        var (w, person) = NpcStockTests.Met();
        w.Minute = Weather.MinuteOn(266) - 2 * 60;
        var camp = Map.Of(w).Camp;
        NpcStockTests.Stocked(w, camp);
        TestKit.Observe(w, person); // and knows it
        var sticks = new TileId(camp.X + 2, camp.Y);
        w.PoolCache![sticks] = [new ForagePool("scree", 1.0, [new ForageItem(Resource.Stone, 1, 0.3, 0.6)])];
        Memory.Of(person).Places[sticks] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        TestKit.TopUp(person.Body);
        return (w, person, sticks);
    }

    /// The registry's job, for the band's camp, at the amount given or its default.
    static Goal Job(World w, string id, double? amount = null, string? recipe = null) =>
        AskableJobs.GoalOf(w, AskableJobs.ById(id), Map.Of(w).Camp, amount, recipe);

    static Goal Ask(World w, Agent person, Goal goal)
    {
        Band.Ask(w, person.Id, goal);
        return MindOf(person).AskedGoal!.Value;
    }

    static List<WorldEvent> LiveUntil(World w, Agent person, int minutes, Func<bool> done)
    {
        var log = new List<WorldEvent>();
        long until = w.Minute + minutes;
        while (w.Minute < until && Sim.IsAlive(person) && !done()) log.AddRange(Sim.Advance(w, 1));
        return log;
    }

    static List<WorldEvent> LiveTheDay(World w, Agent person) => LiveUntil(w, person, 16 * 60, () => false);

    static string Told(List<WorldEvent> log) => string.Join("; ", log.Select(e => e switch
    {
        GoalMet m => $"{m.Minute}: met {m.Goal}",
        NeedDropped d => $"{d.Minute}: dropped {d.Goal}, {d.Reason}",
        Gathered g => $"{g.Minute}: gathered",
        _ => null,
    }).OfType<string>());

    /// The fuel offered by default is for whole nights: under one unchanging sky it is the same whatever minute of the day or night it is asked.
    [Fact]
    public void TheDefaultFuel_IsForWholeNights_WheneverItIsAsked()
    {
        var w = Camp(out var camp);
        w.FixedWeather = Weather.At(w, w.Minute);
        long from = w.Minute;
        var offered = new HashSet<(double Default, double Twice)>();
        for (w.Minute = from; w.Minute < from + 1440; w.Minute++)
        {
            var fuel = AskableJobs.Ways(w, camp).Where(x => x.Goal.Store == StoreKind.Fuel).Select(x => x.Goal.Amount).ToList();
            offered.Add((fuel[0], fuel[1]));
        }

        var (usual, twice) = Assert.Single(offered);
        Assert.True(usual > 0);
        Assert.Equal(2 * usual, twice);
    }

    /// Asked for materials past what the camp holds: it gathers stone, brings it to the camp's pile until the pile holds the
    /// amount, and is let go.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AMaterialsJob_StocksTheCampPileToItsAmount_ThenIsMet()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var asked = Ask(w, person, Job(w, "forage:materials", amount: Deciding.StoreHeld(w, Job(w, "forage:materials") with { For = camp }) + 2));
        Assert.Equal(Priority.Want, PriorityOf(w, person, asked));
        var log = LiveUntil(w, person, 8 * 60, () => MindOf(person).AskedGoal == null);
        Assert.True(Deciding.StoreHeld(w, asked) >= asked.Amount, $"materials at camp {Deciding.StoreHeld(w, asked):0.0} of {asked.Amount:0.0}; {Told(log)}");
        Assert.Equal(asked, Assert.Single(log.OfType<GoalMet>()).Goal);
        Assert.Null(MindOf(person).AskedGoal);
    }

    static Priority PriorityOf(World w, Agent person, Goal goal)
    {
        Minds.Decide(w, person, []);
        return MindOf(person).LastDecision!.Ranked.Where(x => x.Goal == goal).Select(x => x.Priority).FirstOrDefault();
    }

    /// Asked for food past the camp's own line: it brings berries home until the pile holds the kcal asked.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AFoodJob_StocksTheCampPileToItsAmount_ThenIsMet()
    {
        var (w, person) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        NpcStockTests.Remember(w, person, NpcStockTests.East(w, camp, 2), (Resource.Berries, 40));
        var asked = Ask(w, person, Job(w, "forage:food", amount: 3000));
        var log = LiveUntil(w, person, 8 * 60, () => MindOf(person).AskedGoal == null);
        Assert.True(Deciding.StoreHeld(w, asked) >= 3000, $"camp holds {Deciding.StoreHeld(w, asked):0} kcal; {Told(log)}");
        Assert.Contains(log, e => e is GoalMet m && m.Who == person.Id);
    }

    /// Asked for fuel: it brings sticks home until the camp's pile holds the kilograms asked.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AFuelJob_StocksTheCampPileToItsAmount_ThenIsMet()
    {
        var (w, person) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        NpcStockTests.Remember(w, person, NpcStockTests.East(w, camp, 2), (Resource.Stick, 30));
        var amount = Deciding.StoreHeld(w, Job(w, "forage:fuel") with { For = camp }) + 4;
        var asked = Ask(w, person, Job(w, "forage:fuel", amount));
        var log = LiveUntil(w, person, 8 * 60, () => MindOf(person).AskedGoal == null);
        Assert.True(Deciding.StoreHeld(w, asked) >= amount, $"camp holds {Deciding.StoreHeld(w, asked):0.0} kg of fuel of {amount:0.0}; {Told(log)}");
        Assert.Contains(log, e => e is GoalMet m && m.Who == person.Id);
    }

    /// A water job fills the camp past what a person keeps there for themself: it goes on carrying while the free would stop.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AWaterJob_CarriesWaterToCamp_PastWhatThePersonWouldKeepThereUnasked()
    {
        var water = NpcStockTests.SiteWater(ConservationWorlds.Bare(15));
        var camp = new TileId(water.X + 2, water.Y);
        var (w, person) = NpcStockTests.Met(camp);
        w.PoolCache!.Remove(water);
        for (int i = 0; i < Pools.At(w, water).Count; i++) Memory.Of(person).Discovered.Add(new PoolId(water, i));
        Memory.Of(person).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        TestKit.Give(Items.PileAt(w, camp), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 5);
        AskedGoals.Ask(w, person, AskableJobs.GoalOf(w, AskableJobs.ById("water"), camp, Npc.WaterStockL + 6), camp);
        var log = LiveTheDay(w, person);
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL + 6,
            $"camp holds {Items.Have(Items.PileAt(w, camp), Resource.Water):0.0} L; {Told(log)}");
        Assert.Contains(log, e => e is PutOnPile { Resource: Resource.Water } p && p.Who == person.Id);
        Assert.Contains(log, e => e is GoalMet m && m.Who == person.Id);
    }

    /// A hunt is met at camp with the kills asked for counted and the catch put down; short of them it goes on.
    [Fact]
    public void AHuntJob_IsMetAtCamp_WithItsKillsCounted()
    {
        var (w, person, _) = Morning();
        var asked = Ask(w, person, Job(w, "hunt", amount: 2));
        MindOf(person).AskedDone = 1;
        Minds.Decide(w, person, []);
        Assert.Equal(asked, MindOf(person).AskedGoal);
        MindOf(person).AskedDone = 2;
        var events = new List<WorldEvent>();
        Minds.Decide(w, person, events);
        Assert.Equal(asked, Assert.Single(events.OfType<GoalMet>()).Goal);
        Assert.Null(MindOf(person).AskedGoal);
    }

    /// The kill the world keeps no count of is counted as it happens, for a hunt asked, and for no other job.
    [Fact]
    public void AKill_CountsTowardAHuntAsked_AndNoOtherJob()
    {
        var (w, person, _) = Morning();
        Ask(w, person, Job(w, "hunt"));
        AskedGoals.Counted(w, new SmallGameTaken(w.Minute, person.Id, person.Tile, Species.Hare, 1));
        Assert.Equal(1, MindOf(person).AskedDone);
        Ask(w, person, Job(w, "trap"));
        AskedGoals.Counted(w, new SmallGameTaken(w.Minute, person.Id, person.Tile, Species.Hare, 1));
        Assert.Equal(0, MindOf(person).AskedDone);
    }

    /// A snare off the camp's pile is carried to the ground and set there, once; from then the job waits for the next day's check.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ATrapJob_SetsTheCampsSnare_ThenWaitsForTheNextDay()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        Items.PileAt(w, camp).Gear.Add(Items.Make("simple_snare"));
        TestKit.Observe(w, person);
        var asked = Ask(w, person, Job(w, "trap", amount: 100_000));
        var log = LiveUntil(w, person, 6 * 60, () => w.Snares.Count > 0);
        Assert.True(w.Snares.Count > 0, $"no snare set; at {person.Tile}, plan {MindOf(person).Plan?.Goal}; {Told(log)}");
        LiveUntil(w, person, Snares.SetMinutes + 5, () => false);
        Assert.NotEqual(asked, MindOf(person).Plan?.Goal);
        Assert.Equal(asked, MindOf(person).AskedGoal);
    }

    /// With no small game in reach there is nowhere to set the snare on the pile: it is not taken up only to be packed away
    /// again on every setting out, and they see to a chore of their own from end to end.
    [Fact]
    public void ATrapJob_WithNowhereToSetASnare_LeavesThemToTheirChores()
    {
        var (w, person) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        w.Minute = Weather.MinuteOn(282); // past the breeding season: ground hunted out stays so
        foreach (var t in Trip.Routes(w, person.Id).Reached)
        {
            if (!w.Tiles.TryGetValue(t, out var state)) w.Tiles[t] = state = new TileState();
            state.SmallGame = new SmallGameStock(1, w.Minute);
        }
        var pile = Items.PileAt(w, camp);
        TestKit.Give(pile, Resource.Water, Npc.WaterStockL);
        pile.Gear.Add(Items.Make("simple_snare"));
        NpcStockTests.Remember(w, person, NpcStockTests.East(w, camp, 3), (Resource.Berries, 40));
        TestKit.Observe(w, person);
        Ask(w, person, Job(w, "trap", amount: 100_000));
        LiveUntil(w, person, 4 * 60, () => Items.Have(pile, Resource.Berries) > 0);
        Assert.True(Items.Have(pile, Resource.Berries) > 0, $"no berries home; at {person.Tile}, plan {MindOf(person).Plan?.Goal}");
    }

    /// The camp with a fire burning and a rack, a piece of raw meat on the pile.
    static (World World, Agent Person) Butchered()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var fire = new FireState { Tile = camp };
        fire.BurningKg[Resource.BirchFirewood] = 3;
        fire.UnburnedKg[Resource.BirchFirewood] = 20;
        w.Fires[new FireId(w.NextFireId++)] = fire;
        Stations.Build(w, camp);
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.5);
        // The food store held as dried berries, which the racks take no further.
        var pile = Items.PileAt(w, camp);
        TestKit.Remove(pile, Resource.Berries);
        TestKit.Give(pile, Resource.DriedBerries, Npc.FoodStockKcal / Items.Resources[Resource.DriedBerries].KcalPerKg + 0.1);
        TestKit.Observe(w, person);
        return (w, person);
    }

    static string? Working(World w) =>
        w.Stations.Values.Concat(w.Racks.Values.Select(r => r.Work)).SelectMany(s => s.Working).Select(t => t.Recipe).SingleOrDefault();

    /// Smoking and drying keep the meat alike; smoking over the fire is quicker, and anyone does it. With nothing left to work, it is met.
    [Fact]
    public void AProcessJob_PutsTheMeatWhereItKeepsQuickest_ThenIsMet()
    {
        var (w, person) = Butchered();
        Ask(w, person, Job(w, "process"));
        var log = LiveUntil(w, person, 30, () => Working(w) != null);
        Assert.Equal("smoke_meat", Working(w));
        log.AddRange(LiveUntil(w, person, 5, () => MindOf(person).AskedGoal == null));
        Assert.Contains(log, e => e is GoalMet m && m.Who == person.Id);
    }

    /// A build it cannot do whatever it gathers has no step: it is passed over for the person's own day, the job held.
    [Fact]
    public void ABuildJob_LackingWhatNoGatheringGives_IsPassedOverWithWhatIsMissing()
    {
        var (w, person, _) = Morning();
        var refused = Verbs.At(w, person.Id).All.Single(v => v.Activity is Make { Recipe: "mound_fire_pit", Target: null, Prefer: null }).Refused;
        Assert.IsType<MissingCapability>(refused?.Missing);
        var asked = Ask(w, person, Job(w, "build", recipe: "mound_fire_pit"));
        Minds.Decide(w, person, []);
        Assert.NotEqual(asked, MindOf(person).LastDecision!.Serves);
        Assert.Equal(asked, MindOf(person).AskedGoal);
    }

    /// A camp with no shelter yet: branches are gathered nearby, brought to camp and built with, all in the day, and the build
    /// counted meets the job.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ABuildJob_WithoutTheMaterials_GathersThemAndBuildsAtCamp()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        foreach (var inv in new[] { MindOf(person).Pack, Items.PileAt(w, camp) })
            foreach (var r in new[] { Resource.OakBranch, Resource.BirchBranch, Resource.PineBranch }) TestKit.Remove(inv, r);
        var cleared = new TileId(sticks.X, sticks.Y + 1);
        w.PoolCache![cleared] = [new ForagePool("deadfall", 1.0, [new ForageItem(Resource.OakBranch, 1, 1.5, 3.0)])];
        Memory.Of(person).Places[cleared] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        w.Shelters.Remove(camp);
        Ask(w, person, Job(w, "build", recipe: "lean_to"));
        var log = LiveTheDay(w, person);
        Assert.True(log.OfType<GoalMet>().Any(m => m.Who == person.Id), $"{Told(log)}; pack oak {Items.Count(MindOf(person).Pack, Resource.OakBranch)}, at {person.Tile}; "
            + string.Join(", ", log.Where(e => e is Moved or PickedUp or PutOnPile).Take(40)));
        Assert.Equal("Lean-to", w.Shelters[camp].Name);
    }

    /// Its own Need outranks the job: thirsty on the way, it sees to water, and the job is held, not dropped.
    [Fact]
    public void APersonOnJob_WhoGrowsThirsty_SeesToItFirst_AndHoldsTheJob()
    {
        var (w, person, _) = Morning();
        var asked = Ask(w, person, Job(w, "forage:materials", amount: 100));
        LiveUntil(w, person, 10, () => false);
        Assert.Equal(asked, MindOf(person).Plan?.Goal);
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        LiveUntil(w, person, 20, () => MindOf(person).Plan?.Goal == Goal.Water);
        Assert.Equal(Goal.Water, MindOf(person).Plan?.Goal);
        Assert.Equal(asked, MindOf(person).AskedGoal);
    }

    [Fact]
    public void APersonAlreadyThirstyAtDawn_SeesToItBeforeTheJob()
    {
        var (w, person, _) = Morning();
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        var asked = Ask(w, person, Job(w, "forage:materials", amount: 100));
        Minds.Decide(w, person, []);
        Assert.Equal(Goal.Water, MindOf(person).Plan?.Goal);
        Assert.Equal(asked, MindOf(person).AskedGoal);
    }

    [Fact]
    public void APersonOnJob_KeepsTheBandsCamp()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        MindOf(person).Camp = sticks;
        Ask(w, person, Job(w, "forage:materials", amount: 100));
        Assert.Equal(camp, MindOf(person).Camp);
        for (int i = 0; i < 60; i++) Sim.Advance(w, 1);
        Assert.Equal(camp, MindOf(person).Camp);
    }

    /// Unmet at dusk, a job is held into the next morning: a dawn that names no one leaves it as it stands, its count kept.
    [Fact]
    public void AJobUnmet_IsHeldIntoTheNextMorning()
    {
        var (w, person, _) = Morning();
        var asked = Ask(w, person, Job(w, "hunt", amount: 3));
        MindOf(person).AskedDone = 1;
        var dawn = Band.Dawn(w, new Dictionary<AgentId, Goal?>());
        Assert.Equal(asked, MindOf(person).AskedGoal);
        Assert.Equal(1, MindOf(person).AskedDone);
        Assert.Equal(asked, dawn.Asked[person.Id]);
    }

    /// Asked the same again, a job carries on where it stands; asked anything else, that replaces it, begun afresh.
    [Fact]
    public void AskingAgain_TheSameCarriesOn_AnythingElseReplaces()
    {
        var (w, person, _) = Morning();
        Ask(w, person, Job(w, "hunt", amount: 3));
        MindOf(person).AskedDone = 1;
        Ask(w, person, Job(w, "hunt", amount: 3));
        Assert.Equal(1, MindOf(person).AskedDone);
        var water = Ask(w, person, Job(w, "water"));
        Assert.Equal(water, MindOf(person).AskedGoal);
        Assert.Equal(0, MindOf(person).AskedDone);
        Band.Ask(w, person.Id, null);
        Assert.Null(MindOf(person).AskedGoal);
    }

    /// At dusk each member's line says how far the job has come against its amount, or that it is done.
    [Fact]
    public void TheDuskReport_SaysHowFarAJobHasCome_OrThatItIsDone()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        TestKit.Remove(Items.PileAt(w, camp), Resource.Water);
        var dawn = Band.Dawn(w, new Dictionary<AgentId, Goal?> { [person.Id] = Job(w, "water", amount: 24) });
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, 12);
        w.Minute = dawn.ReportMinute;
        var line = BandWords.Report(w, Band.Dusk(w, dawn, [])).Single(l => l.Contains(Names.Person(w, person.Id)));
        Assert.Contains("fetch water for the camp: 12 of 24 L of water at camp", line);

        var met = new BandDay(w.Minute, [new PersonDay(person.Id, Job(w, "water", amount: 24), null, Met: true, null, AtCamp: true)], default, default);
        Assert.Contains(BandWords.Report(w, met), l => l.Contains("fetch water for the camp: done"));
    }

    [Fact]
    public void TheDuskReport_SaysWhatKilledAPerson_AndWhere_ByDayOrInTheNight()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, null, null, false, "a wolf pack", AtCamp: false)], default, default,
            Night: [new PersonDay(person.Id, null, null, false, "the cold", AtCamp: true)]);
        var report = BandWords.Report(w, day).ToList();
        Assert.Contains(report, line => line.EndsWith(": died away from camp: a wolf pack."));
        Assert.Contains(report, line => line.StartsWith("  In the night, ") && line.EndsWith(" died at camp: the cold."));
    }

    /// A member who slept alone is told at first light, though no tile's journal files it; one with company is not.
    [Fact]
    public void TheNightsReport_SaysWhoSleptLightlyAlone()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, null, null, false, null, AtCamp: true)], default, default);
        Assert.DoesNotContain(BandWords.Report(w, Band.Night(w, day, [])), line => line.Contains("more lightly"));
        var night = Band.Night(w, day, [new SleptLightly(w.Minute, person.Id, person.Tile)]);
        Assert.Equal([person.Id], night.SleptLightly);
        Assert.Contains($"  In the night, {Names.Person(w, person.Id)} slept more lightly, being alone.", BandWords.Report(w, night));
    }

    /// The walk to the ground the store's planner chose is one plan for the job, walked tile by tile to its step there, not
    /// chosen again on each tile: to the ground it knows gives what the job is for.
    [Fact]
    public void AJob_WalksToItsGround_AsOnePlan_OnAGoStep()
    {
        var (w, person, scree) = Morning();
        var asked = Ask(w, person, Job(w, "forage:materials", amount: 100));
        var plans = new HashSet<long>();
        bool walkedOnTheWay = false, stepThere = false;
        for (int minute = 0; minute < 60 && person.Tile != scree; minute++)
        {
            Sim.Advance(w, 1);
            if (person.Tile == scree) break;
            plans.Add(Assert.IsType<Plan>(MindOf(person).Plan) is var plan && plan.Goal == asked ? plan.StartedMinute : -1);
            stepThere |= MindOf(person).Steps.Exists(s => s.At == scree);
            walkedOnTheWay |= MindOf(person).DecidedBy == Minds.Stage.InForce;
        }
        Assert.Equal(scree, person.Tile);
        Assert.Single(plans);
        Assert.DoesNotContain(-1L, plans);
        Assert.True(stepThere && walkedOnTheWay, $"a step there {stepThere}, walked on {walkedOnTheWay}");
    }

    static TileId? NearestFrontier(World w, Agent person, double minutesLeft = double.PositiveInfinity) =>
        Frontier.Next(w, MindOf(person).Memory, person.Tile, Trip.Routes(w, person.Id), Trip.Routes(w, person.Id, into: Map.Of(w).Camp), minutesLeft);

    /// The explorer's leg, read from its own memory: a Go step to the nearest tile beside ground it has never seen.
    [Fact]
    public void AnExploreJob_GoesOnAGoStep_ToTheNearestFrontierTile()
    {
        var (w, person, _) = Morning();
        var asked = Ask(w, person, Job(w, "explore"));
        Sim.Advance(w, 1);
        var leg = Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go);
        Assert.Equal(asked, MindOf(person).Plan?.Goal);
        Assert.Equal(NearestFrontier(w, person), leg.At);
    }

    /// Far out, over twenty tiles from camp, an explorer still plans its legs and its way home over
    /// the ground it remembers: it goes on to a frontier, and the job is held.
    [Fact]
    public void AnExplorerFarFromCamp_PlansItsWayHome_AndGoesOn()
    {
        var (w, person, _) = Morning();
        var m = Map.Of(w);
        var camp = m.Camp;
        const int known = 24;
        var explored = Memory.Of(person).Explored!;
        for (int x = camp.X - known; x <= camp.X + known; x++)
            for (int y = camp.Y - known; y <= camp.Y + known; y++)
                if (new TileId(x, y) is var t && m.InBounds(t) && MapGen.Manhattan(t, camp) <= known)
                    explored.Remember(t, SeenSurface.Of(Ground.Within(w, t)), w.Minute);
        var routes = Trip.Routes(w, person.Id);
        var far = routes.Minutes.Keys.Where(t => MapGen.Manhattan(t, camp) == known - 2).OrderBy(t => t).First();
        person.Tile = far;
        Ask(w, person, Job(w, "explore"));
        Sim.Advance(w, 1);
        Assert.NotNull(MindOf(person).AskedGoal);
        var leg = Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go);
        Assert.NotEqual(camp, leg.At);
        Assert.True(MapGen.Manhattan(leg.At, camp) > 20, $"the leg {leg.At} is {MapGen.Manhattan(leg.At, camp)} tiles from camp");
        Assert.True(Trip.Routes(w, person.Id, into: camp).Reaches(leg.At));
    }

    /// Arrived at the frontier it saw past, it walks to the next one: the leg is planned again from what it now knows.
    [Fact]
    public void AnExplorer_OnArrival_PicksTheNextLeg()
    {
        var (w, person, _) = Morning();
        Ask(w, person, Job(w, "explore", amount: 10_000));
        Sim.Advance(w, 1);
        var first = MindOf(person).Steps.Single(s => s.Verb == StepVerb.Go).At;
        for (int minute = 0; minute < 240 && person.Tile != first; minute++) Sim.Advance(w, 1);
        Assert.Equal(first, person.Tile);
        Sim.Advance(w, 1);
        var next = Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go);
        Assert.NotEqual(first, next.At);
        Assert.True(Frontier.Is(w, MindOf(person).Memory, next.At), $"{next.At} is no frontier");
        Assert.NotNull(MindOf(person).AskedGoal);
    }

    /// Two tiles from camp with daylight for the walk back and a quarter of an hour over, no frontier leaves time to get back:
    /// it heads home. With an hour more it goes on exploring.
    [Fact]
    public void AnExplorer_HeadsHome_WhenNoFrontierLeavesTimeToBeBackByDusk()
    {
        (TileId Leg, TileId Camp) Leg(int spareMinutes)
        {
            var (w, person, sticks) = Morning();
            person.Tile = sticks;
            TestKit.Observe(w, person);
            double back = Trip.Routes(w, person.Id, into: Map.Of(w).Camp).MinutesTo(sticks);
            long dark = w.Minute + Weather.MinutesUntilDark(w, w.Minute);
            w.Minute = dark - (long)back - Deciding.DuskSlackMinutes - spareMinutes;
            w.WeatherCache = null;
            Ask(w, person, Job(w, "explore", amount: 10_000));
            Sim.Advance(w, 1);
            Assert.NotNull(MindOf(person).AskedGoal);
            return (Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go).At, Map.Of(w).Camp);
        }

        var (onward, camp) = Leg(spareMinutes: 75);
        Assert.NotEqual(camp, onward);
        Assert.Equal(camp, Leg(spareMinutes: 15).Leg);
    }

    /// A day's exploring past what a day can see, with the day's water and food in the pack: out leg by leg over ground it had
    /// never seen, and back at camp before dark, the job held for the morning.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AnExploreJob_GoesOutOverNewGround_AndIsBackAtCampByDusk()
    {
        var (w, person, _) = Morning();
        TestKit.Give(MindOf(person).Pack, Resource.Water, 2);
        TestKit.Give(MindOf(person).Pack, Resource.Berries, 4);
        var camp = Map.Of(w).Camp;
        long dark = w.Minute + Weather.MinutesUntilDark(w, w.Minute);
        int knew = Memory.Of(person).Explored!.Count;
        Ask(w, person, Job(w, "explore", amount: 10_000));
        var log = LiveUntil(w, person, (int)(dark - w.Minute), () => false);
        int farthest = log.OfType<Moved>().Where(m => m.Who == person.Id).Max(m => MapGen.Chebyshev(m.To, camp));
        Assert.True(person.Tile == camp, $"at {person.Tile} at dark, camp {camp}");
        Assert.True(farthest >= 6, $"went no farther than {farthest} tiles from camp");
        Assert.True(Memory.Of(person).Explored!.Count > knew + 100, $"knew {knew} tiles, now {Memory.Of(person).Explored!.Count}");
        Assert.NotNull(MindOf(person).AskedGoal);
    }

    /// Asked for so many new tiles, it is met once it has seen them, counted from what it knew when asked.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AnExploreJob_IsMet_OnceItHasSeenTheNewTilesAsked()
    {
        var (w, person, _) = Morning();
        int knew = Memory.Of(person).Explored!.Count;
        var asked = Ask(w, person, Job(w, "explore", amount: 30));
        Assert.Equal(knew, asked.Base);
        var log = LiveUntil(w, person, 8 * 60, () => MindOf(person).AskedGoal == null);
        Assert.Equal(asked, Assert.Single(log.OfType<GoalMet>()).Goal);
        Assert.True(Memory.Of(person).Explored!.Count >= knew + 30);
    }

    /// The nearest new ground a longer walk than a full stomach, a full skin and the kit's food last there and back: the job is
    /// over, as when none is within a day, and not held for ever at camp.
    [Fact]
    public void AnExploreJob_IsLetGo_WhenNoNewGroundIsWithinAFullStomachsReach()
    {
        var (w, person, _) = Morning();
        var m = Map.Of(w);
        var explored = Memory.Of(person).Explored!;
        double ThereAndBack() => NearestFrontier(w, person) is TileId t ? 2 * Trip.Routes(w, person.Id).MinutesTo(t) : 0;
        for (int known = 1; known < m.Width + m.Height && ThereAndBack() < 520; known++)
            for (int x = 0; x < m.Width; x++)
                for (int y = 0; y < m.Height; y++)
                    if (new TileId(x, y) is var t && MapGen.Manhattan(t, m.Camp) == known) explored.Remember(t, SeenSurface.Of(Ground.Within(w, t)), w.Minute);
        Assert.InRange(ThereAndBack(), 520, 600);
        Ask(w, person, Job(w, "explore"));
        var events = new List<WorldEvent>();
        Minds.Decide(w, person, events);
        Assert.Single(events.OfType<GoalMet>());
        Assert.Null(MindOf(person).AskedGoal);
    }

    static TileId Unseen(World w, Agent person, Func<TileId, bool> also) =>
        Enumerable.Range(0, Map.Of(w).Width).SelectMany(x => Enumerable.Range(0, Map.Of(w).Height).Select(y => new TileId(x, y)))
            .Where(t => Map.Of(w).TerrainAt(t).IsPassable() && !Memory.Of(person).KnowsGround(t) && also(t))
            .OrderBy(t => MapGen.Chebyshev(t, Map.Of(w).Camp)).ThenBy(t => t).First();

    /// What a member saw for the first time that day: a kind of ground the band had not seen, where it is, the first water seen,
    /// the herds and the sign of what hunts; a herd on ground it already knew is no news. The ground goes on the band's list.
    [Fact]
    public void TheDuskReport_NamesWhatAMemberFoundOnGroundNewToThem()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var dawn = Band.Dawn(w, new Dictionary<AgentId, Goal?> { [person.Id] = Job(w, "explore") });
        var kinds = Band.Grounds(w).Select(g => g.Terrain).ToHashSet();
        var memory = Memory.Of(person);
        var ground = Unseen(w, person, t => MapGen.Chebyshev(t, camp) <= 12 && !kinds.Contains(Map.Of(w).TerrainAt(t)));
        var water = Unseen(w, person, t => t != ground);
        var den = Unseen(w, person, t => t != ground && t != water);
        foreach (var t in new[] { ground, water, den }) memory.Explored!.Remember(t, default, w.Minute);
        memory.Places[water] = new TileMemory { SeenMinute = w.Minute, Water = true };
        memory.Places[den] = new TileMemory { SeenMinute = w.Minute, Danger = Danger.Den };
        memory.Sightings[new AgentId(90_001)] = new Sighting(water, Species.Caribou, 6, w.Minute);
        memory.Sightings[new AgentId(90_002)] = new Sighting(den, Species.Wolf, 3, w.Minute) { Threat = true };
        memory.Sightings[new AgentId(90_003)] = new Sighting(camp, Species.Bison, 9, w.Minute);
        w.Minute = dawn.ReportMinute;

        var line = BandWords.Report(w, Band.Dusk(w, dawn, [])).Single(l => l.Contains(Names.Person(w, person.Id)));

        Assert.Contains($"found new ground at {BandWords.At(w, ground)}, water at {water.X},{water.Y}, herds of caribou, sign of wolf and a den", line);
        Assert.DoesNotContain("bison", line);
        Assert.Contains(Band.Grounds(w), g => g.Tile == ground);
    }

    [Fact]
    public void AnExplorer_WhoFoundNothing_IsToldSo()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, Job(w, "explore"), (0, 30), false, null, AtCamp: true)], default, default);
        Assert.Contains(BandWords.Report(w, day), l => l.EndsWith("explore new ground: 0 of 30 new tiles; found nothing new.", StringComparison.Ordinal));
    }
}
