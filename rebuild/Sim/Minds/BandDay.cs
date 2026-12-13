namespace Survival;

/// What a day came to: each member's, the camp pile at dawn and at dusk, and who died or slept badly in the night after.
public sealed record BandDay(long Began, IReadOnlyList<PersonDay> People, CampStores Before, CampStores After, IReadOnlyList<PersonDay>? Night = null,
    IReadOnlyList<AgentId>? SleptBadly = null);

/// A day set going: when it began, who was alive to be told it, the camp pile then, and the minute of the dusk report.
public sealed record BandDawn(long Began, IReadOnlyList<AgentId> Living, CampStores Before, long ReportMinute);

/// The food, fuel and water on a camp's pile, or that one person put there.
public readonly record struct CampStores(double FoodKcal, double FuelKg, double WaterL);
