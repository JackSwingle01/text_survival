namespace Survival;

/// The one decide every agent the Sim chooses for goes through (spec "One mind for every agent"): it takes the world in,
/// drops failures it has outlived, then flees, keeps with its company, walks the plan in force, and only then weighs its goals.
public static class Minds
{
    /// Events are for what deciding itself did: a fight an NPC chose to start is fought here.
    public static (Activity Activity, int Minutes) Decide(World world, Agent agent, List<WorldEvent> events)
    {
        if (agent.Mind.FromInput) throw new InvalidOperationException("The player's activities come from the UI, not a mind");
        Memories.BeforeDeciding(world, agent);
        var ways = IPursuits.Of(world, agent, events);
        ways.Runner.ForgetOldFailures();
        var (move, by) = ways.Flee() is { } flee ? (flee, Stage.Flee) : ways.KeepWith() is { } keep ? (keep, Stage.KeepWith)
            : ways.OnTheWay() is { } walk ? (walk, Stage.OnTheWay) : (ways.Pursue(), Stage.Pursue);
        agent.Mind.Choice = move.Activity with { };
        agent.Mind.DecidedBy = by;
        agent.Mind.Offered = null;
        return (move.Activity, move.Minutes);
    }

    /// Which of Decide's stages chose: only Pursue weighs goals and makes plans.
    public enum Stage { Flee, KeepWith, OnTheWay, Pursue }
}
