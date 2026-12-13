using System.Text.Json.Serialization;

namespace Survival;

/// A plan's goal at the priority it was taken at, when it was made and its time limit (PlanRunner.TimeLimit).
public sealed record Plan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Goal>))] Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    long StartedMinute, int TimeLimitMinutes);

public enum StepVerb { Go, Pack, TopUp, Gather, PickUp, Butcher, Hunt, Fire, Explore, Flee, Eat, Drink, Rest, Wait, Follow, MakeRoom, Stanch, InHand, Work }

/// Walk to At, then do the verb there, done carrying CarryKg of what it Fetches; Work is the plan's goal worked where it stands,
/// by whatever its planner does there. PerMinute: the source's forecast, then (Begun)
/// what it paid on arrival. Follows: who a Follow step keeps with, At where they are going.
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
    IReadOnlyList<Resource>? Keeps = null,
    TileId? From = null,
    double PerMinute = 0,
    bool Begun = false,
    AgentId? Follows = null);

public sealed record FailedSource(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At, int Index, long Minute);
