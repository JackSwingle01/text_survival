using System.Text.Json.Serialization;

namespace Survival;

/// Its goal: the stat, at the priority it was taken at. An animal's plan has no time limit (null).
public sealed record Plan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    long StartedMinute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? TimeLimitMinutes = null);

/// Pack: the trip kit and its water, leaving camp. TopUp: a pile on the way home. Eat: what an animal eats is chosen on arrival.
public enum StepVerb { Go, Pack, TopUp, Gather, PickUp, Butcher, Hunt, Fire, Explore, Flee, Eat, Drink, Rest, Follow }

/// Walk to At, then do the verb there; done carrying CarryKg of what it Fetches. PerMinute: an animal's source as forecast, against which it thins.
public sealed record PlanStep(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At,
    long DueMinute = long.MaxValue,
    int Index = 0,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ForageFocus>))] ForageFocus Focus = ForageFocus.General,
    double Kg = 0,
    int WorkMinutes = 0,
    double? CarryKg = null,
    IReadOnlyList<Resource>? Fetches = null,
    IReadOnlyList<Resource>? Keep = null,
    TileId? From = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double PerMinute = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AgentId? Follows = null);

public sealed record FailedSource(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At, int Index, long Minute);
