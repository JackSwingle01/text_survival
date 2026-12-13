using System.Text.Json.Serialization;

namespace Survival;

/// Where it last saw one of its kind, and whether it has since looked there and found them gone.
public readonly record struct SeenLast(TileId Tile, Species Species, long Minute)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Gone { get; init; }
}
