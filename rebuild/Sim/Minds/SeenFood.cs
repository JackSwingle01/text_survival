using System.Text.Json.Serialization;

namespace Survival;

/// Food a native memory knows of, from the minute it noticed it: a carcass (Carcass), a cache (Cache), else a pile.
public sealed record SeenFood(TileId Tile, long Minute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Carcass = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CacheId? Cache = null);
