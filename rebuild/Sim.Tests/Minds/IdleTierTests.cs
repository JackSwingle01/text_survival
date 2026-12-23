using Survival;
using Xunit.Abstractions;
using static TestKit;

/// The idle tier, by the spec 2026-12-13 decide-loop-goals: read once no Want has a step. At night it sleeps; by day
/// an unweighted draw among the items that apply, each a one-step plan at no priority; with none, it waits on no plan.
/// Each world is NpcWashTests' calm camp, with every tile's ground known so no frontier is left, and only the kit's tinder in the pack.
public class IdleTierTests(ITestOutputHelper output)
{
    internal static (World World, Agent Npc) NothingApplies()
    {
        var (w, npc) = NpcWashTests.Calm();
        KnowAllGround(w, npc);
        ClearResources(MindOf(npc).Pack);
        Give(MindOf(npc).Pack, Resource.Tinder, KitTinderKg);
        return (w, npc);
    }

    /// The kit's tinder, Deciding.KitStrikes strikes' worth.
    const double KitTinderKg = 5 * Verbs.TinderKg;

    /// Every tile's ground known, and as Calm has it near camp, nothing grows on any.
    static void KnowAllGround(World w, Agent npc)
    {
        var map = Map.Of(w);
        var memory = Memory.Of(npc);
        memory.Explored ??= new GroundMemory(map.Width, map.Height);
        for (int x = 0; x < map.Width; x++)
            for (int y = 0; y < map.Height; y++)
            {
                memory.Explored.Remember(new TileId(x, y), default, w.Minute);
                w.PoolCache![new TileId(x, y)] = [];
            }
    }

    static (Activity Activity, Plan? Plan) Decide(World w, Agent npc)
    {
        var (a, _) = Minds.Decide(w, npc, []);
        return (a, MindOf(npc).Plan);
    }

    static void AssertIdlePick(Plan? plan, Goal goal)
    {
        Assert.Equal((goal, Priority.None), (plan?.Goal, plan?.Priority));
    }

    static void AssertWaits(World w, Agent npc)
    {
        var (a, plan) = Decide(w, npc);
        Assert.IsType<Wait>(a);
        Assert.Null(plan);
    }

    static double TiredMinutes(Agent npc, double tiredPct) => tiredPct * SleepDebt.FullMinutes(SpeciesTable.Of(npc.Species));

    static Agent Companion(World w, Agent npc, double companyPct)
    {
        var other = w.Agent(Npc.Spawn(w, npc.Tile));
        npc.Body.CompanyPct = companyPct;
        other.Body.CompanyPct = 1;
        return other;
    }

    /// A fire that burns through the night.
    internal static FireId Burning(World w, TileId tile)
    {
        var id = new FireId(w.NextFireId++);
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        w.Fires[id] = pit;
        Fire.AddFuel(pit, Resource.Stick, 10);
        Fire.AddFuel(pit, Resource.OakBranch, 40);
        Fire.IgniteAll(pit);
        return id;
    }

    /// Fed and at its build: food is at no priority, so food to hand is no Want's step.
    static void Sated(World w, Agent npc)
    {
        MindOf(npc).TargetFatKg = npc.Body.FatKg;
        npc.Body.CaloriesKcal = 0.9 * Body.CaloriesCapacityKcal(npc.Body);
        Assert.Equal(Priority.None, Priorities.Of(w, npc.Id)[Stat.Food]);
    }

    static void ToNight(World w, Species species)
    {
        for (int i = 0; i < 1440 && Fauna.ActiveNow(w, species); i++) w.Minute += 5;
        w.WeatherCache = null;
        Assert.False(Fauna.ActiveNow(w, species));
    }

    [Fact]
    public void WithNothingThatApplies_ItWaits_OnNoPlan()
    {
        var (w, npc) = NothingApplies();
        AssertWaits(w, npc);
    }

    [Fact]
    public void AtNight_WithNothingWanted_APersonSleeps()
    {
        var (w, npc) = NothingApplies();
        ToNight(w, npc.Species);
        Burning(w, npc.Tile);
        ClearResources(Items.PileAt(w, npc.Tile)); // nothing to feed it with, so the rest planner's fire is kept as it is
        ClearResources(MindOf(npc).Pack);

        var (a, plan) = Decide(w, npc);

        Assert.IsType<Sleep>(a);
        AssertIdlePick(plan, Goal.Rest);
    }

    [Fact]
    public void AtNight_WithNothingWanted_AnAnimalSleeps()
    {
        var w = Survival.Tests.Verification.ConservationWorlds.Bare(15);
        w.Agents.Remove(AgentId.Player);
        var at = Map.Of(w).Camp;
        var caribou = w.Agent(Animals.Spawn(w, Species.Caribou, at, 1));
        ToNight(w, caribou.Species);
        SetHunger(caribou, 0);
        MindOf(caribou).TargetFatKg = caribou.Body.FatKg;
        caribou.Body.SleepDebtMinutes = 0;

        var (a, plan) = Decide(w, caribou);

        Assert.IsType<Sleep>(a);
        AssertIdlePick(plan, Goal.Rest);
    }

    [Fact]
    public void AWash_PastItsLineAlone()
    {
        var (w, npc) = NothingApplies();
        NpcWashTests.SnowAtCamp(w, npc);
        Effects.Set(npc.Body, EffectKind.Dirty, 0.04);
        AssertWaits(w, npc);

        Effects.Set(npc.Body, EffectKind.Dirty, 0.1);
        var (a, plan) = Decide(w, npc);
        Assert.IsType<Wash>(a);
        AssertIdlePick(plan, Goal.Dirty);
    }

    [Fact]
    public void FixingTheKit_WhenThePackHoldsWhatIsNotInIt()
    {
        var (w, npc) = NothingApplies();
        AssertWaits(w, npc);

        Give(MindOf(npc).Pack, Resource.Stick, 3);
        var (a, plan) = Decide(w, npc);
        Assert.Equal(Resource.Stick, Assert.IsType<PutDown>(a).Resource);
        AssertIdlePick(plan, Goal.Kit);
    }

    [Fact]
    public void ANap_PastItsLineAlone()
    {
        var (w, npc) = NothingApplies();
        npc.Body.SleepDebtMinutes = TiredMinutes(npc, 0.04);
        AssertWaits(w, npc);

        npc.Body.SleepDebtMinutes = TiredMinutes(npc, 0.06);
        Assert.Equal(Priority.None, Priorities.Of(w, npc.Id)[Stat.Rest]);
        var (a, plan) = Decide(w, npc);
        Assert.IsType<Sleep>(a);
        AssertIdlePick(plan, Goal.Rest);
    }

    [Fact]
    public void ATalk_PastItsLine_WithSomeoneHere()
    {
        var (w, npc) = NothingApplies();
        var other = Companion(w, npc, companyPct: 0.97);
        AssertWaits(w, npc);

        npc.Body.CompanyPct = 0.9;
        Assert.Equal(Priority.None, Priorities.Of(w, npc.Id)[Stat.Company]);
        var (a, plan) = Decide(w, npc);
        Assert.Equal(other.Id, Assert.IsType<Talk>(a).With);
        AssertIdlePick(plan, Goal.Company);
    }

    [Fact]
    public void TakingFinishedFoodOffTheFire()
    {
        var (w, npc) = NothingApplies();
        Sated(w, npc);
        var id = Burning(w, npc.Tile);
        AssertWaits(w, npc);

        var station = Stations.At(w, id);
        w.Stations[id] = station;
        Give(station.Ready, Resource.CookedMeat, 0.5);
        var (a, plan) = Decide(w, npc);
        Assert.IsType<TakeFinished>(a);
        AssertIdlePick(plan, Goal.Make);
    }

    [Fact]
    public void ExploringALeg_WhenGroundIsUnknown()
    {
        var (w, npc) = NothingApplies();
        Memory.Of(npc).Explored = null;
        Memories.Glance(w, npc);

        var (_, plan) = Decide(w, npc);
        AssertIdlePick(plan, Goal.Explore);
        var leg = Assert.Single(MindOf(npc).Steps, s => s.Verb == StepVerb.Go);
        Assert.True(Frontier.Is(w, Memory.Of(npc), leg.At));
    }

    [Fact]
    public void ASnack_WhenFoodIsHere_AtNoHunger_IsOneMeal()
    {
        var (w, npc) = NothingApplies();
        Sated(w, npc);
        AssertWaits(w, npc);

        Give(Items.PileAt(w, npc.Tile), Resource.Berries, 3);
        var (a, plan) = Decide(w, npc);
        var take = Assert.IsType<PickUp>(a);
        AssertIdlePick(plan, Goal.Food);
        Assert.Equal(Resource.Berries, take.Resource);
        Assert.InRange(take.Kg * Items.Resources[Resource.Berries].KcalPerKg, 0.9 * Verbs.MealKcal, 1.1 * Verbs.MealKcal);
    }

    /// Wash, nap and talk all apply: each is drawn about a third of the time.
    [Fact]
    public void WithSeveralApplying_EachIsPickedAboutEqually()
    {
        var (w, npc) = NothingApplies();
        NpcWashTests.SnowAtCamp(w, npc);
        Effects.Set(npc.Body, EffectKind.Dirty, 0.2);
        npc.Body.SleepDebtMinutes = TiredMinutes(npc, 0.1);
        Companion(w, npc, companyPct: 0.8);
        var won = new List<Goal?>();
        for (int i = 0; i < 150; i++)
        {
            MindOf(npc).Plan = null;
            MindOf(npc).Steps.Clear();
            won.Add(Decide(w, npc).Plan?.Goal);
        }
        foreach (var goal in new[] { Goal.Dirty, Goal.Rest, Goal.Company })
        {
            double share = won.Count(g => g == goal) / (double)won.Count;
            output.WriteLine($"{goal} {share:0.000}");
            Assert.InRange(share, 0.2, 0.47); // a third each, give or take the draw
        }
    }

    /// An idle pick has no priority: a Want with a step rising under it ends it.
    [Fact]
    public void AWantRising_EndsAnIdlePick()
    {
        var (w, npc) = NothingApplies();
        npc.Body.SleepDebtMinutes = TiredMinutes(npc, 0.1);
        Decide(w, npc);
        AssertIdlePick(MindOf(npc).Plan, Goal.Rest);

        NpcWashTests.SnowAtCamp(w, npc);
        Effects.Set(npc.Body, EffectKind.Dirty, 0.7);
        var (a, plan) = Decide(w, npc);
        Assert.IsType<Wash>(a);
        Assert.Equal((Goal.Dirty, Priority.Want), (plan?.Goal, plan?.Priority));
    }

    /// A hungry wolf waiting on its food plan eats a kill that turns up on its own tile at its next decision, not when the plan's time is up.
    [Fact]
    public void WaitingOnAFoodPlan_ItEatsAKillThatTurnsUpWhereItStands()
    {
        var w = PlannerTests.Strip();
        var tile = new TileId(20, 0);
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, tile));
        TestKit.ToActiveHours(w, Species.Wolf);
        TestKit.SetHunger(wolf, 0.8);
        var priority = Priorities.Of(w, wolf.Id)[Stat.Food];
        Assert.Equal(Priority.Need, priority);
        wolf.Mind.Plan = new Plan(Goal.Food, priority, w.Minute, 90);
        wolf.Mind.Steps = [new PlanStep(StepVerb.Wait, tile, WorkMinutes: 30)];
        Combat.LeaveCarcass(w, tile, Species.Caribou, SpeciesTable.Average(Species.Caribou), new Cause(null, "a test"));

        var (a, _) = Decide(w, wolf);

        Assert.IsType<Eat>(a);
    }
}
