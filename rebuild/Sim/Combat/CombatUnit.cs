using System.Text.Json.Serialization;

namespace Survival;

public sealed class CombatUnit
{
    public required AgentId Agent { get; init; }
    public required int Member { get; init; }
    /// 0 is team A, 1 is team B.
    public required int Team { get; init; }
    public Cell Position { get; set; }
    /// False once dead or fled. Team rosters never shrink, so the aftermath can see who fell.
    public bool InField { get; set; } = true;
    /// Read it through Combat.StateOf, which adds Down and Gone.
    public FighterState State { get; set; }
    /// 0-1: how near an unaware fighter is to knowing it is in a fight; once aware it stays at 1.
    public double AlertnessLevel { get; set; }
    /// The index in Encounter.Units of the fighter it faces.
    public int? Target { get; set; }
    /// Gone by running or breaking off: which way, and how many tiles on it ended up (100 m each, five at most).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Direction? FledHeading { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FledTiles { get; set; }
    /// Gone after a runner, not away from the fight.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool LeftChasing { get; set; }
    /// Run down this round: no defence, and no second flight, until the round ends.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool RunDown { get; set; }
    /// Whether it has turned to run in this fight: the chase instinct fires on the first time only.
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
    /// Kept only while a watcher is attached (Combat.Record).
    [JsonIgnore] internal CombatAction? RoundAction { get; set; }
    [JsonIgnore] internal int? RoundTarget { get; set; }
}
