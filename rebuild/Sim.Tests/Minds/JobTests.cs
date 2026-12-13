using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// A job is the work the band's leader sets a person for the day: it ranks at Need, under the person's own
/// Critical and Need, and closes with a reason the dusk report reads.
public class JobTests
{
    /// A person at camp at first light, every need met, with stone to gather two tiles east.
    static (World World, Agent Person, TileId Sticks) Morning()
    {
        var (w, person) = NpcStockTests.Met();
        w.Minute = Weather.MinuteOn(266) - 2 * 60;
        var camp = Map.Of(w).Camp;
        var sticks = new TileId(camp.X + 2, camp.Y);
        w.PoolCache![sticks] = [new ForagePool("scree", 1.0, [new ForageItem(Resource.Stone, 1, 0.3, 0.6)])];
        Memory.Of(person).Places[sticks] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        TestKit.TopUp(person.Body);
        return (w, person, sticks);
    }

    static List<WorldEvent> LiveTheDay(World w, Agent person)
    {
        var log = new List<WorldEvent>();
        long until = w.Minute + 16 * 60;
        while (w.Minute < until && Sim.IsAlive(person)) log.AddRange(Sim.Advance(w, 1));
        return log;
    }

    static string Told(List<WorldEvent> log) => string.Join("; ", log.Select(e => e switch
    {
        JobClosed c => $"{c.Minute}: closed, {c.Reason}",
        JobHeld h => $"{h.Minute}: held for {h.Stat} at {h.Priority}",
        Gathered g => $"{g.Minute}: gathered",
        _ => null,
    }).OfType<string>());

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AForageJob_BringsWhatItGathersToTheCampPile_AndClosesAtDusk()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        double before = Items.Have(Items.PileAt(w, camp), Resource.Stone);
        Band.Assign(w, person.Id, new Job(JobKind.Forage, sticks, ForageFocus.Materials));
        var log = LiveTheDay(w, person);
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Stone) > before + 2,
            $"stone on the camp pile {Items.Have(Items.PileAt(w, camp), Resource.Stone):0.0} kg, {before:0.0} at dawn; carried {Items.Have(MindOf(person).Pack, Resource.Stone):0.0}, at {person.Tile} (camp {camp}), dark in {Weather.MinutesUntilDark(w, w.Minute)} at {w.Minute}; {Told(log)}");
        var closed = Assert.Single(log.OfType<JobClosed>());
        Assert.Equal(JobKind.Forage, closed.Kind);
        Assert.Equal(camp, person.Tile);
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
        return (w, person);
    }

    static string? Working(World w) =>
        w.Stations.Values.Concat(w.Racks.Values.Select(r => r.Work)).SelectMany(s => s.Working).Select(t => t.Recipe).SingleOrDefault();

    [Theory]
    [InlineData(false, "dry_meat")]
    [InlineData(true, "smoke_meat")]
    public void AProcessJob_PutsTheMeatWhereItKeepsQuickest_ThatThePersonKnows(bool knowsSmoking, string way)
    {
        var (w, person) = Butchered();
        if (knowsSmoking) Technologies.Teach(MindOf(person), "smoking");
        Band.Assign(w, person.Id, new Job(JobKind.Process, Map.Of(w).Camp));
        for (int i = 0; i < 30 && Working(w) == null; i++) Sim.Advance(w, 1);
        Assert.Equal(way, Working(w));
    }

    [Fact]
    public void ABuildJob_LackingWhatNoGatheringGives_ClosesWithWhatIsMissing()
    {
        var (w, person, _) = Morning();
        var camp = Map.Of(w).Camp;
        var refused = Verbs.At(w, person.Id).All.Single(v => v.Activity is Make { Recipe: "mound_fire_pit", Target: null, Prefer: null }).Refused;
        Assert.IsType<MissingCapability>(refused?.Missing);
        Band.Assign(w, person.Id, new Job(JobKind.Build, camp, Recipe: "mound_fire_pit"));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 5; i++) log.AddRange(Sim.Advance(w, 1));
        Assert.Equal(refused!.Reason, Assert.Single(log.OfType<JobClosed>()).Reason);
    }

    /// Branches are gathered a tile from where the lean-to is wanted, brought there and built with, all in the day.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ABuildJob_WithoutTheMaterials_GathersThemAndBuilds()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        foreach (var inv in new[] { MindOf(person).Pack, Items.PileAt(w, camp) })
            foreach (var r in new[] { Resource.OakBranch, Resource.BirchBranch, Resource.PineBranch }) TestKit.Remove(inv, r);
        var cleared = new TileId(sticks.X, sticks.Y + 1);
        w.PoolCache![cleared] = [new ForagePool("deadfall", 1.0, [new ForageItem(Resource.OakBranch, 1, 1.5, 3.0)])];
        Memory.Of(person).Places[cleared] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };
        Assert.DoesNotContain(sticks, w.Shelters.Keys);
        Band.Assign(w, person.Id, new Job(JobKind.Build, sticks, Recipe: "lean_to"));
        var log = LiveTheDay(w, person);
        Assert.True("built the lean-to" == log.OfType<JobClosed>().First().Reason, $"{Told(log)}; pack oak {Items.Count(MindOf(person).Pack, Resource.OakBranch)}, at {person.Tile}; " + string.Join(", ", log.Where(e => e is Moved or PickedUp or PutOnPile).Take(40)));
        Assert.Equal("Lean-to", w.Shelters[sticks].Name);
    }

    [Fact]
    public void APersonOnJob_WhoGrowsThirsty_IsHeldFromIt_AndSaysSo()
    {
        var (w, person, sticks) = Morning();
        Band.Assign(w, person.Id, new Job(JobKind.Forage, sticks, ForageFocus.Materials));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 10; i++) log.AddRange(Sim.Advance(w, 1));
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        for (int i = 0; i < 10; i++) log.AddRange(Sim.Advance(w, 1));
        var held = Assert.Single(log.OfType<JobHeld>());
        Assert.Equal(Stat.Water, held.Stat);
        Assert.Null(MindOf(person).Job!.Closed);
    }

    [Fact]
    public void APersonAlreadyThirstyAtDawn_IsHeldFromTheJob_AndSaysSo()
    {
        var (w, person, sticks) = Morning();
        person.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(person.Body);
        Band.Assign(w, person.Id, new Job(JobKind.Forage, sticks, ForageFocus.Materials));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 5; i++) log.AddRange(Sim.Advance(w, 1));
        Assert.Equal(Stat.Water, Assert.Single(log.OfType<JobHeld>()).Stat);
    }

    [Fact]
    public void APersonOnJob_KeepsTheBandsCamp()
    {
        var (w, person, sticks) = Morning();
        var camp = Map.Of(w).Camp;
        MindOf(person).Camp = sticks;
        Band.Assign(w, person.Id, new Job(JobKind.Forage, sticks, ForageFocus.Materials));
        Assert.Equal(camp, MindOf(person).Camp);
        for (int i = 0; i < 60; i++) Sim.Advance(w, 1);
        Assert.Equal(camp, MindOf(person).Camp);
    }

    [Fact]
    public void TheDuskReport_SaysWhatKilledAPerson_AndWhere_ByDayOrInTheNight()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, null, null, "a wolf pack", AtCamp: false)], default, default,
            Night: [new PersonDay(person.Id, null, null, "the cold", AtCamp: true)]);
        var report = BandWords.Report(w, day).ToList();
        Assert.Contains(report, line => line.EndsWith(": died away from camp: a wolf pack."));
        Assert.Contains(report, line => line.StartsWith("  In the night, ") && line.EndsWith(" died at camp: the cold."));
    }

    /// A member woken alone in the night is told at first light, though no tile's journal files it; one who slept through is not.
    [Fact]
    public void TheNightsReport_SaysWhoSleptBadlyAlone()
    {
        var (w, person, _) = Morning();
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, null, null, null, AtCamp: true)], default, default);
        Assert.DoesNotContain(BandWords.Report(w, Band.Night(w, day, [])), line => line.Contains("slept badly"));
        var night = Band.Night(w, day, [new SleptBadly(w.Minute, person.Id, person.Tile)]);
        Assert.Equal([person.Id], night.SleptBadly);
        Assert.Contains($"  In the night, {Names.Person(w, person.Id)} slept badly, alone.", BandWords.Report(w, night));
    }

    [Fact]
    public void AJobClosedBackAtCamp_ThenOutAgain_IsToldAsOutAgain_NotAsNeverBack()
    {
        var (w, person, _) = Morning();
        var job = new Job(JobKind.Forage, Map.Of(w).Camp) with { Closed = BandWords.BackAtDusk };
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, job, null, null, AtCamp: false)], default, default);
        var line = BandWords.Report(w, day).Single(l => l.Contains(BandWords.BackAtDusk));
        Assert.Contains("out again after dusk", line);
        Assert.DoesNotContain("out of camp at nightfall", line);
    }

    /// The walk to the ground is one plan for the job, walked tile by tile on its Go step, not chosen again on each tile.
    [Fact]
    public void AJob_WalksToItsGround_AsOnePlan_OnAGoStep()
    {
        var (w, person, sticks) = Morning();
        Band.Assign(w, person.Id, new Job(JobKind.Forage, sticks, ForageFocus.Materials));
        var plans = new HashSet<long>();
        bool walkedOnTheWay = false, goStep = false;
        for (int minute = 0; minute < 60 && person.Tile != sticks; minute++)
        {
            Sim.Advance(w, 1);
            if (person.Tile == sticks) break;
            plans.Add(Assert.IsType<Plan>(MindOf(person).Plan) is { Goal: Goal.Job } plan ? plan.StartedMinute : -1);
            goStep |= MindOf(person).Steps.Exists(s => s.Verb == StepVerb.Go && s.At == sticks);
            walkedOnTheWay |= MindOf(person).DecidedBy == Minds.Stage.InForce;
        }
        Assert.Equal(sticks, person.Tile);
        Assert.Single(plans);
        Assert.DoesNotContain(-1L, plans);
        Assert.True(goStep && walkedOnTheWay, $"go step {goStep}, walked on {walkedOnTheWay}");
    }

    /// A forage job that names no ground: the person picks the one they know whose forecast gives most for the walk.
    [Fact]
    public void AForageJob_WithNoGround_GoesToTheKnownGroundThatGivesWhatItIsFor()
    {
        var (w, person, scree) = Morning();
        Band.Assign(w, person.Id, new Job(JobKind.Forage, null, ForageFocus.Materials));
        for (int minute = 0; minute < 30 && person.Tile != scree; minute++) Sim.Advance(w, 1);
        Assert.Equal(scree, MindOf(person).Job!.At);
        Assert.Null(MindOf(person).Job!.Closed);
        Assert.Equal(scree, person.Tile);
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
        Band.Assign(w, person.Id, new Job(JobKind.Water, null));
        MindOf(person).Camp = camp;
        var log = LiveTheDay(w, person);
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL + 6,
            $"camp holds {Items.Have(Items.PileAt(w, camp), Resource.Water):0.0} L; {Told(log)}");
        Assert.Contains(log, e => e is PutOnPile { Resource: Resource.Water } p && p.Who == person.Id);
    }

    static TileId? NearestFrontier(World w, Agent person, double minutesLeft = double.PositiveInfinity) =>
        Frontier.Next(w, MindOf(person).Memory, person.Tile, Trip.Routes(w, person.Id), Trip.Routes(w, person.Id, into: Map.Of(w).Camp), minutesLeft);

    /// The explorer's leg, read from its own memory: a Go step to the nearest tile beside ground it has never seen.
    [Fact]
    public void AnExploreJob_GoesOnAGoStep_ToTheNearestFrontierTile()
    {
        var (w, person, _) = Morning();
        Band.Assign(w, person.Id, new Job(JobKind.Explore, null));
        Sim.Advance(w, 1);
        var leg = Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go);
        Assert.Equal(Goal.Job, MindOf(person).Plan?.Goal);
        Assert.Equal(NearestFrontier(w, person), leg.At);
    }

    /// Far out, more than twice the old planning radius from camp, an explorer still plans its legs and its way home over
    /// the ground it remembers: it goes on to a frontier, and the job is not closed for want of a way back.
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
        Band.Assign(w, person.Id, new Job(JobKind.Explore, null));
        Sim.Advance(w, 1);
        Assert.Null(MindOf(person).Job!.Closed);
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
        Band.Assign(w, person.Id, new Job(JobKind.Explore, null));
        Sim.Advance(w, 1);
        var first = MindOf(person).Steps.Single(s => s.Verb == StepVerb.Go).At;
        for (int minute = 0; minute < 240 && person.Tile != first; minute++) Sim.Advance(w, 1);
        Assert.Equal(first, person.Tile);
        Sim.Advance(w, 1);
        var next = Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go);
        Assert.NotEqual(first, next.At);
        Assert.True(Frontier.Is(w, MindOf(person).Memory, next.At), $"{next.At} is no frontier");
        Assert.Null(MindOf(person).Job!.Closed);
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
            Band.Assign(w, person.Id, new Job(JobKind.Explore, null));
            Sim.Advance(w, 1);
            Assert.Null(MindOf(person).Job!.Closed);
            return (Assert.Single(MindOf(person).Steps, s => s.Verb == StepVerb.Go).At, Map.Of(w).Camp);
        }

        var (onward, camp) = Leg(spareMinutes: 75);
        Assert.NotEqual(camp, onward);
        Assert.Equal(camp, Leg(spareMinutes: 15).Leg);
    }

    /// A day's exploring, with the day's water and food in the pack: out leg by leg over ground it had never seen, and back at
    /// camp before dark, where the job closes.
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
        Band.Assign(w, person.Id, new Job(JobKind.Explore, null));
        var log = LiveTheDay(w, person);
        var closed = Assert.Single(log.OfType<JobClosed>());
        int farthest = log.OfType<Moved>().Where(m => m.Who == person.Id).Max(m => MapGen.Chebyshev(m.To, camp));
        Assert.True(closed.Reason == BandWords.BackAtDusk && closed.Tile == camp && closed.Minute <= dark,
            $"closed {closed.Reason} at {closed.Tile} minute {closed.Minute}, dark at {dark}, camp {camp}; {Told(log)}");
        Assert.True(farthest >= 6, $"went no farther than {farthest} tiles from camp");
        Assert.True(Memory.Of(person).Explored!.Count > knew + 100, $"knew {knew} tiles, now {Memory.Of(person).Explored!.Count}");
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
        var dawn = Band.Dawn(w, new Dictionary<AgentId, Job> { [person.Id] = new(JobKind.Explore, null) });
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
        var day = new BandDay(w.Minute, [new PersonDay(person.Id, new Job(JobKind.Explore, null) with { Closed = BandWords.BackAtDusk }, null, null, AtCamp: true)], default, default);
        Assert.Contains(BandWords.Report(w, day), l => l.EndsWith("explore new ground: back at camp at dusk; found nothing new.", StringComparison.Ordinal));
    }
}
