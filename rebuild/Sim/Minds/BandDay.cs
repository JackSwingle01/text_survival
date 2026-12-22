namespace Survival;

/// What a day came to: each member's, the camp pile at dawn and at dusk, and who died or slept lightly in the night after.
public sealed record BandDay(long Began, IReadOnlyList<PersonDay> People, CampStores Before, CampStores After, IReadOnlyList<PersonDay>? Night = null,
    IReadOnlyList<AgentId>? SleptLightly = null);

/// A day set going: when it began, who was alive, the camp pile, the report's minute, the tiles Seen, Grounds and jobs then.
public sealed record BandDawn(long Began, IReadOnlyList<AgentId> Living, CampStores Before, long ReportMinute,
    IReadOnlyDictionary<AgentId, IReadOnlySet<TileId>> Seen, IReadOnlySet<Terrain> Grounds, IReadOnlyDictionary<AgentId, Goal> Asked);

/// The food, fuel and water on a camp's pile, or that one person put there.
public readonly record struct CampStores(double FoodKcal, double FuelKg, double WaterL);
