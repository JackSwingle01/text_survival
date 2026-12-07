using System.Text.Json.Serialization;

namespace Survival;

/// A plan's goal (the stat, at the priority it was taken at), when it was made and its time limit (PlanRunner.TimeLimit).
public sealed record Plan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    long StartedMinute, int TimeLimitMinutes);

/// Eat, Drink and Rest: at a source the body takes as it is. Wait: nothing pays, so it stays until the step's time is up. Follow: an agent's company.
public enum StepVerb { Go, Pack, TopUp, Gather, PickUp, Butcher, Hunt, Fire, Explore, Flee, Eat, Drink, Rest, Wait, Follow }

/// Walk to At, then do the verb there. Index: a source's pool, carcass or resource. Done carrying CarryKg of what it
/// Fetches; DueMinute: its time limit. From: an explore hop's start. PerMinute: what the source was forecast to pay a minute,
/// then (Begun) what it paid on arrival. Follows: the agent a Follow step keeps with, At where that one is going.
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
    double PerMinute = 0,
    bool Begun = false,
    AgentId? Follows = null);

public sealed record FailedSource(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At, int Index, long Minute);
