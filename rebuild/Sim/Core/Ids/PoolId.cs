using System.Text.Json.Serialization;

namespace Survival;

[JsonConverter(typeof(PoolIdConverter))]
public readonly record struct PoolId(TileId Tile, int Index) : IComparable<PoolId>
{
    public int CompareTo(PoolId o) => Tile.CompareTo(o.Tile) is int c && c != 0 ? c : Index.CompareTo(o.Index);
    public override string ToString() => $"{TileIdConverter.Format(Tile)}#{Index}";
}
