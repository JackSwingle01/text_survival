using System.Text.Json.Serialization;

namespace Survival;

[JsonConverter(typeof(TileIdConverter))]
public readonly record struct TileId(int X, int Y) : IComparable<TileId>
{
    // x-major, then y; field by field, since a tuple compare goes through the generic comparers.
    public int CompareTo(TileId o) => X != o.X ? (X < o.X ? -1 : 1) : Y < o.Y ? -1 : Y > o.Y ? 1 : 0;
}
