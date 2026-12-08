namespace Survival;

/// The one decide every agent the Sim chooses for goes through (spec "One mind for every agent"): it takes the world in,
/// drops failures it has outlived, then flees, keeps with its company, walks the plan in force, and only then weighs its goals
/// (Deciding). A body that keeps watch lying up is not stopped by what it sees, so it decides again each minute; one that walks
/// goes on until it arrives.
public static class Minds
{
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
        return (move.Activity, Sim.KeepsWatchLyingUp(agent.Species) && move.Activity is not Travel ? 1 : move.Minutes);
    }

    /// Only Pursue weighs goals and makes plans.
    public enum Stage { Flee, KeepWith, OnTheWay, Pursue }
}
