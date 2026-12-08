namespace Survival;

/// The decision in force (not saved): its minute, the stat its activity serves (null: none), and the stats as ranked then.
public sealed record Decision(long Minute, Stat? Serves, IReadOnlyList<(Stat Stat, Priority Priority)> Ranked);
