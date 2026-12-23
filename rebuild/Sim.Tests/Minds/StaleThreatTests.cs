using Survival;
using Xunit.Abstractions;
using static NpcPlanTests;
using static TestKit;

/// A person remembers where it last saw an actor until a look that would notice it there does not, or until it sees it on
/// another tile, with no time limit. Each world is a strip of plain with no forage, no small game and no animals
/// but those placed.
public class StaleThreatTests(ITestOutputHelper output)
{
    static readonly WeatherSample Whiteout = new(0, WeatherCondition.Whiteout, -15, 0.6, 0, 0.2, WindDirection.North);

    /// A cave bear outruns a person, so a person keeps two tiles off it.
    const int BearReach = 2;

    /// A whiteout, a cave bear asleep on the camp, the NPC two tiles off having just seen it. Sight is a tile, so no look from
    /// outside the bear's reach can see the camp: for three hours the NPC comes no nearer, and once out of that reach stays out.
    [Fact]
    public void InAWhiteout_ABearSeenOnCamp_IsKeptClearOf_ForHours()
    {
        var w = Strip(Whiteout);
        var (camp, here) = (new TileId(10, 2), new TileId(12, 2));
        var npc = Person(w, here, camp);
        var bear = PlannerTests.Animal(w, Species.CaveBear, camp, sleepDebtMinutes: 20 * 60);
        bear.Body.CaloriesKcal = Body.CaloriesCapacityKcal(bear.Body);
        // Just seen as the whiteout closed in: no look from two tiles makes the bear out now.
        Memory.Of(npc).Sightings[bear.Id] = new Sighting(camp, Species.CaveBear, 1, w.Minute) { Threat = true };
        bool left = false;
        for (long end = w.Minute + 3 * 60; w.Minute < end && Sim.IsAlive(npc);)
        {
            Sim.Advance(w, 1);
            int off = MapGen.Manhattan(npc.Tile, camp);
            left |= off > BearReach;
            Assert.True(left ? off > BearReach : off >= BearReach, $"minute {w.Minute}: back at {npc.Tile}, {off} tiles from the bear on camp; " +
                $"remembered: {string.Join(", ", Memory.Of(npc).Sightings.Values.Select(s => $"{s.Species} at {s.Tile} {w.Minute - s.Minute} min ago"))}");
        }
        output.WriteLine($"the NPC at {npc.Tile}, the bear at {bear.Tile}");
        Assert.True(left, "it never left the bear's reach");
        Assert.Equal(camp, bear.Tile);
    }

    /// Hungry, with a resting bear seen three tiles east and berries two east and four west: the east pile is in the bear's
    /// reach, so it goes west however long ago the bear was seen.
    [Theory]
    [InlineData(10)]
    [InlineData(30)]
    [InlineData(90)]
    [InlineData(4 * 1440)]
    public void ABearSeenLongAgo_StillKeepsItFromTheBerriesBesideIt(long minutesAgo)
    {
        var (w, npc, here) = Hungry();
        var bear = new TileId(here.X + 3, here.Y);
        Memory.Of(npc).Sightings[new AgentId(900)] = new Sighting(bear, Species.CaveBear, 1, w.Minute - minutesAgo) { Threat = true };
        Minds.Decide(w, npc, []);
        output.WriteLine($"plan {MindOf(npc).Plan?.Goal}/{MindOf(npc).Plan?.Priority}: {string.Join(", ", MindOf(npc).Steps)}");
        Assert.Equal(Goal.Food, MindOf(npc).Plan?.Goal);
        Assert.Equal(here.X - 4, TargetOf(npc)?.X);
    }

    /// A stranger it holds a threat, remembered where it stands, and berries a tile west: a person no faster than it is kept
    /// one tile off, and at Need it holds its ground rather than run. A way may lead off from a threat through its reach,
    /// but no source in that reach is picked, as the planner picks none, so it goes for the berries four west.
    [Fact]
    public void AThreatWhereItStands_NoSourceInItsReachIsPicked()
    {
        var (w, npc, here) = Hungry();
        Pile(w, npc, new TileId(here.X - 1, here.Y), Resource.Berries, 2);
        Memory.Of(npc).Sightings[new AgentId(900)] = new Sighting(here, Species.Human, 1, w.Minute - 60) { Threat = true };
        Minds.Decide(w, npc, []);
        output.WriteLine($"plan {MindOf(npc).Plan?.Goal}/{MindOf(npc).Plan?.Priority}: {string.Join(", ", MindOf(npc).Steps)}");
        Assert.Equal(Goal.Food, MindOf(npc).Plan?.Goal);
        Assert.DoesNotContain(MindOf(npc).Steps, s => s.Verb == StepVerb.PickUp && MapGen.Manhattan(s.At, here) <= 1);
    }

    /// The same, fetching tonight's wood for a camp with none, as a fire plan picks its sources: sticks a tile west in the
    /// stranger's reach, more four west.
    [Fact]
    public void AThreatWhereItStands_NoWoodInItsReachIsFetched()
    {
        var w = Strip();
        var here = new TileId(12, 2);
        var npc = Person(w, here, here);
        ClearResources(Items.PileAt(w, here));
        Memory.Of(npc).Places[here].Pile = null;
        Observe(w, npc); // the ground seen by day, before the dark
        w.Minute = 16 * 60;
        Observe(w, npc);
        Memory.Of(npc).LookedFrom = here;
        w.Minute++;
        Pile(w, npc, new TileId(here.X - 1, here.Y), Resource.Stick, 10);
        Pile(w, npc, new TileId(here.X - 4, here.Y), Resource.Stick, 10);
        Memory.Of(npc).Sightings[new AgentId(900)] = new Sighting(here, Species.Human, 1, w.Minute - 60) { Threat = true };
        Minds.Decide(w, npc, []);
        output.WriteLine($"plan {MindOf(npc).Plan?.Goal}/{MindOf(npc).Plan?.Priority}: {string.Join(", ", MindOf(npc).Steps)}");
        Assert.Equal(Goal.Warmth, MindOf(npc).Plan?.Goal);
        Assert.DoesNotContain(MindOf(npc).Steps, s => s.Verb == StepVerb.PickUp && MapGen.Manhattan(s.At, here) <= 1);
        Assert.Contains(MindOf(npc).Steps, s => s.Verb == StepVerb.PickUp && s.At.X == here.X - 4);
    }

    /// The same bear, its tile then looked at from here and seen empty: the sighting goes, and it plans for the nearer berries.
    [Fact]
    public void ABearsTileSeenEmpty_IsPlannedThroughAgain()
    {
        var (w, npc, here) = Hungry();
        var bear = new TileId(here.X + 3, here.Y);
        Memory.Of(npc).Sightings[new AgentId(900)] = new Sighting(bear, Species.CaveBear, 1, w.Minute - 60) { Threat = true };
        Assert.True(Noticing.Of(w, npc).WouldNotice(bear, Species.CaveBear), "the bear's tile is out of sight");
        Observe(w, npc);
        Assert.Empty(Memory.Of(npc).Sightings);
        Minds.Decide(w, npc, []);
        Assert.Equal(here.X + 2, TargetOf(npc)?.X);
    }

    /// The bear still there when it looks: the sighting stays.
    [Fact]
    public void ABearsTileLookedAt_WithTheBearOnIt_KeepsTheSighting()
    {
        var (w, npc, here) = Hungry();
        var bear = PlannerTests.Animal(w, Species.CaveBear, new TileId(here.X + 3, here.Y), sleepDebtMinutes: 20 * 60);
        Observe(w, npc);
        Observe(w, npc);
        Assert.Contains(Memory.Of(npc).Sightings.Values, s => s.Species == Species.CaveBear && s.Tile == bear.Tile);
    }

    /// Walking to berries, a bear comes beside it and onto the berries' tile: the flee runs over the plan and keeps it, and the
    /// plan ends on its own news, a threat where it was going, so it then goes to the other berries.
    [Fact]
    public void AFleeFromABearAtItsGoal_KeepsThePlan_WhichThenEndsForTheOtherBerries()
    {
        var (w, npc, here) = Hungry();
        Minds.Decide(w, npc, []);
        var plan = MindOf(npc).Plan;
        Assert.Equal(here.X + 2, TargetOf(npc)?.X);
        PlannerTests.Animal(w, Species.CaveBear, new TileId(here.X + 2, here.Y), sleepDebtMinutes: 20 * 60);
        Observe(w, npc);
        var (act, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{act}; {string.Join(", ", MindOf(npc).Steps)}");
        Assert.Equal(StepVerb.Flee, MindOf(npc).Steps[0].Verb);
        Assert.Same(plan, MindOf(npc).Plan);
        for (int i = 0; i < 3 * 60 && TargetOf(npc)?.X != here.X - 4; i++) Sim.Advance(w, 1);
        Assert.Equal(here.X - 4, TargetOf(npc)?.X);
    }

    /// At Food Need at x 12, berries two tiles east and four west; it looked about last minute, so deciding now is no look.
    static (World, Agent, TileId) Hungry()
    {
        var w = Strip();
        var here = new TileId(12, 2);
        var npc = Person(w, here, here);
        Observe(w, npc);
        Memory.Of(npc).LookedFrom = here;
        w.Minute++;
        npc.Body.CaloriesKcal = 0.25 * Body.CaloriesCapacityKcal(npc.Body);
        Pile(w, npc, new TileId(here.X + 2, here.Y), Resource.Berries, 2);
        Pile(w, npc, new TileId(here.X - 4, here.Y), Resource.Berries, 2);
        return (w, npc, here);
    }
}
