using Survival;
using Xunit.Abstractions;
using static TestKit;

/// The Want pick: at Want the ladder draws one goal among those with a step, as likely as its goal's weight.
/// Each world is NpcWashTests' calm camp: Dirty at Want with snow at camp to wash in, and, where asked, thirst at Want with
/// water two tiles east. Each draw starts with no plan, on the NPC's own stream, which goes on from draw to draw.
public class WantPickTests(ITestOutputHelper output)
{
    static (World World, Agent Npc) DirtyAndThirsty()
    {
        var (w, npc) = NpcWashTests.Calm();
        NpcWashTests.SnowAtCamp(w, npc);
        Effects.Set(npc.Body, EffectKind.Dirty, 0.7);
        npc.Body.HydrationMl = 0.55 * Body.MaxHydrationMl; // the day's loss would take it to Need: water at Want
        var water = NpcWashTests.EastOfCamp(w, 2);
        Memory.Of(npc).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        return (w, npc);
    }

    static List<Goal?> Draws(World w, Agent npc, int n)
    {
        var won = new List<Goal?>();
        for (int i = 0; i < n; i++)
        {
            MindOf(npc).Plan = null;
            MindOf(npc).Steps.Clear();
            Minds.Decide(w, npc, []);
            won.Add(MindOf(npc).Plan?.Goal);
        }
        return won;
    }

    static Priority RankedAt(Agent npc, Goal goal) => MindOf(npc).LastDecision!.Ranked.FirstOrDefault(r => r.Goal == goal).Priority;

    [Fact]
    public void AWantOfTwiceTheWeight_WinsAboutTwiceAsOften()
    {
        var (w, npc) = DirtyAndThirsty();
        Assert.Equal(2 * Priorities.WantWeight(Goal.Dirty), Priorities.WantWeight(Goal.Water));
        Assert.All(new[] { Goal.Food, Goal.WaterStore, Goal.FoodStore, Goal.FuelStore }, g => Assert.Equal(Priorities.WantWeight(Goal.Water), Priorities.WantWeight(g)));
        var won = Draws(w, npc, 600);
        Assert.Equal(Priority.Want, RankedAt(npc, Goal.Water));
        Assert.Equal(Priority.Want, RankedAt(npc, Goal.Dirty));
        double water = won.Count(g => g == Goal.Water) / (double)won.Count;
        output.WriteLine($"water {water:0.000}, dirty {won.Count(g => g == Goal.Dirty) / (double)won.Count:0.000}");
        Assert.All(won, g => Assert.True(g == Goal.Water || g == Goal.Dirty, $"{g}"));
        Assert.InRange(water, 0.6, 0.73); // two in three, give or take the draw
    }

    [Fact]
    public void TheSameWorld_DrawsTheSame()
    {
        var (w1, a) = DirtyAndThirsty();
        var (w2, b) = DirtyAndThirsty();
        var first = Draws(w1, a, 40);
        Assert.Equal(first, Draws(w2, b, 40));
        Assert.Contains(Goal.Water, first);
        Assert.Contains(Goal.Dirty, first);
    }

    /// Food is a Want of twice dirt's weight, but with no food known and the small game hunted out it has no step: it never wins.
    [Fact]
    public void AWantWithNoStep_NeverWins()
    {
        var (w, npc) = NpcWashTests.Calm();
        NpcWashTests.SnowAtCamp(w, npc);
        Effects.Set(npc.Body, EffectKind.Dirty, 0.7);
        npc.Body.CaloriesKcal = 0.5 * Body.CaloriesCapacityKcal(npc.Body);
        var won = Draws(w, npc, 60);
        Assert.Equal(Priority.Want, RankedAt(npc, Goal.Food));
        Assert.All(won, g => Assert.Equal(Goal.Dirty, g));
    }

    /// Once a Want is drawn its plan holds: deciding again walks it, and draws nothing.
    [Fact]
    public void APlanInForce_IsNotDrawnAgain()
    {
        var (w, npc) = DirtyAndThirsty();
        for (int tries = 0; tries < 20; tries++)
        {
            Draws(w, npc, 1);
            if (MindOf(npc).Plan is { Goal.Kind: GoalKind.Water }) break;
        }
        var plan = MindOf(npc).Plan;
        Assert.Equal(Goal.Water, plan?.Goal);
        for (int i = 0; i < 50; i++)
        {
            Minds.Decide(w, npc, []);
            Assert.Same(plan, MindOf(npc).Plan);
        }
    }

    /// A Need displaces the Want plan in force, where a Want never does.
    [Fact]
    public void APlanAtWant_IsDisplacedByANeed()
    {
        var (w, npc) = DirtyAndThirsty();
        npc.Body.HydrationMl = Body.MaxHydrationMl;
        Draws(w, npc, 1);
        var plan = MindOf(npc).Plan;
        Assert.Equal((Goal.Dirty, Priority.Want), (plan?.Goal, plan?.Priority));
        npc.Body.HydrationMl = 0.2 * Body.MaxHydrationMl;
        Minds.Decide(w, npc, []);
        Assert.Equal((Goal.Water, Priority.Need), (MindOf(npc).Plan?.Goal, MindOf(npc).Plan?.Priority));
    }

    /// At Need the ladder's order holds: water before food, both Needs with a step and food of the same weight, every time.
    [Fact]
    public void AtNeed_TheLadderGoesByItsOrder()
    {
        var (w, npc) = DirtyAndThirsty();
        npc.Body.HydrationMl = 0.2 * Body.MaxHydrationMl;
        npc.Body.CaloriesKcal = 0;
        MindOf(npc).TargetFatKg = npc.Body.FatKg + 5;
        var berries = new TileId(Map.Of(w).Camp.X - 2, Map.Of(w).Camp.Y);
        Give(Items.PileAt(w, berries), Resource.Berries, 2);
        Memory.Of(npc).Places[berries] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Berries] = 2 } };
        var won = Draws(w, npc, 60);
        Assert.Equal(Priority.Need, RankedAt(npc, Goal.Water));
        Assert.Equal(Priority.Need, RankedAt(npc, Goal.Food));
        Assert.Equal(Priorities.WantWeight(Goal.Water), Priorities.WantWeight(Goal.Food));
        Assert.All(won, g => Assert.Equal(Goal.Water, g));
    }
}
