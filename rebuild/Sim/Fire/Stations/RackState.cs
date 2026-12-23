namespace Survival;

/// Never wears, never removed.
public sealed class RackState
{
    public required TileId Tile { get; init; }
    public StationState Work { get; init; } = new();
}
