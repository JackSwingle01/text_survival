namespace Survival;

/// One section of what is offered (Verbs.At): each verb's refusal, and then its forecasts, are worked out when first read,
/// so a mind after one act pays for that one, and a page reading them all pays for them all.
public sealed class Offers : IReadOnlyList<Verb>
{
    readonly World? world;
    readonly Agent? agent;
    readonly IReadOnlyList<(string Label, Activity Activity, int Minutes)> offered;
    readonly Verb?[] made;
    readonly Refusal?[] refusals;
    readonly bool[] refused;

    internal Offers(World world, Agent agent, IReadOnlyList<(string Label, Activity Activity, int Minutes)> offered)
    {
        (this.world, this.agent, this.offered) = (world, agent, offered);
        made = new Verb?[offered.Count];
        refusals = new Refusal?[offered.Count];
        refused = new bool[offered.Count];
    }

    /// Verbs already worked out (a fight's moves).
    internal Offers(IReadOnlyList<Verb> verbs)
    {
        offered = [.. verbs.Select(v => (v.Label, v.Activity, v.Minutes))];
        made = [.. verbs];
        refusals = new Refusal?[verbs.Count];
        refused = new bool[verbs.Count];
    }

    public int Count => offered.Count;

    public Verb this[int i] => made[i] ??=
        Activities.Of(offered[i].Activity).Offers(world!, agent!, new Verb(offered[i].Label, offered[i].Activity, offered[i].Minutes, RefusalAt(i)));

    Refusal? RefusalAt(int i)
    {
        if (made[i] is { } v) return v.Refused;
        if (!refused[i]) (refusals[i], refused[i]) = (Sim.Refusal(world!, offered[i].Activity), true);
        return refusals[i];
    }

    /// The first verb whose act matches, read alone; null where none is offered.
    public Verb? First(Func<Activity, bool> which) => IndexOf(which) is int i ? this[i] : null;

    /// The first matching act and its refusal, without its forecasts: what a mind takes.
    public (Activity Activity, Refusal? Refused)? Pick(Func<Activity, bool> which) =>
        IndexOf(which) is int i ? (offered[i].Activity, RefusalAt(i)) : null;

    int? IndexOf(Func<Activity, bool> which)
    {
        for (int i = 0; i < offered.Count; i++)
            if (which(offered[i].Activity)) return i;
        return null;
    }

    public IEnumerator<Verb> GetEnumerator()
    {
        for (int i = 0; i < offered.Count; i++) yield return this[i];
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
