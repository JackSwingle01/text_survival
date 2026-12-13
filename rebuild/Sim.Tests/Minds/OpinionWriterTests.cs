using Survival;
using Xunit;

/// What an agent witnesses changes its opinion of the one who did it (#757): one row of OpinionWriters per test, each
/// moving the opinion of a witness on the event's tile and awake, and of nobody away or asleep.
public class OpinionWriterTests
{
    static TileId T(int x, int y = 2) => new(x, y);

    public enum Witness { There, Away, Asleep }

    /// The minute's events, read as the sim reads them at the minute's close.
    static void Happen(World w, params WorldEvent[] events)
    {
        int filed = 0;
        Journal.File(w, [.. events], ref filed);
    }

    static void Place(World w, Agent witness, Witness how)
    {
        if (how == Witness.Away) witness.Tile = T(20);
        if (how == Witness.Asleep) Effects.Set(witness.Body, EffectKind.Asleep, 40 / 90.0);
    }

    [Theory]
    [InlineData(Witness.There, 0.225)] // 0.2 + (0.7 - 0.2) / 20
    [InlineData(Witness.Away, 0.2)]
    [InlineData(Witness.Asleep, 0.2)]
    public void FeedingTheCampFire_MovesTheCampsOpinionOfTheFeeder_ATwentiethOfTheWayTo07(Witness how, double after)
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var feeder = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        Place(w, camper, how);

        Happen(w, new FuelAdded(w.Minute, new FireId(1), T(10), feeder.Id, Resource.Stick, 0.5, 1));

        Assert.Equal(after, Opinion.Of(camper, feeder), 9);
    }

    [Theory]
    [InlineData(Witness.There, 0.225)] // 0.2 + (0.7 - 0.2) / 20
    [InlineData(Witness.Away, 0.2)]
    [InlineData(Witness.Asleep, 0.2)]
    public void GivingToTheCampPile_MovesTheCampsOpinionOfTheGiver_ATwentiethOfTheWayTo07(Witness how, double after)
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var giver = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        Place(w, camper, how);

        Happen(w, new PutOnPile(w.Minute, giver.Id, T(10), Resource.Stick, 0.5, 1));

        Assert.Equal(after, Opinion.Of(camper, giver), 9);
    }

    [Theory]
    [InlineData(Witness.There, 0.1)] // 0.2 - 0.1
    [InlineData(Witness.Away, 0.2)]
    [InlineData(Witness.Asleep, 0.2)]
    public void TakingFromTheCampPile_LowersTheCampsOpinionOfTheTaker_ByATenth(Witness how, double after)
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var taker = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        Place(w, camper, how);

        Happen(w, new PickedUp(w.Minute, taker.Id, T(10), Resource.Stick, 0.5, Taken: true, 1));

        Assert.Equal(after, Opinion.Of(camper, taker), 9);
    }

    /// The camp's rows are people's: a wolf at the camp's fire thinks nothing new of the one who fed it.
    [Fact]
    public void AnAnimalOnTheCampTile_IsUnmovedByTheCampsRows()
    {
        var w = PlannerTests.Strip();
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var feeder = w.Agent(Npc.Spawn(w, T(10)));

        Happen(w, new FuelAdded(w.Minute, new FireId(1), T(10), feeder.Id, Resource.Stick, 0.5, 1));

        Assert.Equal(0, Opinion.Of(wolf, feeder), 9);
    }

    /// The player and a companion beat off a wolf together: each thinks better of the other, a fifth of the way to 0.9.
    [Theory]
    [InlineData(Witness.There, 0.34)] // 0.2 + (0.9 - 0.2) / 5
    [InlineData(Witness.Away, 0.2)]
    [InlineData(Witness.Asleep, 0.2)]
    public void FightingOnOneSide_MovesEachOfTheSideOfTheOthers_AFifthOfTheWayTo09(Witness how, double after)
    {
        var w = PlannerTests.Strip();
        var player = TestKit.PlayerAt(w, T(10));
        var ally = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        var wolf = Agents.Spawn(w, Species.Wolf, T(10));
        var fight = Combat.Create(w, [new Fighter(player.Id), new Fighter(ally.Id)], [new Fighter(wolf)], T(10), 20, Awareness.Engaged, Awareness.Engaged);
        fight.Units.Single(u => u.Agent == wolf).InField = false; // it ran: the fight is over, nobody hurt
        var events = new List<WorldEvent>();
        Combat.Finish(w, fight, events);
        Place(w, ally, how);

        Happen(w, [.. events]);

        Assert.Equal(after, Opinion.Of(ally, player), 9);
        Assert.Equal(0.34, Opinion.Of(player, ally), 9);
    }

    /// The same kindness, again and again: the opinion closes on its ceiling and never passes it.
    [Fact]
    public void TheSameKindness_Repeated_ApproachesItsCeiling_AndNeverPassesIt()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var feeder = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        double last = Opinion.Of(camper, feeder);
        for (int i = 0; i < 500; i++, w.Minute++)
        {
            Happen(w, new FuelAdded(w.Minute, new FireId(1), T(10), feeder.Id, Resource.Stick, 0.5, 1));
            double now = Opinion.Of(camper, feeder);
            Assert.True(now >= last && now <= OpinionWriters.FedTheFire.Ceiling, $"after {i + 1}: {now}");
            last = now;
        }
        Assert.InRange(last, 0.69, 0.7);
    }

    /// One minute's kindness is one kindness, however many things went on the pile.
    [Fact]
    public void ManyGiftsInOneMinute_WriteOnce()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var giver = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));

        Happen(w, new PutOnPile(w.Minute, giver.Id, T(10), Resource.Stick, 0.5, 1), new PutOnPile(w.Minute, giver.Id, T(10), Resource.Tinder, 0.1, 1));

        Assert.Equal(0.225, Opinion.Of(camper, giver), 9);
    }

    /// A gift, a theft and a gift again in one minute: each cause writes once.
    [Fact]
    public void ACauseRepeatedInOneMinute_AfterAnother_WritesOnce()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var visitor = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        var give = new PutOnPile(w.Minute, visitor.Id, T(10), Resource.Stick, 0.5, 1);

        Happen(w, give, new PickedUp(w.Minute, visitor.Id, T(10), Resource.Stick, 0.5, Taken: true, 1), give);

        Assert.Equal(0.125, Opinion.Of(camper, visitor), 9); // 0.2 + 0.5 / 20, less 0.1
        Assert.Equal(2, Opinion.CausesOf(camper, visitor).Count);
    }

    /// A companion takes from the camp it shares: PickedUp says it was not taken, and nobody thinks less of it.
    [Fact]
    public void ACompanionTakingFromItsOwnCamp_WritesNothing()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var companion = w.Agent(Npc.Spawn(w, T(10)));
        TestKit.Give(Items.PileAt(w, T(10), new Cause(camper.Id, "test")), Resource.Stick, 2);
        var events = new List<WorldEvent>();

        Items.TakeFrom(w, companion.Id, null, Resource.Stick, 1, events, into: Items.Pack(w, companion.Id));
        Happen(w, [.. events]);

        Assert.False(Assert.Single(events.OfType<PickedUp>()).Taken);
        Assert.Equal(Opinion.SameKindOpinion, Opinion.Of(camper, companion), 9);
        Assert.Empty(Opinion.CausesOf(camper, companion));
    }

    /// What moved an opinion is kept beside it, the latest four, the latest last.
    [Fact]
    public void TheCausesKeptForAPair_AreTheLatestFour()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var visitor = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        var expected = new List<OpinionCauseSeen>();
        for (int i = 0; i < 6; i++, w.Minute++)
        {
            bool give = i % 2 == 0;
            Happen(w, give
                ? new PutOnPile(w.Minute, visitor.Id, T(10), Resource.Stick, 0.5, 1)
                : new PickedUp(w.Minute, visitor.Id, T(10), Resource.Stick, 0.5, Taken: true, 1));
            expected.Add(new(give ? OpinionCause.GaveToThePile : OpinionCause.TookFromThePile, w.Minute));
        }

        Assert.Equal(expected.Skip(2), Opinion.CausesOf(camper, visitor));
    }

    /// The causes go with the opinion: a pair forgotten, its body found, keeps none.
    [Fact]
    public void ThePairsCauses_AreDroppedWithIt()
    {
        var w = PlannerTests.Strip();
        var camper = w.Agent(Npc.Spawn(w, T(10)));
        var giver = w.Agent(Npc.Spawn(w, T(10), camp: T(30)));
        Happen(w, new PutOnPile(w.Minute, giver.Id, T(10), Resource.Stick, 0.5, 1));
        Assert.Single(Opinion.CausesOf(camper, giver));

        Body.MarkDead(giver.Body, w.Minute, new Cause(null, "a test"));
        w.Minute++;
        TestKit.Observe(w, camper);

        Assert.Null(camper.Mind.OpinionCauses);
        Assert.Null(camper.Mind.LearnedOpinions);
    }
}
