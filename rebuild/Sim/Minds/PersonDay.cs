namespace Survival;

/// One member's day, as the dusk report tells it: the job and how it closed, the last need that held them from it, what they put
/// on the camp's pile and what they found. DiedOf: what killed them that day.
public sealed record PersonDay(AgentId Who, Job? Job, Stat? HeldFor, string? DiedOf, bool AtCamp, CampStores Brought = default, Finds? Found = null);
