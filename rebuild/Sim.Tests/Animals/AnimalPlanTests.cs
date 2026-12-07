using Survival;
using Xunit.Abstractions;

/// An animal's plans on the shared runner (spec 2026-12-07 one-mind-for-every-agent): the rules NpcPlanTests checks for a
/// person, checked for an animal. Each world is a strip of plain with nothing growing and no animals but those placed.
public class AnimalPlanTests(ITestOutputHelper output)
{
    /// A strip at nine in the morning, when caribou are about.
    static World Strip(int rows = 3, params TileId[] water)
    {
        var w = PlannerTests.Strip(rows: rows, water: water);
        w.Minute = 9 * 60;
        return w;
    }

    static TileId T(int x, int y = 2) => new(x, y);

    static Agent Caribou(World w, TileId at, double hydrationPct = 1)
    {
        var a = PlannerTests.Animal(w, Species.Caribou, at, hydrationPct);
        a.Body.CaloriesKcal = Body.CaloriesCapacityKcal(a.Body);
        return a;
    }

    static double CriticalDebt(Agent a) => SleepDebt.CollapseOnsetMinutes(SpeciesTable.Of(a.Species)) + 60;

    /// Thirsty, with water eight tiles east: the plan made where it stands is the one it arrives with, the same object, its
    /// steps untouched on the tiles between.
    [Fact]
    public void AWalkOfSeveralTiles_PlansNothingOnTheWay()
    {
        var w = Strip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        Sim.Advance(w, 1);
        var plan = Assert.IsType<Plan>(caribou.Mind.Plan);
        var steps = caribou.Mind.Steps.ToList();
        output.WriteLine($"{plan}; {string.Join(", ", steps)}");
        for (int i = 0; i < 6 * 60 && caribou.Tile.X < 19; i++)
        {
            Sim.Advance(w, 1);
            Assert.Same(plan, caribou.Mind.Plan);
        }
        Assert.Equal(19, caribou.Tile.X);
        Assert.Equal(steps, caribou.Mind.Steps);
    }

    /// Walking to water at Need, its rest goes Critical: a Critical over a lower plan cuts in on the way, at the next tile.
    [Fact]
    public void ACritical_CutsIntoALowerPlan_OnTheWay()
    {
        var w = Strip(water: T(30));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        Sim.Advance(w, 3);
        Assert.Equal((Stat.Water, Priority.Need), (caribou.Mind.Plan!.Stat, caribou.Mind.Plan.Priority));
        caribou.Body.SleepDebtMinutes = CriticalDebt(caribou);
        var from = caribou.Tile;
        for (int i = 0; i < 60 && caribou.Mind.Plan?.Stat == Stat.Water; i++) Sim.Advance(w, 1);
        Assert.Equal(Stat.Rest, caribou.Mind.Plan?.Stat);
        Assert.True(MapGen.Manhattan(caribou.Tile, from) <= 1, $"walked on from {from} to {caribou.Tile}");
    }

    /// Walking to water at Critical, its rest goes Critical too: nothing cuts into a Critical plan.
    [Fact]
    public void NothingCutsIntoACriticalPlan()
    {
        var w = Strip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: Priorities.WaterCriticalPct - 0.01);
        Sim.Advance(w, 3);
        Assert.Equal((Stat.Water, Priority.Critical), (caribou.Mind.Plan!.Stat, caribou.Mind.Plan.Priority));
        caribou.Body.SleepDebtMinutes = CriticalDebt(caribou);
        for (int i = 0; i < 6 * 60 && caribou.Tile.X < 19; i++)
        {
            Sim.Advance(w, 1);
            Assert.Equal(Stat.Water, caribou.Mind.Plan?.Stat);
        }
        Assert.Equal(19, caribou.Tile.X);
    }

    /// A plan at Want walking on, its water goes Need: a Need waits for the step's end, then the worse priority ends the plan.
    [Fact]
    public void ANeed_WaitsForTheStepsEnd()
    {
        var w = Strip(water: T(30));
        var caribou = Caribou(w, T(12));
        var mind = caribou.Mind;
        mind.Plan = new Plan(Stat.Food, Priority.Want, w.Minute, 600);
        mind.Steps.Add(new PlanStep(StepVerb.Go, T(16), w.Minute + 600));
        caribou.Body.HydrationMl = 0.4 * Body.MaxHydrationMlOf(caribou.Body);
        for (int i = 0; i < 6 * 60 && caribou.Tile != T(16); i++)
        {
            Sim.Advance(w, 1);
            if (caribou.Tile != T(16)) Assert.Equal(Stat.Food, mind.Plan?.Stat);
        }
        Assert.Equal(T(16), caribou.Tile);
        Sim.Advance(w, 2);
        Assert.Equal(Stat.Water, mind.Plan?.Stat);
    }

    /// The water it would go to a failed source: it goes elsewhere.
    [Fact]
    public void AFailedSource_IsPassedOver()
    {
        var w = Strip(water: [T(8), T(20)]);
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        Fauna.Decide(w, caribou);
        var near = TestKit.PlanTarget(caribou)!.Value;
        Assert.True(near.X < 12, $"the nearer water is west, not {near}");
        caribou.Mind.Plan = null;
        caribou.Mind.Steps.Clear();
        caribou.Mind.FailedSources.Add(new FailedSource(StepVerb.Drink, near, 0, w.Minute));
        Fauna.Decide(w, caribou);
        Assert.NotEqual(near, TestKit.PlanTarget(caribou));
    }

    /// A step past its time limit ends the plan; the next is made with fresh time limits.
    [Fact]
    public void AStepPastItsTimeLimit_EndsThePlan()
    {
        var w = Strip(water: T(20));
        var caribou = Caribou(w, T(12), hydrationPct: 0.4);
        Sim.Advance(w, 1);
        var plan = caribou.Mind.Plan;
        caribou.Mind.Steps[0] = caribou.Mind.Steps[0] with { DueMinute = w.Minute - 1 };
        Fauna.Decide(w, caribou);
        Assert.NotSame(plan, caribou.Mind.Plan);
        Assert.All(caribou.Mind.Steps, s => Assert.True(s.DueMinute >= w.Minute, $"{s}"));
    }

    /// Run from where it was hurt: it walks on, several tiles off, to a tile out of that tile's reach, not one tile and done.
    [Fact]
    public void AFlee_WalksSeveralTiles_ToATileOutOfReach()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        Fauna.AfterEncounter(w, caribou.Id, CombatResult.Fled, killedOne: false, T(12));
        Assert.True(Fauna.Fleeing(Fauna.MindOf(caribou)));
        for (int i = 0; i < 60 && Fauna.Fleeing(Fauna.MindOf(caribou)); i++) Sim.Advance(w, 1);
        Assert.False(Fauna.Fleeing(Fauna.MindOf(caribou)));
        Assert.True(MapGen.Manhattan(caribou.Tile, T(12)) >= 2, $"at {caribou.Tile}");
    }

    /// One of a herd of two goes to water; the other, not thirsty, follows to where its company went, by a Follow step.
    [Fact]
    public void AFollower_WalksToWhereItsCompanyWent()
    {
        var w = Strip(water: T(20));
        var thirsty = Caribou(w, T(12), hydrationPct: 0.4);
        var follower = Caribou(w, T(12));
        bool followed = false;
        for (int i = 0; i < 6 * 60 && follower.Tile.X < 19; i++)
        {
            Sim.Advance(w, 1);
            followed |= follower.Mind.Steps is [{ Verb: StepVerb.Follow, Follows: var lead }, ..] && lead == thirsty.Id;
        }
        Assert.True(followed, "no Follow step");
        Assert.True(follower.Tile.X >= 18, $"the follower stopped at {follower.Tile}, its company at {thirsty.Tile}");
    }
}
