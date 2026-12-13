using System.Text.Json.Serialization;

namespace Survival;

[JsonConverter(typeof(FireIdConverter))]
public readonly record struct FireId(int Value) : IComparable<FireId>
{
    public int CompareTo(FireId o) => Value.CompareTo(o.Value);
}
