using System.Text.Json.Serialization;

namespace Survival;

/// A plan's goal (the stat, at the priority it was taken at), when it was made and its time limit (PlanRunner.TimeLimit).
public sealed record Plan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    long StartedMinute, int TimeLimitMinutes);

public enum StepVerb { Go, Pack, TopUp, Gather, PickUp, Butcher, Hunt, Fire, Explore, Flee }

/// Walk to At, then do the verb there. Index: a source's pool, carcass or resource. Done carrying CarryKg of what it
/// Fetches; DueMinute: its time limit. From: an explore hop's start, so the next goes on ahead.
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
    TileId? From = null);

public sealed record FailedSource(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At, int Index, long Minute);
