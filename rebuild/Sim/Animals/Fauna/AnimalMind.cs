namespace Survival;

/// Its hunger is its body's calorie store (Fauna.Hunger), never stored apart from it.
public sealed record AnimalMind : Mind
{
    public const long Never = -1_000_000;

    public override bool KeepsWith(Agent me, Agent other) => Fauna.IsKin(me, other);
    /// Where a denning animal (a predator) sleeps best: its rest source, and what people remember as its den. Null for the rest.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TileId? Den { get; set; }
    /// What its mind chose last (Decide), as watchers read it: lying up, grazing, feeding; a copy of its Doing's record.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Activity? Choice { get; set; }
    public long FledMinute { get; set; } = Never;
    /// Learned fear 0-1: scales boldness down, and a frightened pack will not hunt.
    public double Fear { get; set; }
    public long LastEncounterMinute { get; set; } = Never;
    /// When it last ate (the observer shows it); hunger itself is its body's.
    public long LastFedMinute { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Sensed>? Sightings { get; set; }
    /// The verbs offered it while it decides (Fauna.Offered), never kept past the decision.
    [System.Text.Json.Serialization.JsonIgnore]
    internal Here? Offered { get; set; }
}
