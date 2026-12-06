namespace Survival;

/// Who a person travels with: an agreement between two, not a rank, held on both sides (PersonMind.TravellingWith).
/// While it holds, the animals' cohesion rules apply to the person (Fauna.KeepsWith). It ends when either thinks less
/// than nothing of the other, when one dies or leaves the world, or when either ends it.
public static class Travelling
{
    /// A person's cohesion: a trip to a tile with none of those it travels with near costs (1 + this) times as much.
    public const double Cohesion = 0.5;

    public static void Agree(World world, AgentId one, AgentId other)
    {
        if (one == other) throw new ArgumentException($"{one} cannot travel with itself");
        Add(world.Agent(one), other);
        Add(world.Agent(other), one);
    }

    /// Either side ends it for both.
    public static void End(World world, AgentId one, AgentId other)
    {
        if (world.Agents.TryGetValue(one, out var a)) Remove(a, other);
        if (world.Agents.TryGetValue(other, out var b)) Remove(b, one);
    }

    public static bool With(Agent me, AgentId other) => me.Mind is PersonMind { TravellingWith: { } with } && with.Contains(other);

    /// The agreement holds: alive, and neither thinks less than nothing of the other.
    public static bool Holds(Agent me, Agent other) =>
        With(me, other.Id) && Sim.IsAlive(other) && Opinion.Of(me, other) >= 0 && Opinion.Of(other, me) >= 0;

    /// Those it travels with, alive and in the world, in id order.
    public static List<Agent> Companions(World world, Agent me)
    {
        var them = new List<Agent>();
        if (me.Mind is not PersonMind { TravellingWith: { } with }) return them;
        foreach (var id in with)
            if (world.Agents.TryGetValue(id, out var other) && Holds(me, other) && Sim.InTheWorld(world, other)) them.Add(other);
        return them;
    }

    /// Run with each opinion look: an agreement that no longer holds ends.
    public static void Keep(World world)
    {
        List<(AgentId, AgentId)>? ended = null;
        foreach (var me in world.Agents.Values)
        {
            if (me.Mind is not PersonMind { TravellingWith: { } with }) continue;
            foreach (var id in with)
                if (!world.Agents.TryGetValue(id, out var other) || !Holds(me, other) || !Sim.InTheWorld(world, other) || !Sim.InTheWorld(world, me))
                    (ended ??= []).Add((me.Id, id));
        }
        foreach (var (a, b) in ended ?? []) End(world, a, b);
    }

    /// One gone from the world is travelled with by no one.
    internal static void Forget(World world, AgentId gone)
    {
        foreach (var a in world.Agents.Values) Remove(a, gone);
    }

    static void Add(Agent me, AgentId other)
    {
        var person = me.Mind as PersonMind ?? throw new ArgumentException($"{me.Id} is not a person");
        (person.TravellingWith ??= []).Add(other);
    }

    static void Remove(Agent me, AgentId other)
    {
        if (me.Mind is not PersonMind { TravellingWith: { } with }) return;
        with.Remove(other);
        if (with.Count == 0) ((PersonMind)me.Mind).TravellingWith = null;
    }
}
