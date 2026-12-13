namespace Survival.Tests;

/// What a person is seen doing: their plan's stat and step, or their activity, read through the sighting the watcher keeps, as a herd's is.
public class PersonSeenTests
{
    static (World W, Agent Player, Agent Npc) Together()
    {
        var w = TestWorlds.New(17);
        var player = w.Agent(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, player.Tile));
        return (w, player, npc);
    }

    static Sighting SeenBy(World w, Agent watcher, Agent seen) => Memories.Seen(w, watcher).Single(s => s.Key == seen.Id).Value;

    static string? Read(World w, Agent watcher, Agent seen) => Names.Doing(SeenBy(w, watcher, seen));

    [Fact]
    public void ACompanionFeedingTheFire_IsSeenTendingIt()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Plain = new AddFuel(npc.Id, Resource.Stick, 0.3), MinutesLeft = 1 };
        Assert.Equal("Tending the fire", Read(w, player, npc));
    }

    /// At the step's own tile, doing its work: the plan's stat and the step.
    [Fact]
    public void ACompanionGatheringForTheFire_IsSeenByHerPlanAndStep()
    {
        var (w, player, npc) = Together();
        npc.Mind.Plan = new Plan(Goal.Warmth, Priority.Want, w.Minute, 600);
        npc.Mind.Steps = [new PlanStep(StepVerb.Gather, npc.Tile), new PlanStep(StepVerb.Fire, player.Tile)];
        npc.Doing = new Doing { Work = new WorkSession { Activity = new Gather(npc.Id, 0, ForageFocus.Fuel) }, MinutesLeft = 30 };
        Assert.Equal("Gathering for warmth", Read(w, player, npc));
    }

    /// Walking back to the fire: the plan's stat and the walk, and which way, never where to; the step's target stays hers.
    [Fact]
    public void ACompanionWalkingHomeWithWood_IsSeenWalkingForWarmth()
    {
        var (w, player, npc) = Together();
        var camp = new TileId(player.Tile.X + 3, player.Tile.Y);
        npc.Mind.Plan = new Plan(Goal.Warmth, Priority.Want, w.Minute, 600);
        npc.Mind.Steps = [new PlanStep(StepVerb.Fire, camp)];
        npc.Doing = new Doing { Plain = new Travel(npc.Id, Direction.East), MinutesLeft = 20 };
        var seen = SeenBy(w, player, npc);
        Assert.Equal((GoalKind.Warmth, StepVerb.Go), (seen.Goal, seen.Step));
        Assert.Equal("Walking east for warmth", Names.Doing(seen));
    }

    /// The minute one activity ends the next has not begun: one with somewhere to go reads as on the way, not as nothing.
    [Fact]
    public void BetweenActivities_ACompanionWithSomewhereToGo_IsSeenWalkingThatWay()
    {
        var (w, player, npc) = Together();
        var there = new TileId(player.Tile.X - 2, player.Tile.Y);
        npc.Mind.Steps = [new PlanStep(StepVerb.Go, there)];
        npc.Doing = null;
        Assert.Equal((StepVerb.Go, there), (SeenBy(w, player, npc).Step, SeenBy(w, player, npc).Toward));
        Assert.Equal("Walking west", Read(w, player, npc));
    }

    /// A wait kept in her plan while she eats what is in her hand: she reads eating, not waiting.
    [Fact]
    public void ACompanionEatingUnderAKeptWait_IsSeenEating()
    {
        var (w, player, npc) = Together();
        npc.Mind.Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        npc.Mind.Steps = [new PlanStep(StepVerb.Wait, npc.Tile, WorkMinutes: 45)];
        npc.Doing = new Doing { Plain = new Eat(npc.Id, Resource.CookedMeat, 0.2), MinutesLeft = 5 };
        Assert.Equal("Eating", Read(w, player, npc));
    }

    [Fact]
    public void ACompanionAsleep_IsSeenSleeping()
    {
        var (w, player, npc) = Together();
        npc.Mind.Plan = new Plan(Goal.Rest, Priority.Need, w.Minute, 600);
        npc.Doing = new Doing { Plain = new Sleep(npc.Id), MinutesLeft = 60 };
        Assert.Equal("Sleeping", Read(w, player, npc));
    }

    /// What the player last saw them doing stays with the sighting once they are out of sight, and through a save.
    [Fact]
    public void WhatACompanionWasDoing_IsRemembered_AfterASave()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Plain = new AddFuel(npc.Id, Resource.Stick, 0.3), MinutesLeft = 1 };
        Memories.Glance(w, player);
        var back = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal("Tending the fire", Names.Doing(Memory.Of(back.Agent(AgentId.Player)).Sightings[npc.Id]));
    }
}
