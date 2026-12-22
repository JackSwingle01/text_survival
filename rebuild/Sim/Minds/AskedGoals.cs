namespace Survival;

/// GLOSSARY: Job. The one goal a person was asked: asking again replaces it, unless it is the same ask, which carries on.
public static class AskedGoals
{
    /// Its takings go to dropOff; the person keeps its own camp.
    public static void Ask(World world, Agent person, Goal goal, TileId? dropOff)
    {
        if (!Fauna.HasHands(person)) throw new InvalidOperationException($"{person.Id} has no hands to take a job");
        var asked = goal with { Asked = true, For = goal.Kind == GoalKind.Company ? null : dropOff, Base = goal.Kind == GoalKind.Explore ? Explored(person) : 0 };
        if (person.Mind.AskedGoal is { } held && Same(held, asked)) return;
        person.Mind.AskedGoal = asked;
        person.Mind.AskedDone = 0;
    }

    static bool Same(Goal held, Goal asked) => held with { Base = 0 } == asked with { Base = 0 };

    public static void Release(Agent person)
    {
        person.Mind.AskedGoal = null;
        person.Mind.AskedDone = 0;
    }

    static int Explored(Agent person) => person.Mind.Memory.GroundSeenCount;

    /// What the world keeps no count of, counted as it happens: a kill for a hunt asked, a build of the recipe asked.
    internal static void Counted(World world, WorldEvent e)
    {
        var (who, counts) = e switch
        {
            SmallGameTaken t => (t.Who, (Func<Goal, bool>)(g => g.How == How.Hunting)),
            Built b => (b.Who, g => g.Kind == GoalKind.Make && g.Recipe == b.Recipe),
            _ => (default(AgentId), null),
        };
        if (counts != null && world.Agents.GetValueOrDefault(who)?.Mind is { AskedGoal: { } goal } mind && counts(goal)) mind.AskedDone++;
    }

    /// How far it has come against its line, for the dusk report; none for a goal with no line: the racks fed, come along.
    public static (double Done, double Of)? Progress(World world, Agent person, Goal goal) => goal.Kind switch
    {
        GoalKind.Store when goal.How == How.Hunting => (person.Mind.AskedDone, goal.Amount),
        GoalKind.Store => (Deciding.StoreHeld(world, goal), goal.Amount),
        GoalKind.Make when goal.Recipe != null => (person.Mind.AskedDone, goal.Amount),
        GoalKind.Explore => (Explored(person) - goal.Base, goal.Amount),
        GoalKind.Make or GoalKind.Company or GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health
            or GoalKind.Upkeep or GoalKind.March or GoalKind.Kit => null,
    };
}
