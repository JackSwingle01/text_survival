using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// A grazer's food no person sees or forages: grass, ground growth and lichen; shrub, twigs, buds and leaves.
public enum Pasture { Grass, Shrub }

/// What a grazer eats off a forage pool and its grazing is kept by: an item of the pool, or a pasture field. One number,
/// fields negative so they sort first, so a compare on the grazing hot path is one int's; default names neither.
[JsonConverter(typeof(FodderConverter))]
public readonly record struct Fodder : IComparable<Fodder>
{
    readonly int code;

    Fodder(int code) => this.code = code;

    public static implicit operator Fodder(Resource item) => new((int)item + 1);
    public static implicit operator Fodder(Pasture field) => new(-(int)field - 1);

    public Resource? Item => code > 0 ? (Resource)(code - 1) : null;
    public Pasture? Field => code < 0 ? (Pasture)(-code - 1) : null;

    public int CompareTo(Fodder other) => code.CompareTo(other.code);

    public override string ToString() => Field is Pasture f ? FieldNames[f] : Item?.ToString() ?? "nothing";

    static readonly Dictionary<Pasture, string> FieldNames = Enum.GetValues<Pasture>().ToDictionary(f => f, f => f.ToString().ToLowerInvariant());

    static readonly Dictionary<string, Fodder> ByName = Enum.GetValues<Resource>().Select(r => (Fodder)r)
        .Concat(Enum.GetValues<Pasture>().Select(f => (Fodder)f)).ToDictionary(f => f.ToString(), StringComparer.Ordinal);

    public static Fodder Parse(string? name) => name != null && ByName.TryGetValue(name, out var f) ? f
        : throw new JsonException($"no fodder '{name}' (a pasture field, {string.Join(" or ", FieldNames.Values)}, or a resource's name)");
}
