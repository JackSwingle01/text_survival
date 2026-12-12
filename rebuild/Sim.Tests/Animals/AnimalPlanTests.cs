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
        Minds.Decide(w, caribou, []);
        var near = TestKit.PlanTarget(caribou)!.Value;
        Assert.True(near.X < 12, $"the nearer water is west, not {near}");
        caribou.Mind.Plan = null;
        caribou.Mind.Steps.Clear();
        caribou.Mind.FailedSources.Add(new FailedSource(StepVerb.Drink, near, 0, w.Minute));
        Minds.Decide(w, caribou, []);
        Assert.NotEqual(near, TestKit.PlanTarget(caribou));
    }

    /// At a carcass it planned for that is gone: the carcass's going marks nothing (it is gone of itself), while grazing found
    /// grazed out is passed over there for the day.
    [Theory]
    [InlineData(Fauna.FoodKind.Meat, false)]
    [InlineData(Fauna.FoodKind.Graze, true)]
    public void OnlyFailedGrazingOrAStore_IsMarked(Fauna.FoodKind kind, bool marked)
    {
        var w = Strip();
        TestKit.NoSmallGame(w, T(12));
        var fox = PlannerTests.Animal(w, Species.Fox, T(12));
        fox.Body.CaloriesKcal = 0;
        var mind = fox.Mind;
        mind.Plan = new Plan(Stat.Food, Priority.Need, w.Minute, 600);
        mind.Steps.Add(new PlanStep(StepVerb.Eat, T(12), w.Minute + 600, Index: (int)kind, WorkMinutes: 60, PerMinute: 10));
        Minds.Decide(w, fox, []);
        output.WriteLine($"{mind.Plan}; failed {string.Join(", ", mind.FailedSources)}");
        Assert.Equal(marked, mind.FailedSources.Exists(f => f.At == T(12)));
    }

    /// Grazing that failed on a tile is passed over there for the day; a carcass on that tile is not.
    [Fact]
    public void FailedGrazing_DoesNotBarACarcassThere()
    {
        var w = Strip();
        var fox = PlannerTests.Animal(w, Species.Fox, T(12));
        fox.Body.CaloriesKcal = 0;
        var mind = fox.Mind;
        var c = Carcasses.Create(w, T(14), "Caribou", BodyState.Create(BodyKind.Quadruped, 100, 0.15, 0.6), w.Minute);
        mind.FailedSources.Add(new FailedSource(StepVerb.Eat, T(14), (int)Fauna.FoodKind.Graze, w.Minute));
        mind.Memory.SawCarcass(w, T(14), c);
        Minds.Decide(w, fox, []);
        Assert.Equal(T(14), TestKit.PlanTarget(fox));
    }

    /// Lamed and set running, it cannot run: it gives the flight up, and its needs take over where it lies.
    [Fact]
    public void AnAnimalThatCannotWalk_GivesUpItsFlight()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        foreach (var leg in caribou.Body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(caribou.Body, layer, 0);
        Assert.Equal(0, Body.Speed(caribou.Body));
        Fauna.Escaped(w, caribou.Id, [Foe(w, T(12))]);
        Assert.True(Fauna.Fleeing(caribou.Mind));
        Minds.Decide(w, caribou, []);
        Assert.False(Fauna.Fleeing(caribou.Mind));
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
        Minds.Decide(w, caribou, []);
        Assert.NotSame(plan, caribou.Mind.Plan);
        Assert.All(caribou.Mind.Steps, s => Assert.True(s.DueMinute >= w.Minute, $"{s}"));
    }

    /// The one it fought: a bison that cannot walk, so it stays where it is put.
    static Agent Foe(World w, TileId at)
    {
        var foe = PlannerTests.Animal(w, Species.Bison, at, 1);
        foreach (var leg in foe.Body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(foe.Body, layer, 0);
        return foe;
    }

    /// Run from the one that hurt it: it walks on, several tiles off, to a tile out of its reach, not one tile and done.
    [Fact]
    public void AFlee_WalksSeveralTiles_ToATileOutOfReach()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        Fauna.AfterEncounter(w, caribou.Id, CombatResult.Fled, [Foe(w, T(12))]);
        Assert.True(Fauna.Fleeing(caribou.Mind));
        for (int i = 0; i < 60 && Fauna.Fleeing(caribou.Mind); i++) Sim.Advance(w, 1);
        Assert.False(Fauna.Fleeing(caribou.Mind));
        Assert.True(MapGen.Manhattan(caribou.Tile, T(12)) >= 2, $"at {caribou.Tile}");
    }

    /// It runs from its foe where it next sees it, not from the tile they fought on: the foe a step east, it runs west.
    [Fact]
    public void AFlee_RunsFromItsFoe_WhereItIsSeen()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        var foe = Foe(w, T(12));
        Fauna.AfterEncounter(w, caribou.Id, CombatResult.Fled, [foe]);
        foe.Tile = T(13);
        Minds.Decide(w, caribou, []);
        var flee = Assert.Single(caribou.Mind.Steps, s => s.Verb == StepVerb.Flee);
        Assert.True(flee.At.X < 12, $"runs to {flee.At}, its foe at {foe.Tile}");
    }

    /// With no foe left standing it has nothing to run from.
    [Fact]
    public void AfterAFight_WithNoFoeLeft_ItDoesNotRun()
    {
        var w = Strip();
        var caribou = Caribou(w, T(12));
        Fauna.AfterEncounter(w, caribou.Id, CombatResult.Defeat, []);
        Assert.False(Fauna.Fleeing(caribou.Mind));
        Assert.True(caribou.Mind.Fear > 0);
    }

    /// The younger of a herd of two goes to water and its lead stays: apart, their company drains, and one walks back to the other
    /// by its company plan's Follow step. The elder setting out would take the younger along on a job.
    [Fact]
    public void AHerdOfTwo_ParkedApart_RegroupsByAFollowStep()
    {
        var w = Strip(water: T(20));
        var stayer = Caribou(w, T(12));
        var thirsty = Caribou(w, T(12), hydrationPct: 0.4);
        bool followed = false, apart = false;
        for (int i = 0; i < 6 * 60 && !(apart && MapGen.Chebyshev(thirsty.Tile, stayer.Tile) <= 1); i++)
        {
            Sim.Advance(w, 1);
            apart |= MapGen.Chebyshev(thirsty.Tile, stayer.Tile) > 2;
            followed |= new[] { thirsty, stayer }.Any(a => a.Mind is { Plan.Stat: Stat.Company, Steps: [{ Verb: StepVerb.Follow }, ..] });
        }
        output.WriteLine($"thirsty {thirsty.Tile}, stayer {stayer.Tile}, minute {w.Minute}");
        Assert.True(apart, "they never parted");
        Assert.True(followed, "no Follow step on a company plan");
        Assert.True(MapGen.Chebyshev(thirsty.Tile, stayer.Tile) <= 1, $"still apart: {thirsty.Tile} and {stayer.Tile}");
    }

    /// Lying up before dawn with sleep owed, it sleeps until its hours begin, not past them.
    [Fact]
    public void ASleep_EndsWhenItsHoursBegin()
    {
        var w = Strip();
        w.Minute = 0;
        while (Fauna.ActiveNow(w, Species.Caribou) || Fauna.ActivityPct(w, Species.Caribou, w.Minute + 60) < 0.5) w.Minute++;
        var caribou = Caribou(w, T(12));
        caribou.Body.SleepDebtMinutes = SleepDebt.WakingDayMinutes(SpeciesTable.Of(Species.Caribou));
        var (sleep, minutes) = Minds.Decide(w, caribou, []);
        Assert.IsType<Sleep>(sleep);
        long woke = w.Minute + minutes;
        Assert.True(Fauna.ActivityPct(w, Species.Caribou, woke) >= 0.5, $"wakes at {woke}, before its hours");
        Assert.True(Fauna.ActivityPct(w, Species.Caribou, woke - 1) < 0.5, $"wakes at {woke}, after its hours began");
    }
}
