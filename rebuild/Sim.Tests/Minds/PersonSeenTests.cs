namespace Survival.Tests;

/// What a person is seen doing (#775): their activity, read through the sighting the watcher keeps, as a herd's is.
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

    [Fact]
    public void ACompanionFeedingTheFire_IsSeenTendingIt()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Plain = new AddFuel(npc.Id, Resource.Stick, 0.3), MinutesLeft = 1 };
        Assert.Equal(SeenActivity.TendingFire, SeenBy(w, player, npc).Activity);
    }

    [Fact]
    public void ACompanionGatheringForTheFire_IsSeenGatheringFuel()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Work = new WorkSession { Activity = new Gather(npc.Id, 0, ForageFocus.Fuel) }, MinutesLeft = 30 };
        Assert.Equal(SeenActivity.GatheringFuel, SeenBy(w, player, npc).Activity);
    }

    /// Walking back with wood and nothing left to fetch: carrying it, and where to.
    [Fact]
    public void ACompanionWalkingHomeWithWood_IsSeenCarryingFuelToCamp()
    {
        var (w, player, npc) = Together();
        var camp = new TileId(player.Tile.X + 3, player.Tile.Y);
        Items.AddPiece(Items.PackOf(npc)!, Resource.PineFirewood, 2.4);
        npc.Mind.Steps = [new PlanStep(StepVerb.Fire, camp)];
        npc.Doing = new Doing { Plain = new Travel(npc.Id, Direction.East), MinutesLeft = 20 };
        var seen = SeenBy(w, player, npc);
        Assert.Equal(SeenActivity.CarryingFuel, seen.Activity);
        Assert.Equal(camp, seen.Toward);
    }

    /// Kindling is in every pack: walking out to gather, it is only walking.
    [Fact]
    public void ACompanionWalkingOutToGather_IsSeenTraveling_NotCarrying()
    {
        var (w, player, npc) = Together();
        var wood = new TileId(player.Tile.X, player.Tile.Y + 2);
        Items.AddPiece(Items.PackOf(npc)!, Resource.PineFirewood, 2.4);
        npc.Mind.Steps = [new PlanStep(StepVerb.Gather, wood), new PlanStep(StepVerb.Fire, player.Tile)];
        npc.Doing = new Doing { Plain = new Travel(npc.Id, Direction.South), MinutesLeft = 20 };
        var seen = SeenBy(w, player, npc);
        Assert.Equal(SeenActivity.Traveling, seen.Activity);
        Assert.Equal(wood, seen.Toward);
    }

    /// The minute one activity ends the next has not begun: one with somewhere to go reads as on the way, not as nothing.
    [Fact]
    public void BetweenActivities_ACompanionWithSomewhereToGo_IsSeenTravelingThere()
    {
        var (w, player, npc) = Together();
        var there = new TileId(player.Tile.X - 2, player.Tile.Y);
        npc.Mind.Steps = [new PlanStep(StepVerb.Go, there)];
        npc.Doing = null;
        Assert.Equal((SeenActivity.Traveling, there), (SeenBy(w, player, npc).Activity, SeenBy(w, player, npc).Toward));
    }

    [Fact]
    public void ACompanionAsleep_IsSeenSleeping()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Plain = new Sleep(npc.Id), MinutesLeft = 60 };
        Assert.Equal(SeenActivity.Sleeping, SeenBy(w, player, npc).Activity);
    }

    /// What the player last saw them doing stays with the sighting once they are out of sight, and through a save.
    [Fact]
    public void WhatACompanionWasDoing_IsRemembered_AfterASave()
    {
        var (w, player, npc) = Together();
        npc.Doing = new Doing { Plain = new AddFuel(npc.Id, Resource.Stick, 0.3), MinutesLeft = 1 };
        Memories.Glance(w, player);
        var back = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(SeenActivity.TendingFire, Memory.Of(back.Agent(AgentId.Player)).Sightings[npc.Id].Activity);
    }
}
