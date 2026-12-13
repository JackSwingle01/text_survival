using Survival;
using static TestKit;

/// The player's proposals to a person on its tile (issue #760): give, ask for, come with me, would you...? and go your own way. The
/// person decides from its own needs and its opinion of the player; each answer is a line in the log.
public class ProposalTests
{
    static readonly AgentId P = AgentId.Player;

    /// The player and a person on a tile beside camp, where the person keeps nothing on a pile: what it carries is all it holds.
    static (World World, Agent Person) Met(double opinion = 0.5)
    {
        var w = Camp(out var camp);
        var here = Map.Step(camp, Direction.East);
        w.Agent(P).Tile = here;
        var person = w.Agent(Npc.Spawn(w, here, camp));
        ClearResources(MindOf(person).Pack);
        Opinion.Set(person, w.Agent(P), opinion);
        return (w, person);
    }

    static StepResult Propose(World w, Activity a)
    {
        Assert.Null(Sim.Refusal(w, a));
        return Sim.Step(w, a, 1);
    }

    static Answered AnswerIn(StepResult r) => Assert.Single(r.Events.OfType<Answered>());

    static string LineOf(World w, WorldEvent e) => Narration.Of(w, e)!.Text;

    [Fact]
    public void Give_MovesTheItem_AndWritesTheRow()
    {
        var (w, person) = Met();
        var pack = Items.Pack(w, P);
        ClearResources(pack);
        Give(pack, Resource.Stick, 2);

        var r = Propose(w, new Give(P, person.Id, Resource.Stick, 2));

        Assert.Equal(0, Items.Have(pack, Resource.Stick), 6);
        Assert.Equal(2, Items.Have(MindOf(person).Pack, Resource.Stick), 6);
        var gave = Assert.Single(r.Events.OfType<Gave>());
        Assert.False(gave.Needed);
        Assert.Contains(Opinion.CausesOf(person, w.Agent(P)), c => c.What == OpinionCause.GaveMe);
        Assert.Contains("give", LineOf(w, gave));
    }

    /// A whole piece that would not fit in its pack is refused before it is offered, so no gift goes without its line.
    [Fact]
    public void Give_APieceTooBigForTheirPack_IsRefused()
    {
        var (w, person) = Met();
        Items.AddPiece(Items.Pack(w, P), Resource.Stone, 1.5);
        Give(MindOf(person).Pack, Resource.Stick, Items.PackRoomKg(MindOf(person).Pack) - 1);

        Assert.NotNull(Sim.Refusal(w, new Give(P, person.Id, Resource.Stone, 1.5)));
    }

    /// Water to one at Need for water closes a tenth of the gap to 0.8; to one who is not thirsty, a twentieth of the gap to 0.3.
    [Fact]
    public void ANeededGift_MovesOpinionMoreThanATokenOne()
    {
        double RiseAfterGivingWater(bool thirsty)
        {
            var (w, person) = Met(opinion: 0.2);
            if (thirsty) person.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
            Give(Items.Pack(w, P), Resource.Water, 1);
            double before = Opinion.Of(person, w.Agent(P));
            var r = Propose(w, new Give(P, person.Id, Resource.Water, 1));
            Assert.Equal(thirsty, Assert.Single(r.Events.OfType<Gave>()).Needed);
            Assert.Contains(Opinion.CausesOf(person, w.Agent(P)), c => c.What == (thirsty ? OpinionCause.GaveWhatINeeded : OpinionCause.GaveMe));
            return Opinion.Of(person, w.Agent(P)) - before;
        }

        double needed = RiseAfterGivingWater(thirsty: true), token = RiseAfterGivingWater(thirsty: false);

        Assert.True(needed > token, $"needed {needed}, token {token}");
        Assert.Equal((0.8 - 0.2) / 10, needed, 3);
    }

    [Fact]
    public void AskFor_WithSpareAndGoodOpinion_HandsItOver()
    {
        var (w, person) = Met();
        Give(MindOf(person).Pack, Resource.Water, Npc.WaterStockL + 2);
        double had = Items.Have(Items.Pack(w, P), Resource.Water);

        var r = Propose(w, new AskFor(P, person.Id, Stat.Water, 1));

        Assert.Empty(r.Events.OfType<Answered>());
        var gave = Assert.Single(r.Events.OfType<Gave>());
        Assert.Equal((person.Id, P), (gave.Who, gave.To));
        Assert.Equal(had + 1, Items.Have(Items.Pack(w, P), Resource.Water), 6);
    }

    /// It hands over no more than it holds beyond its camp stock.
    [Fact]
    public void AskFor_MoreThanItsSpare_HandsOverOnlyTheSpare()
    {
        var (w, person) = Met();
        Give(MindOf(person).Pack, Resource.Water, Npc.WaterStockL + 0.5);

        var r = Propose(w, new AskFor(P, person.Id, Stat.Water, 2));

        Assert.Equal(0.5, Assert.Single(r.Events.OfType<Gave>()).Kg, 6);
    }

    [Fact]
    public void AskFor_IsRefused_ForEachReason_WithItsOwnLine()
    {
        var (w, cold) = Met(opinion: 0.1);
        Give(MindOf(cold).Pack, Resource.Water, Npc.WaterStockL + 2);
        var tooLittle = AnswerIn(Propose(w, new AskFor(P, cold.Id, Stat.Water, 1)));
        Assert.Equal(Answer.ThinksTooLittle, tooLittle.Answer);

        var (w2, short_) = Met();
        Give(MindOf(short_).Pack, Resource.Water, Npc.WaterStockL - 1);
        var none = AnswerIn(Propose(w2, new AskFor(P, short_.Id, Stat.Water, 1)));
        Assert.Equal(Answer.NoneToSpare, none.Answer);

        Assert.NotEqual(LineOf(w, tooLittle), LineOf(w2, none));
        Assert.Equal(Npc.WaterStockL - 1, Items.Have(MindOf(short_).Pack, Resource.Water), 1);
    }

    /// Food is asked for in kcal, beyond its camp stock of food, the least dense first: a whole piece goes when it is within the spare.
    [Fact]
    public void AskForFood_HandsOverAWholePiece_WithinItsSpare()
    {
        var (w, person) = Met();
        Give(MindOf(person).Pack, Resource.Nuts, Npc.FoodStockKcal / Items.Resources[Resource.Nuts].KcalPerKg);
        Items.AddPiece(MindOf(person).Pack, Resource.DriedMeat, 0.2);

        var r = Propose(w, new AskFor(P, person.Id, Stat.Food, 500));

        var gave = Assert.Single(r.Events.OfType<Gave>());
        Assert.Equal((Resource.DriedMeat, 0.2, 1), (gave.Resource, gave.Kg, gave.Pieces));
    }

    [Fact]
    public void ComeWithMe_IsAgreed_AtGoodOpinion_AndGoYourOwnWay_EndsIt()
    {
        var (w, person) = Met();

        var agreed = AnswerIn(Propose(w, new ComeWithMe(P, person.Id)));

        Assert.Equal(Answer.Agreed, agreed.Answer);
        Assert.True(Travelling.With(person, w.Agent(P)) && Travelling.With(w.Agent(P), person));
        Assert.NotNull(Sim.Refusal(w, new ComeWithMe(P, person.Id)));

        var parted = AnswerIn(Propose(w, new GoYourOwnWay(P, person.Id)));

        Assert.Equal(Proposal.GoYourOwnWay, parted.Proposal);
        Assert.False(Travelling.With(person, w.Agent(P)) || Travelling.With(w.Agent(P), person));
        Assert.NotNull(Sim.Refusal(w, new GoYourOwnWay(P, person.Id)));
    }

    [Fact]
    public void ComeWithMe_IsRefused_AtLowOpinion_AndAtCritical_EachWithItsOwnLine()
    {
        var (w, cold) = Met(opinion: 0.1);
        var tooLittle = AnswerIn(Propose(w, new ComeWithMe(P, cold.Id)));
        Assert.Equal(Answer.ThinksTooLittle, tooLittle.Answer);
        Assert.False(Travelling.With(cold, w.Agent(P)));

        var (w2, parched) = Met();
        parched.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        Assert.Equal(Priority.Critical, Priorities.Of(w2, parched.Id).Worst);
        var critical = AnswerIn(Propose(w2, new ComeWithMe(P, parched.Id)));
        Assert.Equal(Answer.SeeingToItself, critical.Answer);
        Assert.False(Travelling.With(parched, w2.Agent(P)));

        Assert.NotEqual(LineOf(w, tooLittle), LineOf(w2, critical));
    }

    [Fact]
    public void ASleepingPerson_IsNotProposedTo()
    {
        var (w, person) = Met();
        Assert.Null(Sim.Start(w, new Sleep(person.Id), 240, [], out var doing));
        person.Doing = doing;

        Assert.NotNull(Sim.Refusal(w, new ComeWithMe(P, person.Id)));
        Assert.NotNull(Sim.Refusal(w, new AskFor(P, person.Id, Stat.Water, 1)));
    }

    [Fact]
    public void APersonHere_OffersTheProposals_AndOneElsewhereDoesNot()
    {
        var (w, person) = Met();
        Give(Items.Pack(w, P), Resource.Stick, 1);

        var menu = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, person.Id)).Menu;

        Assert.Contains(menu, v => v.Activity is Give { Resource: Resource.Stick });
        Assert.Contains(menu, v => v.Activity is AskFor { For: Stat.Water });
        Assert.Contains(menu, v => v.Activity is AskFor { For: Stat.Food });
        Assert.Contains(menu, v => v.Activity is ComeWithMe);
        Assert.Contains(menu, v => v.Activity is WouldYou && v.Variants!.Count > 1);
        Assert.All(menu, v => Assert.Equal(v.Refused, Sim.Refusal(w, v.Activity)));

        person.Tile = Map.Step(person.Tile, Direction.East);
        Assert.NotNull(Sim.Refusal(w, new ComeWithMe(P, person.Id)));
    }

    static readonly Job FetchWater = new(JobKind.Water, null);

    /// Agreed, the job is theirs, asked by the player, its takings for the player's camp while they keep their own; Go your own way
    /// releases it.
    [Fact]
    public void WouldYou_IsAgreed_AtGoodOpinion_TheJobIsTheirs_AndGoYourOwnWay_ReleasesIt()
    {
        var (w, person) = Met();
        MindOf(person).Camp = person.Tile;

        var agreed = AnswerIn(Propose(w, new WouldYou(P, person.Id, FetchWater)));

        Assert.Equal((Proposal.WouldYou, Answer.Agreed), (agreed.Proposal, agreed.Answer));
        Assert.Equal(FetchWater with { AskedBy = P, DropOff = w.Agent(P).Mind.Camp }, MindOf(person).Job);
        Assert.Equal(person.Tile, MindOf(person).Camp);
        Assert.Contains("fetch water", LineOf(w, agreed));
        Assert.NotNull(Sim.Refusal(w, new WouldYou(P, person.Id, FetchWater)));
        var menu = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, person.Id)).Menu;
        Assert.DoesNotContain(menu, v => v.Activity is WouldYou or ComeWithMe);

        var released = Propose(w, new GoYourOwnWay(P, person.Id));

        Assert.Null(MindOf(person).Job);
        Assert.Equal("released", Assert.Single(released.Events.OfType<JobClosed>()).Reason);
    }

    /// Each no has its reason and its own line: thought too little of, its own Critical first, or a build it does not know.
    [Fact]
    public void WouldYou_IsRefused_AtLowOpinion_AtCritical_AndNotKnowingHow_EachWithItsOwnLine()
    {
        var (w, cold) = Met(opinion: 0.1);
        var tooLittle = AnswerIn(Propose(w, new WouldYou(P, cold.Id, FetchWater)));

        var (w2, parched) = Met();
        parched.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        var critical = AnswerIn(Propose(w2, new WouldYou(P, parched.Id, FetchWater)));

        var (w3, unskilled) = Met();
        var smoking = new Job(JobKind.Build, null, Recipe: "smoke_meat");
        var unknown = AnswerIn(Propose(w3, new WouldYou(P, unskilled.Id, smoking)));

        Assert.Equal([Answer.ThinksTooLittle, Answer.SeeingToItself, Answer.DoesNotKnowHow], [tooLittle.Answer, critical.Answer, unknown.Answer]);
        Assert.All([cold, parched, unskilled], p => Assert.Null(MindOf(p).Job));
        Assert.Equal(3, new[] { LineOf(w, tooLittle), LineOf(w2, critical), LineOf(w3, unknown) }.Distinct().Count());

        Technologies.Teach(MindOf(unskilled), "smoking");
        Assert.Equal(Answer.Agreed, AnswerIn(Propose(w3, new WouldYou(P, unskilled.Id, smoking))).Answer);
    }

    /// Explore is asked as every job is: offered among Would you...?'s jobs, and agreed or refused by the same rules.
    [Fact]
    public void WouldYouExplore_IsOffered_AndAnsweredAsEveryJobAsked()
    {
        var explore = new Job(JobKind.Explore, null);
        var (w, person) = Met();
        var asked = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, person.Id)).Menu.Single(v => v.Activity is WouldYou);
        Assert.Contains(asked.Variants!, v => v.Activity is WouldYou { Job.Kind: JobKind.Explore } && v.Label == "Explore new ground");

        var agreed = AnswerIn(Propose(w, new WouldYou(P, person.Id, explore)));
        var (w2, cold) = Met(opinion: 0.1);
        var tooLittle = AnswerIn(Propose(w2, new WouldYou(P, cold.Id, explore)));

        Assert.Equal([Answer.Agreed, Answer.ThinksTooLittle], [agreed.Answer, tooLittle.Answer]);
        Assert.Equal(explore with { AskedBy = P, DropOff = w.Agent(P).Mind.Camp }, MindOf(person).Job);
        Assert.Contains("explore new ground", LineOf(w, agreed));
        Assert.Null(MindOf(cold).Job);
    }

    /// Every job the registry holds is offered under "Would you...?", by the registry's label, a build once for each thing it may make.
    [Fact]
    public void WouldYou_OffersEveryAskableJob_ByItsLabel()
    {
        var (w, person) = Met();
        var asked = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature == LocationFeatures.OfAgent(w, person.Id)).Menu.Single(v => v.Activity is WouldYou);

        Assert.Equal(AskableJobs.Ways().Select(x => (x.Label, x.Job)), asked.Variants!.Select(v => (v.Label, ((WouldYou)v.Activity).Job)));
        Assert.Contains(asked.Variants!, v => v.Label == "Build a lean-to" && v.Activity is WouldYou { Job: { Kind: JobKind.Build, Recipe: "lean_to" } });
        Assert.DoesNotContain(asked.Variants!, v => v.Activity is WouldYou { Job.Kind: JobKind.Research });
    }

    /// Each no names its cause and, where there is one, what would change it: the opinion against the line it falls short of, the
    /// Critical need, the technology lacked, none to spare.
    [Fact]
    public void ARefusedWouldYou_NamesTheOpinionItFallsShortOf_AndWhatRaisesIt()
    {
        var (w, cold) = Met(opinion: 0.1);
        var line = LineOf(w, AnswerIn(Propose(w, new WouldYou(P, cold.Id, FetchWater))));
        Assert.Equal($"{Names.Cap(Cause.Describe(w, cold.Id))} refuses to fetch water for the camp: their opinion of you is +0.10, and work takes +0.25; "
            + "time together, gifts and help at their camp raise it.", line);
    }

    [Fact]
    public void ARefusedWouldYou_AtCritical_NamesTheNeed()
    {
        var (w, parched) = Met();
        parched.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        var line = LineOf(w, AnswerIn(Propose(w, new WouldYou(P, parched.Id, FetchWater))));
        Assert.Equal($"{Names.Cap(Cause.Describe(w, parched.Id))} refuses to fetch water for the camp: they are parched, and see to that first.", line);
    }

    [Fact]
    public void ARefusedWouldYou_NotKnowingHow_NamesTheTechnology()
    {
        var (w, unskilled) = Met();
        var line = LineOf(w, AnswerIn(Propose(w, new WouldYou(P, unskilled.Id, new Job(JobKind.Build, null, Recipe: "smoke_meat")))));
        Assert.Equal($"{Names.Cap(Cause.Describe(w, unskilled.Id))} refuses to build a smoke meat: they do not know {Technologies.NameOf("smoking")}.", line);
    }

    [Fact]
    public void ARefusedComeWithMe_NamesItsCause()
    {
        var (w, cold) = Met(opinion: 0.1);
        var (w2, starving) = Met();
        string name = Names.Cap(Cause.Describe(w, cold.Id)), name2 = Names.Cap(Cause.Describe(w2, starving.Id));
        Assert.Equal($"{name} refuses to come with you: their opinion of you is +0.10, and coming along takes +0.25; time together, gifts and help at their camp raise it.",
            LineOf(w, AnswerIn(Propose(w, new ComeWithMe(P, cold.Id)))));

        starving.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        Assert.Equal($"{name2} refuses to come with you: they are parched, and see to that first.", LineOf(w2, AnswerIn(Propose(w2, new ComeWithMe(P, starving.Id)))));
    }

    [Fact]
    public void ARefusedAsk_NamesItsCause()
    {
        var (w, cold) = Met(opinion: -0.2);
        Give(MindOf(cold).Pack, Resource.Water, Npc.WaterStockL + 2);
        Assert.Equal($"{Names.Cap(Cause.Describe(w, cold.Id))} refuses you water: their opinion of you is −0.20, and sharing takes +0.25; time together, gifts and help at their camp raise it.",
            LineOf(w, AnswerIn(Propose(w, new AskFor(P, cold.Id, Stat.Water, 1)))));

        var (w2, short_) = Met();
        Assert.Equal($"{Names.Cap(Cause.Describe(w2, short_.Id))} refuses you food: they have none to spare.",
            LineOf(w2, AnswerIn(Propose(w2, new AskFor(P, short_.Id, Stat.Food, 500)))));
    }
}
