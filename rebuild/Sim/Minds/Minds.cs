namespace Survival;

/// The one decide for every agent the Sim chooses for: it flees, keeps with its company, walks the plan in force, and only then
/// weighs its goals (Deciding). What it chose runs its own minutes, until news stops it.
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
        (agent.Mind.DecidedMinute, agent.Mind.DecidedPriorities) = (world.Minute, deciding.BodyWantsNow());
        return (move.Activity, move.Minutes);
    }

    public static bool Worsened(World world, Agent agent) =>
        agent.Mind.DecidedPriorities is { } then && new Deciding(world, agent, []).BodyWantsNow() is var now
        && Priorities.Ladder.Any(s => now[s] >= Priority.Need && now[s] > then[s]);

    public static bool SawSomethingToGoFor(World world, Agent agent) => new Deciding(world, agent, []).SawSomethingToGoFor();

    public enum Stage { Flee, KeepWith, OnTheWay, Pursue }
}
