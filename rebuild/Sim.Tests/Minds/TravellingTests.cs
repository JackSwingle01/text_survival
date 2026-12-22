using Survival;
using Xunit.Abstractions;
using static TestKit;

/// People travelling together (issue #758): while the agreement holds, the animals' cohesion rules apply to a person. Two
/// people at a camp on a strip of plain, a lake east of them; one goes for water and the other is read.
public class TravellingTests(ITestOutputHelper output)
{
    static readonly TileId CampTile = new(5, 2), Lake = new(14, 2);

    static World Strip()
    {
        var w = PlannerTests.Strip(water: [Lake]);
        w.Minute = 9 * 60;
        for (int x = 0; x < PlannerTests.Width; x++)
            for (int y = 1; y <= 3; y++) NoSmallGame(w, new TileId(x, y));
        return w;
    }

    /// At camp with tonight's fire's makings, a day's water in its pack and food on the pile, enough that an
    /// hour's snacks leave the store above its line, knowing the lake and all the strip's
    /// ground, so no idle leg out to new ground: nothing due.
    static Agent Person(World w)
    {
        var npc = w.Agent(Npc.Spawn(w, CampTile, CampTile));
        var pack = MindOf(npc).Pack;
        ClearResources(pack);
        Give(pack, Resource.Tinder, 0.3);
        Give(pack, Resource.Water, Npc.WaterStockL);
        var pile = Items.PileAt(w, CampTile);
        Give(pile, Resource.OakBranch, 40);
        Give(pile, Resource.Stick, 10);
        Give(pile, Resource.DriedMeat, 6);
        var memory = Memory.Of(npc);
        memory.Places[CampTile] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new(Items.KgByResource(pile)) };
        memory.Places[Lake] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        memory.Explored = new GroundMemory(Map.Of(w).Width, Map.Of(w).Height);
        for (int x = 0; x < Map.Of(w).Width; x++)
            for (int y = 0; y < Map.Of(w).Height; y++) memory.Explored.Remember(new TileId(x, y), default, w.Minute);
        return npc;
    }

    /// At Need, with no water to hand.
    static void Thirsty(Agent npc)
    {
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Items.Take(MindOf(npc).Pack, Resource.Water, Items.Have(MindOf(npc).Pack, Resource.Water));
    }

    /// Asleep as if its mind chose it, its stats as they stood then.
    static void Sleeping(World w, Agent npc)
    {
        Assert.Null(Sim.Start(w, new Sleep(npc.Id), 240, [], out var doing));
        npc.Doing = doing;
        npc.Mind.DecidedPriorities = new GoalPriorities(Priorities.Of(w, npc.Id));
    }

    /// Lives the world until the goer sets out and then for the minutes given: where the goer went, and whether the other stood there.
    (TileId? Theirs, bool Joined) Live(World w, Agent goer, Agent other, int minutes)
    {
        TileId? theirs = null;
        bool joined = false;
        for (int i = 0; i < minutes && !joined; i++)
        {
            Sim.Advance(w, 1);
            if (theirs == null && goer.Tile != CampTile) theirs = TargetOf(goer) ?? goer.Tile;
            joined = theirs is TileId t && other.Tile == t && t != CampTile;
        }
        output.WriteLine($"goer {goer.Tile}, went for {theirs}; other {other.Tile} doing {other.Doing?.Activity}; minute {w.Minute}");
        return (theirs, joined);
    }

    /// The other, with nothing due, follows by its Come along job's Follow step on the goer to where it went.
    [Fact]
    public void AFollower_WalksToWhereItsCompanyWent()
    {
        var w = Strip();
        var (goer, other) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, other.Id);
        Thirsty(goer);
        (bool followed, TileId? went, bool joined) = (false, null, false);
        for (int i = 0; i < 240 && !joined; i++)
        {
            Sim.Advance(w, 1);
            followed |= MindOf(other).Steps is [{ Verb: StepVerb.Follow, Follows: var lead }, ..] && lead == goer.Id;
            if (went == null && goer.Tile != CampTile) went = TargetOf(goer) ?? goer.Tile;
            joined = went is TileId t && other.Tile == t;
        }
        output.WriteLine($"goer {goer.Tile}, went for {went}; other {other.Tile}");
        Assert.True(followed, "no Follow step");
        Assert.True(joined, $"the other stopped at {other.Tile}");
    }

    /// One it agreed to come along with setting out puts its Come along job at Want on the spot, as every job, so its plan
    /// follows; its company is the plain stat, left as it was.
    [Fact]
    public void AnAgreedCompanionSettingOut_PutsTheComeAlongJobAtWant_AndLeavesCompanyAlone()
    {
        var w = Strip();
        var (goer, other) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, other.Id);
        Thirsty(goer);
        for (int i = 0; i < 120 && goer.Crossing == null && goer.Tile == CampTile; i++) Sim.Advance(w, 1);
        Sim.Advance(w, 2);

        Assert.True(other.Body.CompanyPct > Priorities.CompanyWantPct, $"company {other.Body.CompanyPct:0.00}");
        Assert.Equal(new Plan(other.Mind.AskedGoal!.Value, Priority.Want, 0, 0), other.Mind.Plan! with { StartedMinute = 0, TimeLimitMinutes = 0 });
        Assert.Contains(other.Mind.Steps, s => s.Verb == StepVerb.Follow && s.Follows == goer.Id);
    }

    /// Out for berries for the camp when the one it agreed to come along with sets off the other way: it turns round on the walk,
    /// and is never left more than a few tiles behind.
    [Fact]
    public void AFollowerBusyWithItsOwnWant_DropsIt_AndKeepsUpWithTheLead()
    {
        var w = Strip();
        var player = PlayerAt(w, CampTile);
        var person = Person(w);
        Travelling.Agree(w, player.Id, person.Id);
        TestKit.Remove(Items.PileAt(w, CampTile), Resource.DriedMeat);
        Give(Items.PileAt(w, CampTile), Resource.Water, Npc.WaterStockL);
        NpcStockTests.Remember(w, person, new TileId(CampTile.X + 5, CampTile.Y), (Resource.Berries, 40));
        for (int i = 0; i < 120 && person.Tile == CampTile; i++) Sim.Step(w, new Wait(player.Id), 1);
        Assert.Equal((false, Priority.Want), (person.Mind.Plan?.Goal.Asked, person.Mind.Plan?.Priority));

        int farthest = 0;
        for (int i = 0; i < 120 && player.Tile.X > 0; i++)
        {
            Sim.Step(w, new Travel(player.Id, Direction.West), 1);
            farthest = Math.Max(farthest, MapGen.Chebyshev(player.Tile, person.Tile));
        }
        for (int i = 0; i < 30 && person.Tile != player.Tile; i++) Sim.Step(w, new Wait(player.Id), 1);

        output.WriteLine($"lead {player.Tile}, person {person.Tile}, farthest apart {farthest}");
        Assert.Equal(player.Tile, person.Tile);
        Assert.InRange(farthest, 1, 3);
    }

    [Fact]
    public void ASleeper_WakesAndFollows_WhereTheOtherSetOutFor()
    {
        var w = Strip();
        var (goer, sleeper) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, sleeper.Id);
        Thirsty(goer);
        Sleeping(w, sleeper);

        var (theirs, joined) = Live(w, goer, sleeper, 240);

        Assert.NotNull(theirs);
        Assert.True(joined, $"the sleeper stayed on {sleeper.Tile}");
    }

    [Fact]
    public void OneGoingForWaterAtNeed_TheOtherComesToTheSameWater()
    {
        var w = Strip();
        var (goer, other) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, other.Id);
        Thirsty(goer);

        var (theirs, joined) = Live(w, goer, other, 240);

        Assert.True(theirs is TileId t && MapGen.Manhattan(t, Lake) <= 1, $"the goer went for {theirs}");
        Assert.True(joined, $"the other stayed on {other.Tile}");
    }

    /// The Come along job waits on a Critical: the cold one stays at camp while its warmth plan is Critical.
    [Fact]
    public void APersonAtCritical_DoesNotFollow()
    {
        var w = Strip();
        var (goer, other) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, other.Id);
        Thirsty(goer);
        other.Body.CoreTempF = Priorities.HypothermiaCoreF - 0.3;

        bool goerLeft = false;
        for (int i = 0; i < 90 && (Priorities.Of(w, other.Id).Warmth == Priority.Critical || other.Mind.Plan is { Priority: Priority.Critical }); i++)
        {
            Sim.Advance(w, 1);
            goerLeft |= goer.Tile != CampTile;
            Assert.Equal(CampTile, other.Tile);
        }

        Assert.True(goerLeft, "the goer never set out");
    }

    [Fact]
    public void OpinionBelowZero_EndsTheAgreement_AndNothingFollows()
    {
        var w = Strip();
        var (goer, sleeper) = (Person(w), Person(w));
        Travelling.Agree(w, goer.Id, sleeper.Id);
        Opinion.Set(sleeper, goer, -0.2);
        Sim.Advance(w, Opinion.LookEveryMinutes);
        Assert.False(Travelling.With(goer, sleeper) || Travelling.With(sleeper, goer));
        Thirsty(goer);
        TestKit.Remove(Items.PileAt(w, CampTile), Resource.Water); // what the camp stocked meanwhile: the goer goes to the lake
        Sleeping(w, sleeper);

        var (theirs, joined) = Live(w, goer, sleeper, 120);

        Assert.NotNull(theirs);
        Assert.False(joined);
        Assert.Equal(CampTile, sleeper.Tile);
    }

    [Fact]
    public void WithNoAgreement_NothingFollows()
    {
        var w = Strip();
        var (goer, sleeper) = (Person(w), Person(w));
        Thirsty(goer);
        Sleeping(w, sleeper);

        var (theirs, joined) = Live(w, goer, sleeper, 120);

        Assert.NotNull(theirs);
        Assert.False(joined);
        Assert.Equal(CampTile, sleeper.Tile);
    }

    [Fact]
    public void TheAgreementEnds_WhenOneDies_OrLeavesTheWorld()
    {
        var w = Strip();
        var (a, b, c) = (Person(w), Person(w), Person(w));
        Travelling.Agree(w, a.Id, b.Id);
        Travelling.Agree(w, a.Id, c.Id);
        TestKit.BleedTo(b.Body);
        Agents.Remove(w, c.Id);
        Assert.Equal([b.Id], Nearby.People(w).Where(o => Travelling.With(a, o)).Select(o => o.Id));

        Travelling.EndWhereBroken(w);

        Assert.False(Travelling.With(a, b) || Travelling.With(b, a));
    }

    [Fact]
    public void EitherSide_EndsItForBoth()
    {
        var w = Strip();
        var (a, b) = (Person(w), Person(w));
        Travelling.Agree(w, a.Id, b.Id);
        Assert.True(Company.KeepsWith(a, b) && Company.KeepsWith(b, a));

        Travelling.End(w, b.Id, a.Id);

        Assert.False(Company.KeepsWith(a, b) || Company.KeepsWith(b, a));
    }

    /// Asked to come along (Proposals), a person follows the player, who has no plan to read its way from, as it follows anyone.
    [Fact]
    public void APersonWhoAgreedToCome_FollowsThePlayer()
    {
        var w = Strip();
        var player = PlayerAt(w, CampTile);
        var person = Person(w);
        Opinion.Set(person, player, 0.5);
        Assert.Equal(Answer.Agreed, Sim.Step(w, new ComeWithMe(player.Id, person.Id), 1).Events.OfType<Answered>().Single().Answer);

        var goal = new TileId(CampTile.X + 3, CampTile.Y);
        for (int i = 0; i < 600 && player.Tile != goal; i++) Sim.Step(w, new Travel(player.Id, Direction.East), 1);
        Assert.Equal(goal, player.Tile);
        for (int i = 0; i < 120 && person.Tile != goal; i++) Sim.Step(w, new Wait(player.Id), 1);

        output.WriteLine($"person {person.Tile} doing {person.Doing?.Activity}; minute {w.Minute}");
        Assert.Equal(goal, person.Tile);
    }
    /// A lead standing still a tile off pulls no one back from their own Wants; the job rises to Want once it is on the move.
    [Fact]
    public void ALeadStandingStill_LeavesTheComeAlongJobDown_UntilItMoves()
    {
        var w = Strip();
        var player = PlayerAt(w, new TileId(CampTile.X + 1, CampTile.Y));
        var person = Person(w);
        Travelling.Agree(w, player.Id, person.Id);

        for (int i = 0; i < 60; i++)
        {
            Sim.Step(w, new Wait(player.Id), 1);
            Assert.NotEqual(true, person.Mind.Plan?.Goal.Asked);
        }
        Assert.Equal(CampTile, person.Tile);
        for (int i = 0; i < 10 && person.Mind.Plan?.Goal.Asked != true; i++) Sim.Step(w, new Travel(player.Id, Direction.East), 1);
        Assert.Equal(new Plan(person.Mind.AskedGoal!.Value, Priority.Want, 0, 0), person.Mind.Plan! with { StartedMinute = 0, TimeLimitMinutes = 0 });
    }
}
