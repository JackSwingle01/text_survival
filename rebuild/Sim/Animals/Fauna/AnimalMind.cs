namespace Survival;

/// Its hunger is its body's calorie store (Fauna.Hunger), never stored apart from it.
public sealed record AnimalMind : Mind
{
    public const long Never = -1_000_000;

    public override bool KeepsWith(Agent me, Agent other) => Fauna.IsKin(me, other);
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TileId? Den { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Activity? Choice { get; set; }
    public long FledMinute { get; set; } = Never;
    /// Learned fear 0-1: scales boldness down, and a frightened pack will not hunt.
    public double Fear { get; set; }
    public long LastEncounterMinute { get; set; } = Never;
    public long LastFedMinute { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Sensed>? Sightings { get; set; }
}
