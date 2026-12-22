namespace Survival.Tests;

/// A person and an animal know the world the same way (IMemory, written by Memories): what each does follows from what it saw.
public class OneMemoryTests(Xunit.Abstractions.ITestOutputHelper output)
{
    static TileId T(int x, int y = 4) => new(x, y);

    static readonly TileId Start = T(10), Water = T(16), Predator = T(13);

    /// Seven rows wide, so a way round the predator's reach exists for either; water six tiles east, the predator halfway.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnAnimalAndAPerson_ThatSawAPredator_KeepOffItsTile(bool person, bool saw)
    {
        var w = PlannerTests.Strip(rows: 7, water: [Water]);
        var agent = person ? w.Agent(Npc.Spawn(w, Start)) : PlannerTests.Animal(w, Species.Caribou, Start);
        Memories.Glance(w, agent); // the ground and the water seen by day, before the dark
        w.Minute = 12 * 60;
        agent.Body.HydrationMl = 0.3 * Body.MaxHydrationMlOf(agent.Body);
        Memories.Glance(w, agent);
        agent.Mind.Memory.LookedFrom = agent.Tile;
        if (saw) TestKit.SeeThreat(w, agent, Predator);
        Minds.Decide(w, agent, []);
        output.WriteLine($"{agent.Mind.Plan}: {string.Join(", ", agent.Mind.Steps.Select(s => s.Verb + "@" + s.At))} via {string.Join(" ", agent.Mind.Route)}");
        Assert.True(agent.Mind.Plan is { Goal.Kind: GoalKind.Water } && MapGen.Manhattan(agent.Mind.Steps[^1].At, Water) <= 1, "it makes for the water");
        Assert.Equal(!saw, agent.Mind.Route.Contains(Predator));
    }

    /// A carcass that fell after its last look it knows nothing of, and plans nothing toward; once it looks, it goes.
    [Fact]
    public void AnAnimal_ThatHasNotNoticedACarcass_DoesNotPlanToIt()
    {
        var w = PlannerTests.Strip();
        var fox = PlannerTests.Animal(w, Species.Fox, new TileId(12, 2));
        fox.Body.CaloriesKcal = 0;
        fox.Mind.Memory.LookedFrom = fox.Tile;
        var at = new TileId(14, 2);
        Carcasses.Create(w, at, "Caribou", BodyState.Create(BodyKind.Quadruped, 100, 0.15, 0.6), w.Minute);
        Minds.Decide(w, fox, []);
        Assert.False(fox.Mind.Memory.KnowsCarcass(at));
        Assert.NotEqual(at, TestKit.PlanTarget(fox));

        Memories.Glance(w, fox);
        fox.Mind.Plan = null;
        fox.Mind.Steps.Clear();
        fox.Mind.Route.Clear();
        Minds.Decide(w, fox, []);
        Assert.Equal(at, TestKit.PlanTarget(fox));
    }
}
