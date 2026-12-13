using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

sealed class CacheIdConverter : JsonConverter<CacheId>
{
    public override CacheId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => new(r.GetInt32());
    public override void Write(Utf8JsonWriter w, CacheId id, JsonSerializerOptions o) => w.WriteNumberValue(id.Value);
    public override CacheId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        new(int.Parse(r.GetString() ?? throw new JsonException("CacheId key is null")));
    public override void WriteAsPropertyName(Utf8JsonWriter w, CacheId id, JsonSerializerOptions o) =>
        w.WritePropertyName(id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
