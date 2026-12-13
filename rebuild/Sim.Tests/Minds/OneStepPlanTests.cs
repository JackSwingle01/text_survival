using Survival;
using static TestKit;

/// Every plan has at least one step, as the spec 2026-12-13 decide-loop-goals has it: work done where the agent stands is a one-step plan
/// whose step is at its tile, so the plan is worked by the runner and its detours and interrupts are read at that step.
public class OneStepPlanTests
{
    static FireState Burning(World w, TileId tile)
    {
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Fire.AddFuel(pit, Resource.Stick, 10);
        Fire.IgniteAll(pit);
        return pit;
    }

    static void ToDark(World w)
    {
        w.Minute += Weather.MinutesUntilDark(w, w.Minute) + 30;
        w.WeatherCache = null;
        Assert.True(Weather.IsDarkOut(w, w.Minute));
    }

    static PlanStep OneStepHere(Agent a)
    {
        var step = Assert.Single(MindOf(a).Steps);
        Assert.Equal(a.Tile, step.At);
        return step;
    }

    /// Tired at camp after dark, a day's job still open: it sleeps on a one-step plan, and its step reads the job's dusk
    /// close, which a plan worked in hand never read.
    [Fact]
    public void ASleepAtCamp_IsAOneStepPlan_AndItsStepClosesTheDaysJobAtDusk()
    {
        var (w, npc) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        ClearResources(MindOf(npc).Pack);
        Burning(w, camp);
        Band.Assign(w, npc.Id, new Job(JobKind.Forage, camp, ForageFocus.Materials));
        ToDark(w);
        npc.Body.SleepDebtMinutes = SleepDebt.OnsetMinutes(SpeciesTable.Of(npc.Species)) + 60;

        Minds.Decide(w, npc, []);

        Assert.Equal(Goal.Rest, MindOf(npc).Plan?.Goal);
        Assert.Equal(StepVerb.Work, OneStepHere(npc).Verb);
        Assert.Equal(BandWords.BackAtDusk, MindOf(npc).Job?.Closed);
    }

    /// Cold by its fire: the warm-up is a one-step plan. A bite in hand, a Need beside it, is a detour read at that step,
    /// the plan kept; past the plan's time limit, an interrupt ends it.
    [Fact]
    public void AWarmUpAtTheFire_IsAOneStepPlan_WhoseStepReadsADetourAndAnInterrupt()
    {
        var (w, npc) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        ClearResources(MindOf(npc).Pack);
        Burning(w, camp);
        npc.Body.CoreTempF = 96.5;

        Minds.Decide(w, npc, []);
        var plan = Assert.IsType<Plan>(MindOf(npc).Plan);
        Assert.Equal(Goal.Warmth, plan.Goal);
        Assert.Equal(StepVerb.Work, OneStepHere(npc).Verb);

        Give(MindOf(npc).Pack, Resource.Berries, 1);
        npc.Body.CaloriesKcal = 0;
        Assert.True(Priorities.Of(w, npc.Id)[Stat.Food] >= Priority.Need);
        var (bite, _) = Minds.Decide(w, npc, []);
        Assert.IsType<Eat>(bite);
        Assert.Same(plan, MindOf(npc).Plan);
        Assert.Equal([StepVerb.InHand, StepVerb.Work], MindOf(npc).Steps.Select(s => s.Verb));

        TestKit.Remove(MindOf(npc).Pack, Resource.Berries);
        w.Minute = plan.StartedMinute + plan.TimeLimitMinutes + 1;
        Minds.Decide(w, npc, []);
        Assert.Equal(w.Minute, MindOf(npc).Plan?.StartedMinute);
    }

    /// At camp on the day's hunting job, hunting there: its plan and the hunt it chose.
    static (World World, Agent Npc, Plan Plan) Hunting()
    {
        var (w, npc) = NpcStockTests.Met();
        Band.Assign(w, npc.Id, new Job(JobKind.Hunt, Map.Of(w).Camp));
        var (hunt, _) = Minds.Decide(w, npc, []);
        Assert.IsType<HuntSmallGame>(hunt);
        return (w, npc, Assert.IsType<Plan>(MindOf(npc).Plan));
    }

    /// A hunt from camp for the day's job is a one-step plan; a Critical bleed is stanched at its step, the plan kept, and a
    /// Need of its own ends it.
    [Fact]
    public void AHuntFromCamp_IsAOneStepPlan_WhoseStepReadsADetourAndAnInterrupt()
    {
        var (w, npc, plan) = Hunting();
        Assert.Equal(Goal.Job, plan.Goal);
        Assert.Equal(StepVerb.Work, OneStepHere(npc).Verb);

        Body.Damage(npc.Body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "npc-cut"));
        npc.Body.Regions.SelectMany(r => r.Injuries).Single().Bleed(0.6);
        GivePieces(MindOf(npc).Pack, Resource.MossBandage, 1);
        var (stanch, _) = Minds.Decide(w, npc, []);
        Assert.IsType<UseRemedy>(stanch);
        Assert.Same(plan, MindOf(npc).Plan);
        Assert.Equal([StepVerb.Stanch, StepVerb.Work], MindOf(npc).Steps.Select(s => s.Verb));

        (w, npc, _) = Hunting();
        Give(MindOf(npc).Pack, Resource.Water, 1);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMlOf(npc.Body);
        Minds.Decide(w, npc, []);
        Assert.Equal(Goal.Water, MindOf(npc).Plan?.Goal);
    }
}
