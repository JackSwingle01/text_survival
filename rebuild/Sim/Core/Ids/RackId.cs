using System.Text.Json.Serialization;

namespace Survival;

/// A curing rack (Stations): never reused (World.NextRackId).
[JsonConverter(typeof(RackIdConverter))]
public readonly record struct RackId(int Value) : IComparable<RackId>
{
    public int CompareTo(RackId o) => Value.CompareTo(o.Value);
}
