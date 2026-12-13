using System.Text.Json.Serialization;

namespace Survival;

/// Something at a named place. Chance is the odds generation puts it on a given tile;
/// RevealAtHours 0 is in plain sight, otherwise search hours.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization)]
[JsonDerivedType(typeof(SiteForage), "forage")]
[JsonDerivedType(typeof(SiteTrees), "trees")]
[JsonDerivedType(typeof(SiteStock), "stock")]
[JsonDerivedType(typeof(SiteWater), "water")]
[JsonDerivedType(typeof(SiteSmallGame), "smallGame")]
[JsonDerivedType(typeof(SiteShelter), "shelter")]
[JsonDerivedType(typeof(SiteCache), "cache")]
[JsonDerivedType(typeof(SiteFind), "find")]
[JsonDerivedType(typeof(SiteEvent), "event")]
public abstract record SiteFeature
{
    public double Chance { get; init; } = 1;
    public double RevealAtHours { get; init; }
}

public sealed record SiteForage(double Density, IReadOnlyList<ForageItem> Items) : SiteFeature;
public sealed record SiteTrees(string Name, double MinutesToFell, Resource? Wood = null, int? Trees = null, double RespawnHoursPerTree = 168) : SiteFeature;
/// Harvest takes Items one cycle at a time; Salvage rolls a Loot table once, when generated. Verb: what working it is
/// called (discoveries.json's header has the rule). Stagnant: as a find's, its water is still.
public sealed record SiteStock(string Name, StockKind Work, int Minutes, IReadOnlyList<SiteStockItem>? Items = null,
    string? Loot = null, string? Description = null, string? Verb = null, bool Stagnant = false) : SiteFeature;
/// UnitsMax: units drawn in [Units, UnitsMax] when generated. RequiresTool: only someone carrying it works this item.
public sealed record SiteStockItem(Resource Resource, int Units, double KgPerUnit, double RespawnHoursPerUnit, int? UnitsMax = null, ToolType? RequiresTool = null);

/// Weight: its share of the mix, against the others'.
public sealed record SmallGameEntry(Species Animal, double Weight);
/// Replaces its tile's small-game density and mix (terrain.json smallGame; SmallGame.Ground).
public sealed record SiteSmallGame(double Density, IReadOnlyList<SmallGameEntry> Animals) : SiteFeature;
/// A found cache of its kind (shelters.json caches), placed by Caches when the world is made.
public sealed record SiteCache(string Name, CacheKind Cache) : SiteFeature;
public sealed record SiteEvent(string Event) : SiteFeature;
public sealed record SiteFind(string Find) : SiteFeature;
/// What it gives now and the most it can be improved to; a cap left out is the kind's (shelters.json kinds). Placed by Shelters.
public sealed record SiteShelter(string Name, ShelterKind Type, double Insulation, double Overhead, double Wind,
    double? InsulationCap = null, double? OverheadCap = null, double? WindCap = null) : SiteFeature;
