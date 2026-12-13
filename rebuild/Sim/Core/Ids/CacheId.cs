using System.Text.Json.Serialization;

namespace Survival;

/// A cache (Caches): never reused (World.NextCacheId).
[JsonConverter(typeof(CacheIdConverter))]
public readonly record struct CacheId(int Value) : IComparable<CacheId>
{
    public int CompareTo(CacheId o) => Value.CompareTo(o.Value);
}
