using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// Company as a stat on the ladder: it drains apart by
/// the kind's cohesion and fills beside its own kind; its goal sends an agent to its kind; Talk fills two people; sleep with too
/// little is lighter. Each world is a strip of plain with nothing growing.
public class CompanyTests(ITestOutputHelper output)
{
    static World Strip()
    {
        var w = PlannerTests.Strip();
        w.Minute = 9 * 60;
        return w;
    }

    static TileId T(int x) => new(x, 2);

    static Agent Fed(World w, Species s, TileId at)
    {
        var a = PlannerTests.Animal(w, s, at);
        a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        return a;
    }

    /// From full, apart: a bison in minutes, a caribou within two hours, a person after half a day to two days; a bear never.
    [Theory]
    [InlineData(Species.Bison, 0, 15)]
    [InlineData(Species.Caribou, 15, 120)]
    [InlineData(Species.Human, 12 * 60, 48 * 60)]
    public void Apart_ItReachesNeed_ByItsKindsCohesion(Species kind, double fromMinutes, double toMinutes)
    {
        double minutes = (1 - Priorities.CompanyNeedPct) / Company.DrainPctPerMinute(kind);
        output.WriteLine($"{kind}: Need after {minutes:0} minutes apart");
        Assert.InRange(minutes, fromMinutes, toMinutes);
        Assert.Equal(0, Company.DrainPctPerMinute(Species.Bear));
    }

    /// A Want under half, held short of full; a Need under a quarter; never Critical, for any kind.
    [Theory]
    [InlineData(0.6, false, Species.Caribou, Priority.None)]
    [InlineData(0.4, false, Species.Caribou, Priority.Want)]
    [InlineData(0.6, true, Species.Caribou, Priority.Want)]
    [InlineData(0.8, true, Species.Caribou, Priority.None)]
    [InlineData(0.2, false, Species.Caribou, Priority.Need)]
    [InlineData(0.4, true, Species.Caribou, Priority.Want)]
    [InlineData(0, false, Species.Caribou, Priority.Need)]
    [InlineData(0, false, Species.Wolf, Priority.Need)]
    [InlineData(0, false, Species.Bison, Priority.Need)]
    public void ItsPriority_ReadsTheLevel(double pct, bool seeingTo, Species kind, Priority expected)
    {
        var w = Strip();
        var a = Fed(w, kind, T(5));
        a.Body.CompanyPct = pct;
        Assert.Equal(expected, Priorities.CompanyPriority(pct, seeingTo));
        Assert.Equal(pct < Priorities.CompanyNeedPct ? Priority.Need : Priorities.CompanyPriority(pct, false), Priorities.Of(w, a.Id).Company);
    }

    /// Two caribou of one herd on one tile, empty, are full in about an hour; one alone drains over the same hour.
    [Fact]
    public void BesideItsKind_ItFillsInAboutAnHour_AndAloneItDrains()
    {
        var w = Strip();
        var (one, two, alone) = (Fed(w, Species.Caribou, T(5)), Fed(w, Species.Caribou, T(5)), Fed(w, Species.Caribou, T(30)));
        Opinion.Acquaint(w, [one.Id, two.Id]);
        one.Body.CompanyPct = two.Body.CompanyPct = 0;
        Sim.Advance(w, 50);
        Assert.InRange(one.Body.CompanyPct, 0.8, 0.9);
        Sim.Advance(w, 10);
        Assert.True(one.Body.CompanyPct >= 0.99 && two.Body.CompanyPct >= 0.99, $"{one.Body.CompanyPct:0.00}, {two.Body.CompanyPct:0.00}");
        Assert.True(alone.Body.CompanyPct < 0.8, $"alone {alone.Body.CompanyPct:0.00}");
    }

    /// A caribou short of company, its kin six tiles off: its company plan is a Follow step on one of them, and it joins them.
    [Fact]
    public void AloneAtNeed_ItGoesToItsKind()
    {
        var w = Strip();
        var herd = new[] { Fed(w, Species.Caribou, T(16)), Fed(w, Species.Caribou, T(16)) };
        var straggler = Fed(w, Species.Caribou, T(10));
        straggler.Body.CompanyPct = 0.1;
        bool followed = false;
        for (int i = 0; i < 120 && !Company.CompanyAt(w, straggler, straggler.Tile); i++)
        {
            Sim.Advance(w, 1);
            followed |= straggler.Mind is { Plan.Goal.Kind: GoalKind.Company, Steps: [{ Verb: StepVerb.Follow }, ..] };
        }
        output.WriteLine($"straggler {straggler.Tile}, herd {herd[0].Tile} and {herd[1].Tile}, minute {w.Minute}");
        Assert.True(followed, "no Follow step on a company plan");
        Assert.True(Company.CompanyAt(w, straggler, straggler.Tile), $"the straggler stopped at {straggler.Tile}");
    }

    /// A person alone in an empty valley, fed, watered and rested by day, its company at Need.
    static (World World, Agent Npc) Lonely()
    {
        var w = ConservationWorlds.Bare(15);
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        npc.Body.CompanyPct = 0.1;
        npc.Body.CaloriesKcal = Body.CaloriesCapacityKcal(npc.Body);
        npc.Body.FatKg = npc.Mind.TargetFatKg;
        npc.Body.HydrationMl = Body.MaxHydrationMlOf(npc.Body);
        return (w, npc);
    }

    /// Short of company, remembering none of its kind: company's planner skips, with no plan and no explore. The Need holds,
    /// told once as passed over, and the ladder goes on to what it can act on.
    [Fact]
    public void AtNeed_RememberingNoOne_ItSkips_AndTheLadderGoesOn()
    {
        var (w, npc) = Lonely();
        var events = new List<WorldEvent>();
        Minds.Decide(w, npc, events);
        Assert.Equal(Priority.Need, npc.Mind.DecidedPriorities!.Value[Goal.Company]);
        Assert.NotEqual(Goal.Company, npc.Mind.Plan?.Goal);
        Assert.Contains(new PassedOver(Goal.Company, Priority.Need, "skips: knows none of its kind"), npc.Mind.PassedOver!);
        Assert.DoesNotContain(events, e => e is NeedStuck);
        Assert.DoesNotContain(npc.Mind.Steps, s => s.Verb == StepVerb.Explore);
    }

    /// Told once, whatever is saved between: a Need passed over again for the same reason after a load is still no news.
    [Fact]
    public void ANeedPassedOver_IsNotToldAgain_AfterASaveAndLoad()
    {
        var (w, npc) = Lonely();
        var before = new List<WorldEvent>();
        Minds.Decide(w, npc, before);
        Assert.Single(before.OfType<NeedDropped>(), d => d.Goal == Goal.Company);

        var loaded = TestWorlds.Load(Save.ToJson(w));
        var after = new List<WorldEvent>();
        npc.Mind.Plan = loaded.Agent(npc.Id).Mind.Plan = null; // so both choose again
        Minds.Decide(w, npc, []);
        Minds.Decide(loaded, loaded.Agent(npc.Id), after);

        Assert.Empty(after.OfType<NeedDropped>());
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }

    /// Short of company, remembering one it thinks well of whom it no longer makes out: its company plan goes to where it last
    /// saw them, read from memory alone, as they are gone from the world; once there, finding them gone, explores outward.
    [Fact]
    public void AtNeed_RememberingOneItThinksWellOf_ItGoesWhereItLastSawThem_ThenExplores()
    {
        var (w, npc) = Lonely();
        var there = new TileId(npc.Tile.X + 3, npc.Tile.Y);
        var friend = w.Agent(Npc.Spawn(w, there, there));
        Opinion.Set(npc, friend, 0.5);
        TestKit.Observe(w, npc);
        Assert.Equal(there, Memories.Of(npc).LastSeen![friend.Id].Tile);
        Agents.Remove(w, friend.Id);

        Minds.Decide(w, npc, []);
        Assert.True(Goal.Company == npc.Mind.Plan?.Goal, $"{npc.Mind.LastDecision}: {string.Join(", ", npc.Mind.PassedOver ?? [])}");
        Assert.True(npc.Mind.Steps is [.., { Verb: StepVerb.Go } go] && go.At == there, string.Join(", ", npc.Mind.Steps));

        npc.Mind.Plan = null;
        npc.Mind.Steps.Clear();
        npc.Tile = there;
        w.Minute += 30;
        TestKit.Observe(w, npc);
        Assert.True(Memories.Of(npc).LastSeen![friend.Id].Gone);
        Minds.Decide(w, npc, []);
        Assert.True(Goal.Company == npc.Mind.Plan?.Goal, $"{npc.Mind.LastDecision}");
        Assert.True(npc.Mind.Steps is [.., { Verb: StepVerb.Explore }], string.Join(", ", npc.Mind.Steps));
    }

    /// The fill is the root of what it thinks of each of its kind there, summed: a stranger fills it by the root of its share of
    /// what kin it knows do, one it hates not at all, and a bigger group faster, by less each, so enough strangers beat one it knows.
    [Fact]
    public void AnyOfItsKind_FillsIt_TheFasterTheBetterItThinksOfThem_AndTheMoreThereAre()
    {
        var w = Strip();
        var (one, two) = (Fed(w, Species.Caribou, T(5)), Fed(w, Species.Caribou, T(5)));
        double stranger = Company.FillsAt(w, one, one.Tile);
        Opinion.Acquaint(w, [one.Id, two.Id]);
        double kin = Company.FillsAt(w, one, one.Tile);
        Opinion.Set(one, two, -1);
        double hated = Company.FillsAt(w, one, one.Tile);
        Opinion.Acquaint(w, [one.Id, two.Id]);
        var three = Fed(w, Species.Caribou, T(5));
        Opinion.Acquaint(w, [one.Id, three.Id]);
        double twoKin = Company.FillsAt(w, one, one.Tile);
        Opinion.Set(one, three, 0);
        Opinion.Set(one, two, 0);
        for (int i = 0; i < 4; i++) Fed(w, Species.Caribou, T(5));
        double strangers = Company.FillsAt(w, one, one.Tile);
        output.WriteLine($"a minute: stranger {stranger:0.0000}, kin {kin:0.0000}, hated {hated:0.0000}, two kin {twoKin:0.0000}, four strangers {strangers:0.0000}");
        Assert.InRange(kin * 60, 0.95, 1.05);
        Assert.Equal(Math.Sqrt(Opinion.SameKindOpinion / Opinion.SeededOpinion), stranger / kin, 6);
        Assert.Equal(0, hated);
        Assert.Equal(Math.Sqrt(2), twoKin / kin, 6);
        Assert.True(strangers > kin, "four strangers fill faster than one it knows");
        Assert.Equal(0, Company.FillsAt(w, one, T(30)));
    }

    /// Talking a quarter hour fills both, the one talked to resting on through it.
    [Fact]
    public void Talk_FillsBothInAQuarterHour()
    {
        var w = Strip();
        var player = PlayerAt(w, T(5));
        var person = w.Agent(Npc.Spawn(w, T(5)));
        Assert.Null(Sim.Start(w, new Rest(person.Id), 60, [], out var resting));
        person.Doing = resting;
        player.Body.CompanyPct = person.Body.CompanyPct = 0;
        var talk = Assert.Single(Verbs.At(w, player.Id).LocationFeatures.SelectMany(f => f.Verbs), v => v.Activity is Talk);
        Assert.Null(talk.Refused);

        Sim.Step(w, talk.Activity, Talking.Minutes);

        Assert.True(player.Body.CompanyPct >= 0.99 && person.Body.CompanyPct >= 0.99, $"{player.Body.CompanyPct:0.00}, {person.Body.CompanyPct:0.00}");
    }

    /// The other walking off or falling asleep after some minutes ends the talk, finished, and the player is told how long the
    /// two talked and why it ended, by name. Company filled only for the minutes they shared.
    [Theory]
    [InlineData(TalkEnd.Left, 5, "You talked with {0} for 5 minutes; {0} left.")]
    [InlineData(TalkEnd.FellAsleep, 7, "You talked with {0} for 7 minutes; {0} fell asleep.")]
    [InlineData(TalkEnd.Left, 1, "You talked with {0} for 1 minute; {0} left.")]
    public void TheOtherGone_EndsTheTalk_AndTellsHowLong(TalkEnd why, int shared, string told)
    {
        var w = Strip();
        var player = PlayerAt(w, T(5));
        var person = w.Agent(Npc.Spawn(w, T(5)));
        Assert.Null(Sim.Start(w, new Rest(person.Id), 60, [], out var resting));
        person.Doing = resting;
        player.Body.CompanyPct = person.Body.CompanyPct = 0;
        var events = new List<WorldEvent>();
        Assert.Null(Sim.Start(w, new Talk(player.Id, person.Id), Talking.Minutes, events, out var talking));
        player.Stepping = talking.Activity;
        for (int i = 0; i < shared; i++)
        {
            w.Minute++;
            Assert.Null(Sim.Live(w, player, talking, events));
        }

        if (why == TalkEnd.Left) person.Tile = T(6);
        else
        {
            Assert.Null(Sim.Start(w, new Sleep(person.Id), 240, [], out var sleeping));
            person.Doing = sleeping;
        }
        w.Minute++;
        var stop = Sim.Live(w, player, talking, events);

        string name = Names.Cap(Cause.Describe(w, person.Id));
        Assert.Equal(StopKind.Finished, stop!.Kind);
        Assert.Contains(name, stop.Words);
        var ended = Assert.Single(events.OfType<TalkEnded>());
        Assert.Equal((player.Id, person.Id, shared, why), (ended.Who, ended.With, ended.MinutesShared, ended.Why));
        Assert.Equal(string.Format(told, name), Narration.ForPlayer(w, ended)!.Text);
        Assert.False(Journal.Files(ended), "the player's own tally, told as it happens, not again from camp's journal");
        // Each shared minute filled both by the talk's share, and the minute alone none: the person lives no minute of its own
        // here, so the talk is all it has; the player, living its body, may take a little more from being beside it.
        Assert.Equal(shared / (double)Talking.Minutes, person.Body.CompanyPct, 9);
        Assert.InRange(player.Body.CompanyPct, shared / (double)Talking.Minutes - 1e-9, 1);
    }

    /// A person short of company, with the player beside it whom it thinks well of, talks with the player. Tonight's wood is
    /// at its camp, so warmth, which outranks company at Need, is not short.
    [Fact]
    public void APersonShortOfCompany_TalksWithOneBesideIt()
    {
        var w = Strip();
        var player = PlayerAt(w, T(5));
        var person = w.Agent(Npc.Spawn(w, T(5)));
        Give(MindOf(person).Pack, Resource.Tinder, 0.3);
        Give(Items.PileAt(w, T(5)), Resource.OakBranch, 40);
        Give(Items.PileAt(w, T(5)), Resource.Stick, 10);
        Memory.Of(person).Places[T(5)] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.OakBranch] = 40, [Resource.Stick] = 10 } };
        Opinion.Set(person, player, 0.5);
        person.Body.CompanyPct = 0.1;

        var (chose, _) = Minds.Decide(w, person, []);

        Assert.Equal(new Talk(person.Id, player.Id), chose);
        Assert.Equal(Goal.Company, person.Mind.Plan?.Goal);
    }

    /// Asleep with no company it repays less but sleeps through, and the player's log says why once, when the sleep ends.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SleepAlone_IsLighter_AndSaysWhy(bool alone)
    {
        var w = Strip();
        var player = PlayerAt(w, T(5));
        if (!alone)
        {
            var friend = w.Agent(Npc.Spawn(w, T(5)));
            Opinion.Set(player, friend, 0.5);
        }
        player.Body.CompanyPct = alone ? 0 : 1;
        player.Body.SleepDebtMinutes = 48 * 60;
        Assert.Equal(alone ? 0.75 : 1, Body.AloneSleepPct(player.Body), 3);
        var night = Sim.Step(w, new Sleep(player.Id), 480);
        var lines = Narration.Heard(w, night.Events).Select(n => n.Text).ToList();
        output.WriteLine(string.Join("\n", lines));
        Assert.Equal(480, night.MinutesElapsed);
        Assert.Equal(alone ? 1 : 0, lines.Count(l => l == "You slept more lightly, being alone."));
    }
}
