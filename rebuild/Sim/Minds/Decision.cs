namespace Survival;

/// The decision in force (not saved): its minute, the goal its activity serves (null: none), the goals as ranked then, and
/// each goal at Need or worse it passed over, with its priority and why.
public sealed record Decision(long Minute, Goal? Serves, IReadOnlyList<(Goal Goal, Priority Priority)> Ranked,
    IReadOnlyDictionary<Goal, (Priority Priority, string Reason)> Dropped);
