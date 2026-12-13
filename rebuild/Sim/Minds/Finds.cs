namespace Survival;

/// What one person saw on ground they had never seen before: a tile of each kind of ground new to the band's list, the water
/// nearest camp, the kinds of herd, what hunts there by its prints or in sight, and whether a den.
public sealed record Finds(IReadOnlyList<(TileId Tile, Terrain Terrain)> Grounds, TileId? Water, IReadOnlyList<Species> Herds,
    IReadOnlyList<Species> Hunters, bool Den);
