using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// TileId keys World.Tiles, so it serializes as "x,y" everywhere, key or value.
sealed class TileIdConverter : JsonConverter<TileId>
{
    public override TileId Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void Write(Utf8JsonWriter w, TileId id, JsonSerializerOptions o) => w.WriteStringValue(Format(id));
    public override TileId ReadAsPropertyName(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => Parse(r.GetString());
    public override void WriteAsPropertyName(Utf8JsonWriter w, TileId id, JsonSerializerOptions o) => w.WritePropertyName(Format(id));
    internal static string Format(TileId id) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{id.X},{id.Y}");
    internal static TileId Parse(string? s)
    {
        var parts = (s ?? throw new JsonException("TileId is null")).Split(',');
        if (parts.Length != 2) throw new JsonException($"TileId '{s}' is not x,y");
        return new(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
    }
}
