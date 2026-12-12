using System.Text.Json.Serialization;

namespace Survival;

public sealed class CombatUnit
{
    public required AgentId Agent { get; init; }
    public required int Member { get; init; }
    public required int Team { get; init; }
    public Cell Position { get; set; }
    public bool InField { get; set; } = true;
    /// Read it through Combat.StateOf, which adds Down and Gone.
    public FighterState State { get; set; }
    public double AlertnessLevel { get; set; }
    public int? Target { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Direction? FledHeading { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FledTiles { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool LeftChasing { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RunDown { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool HasRun { get; set; }
    [JsonIgnore]
    public Awareness Awareness => State switch
    {
        FighterState.Unaware => Awareness.Unaware,
        FighterState.Wary => Awareness.Alert,
        FighterState.Pressing or FighterState.Standoff or FighterState.GivingGround or FighterState.Fleeing or FighterState.Gone or FighterState.Down => Awareness.Engaged,
    };
    public double DetectionFactor { get; set; } = 1.0;
    public double BoldnessDelta { get; set; }
    public Gear? Weapon { get; set; }
    public double SignalDelta { get; set; }
    public long SignalExpiresMinute { get; set; }
    public long? LastSignalMinute { get; set; }
    /// Fled, and since gone into another fight (Combat.Admit): nothing here reads its body again. It stays
    /// listed so Fight.Target indexes keep pointing at the same units.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Released { get; set; }
    [JsonIgnore] internal CombatAction? RoundAction { get; set; }
    [JsonIgnore] internal int? RoundTarget { get; set; }
}
