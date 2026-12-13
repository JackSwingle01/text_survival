using System.Text.Json.Serialization;

namespace Survival;

/// A set snare (Snares): never reused (World.NextSnareId).
[JsonConverter(typeof(SnareIdConverter))]
public readonly record struct SnareId(int Value) : IComparable<SnareId>
{
    public int CompareTo(SnareId o) => Value.CompareTo(o.Value);
}
