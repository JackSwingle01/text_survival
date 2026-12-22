namespace Survival;

/// The decision in force (not saved): its minute, the goal its activity serves (null: none) and the goals as ranked then.
/// What it passed over is saved, as Mind.PassedOver.
public sealed record Decision(long Minute, Goal? Serves, IReadOnlyList<(Goal Goal, Priority Priority)> Ranked);

/// A goal at Need or worse the last decision passed over, with its priority and why. Saved: the same again at the next is no news to tell.
public readonly record struct PassedOver(Goal Goal, Priority Priority, string Reason);
