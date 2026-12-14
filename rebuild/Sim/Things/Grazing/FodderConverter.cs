using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// A fodder by name, a field's in lower case: renaming a Pasture value changes saves, so it needs Save.MeaningChange.
sealed class FodderConverter : JsonConverter<Fodder>
{
    public override Fodder Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        r.TokenType == JsonTokenType.String ? Fodder.Parse(r.GetString()) : throw new JsonException($"a fodder is written as its name, not {r.TokenType}");

    public override void Write(Utf8JsonWriter w, Fodder f, JsonSerializerOptions o) => w.WriteStringValue(Named(f));

    public override Fodder ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Fodder.Parse(r.GetString());

    public override void WriteAsPropertyName(Utf8JsonWriter w, Fodder f, JsonSerializerOptions o) => w.WritePropertyName(Named(f));

    static string Named(Fodder f) => f.Item != null || f.Field != null ? f.ToString() : throw new JsonException("a fodder that names nothing");
}
