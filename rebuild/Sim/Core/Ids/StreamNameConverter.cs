using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

sealed class StreamNameConverter : JsonConverter<StreamName>
{
    public override StreamName Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => new(r.GetString() ?? throw new JsonException("StreamName is null"));
    public override void Write(Utf8JsonWriter w, StreamName id, JsonSerializerOptions o) => w.WriteStringValue(id.Value);
    public override StreamName ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Read(ref r, t, o);
    public override void WriteAsPropertyName(Utf8JsonWriter w, StreamName id, JsonSerializerOptions o) => w.WritePropertyName(id.Value);
}
