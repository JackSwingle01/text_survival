namespace Survival;

/// The decision in force (not saved): its minute, the stat its activity serves (null: none), the stats as ranked then, and
/// each stat at Need or worse it passed over, with its priority and why.
public sealed record Decision(long Minute, Stat? Serves, IReadOnlyList<(Stat Stat, Priority Priority)> Ranked,
    IReadOnlyDictionary<Stat, (Priority Priority, string Reason)> Dropped);
