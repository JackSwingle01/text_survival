using Survival;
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

    /// A Want under half, held short of full; a Need under a quarter; Critical only for a strong-cohesion prey with none.
    [Theory]
    [InlineData(0.6, false, Species.Caribou, Priority.None)]
    [InlineData(0.4, false, Species.Caribou, Priority.Want)]
    [InlineData(0.6, true, Species.Caribou, Priority.Want)]
    [InlineData(0.8, true, Species.Caribou, Priority.None)]
    [InlineData(0.2, false, Species.Caribou, Priority.Need)]
    [InlineData(0.4, true, Species.Caribou, Priority.Want)]
    [InlineData(0, false, Species.Caribou, Priority.Need)]
    [InlineData(0, false, Species.Wolf, Priority.Need)]
    [InlineData(0, false, Species.Bison, Priority.Critical)]
    public void ItsPriority_ReadsTheLevel(double pct, bool seeingTo, Species kind, Priority expected) =>
        Assert.Equal(expected, Priorities.CompanyPriority(pct, kind, seeingTo));

    /// Two caribou on one tile, empty, are full in about an hour; one alone drains over the same hour.
    [Fact]
    public void BesideItsKind_ItFillsInAboutAnHour_AndAloneItDrains()
    {
        var w = Strip();
        var (one, two, alone) = (Fed(w, Species.Caribou, T(5)), Fed(w, Species.Caribou, T(5)), Fed(w, Species.Caribou, T(30)));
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
            followed |= straggler.Mind is { Plan.Stat: Stat.Company, Steps: [{ Verb: StepVerb.Follow }, ..] };
        }
        output.WriteLine($"straggler {straggler.Tile}, herd {herd[0].Tile} and {herd[1].Tile}, minute {w.Minute}");
        Assert.True(followed, "no Follow step on a company plan");
        Assert.True(Company.CompanyAt(w, straggler, straggler.Tile), $"the straggler stopped at {straggler.Tile}");
    }

    /// A Need it cannot meet holds nothing back: with none of its kind in reach the mind ranks it a Want.
    [Theory]
    [InlineData(true, Priority.Need)]
    [InlineData(false, Priority.Want)]
    public void AtNeed_ItIsANeedOnlyWithItsKindInReach(bool kinInReach, Priority expected)
    {
        var w = Strip();
        if (kinInReach) Fed(w, Species.Caribou, T(16));
        var straggler = Fed(w, Species.Caribou, T(10));
        straggler.Body.CompanyPct = 0.1;
        Minds.Decide(w, straggler, []);
        Assert.Equal(expected, straggler.Mind.DecidedPriorities!.Value[Stat.Company]);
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

    /// A person short of company, with the player beside it whom it thinks well of, talks with the player.
    [Fact]
    public void APersonShortOfCompany_TalksWithOneBesideIt()
    {
        var w = Strip();
        var player = PlayerAt(w, T(5));
        var person = w.Agent(Npc.Spawn(w, T(5)));
        Opinion.Set(person, player, 0.5);
        person.Body.CompanyPct = 0.1;

        var (chose, _) = Minds.Decide(w, person, []);

        Assert.Equal(new Talk(person.Id, player.Id), chose);
        Assert.Equal(Stat.Company, person.Mind.Plan?.Stat);
    }

    /// Asleep with no company it repays less and wakes, and the player is told why; beside a friend it sleeps through.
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
        Assert.Equal(alone ? 0.75 : 1, Body.AloneSleepPct(player.Body), 3);
        var lines = new List<string>();
        for (int i = 0; i < 8; i++)
            lines.AddRange(Sim.Step(w, new Sleep(player.Id), 60).Events.Select(e => Narration.Of(w, e)?.Text).OfType<string>());
        output.WriteLine(string.Join("\n", lines));
        Assert.Equal(alone, lines.Contains("You sleep badly, alone."));
    }

    /// PROTOTYPE: the eldest of three caribou sets out for water ten tiles off; the two younger take a Follow
    /// the lead job on it and walk with it on that job, not on company, and the job closes once they stand beside it stopped.
    [Fact]
    public void ALeadSettingOut_ItsHerdFollowsItOnAJob()
    {
        var w = PlannerTests.Strip(water: T(20));
        w.Minute = 9 * 60;
        var ids = Agents.SpawnGroup(w, Species.Caribou, T(10), 3);
        var (lead, mates) = (w.Agent(ids[0]), ids.Skip(1).Select(w.Agent).ToList());
        foreach (var a in mates.Prepend(lead)) a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        lead.Body.HydrationMl = 0.4 * Body.MaxHydrationMlOf(lead.Body);
        Assert.Same(lead, Herding.LeadOf(w, mates[0]));

        var onTheJob = new HashSet<AgentId>();
        for (int i = 0; i < 180 && !mates.All(m => m.Mind.Job is { Kind: JobKind.FollowLead, Closed: "beside its lead" }); i++)
        {
            Sim.Advance(w, 1);
            foreach (var m in mates)
            {
                if (m.Mind.Plan is { Stat: Stat.Job }) onTheJob.Add(m.Id);
                Assert.NotEqual(Stat.Company, m.Mind.Plan?.Stat);
            }
        }
        output.WriteLine($"minute {w.Minute}: lead {lead.Tile}, mates {string.Join(", ", mates.Select(m => $"{m.Tile} {m.Mind.Job}"))}");
        Assert.Equal(mates.Select(m => m.Id), onTheJob.Order());
        Assert.All(mates, m => Assert.Equal("beside its lead", m.Mind.Job?.Closed));
        Assert.All(mates, m => Assert.Equal(lead.Tile, m.Tile));
        Assert.True(MapGen.Chebyshev(lead.Tile, T(10)) >= 5, $"the lead stopped at {lead.Tile}");
    }
}
