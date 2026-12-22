namespace Survival;

/// One member's day, as the dusk report tells it: their job, how far it has come toward its line or that it was Met, what
/// they put on the camp's pile and what they found. DiedOf: what killed them that day.
public sealed record PersonDay(AgentId Who, Goal? Job, (double Done, double Of)? Progress, bool Met, string? DiedOf, bool AtCamp, CampStores Brought = default,
    Finds? Found = null);
