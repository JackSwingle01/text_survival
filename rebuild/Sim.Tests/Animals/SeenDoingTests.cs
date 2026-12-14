namespace Survival.Tests;

/// What an animal is seen doing comes from its plan: the stat the plan serves and the step it is on; with no plan, its
/// activity's own name; in a fight, fighting, whatever it chose before.
public class SeenDoingTests
{
    static (World W, Agent Me, Agent Lead) Herd(Species species)
    {
        var w = TestWorlds.New(17);
        var me = w.Agent(AgentId.Player);
        var lead = w.Agent(Agents.SpawnGroup(w, species, me.Tile, 3)[0]);
        return (w, me, lead);
    }

    static Sighting SeenBy(World w, Agent me, Agent lead) => Memories.Seen(w, me).Single(s => s.Key == lead.Id).Value;

    /// A pack whose food is where it lies holds off and waits, as Food.WaitOn has it: the player reads the warning, not "resting".
    [Fact]
    public void APackHoldingOffToHunt_ReadsWaitingForFood()
    {
        var (w, me, lead) = Herd(Species.Wolf);
        lead.Mind.Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        lead.Mind.Steps = [new PlanStep(StepVerb.Wait, lead.Tile, WorkMinutes: 45)];
        lead.Mind.Choice = new Wait(lead.Id);
        lead.Doing = null;
        var seen = SeenBy(w, me, lead);
        Assert.Equal((GoalKind.Food, StepVerb.Wait, (string?)null), (seen.Goal, seen.Step, seen.Activity));
        Assert.Equal("Waiting for food", Names.Doing(seen));
    }

    /// An idle animal by day chooses a Wait with no plan behind it: it reads as resting, by its activity's own name.
    [Fact]
    public void ARestingAnimalWithNoNeed_ReadsResting()
    {
        var (w, me, lead) = Herd(Species.Caribou);
        lead.Mind.Plan = null;
        lead.Mind.Steps = [];
        lead.Doing = null;
        foreach (var idle in new Activity[] { new Wait(lead.Id), new Rest(lead.Id) })
        {
            lead.Mind.Choice = idle;
            var seen = SeenBy(w, me, lead);
            Assert.Equal(((GoalKind?)null, (StepVerb?)null), (seen.Goal, seen.Step));
            Assert.Equal("Resting", Names.Doing(seen));
        }
    }

    /// A herd on its way to graze reads its plan's stat and the walk, and which way it heads; never where to.
    [Fact]
    public void AHerdWalkingToGraze_ReadsWalkingForFood()
    {
        var (w, me, lead) = Herd(Species.Caribou);
        var pasture = new TileId(lead.Tile.X, lead.Tile.Y - 3);
        lead.Mind.Plan = new Plan(Goal.Food, Priority.Want, w.Minute, 600);
        lead.Mind.Steps = [new PlanStep(StepVerb.Eat, pasture)];
        lead.Doing = new Doing { Plain = new Travel(lead.Id, Direction.North), MinutesLeft = 20 };
        var seen = SeenBy(w, me, lead);
        Assert.Equal((GoalKind.Food, StepVerb.Go), (seen.Goal, seen.Step));
        Assert.Equal("Walking north for food", Names.Doing(seen));
    }

    /// A pack closing on its prey reads the hunt it is on, and which way, not a walk.
    [Fact]
    public void APackClosingOnPrey_ReadsHuntingForFood()
    {
        var (w, me, lead) = Herd(Species.Wolf);
        lead.Mind.Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        lead.Mind.Steps = [new PlanStep(StepVerb.Hunt, new TileId(lead.Tile.X + 3, lead.Tile.Y))];
        lead.Doing = new Doing { Plain = new Travel(lead.Id, Direction.East), MinutesLeft = 20 };
        Assert.Equal("Hunting east for food", Names.Doing(SeenBy(w, me, lead)));
    }

    /// Prey the player is fighting runs no decision while held, so keeps the choice it made before: it reads fighting all the same.
    [Fact]
    public void PreyInAFightWithThePlayer_ReadsFighting_NotItsStaleChoice()
    {
        var (w, me, lead) = Herd(Species.Caribou);
        foreach (var a in w.Agents.Values.Where(a => a.Species == Species.Caribou)) a.Mind.Choice = TestKit.Grazing(a.Id, a.Tile);
        Fauna.BeginHunt(w, AgentId.Player, lead.Id);
        Assert.Equal("Fighting", Names.Doing(SeenBy(w, me, lead)));
    }
}
