namespace Survival;

/// One member's day, as the dusk report tells it: the duty and how it closed, the last need that held them from it.
public sealed record PersonDay(AgentId Who, Duty? Duty, Stat? HeldFor, bool Alive, bool AtCamp);
