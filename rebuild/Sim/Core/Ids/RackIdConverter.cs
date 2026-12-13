using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

sealed class RackIdConverter : JsonConverter<RackId>
{
    public override RackId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => new(r.GetInt32());
    public override void Write(Utf8JsonWriter w, RackId id, JsonSerializerOptions o) => w.WriteNumberValue(id.Value);
    public override RackId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        new(int.Parse(r.GetString() ?? throw new JsonException("RackId key is null")));
    public override void WriteAsPropertyName(Utf8JsonWriter w, RackId id, JsonSerializerOptions o) =>
        w.WritePropertyName(id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
