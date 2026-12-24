using System.Text.Json.Serialization;

namespace Survival;

public sealed class CacheState
{
    public required TileId Tile { get; init; }
    public required CacheKind Kind { get; init; }
    public Inventory Contents { get; init; } = new();
    /// Broken into by an animal: it lets everyone in until a person repairs it. Damage, so stored.
    public bool TornOpen { get; set; }
    public int BreakInMinutesSpent { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? Cause { get; init; }
}
