namespace Survival;

/// The one decide for every agent the Sim chooses for; what it chooses runs its minutes until news stops it (Scheduler.Minute).
public static class Minds
{
    /// Set running from its foes, if the Sim chooses for it: the player's choices are its own.
    internal static void Run(World world, Agent agent, IReadOnlyList<Agent> from)
    {
        if (!agent.Mind.FromInput) Fauna.StartFleeing(world, agent, from);
    }

    public static (Activity Activity, int Minutes) Decide(World world, Agent agent, List<WorldEvent> events)
    {
        if (agent.Mind.FromInput) throw new InvalidOperationException("The player's activities come from the UI, not a mind");
        Memories.BeforeDeciding(world, agent);
        agent.Mind.Offered = null;
        var deciding = new Deciding(world, agent, events);
        deciding.Runner.ForgetOldFailures();
        var (move, by) = deciding.Flee() is { } flee ? (flee, Stage.Flee) : deciding.KeepWith() is { } keep ? (keep, Stage.KeepWith)
            : deciding.WalkOn() is { } walk ? (walk, Stage.OnTheWay) : (deciding.Pursue(), Stage.Pursue);
        agent.Mind.Choice = move.Activity with { };
        agent.Mind.DecidedBy = by;
        agent.Mind.Offered = null;
        // Read after the plan is settled: the ladder's hysteresis follows the plan in force.
        (agent.Mind.DecidedMinute, agent.Mind.DecidedPriorities) = (world.Minute, Deciding.BodyLadder(world, agent));
        return (move.Activity, move.Minutes);
    }

    internal static bool Worsened(World world, Agent agent)
    {
        var (then, now) = (agent.Mind.DecidedPriorities, Deciding.BodyLadder(world, agent));
        foreach (var stat in Priorities.Ladder)
            if (now[stat] >= Priority.Need && now[stat] > then[stat]) return true;
        return false;
    }

    internal static bool SawSomethingToGoFor(World world, Agent agent) => new Deciding(world, agent, []).SawSomethingToGoFor();

    public enum Stage { Flee, KeepWith, OnTheWay, Pursue }
}
