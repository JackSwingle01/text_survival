namespace Survival;

/// What one agent thinks of another, -1 to 1: zero a stranger, below zero one who has wronged it (decision
/// 2026-12-06-opinion-replaces-familiarity). Only what it learned is stored; the start comes from the two species.
public static class Opinion
{
    public const double SameKindOpinion = 0.1;
    public const double SeededOpinion = 0.5;
    public const int LookEveryMinutes = 10;
    public const int CausesKept = 4;
    /// A look apart keeps this much of what was learned: halved in about 30 days.
    const double FadeFactorPerLook = 0.99984;
    const double ForgottenLevel = 0.01;

    static double StartOf(Agent me, Agent other) => me.Species == other.Species ? SameKindOpinion : 0;

    public static double Of(Agent me, Agent other) => Math.Clamp(StartOf(me, other) + Learned(me, other.Id), -1, 1);

    static double Learned(Agent me, AgentId other) =>
        me.Mind.LearnedOpinions is { } learned && learned.TryGetValue(other, out var level) ? level : 0;

    public static void Set(Agent me, Agent other, double opinion)
    {
        if (other.Id == me.Id) throw new ArgumentException($"{me.Id} holds no opinion of itself");
        (me.Mind.LearnedOpinions ??= [])[other.Id] = Math.Clamp(opinion, -1, 1) - StartOf(me, other);
    }

    /// What moved me's opinion of other, the latest last: at most CausesKept, gone with the opinion.
    public static IReadOnlyList<OpinionCauseSeen> CausesOf(Agent me, Agent other) =>
        me.Mind.OpinionCauses?.GetValueOrDefault(other.Id) ?? [];

    /// One row of OpinionWriters, once a minute for a pair: a repeat of its latest cause that minute writes nothing.
    internal static void Write(Agent me, Agent other, OpinionRow row, long minute)
    {
        var seen = new OpinionCauseSeen(row.Cause, minute);
        if (CausesOf(me, other) is [.., var last] && last == seen) return;
        double now = Of(me, other), next = row.After(now);
        if (next != now) Set(me, other, next);
        if (!row.Kept || me.Mind.LearnedOpinions?.ContainsKey(other.Id) != true) return;
        var causes = (me.Mind.OpinionCauses ??= []).TryGetValue(other.Id, out var list) ? list : me.Mind.OpinionCauses[other.Id] = [];
        causes.Add(seen);
        if (causes.Count > CausesKept) causes.RemoveAt(0);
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
                if (!(world.Agents.TryGetValue(id, out var other) && Together(world, me, other))) (faded ??= []).Add((id, level * FadeFactorPerLook));
            foreach (var (id, level) in faded ?? [])
                if (Math.Abs(level) < ForgottenLevel) Unlearn(me.Mind, id);
                else learned[id] = level;
        }
        foreach (var other in Nearby.At(world, me.Tile))
            if (other.Id != me.Id && Together(world, me, other)) Write(me, other, OpinionWriters.TimeTogether, world.Minute);
    }

    static bool Together(World world, Agent me, Agent other) => other.Tile == me.Tile && Sim.InTheWorld(world, other);

    /// Each agent once, however many of its members fought.
    internal static void Attacked(World world, IEnumerable<AgentId> one, IEnumerable<AgentId> other)
    {
        var them = other.Distinct().ToList();
        foreach (var a in one.Distinct())
            foreach (var b in them)
            {
                if (a == b || !world.Agents.TryGetValue(a, out var x) || !world.Agents.TryGetValue(b, out var y)) continue;
                Write(x, y, OpinionWriters.Attacked, world.Minute);
                Write(y, x, OpinionWriters.Attacked, world.Minute);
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
        if (world.Agents.TryGetValue(holder, out var a)) Unlearn(a.Mind, of);
    }

    /// A pair forgotten: its opinion and its causes go together.
    static void Unlearn(Mind mind, AgentId of)
    {
        if (mind.LearnedOpinions is { } learned && learned.Remove(of) && learned.Count == 0) mind.LearnedOpinions = null;
        if (mind.OpinionCauses is { } causes && causes.Remove(of) && causes.Count == 0) mind.OpinionCauses = null;
    }
}
