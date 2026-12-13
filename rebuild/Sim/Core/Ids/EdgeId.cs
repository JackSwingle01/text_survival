using System.Text.Json.Serialization;

namespace Survival;

/// The unordered edge between two adjacent tiles: both directions of travel are one edge.
[JsonConverter(typeof(EdgeIdConverter))]
public readonly record struct EdgeId : IComparable<EdgeId>
{
    public int CompareTo(EdgeId o) => A.CompareTo(o.A) is int c && c != 0 ? c : B.CompareTo(o.B);
    public TileId A { get; }
    public TileId B { get; }
    public EdgeId(TileId a, TileId b) => (A, B) = MapGen.EdgeKey(a, b);
}
