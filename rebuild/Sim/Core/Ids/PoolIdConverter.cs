using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// PoolId keys Memory.SearchHours, so it serializes as "x,y#i".
sealed class PoolIdConverter : JsonConverter<PoolId>
{
    public override PoolId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void Write(Utf8JsonWriter w, PoolId id, JsonSerializerOptions o) => w.WriteStringValue(id.ToString());
    public override PoolId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void WriteAsPropertyName(Utf8JsonWriter w, PoolId id, JsonSerializerOptions o) => w.WritePropertyName(id.ToString());
    static PoolId Parse(string? s)
    {
        var parts = (s ?? throw new JsonException("PoolId is null")).Split('#');
        if (parts.Length != 2) throw new JsonException($"PoolId '{s}' is not x,y#i");
        return new(TileIdConverter.Parse(parts[0]), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
    }
}
