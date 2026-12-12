namespace Survival;

/// GLOSSARY: Come along. One asked to come along holds a Come along job that follows the one who asked; read from either
/// side, the two travel together while it holds: alive, and neither thinks less than nothing of the other.
public static class Travelling
{
    /// A person's cohesion: a trip to a tile with none of those it travels with near costs (1 + this) times as much.
    public const double Cohesion = 0.5;

    public static void Agree(World world, AgentId asker, AgentId asked)
    {
        if (asker == asked) throw new ArgumentException($"{asker} cannot travel with itself");
        var mind = world.Agent(asked).Mind;
        mind.Job = new Job(JobKind.ComeAlong, null, AskedBy: asker);
        mind.OnTheJob = true;
    }

    public static void End(World world, AgentId one, AgentId other)
    {
        if (world.Agents.TryGetValue(one, out var a) && Follows(a, other)) a.Mind.Job = null;
        if (world.Agents.TryGetValue(other, out var b) && Follows(b, one)) b.Mind.Job = null;
    }

    static bool Follows(Agent me, AgentId lead) => me.Mind.Job is { Kind: JobKind.ComeAlong or JobKind.FollowLead, Closed: null } job && job.AskedBy == lead;

    public static bool With(Agent me, Agent other) => Follows(me, other.Id) || Follows(other, me.Id);

    /// The agreement holds: alive, and neither thinks less than nothing of the other.
    public static bool Holds(Agent me, Agent other) =>
        With(me, other) && Sim.IsAlive(other) && Opinion.Of(me, other) >= 0 && Opinion.Of(other, me) >= 0;

    public static List<Agent> Companions(World world, Agent me)
    {
        var them = new List<Agent>();
        foreach (var other in Nearby.People(world))
            if (other.Id != me.Id && Holds(me, other) && Sim.InTheWorld(world, other)) them.Add(other);
        return them;
    }

    public static void EndWhereBroken(World world)
    {
        foreach (var me in world.Agents.Values)
            if (me.Mind.Job is { Kind: JobKind.ComeAlong or JobKind.FollowLead, Closed: null, AskedBy: AgentId lead }
                && (!world.Agents.TryGetValue(lead, out var other) || !Holds(me, other) || !Sim.InTheWorld(world, other) || !Sim.InTheWorld(world, me)))
                me.Mind.Job = null;
    }

    internal static void Forget(World world, AgentId gone)
    {
        foreach (var a in world.Agents.Values)
            if (Follows(a, gone)) a.Mind.Job = null;
    }
}
