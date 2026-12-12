namespace Survival;

/// One member's day, as the dusk report tells it: the duty and how it closed, the last need that held them from it, and the
/// food and fuel they put on the camp's pile. DiedOf: what killed them that day.
public sealed record PersonDay(AgentId Who, Duty? Duty, Stat? HeldFor, string? DiedOf, bool AtCamp, double FoodKcal = 0, double FuelKg = 0);
