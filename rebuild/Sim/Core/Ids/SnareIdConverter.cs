using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

sealed class SnareIdConverter : JsonConverter<SnareId>
{
    public override SnareId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => new(r.GetInt32());
    public override void Write(Utf8JsonWriter w, SnareId id, JsonSerializerOptions o) => w.WriteNumberValue(id.Value);
    public override SnareId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        new(int.Parse(r.GetString() ?? throw new JsonException("SnareId key is null")));
    public override void WriteAsPropertyName(Utf8JsonWriter w, SnareId id, JsonSerializerOptions o) =>
        w.WritePropertyName(id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
