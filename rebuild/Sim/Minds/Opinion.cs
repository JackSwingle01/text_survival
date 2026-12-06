namespace Survival;

/// What one agent thinks of another, -1 to 1: zero a stranger, below zero one who has wronged it (decision
/// 2026-12-06-opinion-replaces-familiarity). Only what it learned is stored; the start comes from the two species.
public static class Opinion
{
    public const double SameKindOpinion = 0.1;
    public const double SeededOpinion = 0.5;
    public const int LookEveryMinutes = 10;
    public const double TogetherCeiling = 0.5;
    /// A look together closes this share of the gap to the ceiling: about a quarter of it a day.
    public const double TogetherSharePerLook = 0.002;
    /// A look apart keeps this much of what was learned: halved in about 30 days.
    public const double FadePerLook = 0.99984;
    const double ForgottenLevel = 0.01;
    public const double AttackedDelta = 0.5;

    public static double StartOf(Agent me, Agent other) => me.Species == other.Species ? SameKindOpinion : 0;

    public static double Of(Agent me, Agent other) => Math.Clamp(StartOf(me, other) + Learned(me, other.Id), -1, 1);

    static double Learned(Agent me, AgentId other) =>
        me.Mind.LearnedOpinions is { } learned && learned.TryGetValue(other, out var level) ? level : 0;

    public static void Set(Agent me, Agent other, double opinion)
    {
        if (other.Id == me.Id) throw new ArgumentException($"{me.Id} holds no opinion of itself");
        (me.Mind.LearnedOpinions ??= [])[other.Id] = Math.Clamp(opinion, -1, 1) - StartOf(me, other);
    }

    internal static void Acquaint(World world, IReadOnlyList<AgentId> ids)
    {
        foreach (var id in ids)
            foreach (var other in ids)
                if (other != id) Set(world.Agent(id), world.Agent(other), SeededOpinion);
    }

    /// A newborn thinks of everyone as its mother does, and of her as she of it; each she knows thinks of it as of her.
    internal static void Inherit(World world, Agent mother, Agent young)
    {
        if (mother.Mind.LearnedOpinions is { } hers)
            young.Mind.LearnedOpinions = new SortedDictionary<AgentId, double>(hers);
        Set(young, mother, SeededOpinion);
        Set(mother, young, SeededOpinion);
        foreach (var id in young.Mind.LearnedOpinions!.Keys)
            if (id != mother.Id && world.Agents.TryGetValue(id, out var other) && other.Mind.LearnedOpinions is { } theirs
                && theirs.TryGetValue(mother.Id, out var ofMother)) theirs[young.Id] = ofMother;
    }

    /// Each agent writes only its own opinions, so the order is free.
    public static void Look(World world)
    {
        foreach (var me in world.Agents.Values)
            if (Sim.InTheWorld(world, me)) Look(world, me);
    }

    static void Look(World world, Agent me)
    {
        if (me.Mind.LearnedOpinions is { } learned)
        {
            List<(AgentId, double)>? faded = null;
            foreach (var (id, level) in learned)
                if (!(world.Agents.TryGetValue(id, out var other) && Together(world, me, other))) (faded ??= []).Add((id, level * FadePerLook));
            foreach (var (id, level) in faded ?? [])
                if (Math.Abs(level) < ForgottenLevel) learned.Remove(id);
                else learned[id] = level;
            if (learned.Count == 0) me.Mind.LearnedOpinions = null;
        }
        foreach (var other in Nearby.At(world, me.Tile))
        {
            if (other.Id == me.Id || !Together(world, me, other)) continue;
            double now = Of(me, other);
            if (now >= 0 && now < TogetherCeiling) Set(me, other, now + (TogetherCeiling - now) * TogetherSharePerLook);
        }
    }

    static bool Together(World world, Agent me, Agent other) => other.Tile == me.Tile && Sim.InTheWorld(world, other);

    internal static void Attacked(World world, IEnumerable<AgentId> one, IEnumerable<AgentId> other)
    {
        var them = other.ToList();
        foreach (var a in one)
            foreach (var b in them)
            {
                if (a == b || !world.Agents.TryGetValue(a, out var x) || !world.Agents.TryGetValue(b, out var y)) continue;
                Set(x, y, Math.Min(Of(x, y), 0) - AttackedDelta);
                Set(y, x, Math.Min(Of(y, x), 0) - AttackedDelta);
            }
    }

    internal static void Part(World world, AgentId one, IEnumerable<AgentId> others)
    {
        foreach (var b in others)
        {
            Drop(world, one, b);
            Drop(world, b, one);
        }
    }

    internal static void Forget(World world, AgentId gone)
    {
        foreach (var a in world.Agents.Values) Drop(world, a.Id, gone);
    }

    static void Drop(World world, AgentId holder, AgentId of)
    {
        if (!world.Agents.TryGetValue(holder, out var a) || a.Mind.LearnedOpinions is not { } learned) return;
        learned.Remove(of);
        if (learned.Count == 0) a.Mind.LearnedOpinions = null;
    }
}
