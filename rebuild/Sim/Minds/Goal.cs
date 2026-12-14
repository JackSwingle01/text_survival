using System.Text.Json.Serialization;

namespace Survival;

/// A stat's kind has the stat's number. Within a priority goals rank in the ladder's order of their kinds, Priorities.Ladder.
public enum GoalKind
{
    Warmth = Stat.Warmth,
    Water = Stat.Water,
    Food = Stat.Food,
    Rest = Stat.Rest,
    Dirty = Stat.Dirty,
    Health = Stat.Health,
    Company = Stat.Company,
    Store,
    Make,
    Explore,
    Upkeep,
    March,
    Kit,
}

public enum StoreKind { Water, Food, Fuel, Materials }

public enum How { Any, Hunting, Snares }

/// GLOSSARY: Goal. Kind, Store and Recipe say what; By asked it and For gets its takings; Amount is its satisfied line.
/// A stat's goal is its kind alone. Base: the tiles an explorer knew when asked, to count new ones.
public readonly record struct Goal(
    [property: JsonConverter(typeof(JsonStringEnumConverter<GoalKind>))] GoalKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), JsonConverter(typeof(JsonStringEnumConverter<StoreKind>))] StoreKind? Store = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Recipe = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AgentId? By = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TileId? For = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Amount = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault), JsonConverter(typeof(JsonStringEnumConverter<How>))] How How = How.Any,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Asked = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double Base = 0)
{
    public static readonly Goal Warmth = new(GoalKind.Warmth), Water = new(GoalKind.Water), Food = new(GoalKind.Food), Rest = new(GoalKind.Rest),
        Dirty = new(GoalKind.Dirty), Health = new(GoalKind.Health), Company = new(GoalKind.Company), Upkeep = new(GoalKind.Upkeep), March = new(GoalKind.March);

    /// A camp's own stores, kept by its people unasked.
    public static readonly Goal Kit = new(GoalKind.Kit), Make = new(GoalKind.Make), Explore = new(GoalKind.Explore);

    public static readonly Goal WaterStore = new(GoalKind.Store, StoreKind.Water), FoodStore = new(GoalKind.Store, StoreKind.Food),
        FuelStore = new(GoalKind.Store, StoreKind.Fuel);

    public override string ToString() => Kind == GoalKind.Store ? $"{Store}Store" : Kind.ToString();
}
