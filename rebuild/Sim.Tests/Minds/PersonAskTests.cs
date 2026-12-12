using Survival;
using static TestKit;

/// A person at Need for water or food asks one beside it who holds spare before it goes for its own (issue #761). To the
/// player the ask is a line and a give verb offered for ten minutes; another person answers it at once.
public class PersonAskTests
{
    static readonly AgentId P = AgentId.Player;

    /// The player, holding water, and a thirsty person on a tile beside camp, carrying nothing.
    static (World World, Agent Person, TileId Here) Thirsty(double opinion = 0.5, double playerWaterL = 2)
    {
        var w = Camp(out var camp);
        var here = Map.Step(camp, Direction.East);
        w.Agent(P).Tile = here;
        var person = w.Agent(Npc.Spawn(w, here, camp));
        ClearResources(MindOf(person).Pack);
        Opinion.Set(person, w.Agent(P), opinion);
        person.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Assert.Equal(Priority.Need, Priorities.Of(w, person.Id).Water);
        var pack = Items.Pack(w, P);
        Remove(pack, Resource.Water);
        Give(pack, Resource.Water, playerWaterL);
        return (w, person, here);
    }

    static StepResult Wait(World w, int minutes = 1) => Sim.Step(w, new Wait(P), minutes);

    static string GiveLabel(World w, Agent person) => $"Give {Cause.Describe(w, person.Id)} water";

    static Verb? OfferedGive(World w, Agent person) =>
        Verbs.At(w, P).All.FirstOrDefault(v => v.Label == GiveLabel(w, person));

    [Fact]
    public void AThirstyPerson_AsksThePlayer_AndTheGiveIsOfferedForTenMinutes()
    {
        var (w, person, _) = Thirsty();

        var r = Wait(w);

        var asked = Assert.Single(r.Events.OfType<Asked>());
        Assert.Equal((person.Id, P, Stat.Water), (asked.Who, asked.Of, asked.For));
        Assert.Single(Narration.Heard(w, r.Events), n => n.Text.Contains("asks if you can spare some water"));
        var give = OfferedGive(w, person);
        Assert.NotNull(give);
        Assert.IsType<Give>(give.Activity);
        Assert.Null(give.Refused);
        Assert.Single(Verbs.At(w, P).All, v => v.Activity is Give { Resource: Resource.Water });

        Wait(w, Proposals.AskOpenMinutes - 2);
        Assert.NotNull(OfferedGive(w, person));
        Wait(w, 2);
        Assert.Null(OfferedGive(w, person));
    }

    /// It drinks what it was given before any trip. Its Need met, it goes on, its water plan topping up past Need as any plan does.
    [Fact]
    public void Given_ItDrinksAndStays()
    {
        var (w, person, here) = Thirsty();
        Wait(w);
        var give = OfferedGive(w, person)!;

        var r = Sim.Step(w, give.Activity, 1);
        Assert.Contains(r.Events.OfType<Gave>(), g => g.Who == P && g.To == person.Id && g.Resource == Resource.Water);
        Assert.Null(OfferedGive(w, person));
        var drank = r.Events.OfType<Drank>().Where(d => d.Who == person.Id).ToList();
        for (int i = 0; i < 30; i++)
        {
            drank.AddRange(Wait(w).Events.OfType<Drank>().Where(d => d.Who == person.Id));
            if (drank.Count == 0) Assert.Equal(here, person.Tile);
        }

        Assert.NotEmpty(drank);
        Assert.True(Priorities.Of(w, person.Id).Water < Priority.Need);
    }

    [Fact]
    public void Ignored_ItWaitsOutTheTenMinutes_ThenGoesForWater()
    {
        var (w, person, here) = Thirsty();

        Wait(w, Proposals.AskOpenMinutes);
        Assert.Equal(here, person.Tile);
        Assert.True(Sim.ActivityOf(person) is null or Survival.Wait);

        Wait(w, 2);
        Assert.Equal(Stat.Water, MindOf(person).Plan?.Stat);
        Assert.False(Sim.ActivityOf(person) is null or Survival.Wait);
    }

    [Fact]
    public void ItDoesNotAsk_OneItThinksLessThanNothingOf()
    {
        var (w, _, _) = Thirsty(opinion: -0.2);

        Assert.Empty(Wait(w).Events.OfType<Asked>());
    }

    [Fact]
    public void ItAsks_OneItThinksNothingOf()
    {
        var (w, _, _) = Thirsty(opinion: 0);

        Assert.Single(Wait(w).Events.OfType<Asked>());
    }

    [Fact]
    public void ItDoesNotAsk_OneWhoHoldsNoneToSpare()
    {
        var (w, _, _) = Thirsty(playerWaterL: 0.2);

        Assert.Empty(Wait(w).Events.OfType<Asked>());
    }

    [Fact]
    public void ItDoesNotAskTheSameOneTwice_WithinTheHour()
    {
        var (w, person, _) = Thirsty();
        Wait(w);
        Sim.Step(w, OfferedGive(w, person)!.Activity, 1);
        Wait(w, 20);
        Assert.True(Priorities.Of(w, person.Id).Water < Priority.Need);
        var pack = Items.Pack(w, P);
        Remove(pack, Resource.Water);
        Give(pack, Resource.Water, 2);

        person.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        Assert.Empty(Wait(w).Events.OfType<Asked>());
    }

    /// The player gone off and come back within the ten minutes: the person, gone for its own, is offered no give.
    [Fact]
    public void Ignored_AndGoneForItsOwn_TheGiveIsNotOfferedAgain()
    {
        var (w, person, here) = Thirsty();
        Wait(w);
        var player = w.Agent(P);
        player.Tile = Map.Step(here, Direction.North);
        Wait(w);
        Assert.Equal(Stat.Water, MindOf(person).Plan?.Stat);
        player.Tile = person.Tile;

        Assert.Null(OfferedGive(w, person));
    }

    [Fact]
    public void BetweenTwoPeople_TheAskIsAnsweredInTheSameMinute()
    {
        var w = Camp(out var camp);
        var here = Map.Step(camp, Direction.East);
        w.Agent(P).Tile = camp;
        var thirsty = w.Agent(Npc.Spawn(w, here, camp));
        var holder = w.Agent(Npc.Spawn(w, here, camp));
        ClearResources(MindOf(thirsty).Pack);
        ClearResources(MindOf(holder).Pack);
        Give(MindOf(holder).Pack, Resource.Water, Npc.WaterStockL + 2);
        Opinion.Set(holder, thirsty, 0.5);
        thirsty.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;

        var r = Wait(w);

        var asked = Assert.Single(r.Events.OfType<Asked>());
        Assert.Equal((thirsty.Id, holder.Id), (asked.Who, asked.Of));
        var gave = Assert.Single(r.Events.OfType<Gave>());
        Assert.Equal((holder.Id, thirsty.Id, asked.Minute), (gave.Who, gave.To, gave.Minute));
    }

    [Fact]
    public void ACompanion_LeavingForANeed_SaysWhereItIsGoing()
    {
        var (w, person, here) = Thirsty(playerWaterL: 0);
        var camp = MindOf(person).Camp!.Value;
        Give(Items.PileAt(w, camp), Resource.Water, 3); // water a tile away, on its camp pile, and known
        person.Tile = camp;
        Observe(w, person);
        person.Tile = here;
        Travelling.Agree(w, P, person.Id);

        var events = new List<WorldEvent>();
        for (int i = 0; i < 5 && person.Tile == here; i++) events.AddRange(Wait(w).Events);

        var line = Assert.Single(events.OfType<GoesFor>());
        Assert.Equal((person.Id, Stat.Water, here), (line.Who, line.For, line.Tile));
        string said = $"{Names.Cap(Cause.Describe(w, person.Id))} goes for water.";
        Assert.Equal(said, Narration.Of(w, line)!.Text);
        Assert.Contains(Narration.Heard(w, events), n => n.Text == said);
    }
}
