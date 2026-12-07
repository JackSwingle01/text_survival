namespace Survival;

/// Its hunger is its body's calorie store (Fauna.Hunger), never stored apart from it.
public sealed record HerdMind : Mind
{
    public const long Never = -1_000_000;
    /// Where a denning animal (a predator) sleeps best: its rest source, and what people remember as its den. Null for the rest.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TileId? Den { get; set; }
    /// What its mind chose last (Decide), as watchers read it: lying up, grazing, feeding; a copy of its Doing's record.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Activity? Choice { get; set; }
    /// Grazing, and the steps taken while it grazes (Idle, Cohere): a bout ends on anything else (Decide).
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Grazing { get; set; }
    public long FledMinute { get; set; } = Never;
    /// Learned fear 0-1: scales boldness down, and a frightened pack will not hunt.
    public double Fear { get; set; }
    public long LastEncounterMinute { get; set; } = Never;
    public TileId? FleeFrom { get; set; }
    /// When it last ate (the observer shows it); hunger itself is its body's.
    public long LastFedMinute { get; set; }
    /// What it is seeing to (Fauna.Needs), kept until an interrupt.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Plan? Plan { get; set; }
    /// One step, to its source (null: nothing pays); its Route is popped as walked.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<PlanStep>? Steps { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<TileId>? Route { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Sensed>? Sightings { get; set; }
}
