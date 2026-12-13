namespace Survival;

/// What one agent thinks of another, -1 to 1: zero a stranger, below zero one who has wronged it (decision
/// 2026-12-06-opinion-replaces-familiarity). Only what it learned is stored; the start comes from the two species.
public static class Opinion
{
    /// A stranger of its own kind: welcome by a fire, short of the company line and of being worked for until earned.
    public const double SameKindOpinion = 0.2;
    public const double SeededOpinion = 0.5;
    public const int LookEveryMinutes = 10;
    public const int CausesKept = 4;
    /// A look apart keeps this much of what was learned: halved in about 30 days.
    const double FadeFactorPerLook = 0.99984;
    const double ForgottenLevel = 0.01;

    static double StartOf(Agent me, Species kind) => me.Species == kind ? SameKindOpinion : 0;

    public static double Of(Agent me, Agent other) => Of(me, other.Id, other.Species);

    public static double Of(Agent me, AgentId other, Species kind) => Math.Clamp(StartOf(me, kind) + Learned(me, other), -1, 1);

    public static bool Holds(Agent me, AgentId other) => me.Mind.LearnedOpinions?.ContainsKey(other) == true;

    static double Learned(Agent me, AgentId other) =>
        me.Mind.LearnedOpinions is { } learned && learned.TryGetValue(other, out var level) ? level : 0;

    public static void Set(Agent me, Agent other, double opinion)
    {
        if (other.Id == me.Id) throw new ArgumentException($"{me.Id} holds no opinion of itself");
        (me.Mind.LearnedOpinions ??= [])[other.Id] = Math.Clamp(opinion, -1, 1) - StartOf(me, other.Species);
    }

    /// What moved me's opinion of other, the latest last: at most CausesKept, gone with the opinion.
    public static IReadOnlyList<OpinionCauseSeen> CausesOf(Agent me, Agent other) =>
        me.Mind.OpinionCauses?.GetValueOrDefault(other.Id) ?? [];

    /// One row of OpinionWriters, once a minute for a pair: a cause already kept for that minute writes nothing.
    internal static void Write(Agent me, Agent other, OpinionRow row, long minute)
    {
        var seen = new OpinionCauseSeen(row.Cause, minute);
        if (CausesOf(me, other).Contains(seen)) return;
        double now = Of(me, other), next = row.After(now);
        if (next != now) Set(me, other, next);
        if (!row.Kept || me.Mind.LearnedOpinions?.ContainsKey(other.Id) != true) return;
        var causes = (me.Mind.OpinionCauses ??= []).TryGetValue(other.Id, out var list) ? list : me.Mind.OpinionCauses[other.Id] = [];
        causes.Add(seen);
        if (causes.Count > CausesKept) causes.RemoveAt(0);
    }

    internal static void Acquaint(World world, IReadOnlyList<AgentId> ids, double opinion = SeededOpinion)
    {
        foreach (var id in ids)
            foreach (var other in ids)
                if (other != id) Set(world.Agent(id), world.Agent(other), opinion);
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

    /// Its body seen: what it thought of them goes. Nothing else learns of a death: decision 2026-12-13-death-is-found.
    internal static void FoundDead(Agent me, AgentId dead) => Unlearn(me.Mind, dead);

    static void Unlearn(Mind mind, AgentId of)
    {
        if (mind.LearnedOpinions is { } learned && learned.Remove(of) && learned.Count == 0) mind.LearnedOpinions = null;
        if (mind.OpinionCauses is { } causes && causes.Remove(of) && causes.Count == 0) mind.OpinionCauses = null;
    }
}
