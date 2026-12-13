using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// EdgeId keys World.Trails, so it serializes as "x,y|x,y".
sealed class EdgeIdConverter : JsonConverter<EdgeId>
{
    public override EdgeId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void Write(Utf8JsonWriter w, EdgeId id, JsonSerializerOptions o) => w.WriteStringValue(Format(id));
    public override EdgeId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void WriteAsPropertyName(Utf8JsonWriter w, EdgeId id, JsonSerializerOptions o) => w.WritePropertyName(Format(id));
    static string Format(EdgeId id) => $"{TileIdConverter.Format(id.A)}|{TileIdConverter.Format(id.B)}";
    static EdgeId Parse(string? s)
    {
        var parts = (s ?? throw new JsonException("EdgeId is null")).Split('|');
        if (parts.Length != 2) throw new JsonException($"EdgeId '{s}' is not x,y|x,y");
        return new(TileIdConverter.Parse(parts[0]), TileIdConverter.Parse(parts[1]));
    }
}
