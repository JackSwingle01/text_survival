using System.Text.Json.Serialization;

namespace Survival;

/// Something on a tile that work draws from. Generated from the seed and the tile, never saved: only what has
/// been drawn from is a delta, in TileState.Pools.
public abstract record PoolDef(string Name);

public sealed record ForagePool(string Name, double Density, IReadOnlyList<ForageItem> Items, PastureShares Pasture = default) : PoolDef(Name);
public sealed record ForageTable(PastureShares Pasture, IReadOnlyList<ForageItem> Items);
public sealed record ForageItem(Resource Resource, double Abundance, double MinKg, double MaxKg);

public sealed record TreePool(string Name, Resource? Wood, double MinutesToFell, int? Trees = null, double RespawnHoursPerTree = 168) : PoolDef(Name);

/// Each MinutesPerUnit cycle yields one unit of every item still there; salvage and details are one
/// cycle holding everything. Stings and DormantInIceSeason: discoveries.json's header. Stagnant: the water it gives while its water is not ice is Stagnant. ShutByIce: Pools.IsShut.
public sealed record StockPool(
    string Name, string Verb, StockKind Kind, int MinutesPerUnit, IReadOnlyList<StockItem> Items, double RevealAtHours,
    double PlacementHeightM = 0.6, IReadOnlyList<Gear>? Gear = null, IReadOnlyList<string>? Found = null, StockLook? Frozen = null,
    Stings? Stings = null, bool DormantInIceSeason = false, bool Stagnant = false, bool ShutByIce = false) : PoolDef(Name);
public sealed record Stings(string By, IReadOnlyList<Accident> Hits);
public sealed record StockLook(string Name, string Verb, IReadOnlyList<string>? Found);
/// PieceKgs: a salvage's or a pile's pieces as rolled, one unit of them all; null for a harvest, whose unit is a piece.
/// RequiresTool: only someone carrying it works this item; the rest come by hand.
public sealed record StockItem(Resource Resource, int Units, double KgPerUnit, double RespawnHoursPerUnit = 0, IReadOnlyList<double>? PieceKgs = null,
    ToolType? RequiresTool = null)
{
    public bool Equals(StockItem? other) => other is not null && Resource == other.Resource && Units == other.Units && KgPerUnit == other.KgPerUnit
        && RespawnHoursPerUnit == other.RespawnHoursPerUnit && (PieceKgs ?? []).SequenceEqual(other.PieceKgs ?? []) && RequiresTool == other.RequiresTool;

    public override int GetHashCode() => HashCode.Combine(Resource, Units, KgPerUnit, RespawnHoursPerUnit, RequiresTool);
}

/// A natural shelter, nothing to gather: finding it puts the shelter on the tile.
public sealed record ShelterFind(ShelterDef Shelter, double RevealAtHours, double PlacementHeightM = 2.0, IReadOnlyList<string>? Found = null) : PoolDef(Shelter.Name);

/// A dead animal, nothing to gather from the pool itself: finding it lays the carcass on the tile, dead of what could
/// have killed it there, as FoundCarcasses draws it. EatenPct: the share of its meat a killer ate, if one killed it.
public sealed record CarcassFind(string Name, Species Animal, double EatenPct, double RevealAtHours, IReadOnlyList<string>? Found = null,
    double PlacementHeightM = 0.4, bool Frozen = false) : PoolDef(Name);

/// Something somebody hid: finding it puts what it holds on the tile as a pile.
public sealed record PileFind(string Name, IReadOnlyList<StockItem> Items, IReadOnlyList<Gear> Gear, double RevealAtHours, IReadOnlyList<string>? Found = null,
    double PlacementHeightM = 0.3) : PoolDef(Name);

/// A small-game hotspot, nothing to gather: its tile's small game is DensityFactor as dense, found or not.
public sealed record SmallGameFind(string Name, double DensityFactor, double RevealAtHours, IReadOnlyList<string>? Found = null,
    double PlacementHeightM = 0.2) : PoolDef(Name);

/// A den, nothing to gather: SmallGameDens raids it for one of the tile's small game of the kinds in Animals.
public sealed record SmallGameDen(string Name, IReadOnlyList<Species> Animals, double RevealAtHours, IReadOnlyList<string>? Found = null,
    double PlacementHeightM = 0.3) : PoolDef(Name);

/// How a stock is worked. A harvest takes no impairment check, bad legs slow a salvage, and a detail is a light look.
public enum StockKind { Harvest, Salvage, Detail }

/// What a discovery or detail makes, as read from Content/discoveries.json.
/// Loot: a salvage's or a pile's contents as a loot table, in place of Items. Found: the lines read on finding it.
/// Outcomes: what a salvage or a pile may turn out to hold, one drawn by weight, in place of Loot.
public sealed record FindDef(string Name, StockKind? Work = null, int Minutes = 0, IReadOnlyList<FindItem>? Items = null,
    ShelterKind? Shelter = null, double? Insulation = null, double InsulationSpread = 0, double? Overhead = null, double OverheadSpread = 0,
    double? Wind = null, double WindSpread = 0, double? InsulationCap = null, double? OverheadCap = null, double? WindCap = null,
    string? Loot = null, CarcassRow? Carcass = null, bool Pile = false, IReadOnlyList<string>? Found = null,
    IReadOnlyList<FindOutcome>? Outcomes = null, double? SmallGameFactor = null, string? Verb = null, StockLook? Frozen = null,
    Stings? Stings = null, bool DormantInIceSeason = false, double? PlacementHeightM = null,
    IReadOnlyList<Species>? Den = null, bool Stagnant = false);

/// One way a find can turn out: its loot tables rolled together, none meaning nothing there, each scaled by Scale in
/// kilos and in how many it picks, told by Line after the find's found line.
public sealed record FindOutcome(double Weight, string Line, IReadOnlyList<string> Loot, double Scale = 1);

public sealed record CarcassRow(IReadOnlyList<double> EatenPct, IReadOnlyList<AnimalWeight>? Animals = null, bool Frozen = false, bool SmallGame = false);
public sealed record AnimalWeight(Species Animal, double Weight);

/// One item of a find, rolled in order. Only a harvest's items state RespawnHoursPerUnit; 0 never regrows.
/// Exactly one of Resource, AnyOf, Gear or Shuffle. Every AnyOf of the find shares one draw, made after every count;
/// a Shuffle takes Take to TakeMax of its items, shuffled first.
public sealed record FindItem(Resource? Resource = null, IReadOnlyList<Resource>? AnyOf = null, string? Gear = null,
    IReadOnlyList<FindItem>? Shuffle = null, int Take = 0, int? TakeMax = null, double Chance = 1,
    int Units = 1, int? UnitsMax = null, double KgPerUnit = 0, double? KgPerUnitMax = null, double? RespawnHoursPerUnit = null,
    ToolType? RequiresTool = null);

/// One entry of a discovery draw: a find, or a place WaitsFor holds for a system not built yet.
public sealed record DiscoveryDraw(double SpawnChance, double ExpectedHours, string? Find = null, string? WaitsFor = null);

/// A find no map has fewer than AtLeast of: what the cave draws left short is dealt onto bare cave floors, found after about ExpectedHours of searching.
public sealed record DealtFind(string Find, int AtLeast, double ExpectedHours);

public sealed record DiscoveryTables(IReadOnlyDictionary<string, FindDef> Finds, IReadOnlyDictionary<string, FindDef> Details,
    IReadOnlyDictionary<Terrain, IReadOnlyList<DiscoveryDraw>> Terrains, IReadOnlyList<DiscoveryDraw> Cave, IReadOnlyList<DealtFind> CavePerMap,
    IReadOnlyDictionary<Terrain, IReadOnlyList<string>> DetailDraws, IReadOnlyList<string> ExamineOnly);

/// What drawing from a pool has changed. Only pools something has worked are stored.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(ForageState), "forage")]
[JsonDerivedType(typeof(TreeState), "trees")]
[JsonDerivedType(typeof(StockState), "stock")]
[JsonDerivedType(typeof(LaidState), "laid")]
[JsonDerivedType(typeof(DenState), "den")]
public abstract class PoolState;

public sealed class ForageState : PoolState
{
    public double HoursForaged { get; set; }
    public long LastForagedMinute { get; set; }
    /// Grazing per item or pasture field: level 0-1 as of Minute, regrowing linearly after. Sorted, as DropRegrown drops records.
    public SortedList<Fodder, Grazing> Grazed { get; init; } = [];
}
public readonly record struct Grazing(double Level, long Minute);

/// A stand's chopping, and the tree that lies felled on it: its trunk is the firewood still to cut, worked over as many trips as it takes.
public sealed class TreeState : PoolState
{
    public double MinutesWorked { get; set; }
    public int Felled { get; set; }
    /// When a limited stand was last cut to nothing.
    public long ClearedMinute { get; set; }
    /// The felled tree's firewood still to cut, piece by piece, and how many pieces it held, which times each cut.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<double>? Trunk { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Resource? TrunkWood { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TrunkPieces { get; set; }
}

/// A carcass or pile find whose contents are on the tile: whoever finds it next finds what is left of them.
public sealed class LaidState : PoolState;

public sealed class StockState : PoolState
{
    /// Units left per item as of LastTakenMinute, and when each was last taken, which regrowth counts from.
    public required int[] Units { get; init; }
    public required long[] LastTakenMinute { get; init; }
    public double MinutesWorked { get; set; }
    public bool GearTaken { get; set; }
}

public static class Pools
{
    /// Four weeks, on the slow clock.
    public const double ForageRespawnHours = 672 / SlowClock.Factor;
    static double RegrowMinutes(double calendarHours) => calendarHours * 60 / SlowClock.Factor;
    const double MaxRevealFactor = 10.0;

    /// Generation is a pure function of the seed and the tile. In index order; cached, never saved.
    public static IReadOnlyList<PoolDef> At(World world, TileId tile)
    {
        world.PoolCache ??= [];
        if (!world.PoolCache.TryGetValue(tile, out var pools))
            world.PoolCache[tile] = pools = Generate(world.Seed, Map.Of(world), tile);
        return pools;
    }

    public static PoolDef Def(World world, PoolId id)
    {
        var pools = At(world, id.Tile);
        return id.Index >= 0 && id.Index < pools.Count ? pools[id.Index] : throw new KeyNotFoundException($"No pool {id}");
    }

    internal static IReadOnlyList<PoolDef> Generate(int seed, GeneratedMap m, TileId tile)
    {
        var (pools, rng) = Drawn(seed, m, tile);
        // Last, so a dealt find moves none of the tile's other draws.
        foreach (var dealt in DealtFinds(seed, m).GetValueOrDefault(tile) ?? [])
            pools.Add(Hidden(Make(Finds.Finds[dealt.Find], rng!, 0), RevealAt(rng!, dealt.ExpectedHours))!);
        return pools;
    }

    /// The cavePerMap finds the map's own draws left it short of, each on a cave floor with no site, on a stream
    /// of its own. Worked out once per map, from every cave tile's draws.
    static IReadOnlyDictionary<TileId, IReadOnlyList<DealtFind>> DealtFinds(int seed, GeneratedMap m)
    {
        if (m.DealtFinds is { } known) return known;
        var dealt = new Dictionary<TileId, IReadOnlyList<DealtFind>>();
        if (Finds.CavePerMap.Count > 0)
        {
            var caves = new List<TileId>();
            for (int x = 0; x < m.Width; x++)
                for (int y = 0; y < m.Height; y++)
                    if (m.CaveAt(new(x, y)) != Cave.None) caves.Add(new(x, y));
            var drawn = caves.SelectMany(t => Drawn(seed, m, t).Pools).Select(p => p.Name).ToList();
            foreach (var find in Finds.CavePerMap)
            {
                var rng = Rng.ForSystem(seed, $"per map {find.Find}");
                var free = caves.Where(t => m.CaveAt(t) == Cave.Floor && m.SiteAt(t) == null && !dealt.ContainsKey(t)).ToList();
                for (int have = drawn.Count(n => n == Finds.Finds[find.Find].Name); have < find.AtLeast && free.Count > 0; have++)
                {
                    int at = rng.NextInt(free.Count);
                    dealt[free[at]] = [find];
                    free.RemoveAt(at);
                }
            }
        }
        return m.DealtFinds = dealt;
    }

    static (List<PoolDef> Pools, Rng? Rng) Drawn(int seed, GeneratedMap m, TileId tile)
    {
        var pools = new List<PoolDef>();
        if (!m.InBounds(tile) || !m.TerrainAt(tile).IsPassable()) return (pools, null);
        var rng = Rng.ForSystem(seed, $"pools {TileIdConverter.Format(tile)}");
        var terrain = m.TerrainAt(tile);

        if (tile == m.Camp)
        {
            pools.Add(Pool(0.38, MixedForestTable));
            return (pools, rng);
        }
        // Open-land sites also keep the terrain's hidden finds, and cave sites the passage's, skipping what the site has.
        if (m.SiteAt(tile) is LocationDef site)
        {
            pools.AddRange(SitePools(Map.SiteFeatures(seed, m, tile), GroundOf(m, tile).Pasture, rng));
            if (site.Placement == Placement.Named) pools.AddRange(Discoveries(terrain, rng, SmallGameAnimals));
            else if (site.Placement == Placement.Cave)
                pools.AddRange(CaveDiscoveries(rng).Where(d => pools.All(p => p.Name != d.Name) && site.All.OfType<SiteShelter>().All(s => s.Name != d.Name)));
            if (site.Placement == Placement.Named && !pools.OfType<TreePool>().Any() && terrain.Row().Trees is TreeRow forest)
                pools.Add(new TreePool(forest.Name, null, forest.MinutesToFell));
            return (pools, rng);
        }
        if (m.CaveAt(tile) != Cave.None)
        {
            var forage = m.CaveAt(tile).Row().Forage;
            pools.Add(Pool(forage.Density, ForageTables[forage.Table]));
            pools.AddRange(CaveDiscoveries(rng));
            return (pools, rng);
        }
        pools.Add(TerrainForage(terrain, rng));
        if (terrain.Row().Trees is TreeRow trees) pools.Add(new TreePool(trees.Name, null, trees.MinutesToFell));
        pools.AddRange(Details(terrain, rng));
        pools.AddRange(Discoveries(terrain, rng, SmallGameAnimals));
        // A lake, drawn as a site's water is: last, so the draws before it and saved pools' indices stay as they were.
        if (terrain == Terrain.Water) pools.Add(Lake);
        return (pools, rng);

        IReadOnlyList<SmallGameEntry>? SmallGameAnimals() => SmallGame.BaseAt(seed, m, tile)?.Animals;
    }

    static StockPool WaterToDraw(string name, double revealAtHours) =>
        new(name, "Draw water", StockKind.Harvest, 1, [new StockItem(Resource.Water, 100, 1.0, 0.1)], revealAtHours);

    static readonly StockPool Lake = WaterToDraw("Lake", 0) with { Frozen = new StockLook("Frozen Lake", "Draw water", null), ShutByIce = true };

    static ForagePool TerrainForage(Terrain terrain, Rng rng)
    {
        var forage = terrain.Row().Forage ?? throw new InvalidOperationException($"{terrain} has no forage");
        return Pool(Math.Clamp(Normal(rng, forage.Density, 0.32), 0.1, 2.0), ForageTables[forage.Table]);
    }

    internal static ForagePool Pool(double density, ForageTable table) => new("forage", density, table.Items, table.Pasture);

    static ForageTable GroundOf(GeneratedMap m, TileId tile) =>
        ForageTables[(m.CaveAt(tile) is var c and not Cave.None ? c.Row().Forage : m.TerrainAt(tile).Row().Forage!).Table];

    /// A named site's features as pools, in order. Frozen water is a travel hazard, and a feature with no case below
    /// lays no pool.
    static IEnumerable<PoolDef> SitePools(IReadOnlyList<SiteFeature> features, PastureShares pasture, Rng rng)
    {
        foreach (var f in features)
        {
            switch (f)
            {
                case SiteForage fo: yield return new ForagePool("forage", fo.Density, fo.Items, pasture); break;
                case SiteTrees t: yield return new TreePool(t.Name, t.Wood, t.MinutesToFell, t.Trees, t.RespawnHoursPerTree); break;
                case SiteStock { Work: StockKind.Salvage } s:
                    var (items, gear) = RollLoot(Content.Loot[s.Loot!], rng);
                    yield return new StockPool(s.Name, VerbOf(s.Name, s.Verb), StockKind.Salvage, s.Minutes, items, f.RevealAtHours, PlacementHeightM: 0.3, Gear: gear.Count > 0 ? gear : null);
                    break;
                case SiteStock s:
                    yield return new StockPool(s.Name, VerbOf(s.Name, s.Verb), s.Work, s.Minutes,
                        [.. s.Items!.Select(i => new StockItem(i.Resource, i.UnitsMax is int max ? Between(rng, i.Units, max + 1) : i.Units, i.KgPerUnit, i.RespawnHoursPerUnit,
                            RequiresTool: i.RequiresTool))],
                        f.RevealAtHours, Stagnant: s.Stagnant);
                    break;
                case SiteFind find:
                    yield return Make(Finds.Finds[find.Find], rng, f.RevealAtHours);
                    break;
                case SiteWater { Frozen: false } w:
                    yield return WaterToDraw(w.Name, f.RevealAtHours) with { Stagnant = w.Stagnant };
                    break;
            }
        }
    }

    /// Content/loot.json rolled: one salvage item per resource, plus the gear. Scale counts the pieces; a continuous
    /// resource's kilos are scaled again, a discrete one's pieces keep their weights.
    internal static (List<StockItem> Items, List<Gear> Gear) RollLoot(IReadOnlyList<LootRoll> table, Rng rng, double scale = 1)
    {
        var kg = new SortedDictionary<Resource, List<double>>();
        var gear = new List<Gear>();
        void Take(LootRoll r)
        {
            if (r.Chance < 1 && rng.NextDouble() >= r.Chance) return;
            if (r.Resource is Resource res)
            {
                int pieces = (int)Math.Ceiling((r.Pieces is [var lo, var hi] ? Between(rng, lo, hi + 1) : 1) * scale);
                var rolled = Pieces(rng, pieces, r.Kg![0], r.Kg[1]);
                if (!kg.TryGetValue(res, out var all)) kg[res] = all = [];
                all.AddRange(Items.IsDiscrete(res) ? rolled : [rolled.Sum() * scale]);
            }
            else if (r.Gear != null)
            {
                var g = Items.Make(r.Gear[rng.NextInt(r.Gear.Count)]);
                // An unlimited maximum stays whole: a share of it would come out 0.
                if (r.DurabilityPct is [var d0, var d1] && g.MaxDurability > 0)
                    g.Durability = Math.Max(1, Between(rng, (int)(g.MaxDurability * d0), (int)(g.MaxDurability * d1) + 1));
                gear.Add(g);
            }
            else
            {
                int count = (int)Math.Ceiling(Between(rng, r.Pick![0], r.Pick[1] + 1) * scale);
                var of = r.Of!.ToList();
                for (int i = of.Count - 1; i > 0; i--) { int j = rng.NextInt(i + 1); (of[i], of[j]) = (of[j], of[i]); }
                foreach (var pick in of.Take(count)) Take(pick);
            }
        }
        foreach (var r in table) Take(r);
        return ([.. kg.Select(x => All(x.Key, x.Value))], gear);
    }

    internal static double Normal(Rng rng, double mean, double sd)
    {
        double u1 = 1.0 - rng.NextDouble(), u2 = rng.NextDouble();
        return mean + sd * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    static readonly IReadOnlyDictionary<string, ForageTable> ForageTables = Content.Tables.Forage;
    static readonly ForageTable MixedForestTable = ForageTables["MixedForest"];
    internal static readonly IReadOnlyList<ForageItem> MixedForest = MixedForestTable.Items;

    /// Exponential around the expected hours, so finds vary, capped at MaxRevealFactor times.
    static double RevealAt(Rng rng, double expectedHours)
    {
        double u = rng.NextDouble();
        if (u == 0) u = double.Epsilon;
        return Math.Min(-Math.Log(u) * expectedHours, expectedHours * MaxRevealFactor);
    }

    static int Between(Rng rng, int min, int maxExclusive) => min + rng.NextInt(maxExclusive - min);
    static double Uniform(Rng rng, double min, double max) => min + rng.NextDouble() * (max - min);

    static List<double> Pieces(Rng rng, int count, double min, double max)
    {
        var kg = new List<double>(count);
        for (int i = 0; i < count; i++) kg.Add(Uniform(rng, min, max));
        return kg;
    }

    static readonly DiscoveryTables Finds = Content.Tables.Discoveries;

    /// Quick finds, 15-30 minutes. Details with nothing to take still take their turn in the draw but leave no pool.
    static IEnumerable<PoolDef> Details(Terrain terrain, Rng rng)
    {
        if (rng.NextDouble() < 0.65) yield break;
        var pool = Finds.DetailDraws.GetValueOrDefault(terrain) ?? [];
        if (pool.Count == 0) yield break;
        int count = rng.NextDouble() < 0.5 ? 1 : 2;
        var shuffled = pool.ToList();
        for (int i = shuffled.Count - 1; i > 0; i--) { int j = rng.NextInt(i + 1); (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]); }
        foreach (var name in shuffled.Take(count))
        {
            double reveal = RevealAt(rng, 0.25 + rng.NextDouble() * 0.25);
            if (Finds.Details.TryGetValue(name, out var detail)) yield return Make(detail, rng, reveal);
        }
    }

    static IEnumerable<PoolDef> CaveDiscoveries(Rng rng) => Roll(Finds.Cave, rng, () => null);

    static IEnumerable<PoolDef> Discoveries(Terrain terrain, Rng rng, Func<IReadOnlyList<SmallGameEntry>?> smallGameAnimals) =>
        Roll(Finds.Terrains.GetValueOrDefault(terrain) ?? [], rng, smallGameAnimals);

    /// A draw that waits for a system not built yet still rolls, so building that system changes no other draw.
    static IEnumerable<PoolDef> Roll(IReadOnlyList<DiscoveryDraw> table, Rng rng, Func<IReadOnlyList<SmallGameEntry>?> smallGameAnimals)
    {
        foreach (var t in table)
        {
            if (rng.NextDouble() >= t.SpawnChance) continue;
            var made = t.Find is string id ? Make(Finds.Finds[id], rng, 0, Finds.Finds[id].Carcass?.SmallGame == true ? smallGameAnimals() : null) : null;
            if (Hidden(made, RevealAt(rng, t.ExpectedHours)) is { } hidden) yield return hidden;
        }
    }

    static PoolDef? Hidden(PoolDef? made, double reveal) => made switch
    {
        StockPool stock => stock with { RevealAtHours = reveal },
        ShelterFind find => find with { RevealAtHours = reveal },
        CarcassFind find => find with { RevealAtHours = reveal },
        PileFind find => find with { RevealAtHours = reveal },
        SmallGameFind find => find with { RevealAtHours = reveal },
        SmallGameDen den => den with { RevealAtHours = reveal },
        null => null,
        _ => throw new InvalidOperationException($"No reveal for a {made.GetType().Name}"),
    };

    static string VerbOf(string stock, string? verb) => verb ?? throw new InvalidOperationException($"{stock} is a stock with no verb");

    /// How high a find stands, for how far snow buries it: a bush, a salvage pile, a detail on the ground.
    static double PlacementHeightM(StockKind kind) => kind switch { StockKind.Salvage => 0.3, StockKind.Detail => 0.25, _ => 0.6 };

    internal static PoolDef Make(FindDef d, Rng rng, double revealAtHours, IReadOnlyList<SmallGameEntry>? smallGameAnimals = null)
    {
        if (d.Shelter is ShelterKind kind) return new ShelterFind(ShelterOf(d, kind, rng), revealAtHours, Found: d.Found);
        if (d.SmallGameFactor is double factor) return new SmallGameFind(d.Name, factor, revealAtHours, d.Found);
        if (d.Den is { } denning) return new SmallGameDen(d.Name, denning, revealAtHours, d.Found);
        if (d.Carcass is { } c)
        {
            var animals = c.SmallGame
                ? smallGameAnimals?.Select(a => new AnimalWeight(a.Animal, a.Weight)).ToList() ?? throw new InvalidOperationException($"{d.Name}: no small game here to draw from")
                : c.Animals!;
            double pick = rng.NextDouble() * animals.Sum(a => a.Weight);
            var animal = animals[^1].Animal;
            foreach (var a in animals) { if ((pick -= a.Weight) < 0) { animal = a.Animal; break; } }
            return new CarcassFind(d.Name, animal, Uniform(rng, c.EatenPct[0], c.EatenPct[1]), revealAtHours, d.Found, Frozen: c.Frozen);
        }
        if (d.Outcomes != null)
        {
            var (held, kept, found) = RollOutcome(d, rng);
            return d.Pile ? new PileFind(d.Name, held, kept, revealAtHours, found)
                : new StockPool(d.Name, VerbOf(d.Name, d.Verb), d.Work!.Value, d.Minutes, held, revealAtHours, d.PlacementHeightM ?? PlacementHeightM(d.Work.Value), kept.Count > 0 ? kept : null, Found: found);
        }
        if (d.Pile)
        {
            var (held, kept) = RollLoot(Content.Loot[d.Loot!], rng);
            return new PileFind(d.Name, held, kept, revealAtHours, d.Found);
        }
        var work = d.Work ?? throw new InvalidOperationException($"{d.Name} is neither stock nor shelter");
        if (d.Loot != null)
        {
            var (loot, lootGear) = RollLoot(Content.Loot[d.Loot], rng);
            return new StockPool(d.Name, VerbOf(d.Name, d.Verb), work, d.Minutes, loot, revealAtHours, d.PlacementHeightM ?? PlacementHeightM(work), lootGear.Count > 0 ? lootGear : null, Found: d.Found);
        }
        var items = new List<StockItem>();
        var gear = new List<Gear>();
        var choices = new List<(int Index, IReadOnlyList<Resource> AnyOf)>();
        void Take(FindItem i)
        {
            if (i.Chance < 1 && rng.NextDouble() >= i.Chance) return;
            if (i.Gear != null) { gear.Add(Items.Make(i.Gear)); return; }
            if (i.Shuffle != null)
            {
                var of = i.Shuffle.ToList();
                for (int k = of.Count - 1; k > 0; k--) { int j = rng.NextInt(k + 1); (of[k], of[j]) = (of[j], of[k]); }
                int take = i.TakeMax is int most ? Between(rng, i.Take, most + 1) : i.Take;
                foreach (var x in of.Take(take)) Take(x);
                return;
            }
            int units = i.UnitsMax is int max ? Between(rng, i.Units, max + 1) : i.Units;
            if (i.AnyOf != null) choices.Add((items.Count, i.AnyOf));
            var resource = i.Resource ?? i.AnyOf![0]; // drawn below, after every count
            // Salvage and details: everything comes at once, after the minutes.
            items.Add((work == StockKind.Harvest ? new StockItem(resource, units, i.KgPerUnit, i.RespawnHoursPerUnit!.Value)
                : All(resource, i.KgPerUnitMax is double hi ? Pieces(rng, units, i.KgPerUnit, hi) : [.. Enumerable.Repeat(i.KgPerUnit, units)])) with
            { RequiresTool = i.RequiresTool });
        }
        foreach (var i in d.Items ?? []) Take(i);
        int wood = choices.Count > 0 ? rng.NextInt(choices[0].AnyOf.Count) : 0;
        foreach (var (index, anyOf) in choices) items[index] = items[index] with { Resource = anyOf[wood] };
        return new StockPool(d.Name, VerbOf(d.Name, d.Verb), work, d.Minutes, items, revealAtHours, d.PlacementHeightM ?? PlacementHeightM(work), gear.Count > 0 ? gear : null,
            Found: d.Found, Frozen: d.Frozen, Stings: d.Stings, DormantInIceSeason: d.DormantInIceSeason, Stagnant: d.Stagnant);
    }

    /// One of a find's outcomes, by weight, with its loot tables rolled and merged, and its line after each found line.
    static (List<StockItem> Items, List<Gear> Gear, IReadOnlyList<string> Found) RollOutcome(FindDef d, Rng rng)
    {
        var outcomes = d.Outcomes!;
        double pick = rng.NextDouble() * outcomes.Sum(o => o.Weight);
        var outcome = outcomes[^1];
        foreach (var o in outcomes) { if ((pick -= o.Weight) < 0) { outcome = o; break; } }
        var kg = new SortedDictionary<Resource, List<double>>();
        var gear = new List<Gear>();
        foreach (var table in outcome.Loot)
        {
            var (items, kept) = RollLoot(Content.Loot[table], rng, outcome.Scale);
            foreach (var i in items)
            {
                if (!kg.TryGetValue(i.Resource, out var all)) kg[i.Resource] = all = [];
                all.AddRange(i.PieceKgs!);
            }
            gear.AddRange(kept);
        }
        return ([.. kg.Select(x => All(x.Key, x.Value))], gear, [.. d.Found!.Select(f => $"{f} {outcome.Line}")]);
    }

    /// A cap left out is the kind's. A find's caps are at least its own levels, which rolls can run past the kind's
    /// caps, so work on it never clamps a good one down.
    static ShelterDef ShelterOf(FindDef d, ShelterKind kind, Rng rng)
    {
        var k = Shelters.Kinds[kind];
        double? Level(double? level, double spread) => level is double l && spread > 0 ? l + rng.NextDouble() * spread : level;
        static double? Cap(double? level, double? cap, double kindCap) => level is double l ? Math.Max(cap ?? kindCap, l) : cap;
        double? insulation = Level(d.Insulation, d.InsulationSpread), overhead = Level(d.Overhead, d.OverheadSpread), wind = Level(d.Wind, d.WindSpread);
        return new ShelterDef(d.Name, kind, insulation, overhead, wind,
            Cap(insulation, d.InsulationCap, k.InsulationCap), Cap(overhead, d.OverheadCap, k.OverheadCap), Cap(wind, d.WindCap, k.WindCap));
    }

    static StockItem All(Resource r, IReadOnlyList<double> pieces) => new(r, 1, pieces.Sum(), PieceKgs: pieces);

    static void AddUnit(Inventory to, StockItem item)
    {
        if (item.PieceKgs != null && Items.IsDiscrete(item.Resource)) Items.AddPieces(to, item.Resource, item.PieceKgs);
        else Items.AddUnit(to, item.Resource, item.KgPerUnit);
    }

    static TileState TileOf(World world, TileId tile)
    {
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        return state;
    }

    public static PoolState? StateOf(World world, PoolId id) =>
        world.Tiles.TryGetValue(id.Tile, out var t) && t.Pools?.TryGetValue(id.Index, out var s) == true ? s : null;

    internal static T StateFor<T>(World world, PoolId id, Func<T> create) where T : PoolState
    {
        var tile = TileOf(world, id.Tile);
        tile.Pools ??= [];
        if (!tile.Pools.TryGetValue(id.Index, out var s)) tile.Pools[id.Index] = s = create();
        return (T)s;
    }

    /// Worked ground thins with the hours foraged and regrows linearly to its base over ForageRespawnHours from the last search.
    public static double ForageDensity(World world, PoolId id)
    {
        var def = (ForagePool)Def(world, id);
        if (StateOf(world, id) is not ForageState s || s.HoursForaged <= 0) return def.Density;
        double depleted = def.Density / (1.0 + s.HoursForaged * 2);
        double hoursSince = (world.Minute - s.LastForagedMinute) / 60.0;
        return Math.Min(def.Density, depleted + hoursSince / ForageRespawnHours * (def.Density - depleted));
    }

    public static double GrazedLevel(World world, PoolId id, Fodder f) =>
        GrazedLevel(StateOf(world, id) as ForageState, f, world.Minute);

    /// The same of a pool's state already in hand, null where nothing has been taken.
    internal static double GrazedLevel(ForageState? worked, Fodder f, long minute) =>
        worked != null && worked.Grazed.TryGetValue(f, out var g) ? Math.Max(0, g.Level - (minute - g.Minute) / 60.0 / ForageRespawnHours) : 0;

    public static void SetGrazed(World world, PoolId id, Fodder f, double level) =>
        StateFor(world, id, () => new ForageState()).Grazed[f] = new Grazing(Math.Clamp(level, 0, 1), world.Minute);

    /// Drops grazing regrown to zero, then a forage state with nothing searched or grazed, then the tile's empty
    /// pools: each reads the same gone as kept, so the save holds only what differs.
    internal static void DropRegrown(World world, TileState tile)
    {
        if (tile.Pools is not { } pools) return;
        for (int p = pools.Count - 1; p >= 0; p--)
        {
            if (pools.Values[p] is not ForageState forage) continue;
            for (int g = forage.Grazed.Count - 1; g >= 0; g--)
            {
                var grazing = forage.Grazed.Values[g];
                if (grazing.Level - (world.Minute - grazing.Minute) / 60.0 / ForageRespawnHours <= 0) forage.Grazed.RemoveAt(g);
            }
            if (forage.Grazed.Count == 0 && forage.HoursForaged <= 0) pools.RemoveAt(p);
        }
        if (pools.Count == 0) tile.Pools = null;
    }

    /// The mean of the luck each search once rolled, kept so yields stayed where they were.
    const double FindChanceFactor = 1.085;

    public static string QualityWord(double density) => Content.Tables.Foraging.Quality.First(q => density >= q.AtLeast).Word;

    public static PoolId? ForageAt(World world, TileId tile)
    {
        var pools = At(world, tile);
        for (int i = 0; i < pools.Count; i++) if (pools[i] is ForagePool) return new PoolId(tile, i);
        return null;
    }

    public static ForageState ForageStateFor(World world, PoolId id) => StateFor(world, id, () => new ForageState());

    /// The focuses a forage ground offers, each with the words for what it would turn up: those that grow here, and General.
    public static IReadOnlyList<(ForageFocus Focus, string Hint)> Foci(ForagePool def)
    {
        string Hint(IEnumerable<ForageItem> items) => string.Join(", ", items.Select(i => Content.Tables.Foraging.Hints[i.Resource]).Distinct());
        var foci = new List<(ForageFocus, string)>();
        foreach (var f in new[] { ForageFocus.Fuel, ForageFocus.Food, ForageFocus.Medicine, ForageFocus.Materials })
            if (def.Items.Any(i => Work.InFocus(i.Resource, f))) foci.Add((f, Hint(def.Items.Where(i => Work.InFocus(i.Resource, f)))));
        foci.Add((ForageFocus.General, BalancedSearch));
        return foci;
    }

    public const string BalancedSearch = "balanced search";

    /// How a stock reads now: its frozen look while the tile's water is ice, as the map draws it.
    public static StockLook Look(World world, PoolId id)
    {
        var s = (StockPool)Def(world, id);
        return s.Frozen is { } ice && WaterIsIce(world, id.Tile) ? ice : new(s.Name, s.Verb, s.Found);
    }

    /// Water drawn from this pool now would be Stagnant: a still source's, while its water is not ice.
    public static bool DrawsStagnant(World world, PoolId id) => Def(world, id) is StockPool { Stagnant: true } && !WaterIsIce(world, id.Tile);

    public static bool IsShut(World world, PoolId id) => Def(world, id) is StockPool { ShutByIce: true } && WaterIsIce(world, id.Tile);

    /// The map's test: the lake's ice or the ground's standing water's. Where no water stands, the lake's season.
    static bool WaterIsIce(World world, TileId tile)
    {
        var m = Map.Of(world);
        var ground = Ground.Within(world, tile);
        bool standing = ground.WaterDepthM > 0;
        if (Map.HoldsWater(m, tile)) return Map.IsFrozen(m, tile, world.Minute) || standing && ground.Iced;
        return standing ? ground.Iced : Map.IsIceSeason(world.Minute);
    }

    public static string NameOf(World world, PoolId id) => Def(world, id) switch { StockPool => Look(world, id).Name, var def => def.Name };

    /// The line a finder reads for a discovery, one of its found lines picked by where it lies, so it never rerolls. Null where it has none.
    public static string? FoundLine(World world, PoolId id)
    {
        var found = Def(world, id) switch
        {
            StockPool => Look(world, id).Found,
            ShelterFind f => f.Found,
            CarcassFind f => f.Found,
            PileFind f => f.Found,
            SmallGameFind f => f.Found,
            SmallGameDen f => f.Found,
            _ => null,
        };
        if (found is not { Count: > 0 }) return null;
        int salt = (id.Tile.X * 73856093) ^ (id.Tile.Y * 19349663) ^ (id.Index * 83492791);
        return found[(int)((uint)salt % (uint)found.Count)];
    }

    /// How hard a person has searched a tile, against the longest expected find in its draws: effort, never what is left.
    public static string SearchEffort(World world, AgentId who, TileId tile)
    {
        double hours = (world.Agent(who).Mind.Memory as Memory)?.Places.GetValueOrDefault(tile)?.SearchedHours ?? 0;
        double pct = hours / ThoroughSearchHours(world, tile);
        return Content.Tables.Foraging.SearchBands.First(b => pct < b.BelowPct).Word;
    }

    public static double ThoroughSearchHours(World world, TileId tile)
    {
        var m = Map.Of(world);
        var draws = m.CaveAt(tile) != Cave.None && m.SiteAt(tile)?.Placement != Placement.Named ? Finds.Cave
            : Finds.Terrains.GetValueOrDefault(m.TerrainAt(tile)) ?? [];
        return draws.Select(d => d.ExpectedHours).Concat((DealtFinds(world.Seed, m).GetValueOrDefault(tile) ?? []).Select(d => d.ExpectedHours)).DefaultIfEmpty(1).Max();
    }

    /// Whether working it could bring any of these: what a plan asks before it forecasts how much.
    public static bool MayGive(PoolDef def, IReadOnlyList<Resource> anyOf)
    {
        switch (def)
        {
            case ForagePool forage:
                for (int i = 0; i < forage.Items.Count; i++) if (anyOf.Contains(forage.Items[i].Resource)) return true;
                return false;
            case TreePool:
                for (int i = 0; i < anyOf.Count; i++) if (anyOf[i] is Resource.Stick or Resource.Tinder || Felled.FirewoodKg.ContainsKey(anyOf[i])) return true;
                return false;
            default: return true;
        }
    }

    /// A forecast of the kg each resource searching here is expected to find, before the searcher's eyes and
    /// tools, each minute worth effectivePct of one. rememberedDensity: the ground as a
    /// person remembers it, for a place out of sight, read with no grazing they could not see.
    public static IReadOnlyDictionary<Resource, double> ExpectedForage(World world, PoolId id, int minutes, double effectivePct = 1, double? rememberedDensity = null,
        ForageFocus focus = ForageFocus.General)
    {
        var def = (ForagePool)Def(world, id);
        double density = rememberedDensity ?? ForageDensity(world, id);
        if (minutes <= 0 || density <= 0) return new SortedDictionary<Resource, double>();
        double[]? ungrazed = null;
        if (rememberedDensity == null)
        {
            ungrazed = new double[def.Items.Count];
            for (int i = 0; i < ungrazed.Length; i++) ungrazed[i] = 1 - GrazedLevel(world, id, def.Items[i].Resource);
        }
        var forecast = new ForageForecast(def, density, ungrazed, effectivePct, focus);
        for (int minute = 0; minute < minutes; minute++) forecast.Step();
        var kg = new SortedDictionary<Resource, double>();
        forecast.CopyTo(kg);
        return kg;
    }

    /// ExpectedForage after each minute, on ground of the density given, none grazed where ungrazed is null. One
    /// dictionary, updated in place and never ending.
    public static IEnumerable<IReadOnlyDictionary<Resource, double>> ExpectedForageByMinute(ForagePool def, double density, double[]? ungrazed = null, double effectivePct = 1,
        ForageFocus focus = ForageFocus.General)
    {
        var kg = new SortedDictionary<Resource, double>();
        var forecast = new ForageForecast(def, density, ungrazed, effectivePct, focus);
        while (true)
        {
            forecast.Step();
            forecast.CopyTo(kg);
            yield return kg;
        }
    }

    /// The kg each item is expected to have given, a minute at a time: the ground thins as it gives. Plans ask it of every
    /// tile in reach, so what a minute reads of an item is worked out once.
    sealed class ForageForecast
    {
        readonly double baseDensity, stepHours;
        readonly (Resource Resource, double Abundance, double FocusFactor, double Ungrazed, double MinPlusMaxKg)[] items;
        readonly double[] kg;
        double hours;

        public ForageForecast(ForagePool def, double density, double[]? ungrazed, double effectivePct, ForageFocus focus)
        {
            (baseDensity, stepHours, hours) = (def.Density, effectivePct / 60, HoursBehind(def, density));
            items = new (Resource, double, double, double, double)[def.Items.Count];
            kg = new double[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var item = def.Items[i];
                items[i] = (item.Resource, item.Abundance, Work.FocusAbundanceFactor(item.Resource, focus), ungrazed?[i] ?? 1, item.MinKg + item.MaxKg);
            }
        }

        public void Step()
        {
            double density = baseDensity / (1 + 2 * hours), nonePct = 1;
            for (int i = 0; i < items.Length; i++)
            {
                ref readonly var item = ref items[i];
                double chance = density * item.Abundance * item.FocusFactor * item.Ungrazed * FindChanceFactor * stepHours;
                kg[i] += chance * item.MinPlusMaxKg / 2;
                nonePct *= chance >= 1 ? 0 : 1 - chance;
            }
            hours += stepHours * (1 - nonePct);
        }

        /// One entry a resource, however many items give it.
        public void CopyTo(SortedDictionary<Resource, double> into)
        {
            into.Clear();
            for (int i = 0; i < items.Length; i++) into[items[i].Resource] = into.GetValueOrDefault(items[i].Resource) + kg[i];
        }
    }

    /// A forecast: what chopping here for workMinutes gives from where the work stands: sticks and tinder if the tree comes down, and each piece cut.
    public static IReadOnlyDictionary<Resource, double> ExpectedChop(World world, PoolId id, double workMinutes) =>
        ExpectedChop((TreePool)Def(world, id), StateOf(world, id) as TreeState, workMinutes);

    static SortedDictionary<Resource, double> ExpectedChop(TreePool def, TreeState? s, double workMinutes)
    {
        var f = Felled;
        var kg = new SortedDictionary<Resource, double>();
        double minutes = (s?.MinutesWorked ?? 0) + workMinutes;
        if (s?.Trunk is { Count: > 0 } trunk)
        {
            double cut = Math.Min(trunk.Count, Math.Floor(minutes / MinutesPerPiece(def, s.TrunkPieces) + 1e-9));
            kg[s.TrunkWood!.Value] = cut * trunk.Average();
            return kg;
        }
        double fell = def.MinutesToFell * FellPct;
        if (minutes < fell - 1e-9) return kg;
        double pieces = f.Firewood.MiddleCount();
        double cutPieces = Math.Min(pieces, Math.Floor((minutes - fell) / MinutesPerPiece(def, pieces) + 1e-9));
        IReadOnlyList<(Resource Wood, double Share)> woods = def.Wood is Resource w ? [(w, 1.0)] : f.MixedWood;
        foreach (var (wood, share) in woods)
            if (cutPieces > 0) kg[wood] = cutPieces * share * f.FirewoodKg[wood];
        kg[Resource.Stick] = f.Sticks.MiddleCount() * f.Sticks.MiddleKg();
        kg[Resource.Tinder] = f.Tinder.MiddleCount() * f.Tinder.MiddleKg();
        return kg;
    }

    /// Depletes only when something turned up, and a focus thins the ground as fast as it gives.
    public static List<(Resource Resource, double Kg)> Forage(World world, PoolId id, double hours, Rng rng, ForageFocus focus = ForageFocus.General)
    {
        var def = (ForagePool)Def(world, id);
        double density = ForageDensity(world, id);
        var found = new List<(Resource, double)>();
        foreach (var item in def.Items)
        {
            double chance = density * item.Abundance * Work.FocusAbundanceFactor(item.Resource, focus) * (1 - GrazedLevel(world, id, item.Resource)) * FindChanceFactor * hours;
            int whole = (int)Math.Floor(chance);
            for (int i = 0; i < whole; i++) found.Add((item.Resource, Uniform(rng, item.MinKg, item.MaxKg)));
            double remainder = chance - whole;
            if (remainder > 0 && rng.NextDouble() < remainder) found.Add((item.Resource, Uniform(rng, item.MinKg, item.MaxKg)));
        }
        if (found.Count > 0)
        {
            var s = StateFor(world, id, () => new ForageState());
            // Recover first: regrowth since the last search is earned, then this search thins it again.
            s.HoursForaged = Recovered(world, id, def, s) + hours;
            s.LastForagedMinute = world.Minute;
        }
        return found;
    }

    /// The hours-foraged figure that gives today's density, so a new search re-thins from the regrown ground.
    static double Recovered(World world, PoolId id, ForagePool def, ForageState s) => HoursBehind(def, ForageDensity(world, id));

    static double HoursBehind(ForagePool def, double density) => density >= def.Density ? 0 : (def.Density / density - 1) / 2;

    /// Standing timber anywhere on the tile: a stand not felled out.
    public static bool HasStandingTrees(World world, TileId t)
    {
        var pools = At(world, t);
        for (int i = 0; i < pools.Count; i++)
            if (pools[i] is TreePool && HasTrees(world, new PoolId(t, i))) return true;
        return false;
    }

    public static bool HasTrees(World world, PoolId id)
    {
        var def = (TreePool)Def(world, id);
        if (def.Trees is not int max) return true;
        var s = StateOf(world, id) as TreeState;
        return s?.Trunk is { Count: > 0 } || Standing(world, def, s, max) > 0;
    }

    /// A cleared stand regrows one tree, a week later, and stops as soon as one tree stands.
    static int Standing(World world, TreePool def, TreeState? s, int max)
    {
        int left = max - (s?.Felled ?? 0);
        if (left > 0 || s == null) return left;
        return world.Minute - s.ClearedMinute >= RegrowMinutes(def.RespawnHoursPerTree) ? 1 : 0;
    }

    public static double ChopProgressPct(World world, PoolId id)
    {
        var def = (TreePool)Def(world, id);
        if (StateOf(world, id) is not TreeState s) return 0;
        if (s.Trunk == null) return s.MinutesWorked / def.MinutesToFell;
        double perPiece = MinutesPerPiece(def, s.TrunkPieces);
        return (def.MinutesToFell * FellPct + (s.TrunkPieces - s.Trunk.Count) * perPiece + s.MinutesWorked) / def.MinutesToFell;
    }

    public static readonly Felling Felled = Content.Tables.Felling;

    public const double FellPct = 0.4;

    static double MinutesPerPiece(TreePool def, double trunkPieces) => def.MinutesToFell * (1 - FellPct) / trunkPieces;

    /// The lying trunk's next piece, so a cutter whose pack can't take it stops first.
    public static double? NextPieceKg(World world, PoolId id) =>
        StateOf(world, id) is TreeState { Trunk: [.., var last] } ? last : null;

    public sealed record ChopResult(Inventory Got, bool CameDown, bool CutUp);

    /// Down at FellPct of its minutes with its sticks and tinder, the tree lies here as a trunk, cut a piece at a time over as many trips as it takes.
    /// roomKg: what the cutter can still carry; a piece over it stays on the trunk.
    public static ChopResult Chop(World world, PoolId id, double minutes, Rng rng, double roomKg = double.PositiveInfinity)
    {
        var def = (TreePool)Def(world, id);
        var s = StateFor(world, id, () => new TreeState());
        var got = new Inventory();
        bool cameDown = false;
        s.MinutesWorked += minutes;
        if (s.Trunk == null)
        {
            double fell = def.MinutesToFell * FellPct;
            if (s.MinutesWorked < fell - 1e-9) return new(got, false, false);
            s.MinutesWorked -= fell;
            Fall(world, id, def, s, rng, got);
            cameDown = true;
        }
        var trunk = s.Trunk!;
        double perPiece = MinutesPerPiece(def, s.TrunkPieces);
        while (trunk.Count > 0 && s.MinutesWorked >= perPiece - 1e-9)
        {
            if (trunk[^1] > roomKg - Items.WeightKg(got) + 1e-9) { s.MinutesWorked = perPiece; break; }
            s.MinutesWorked -= perPiece;
            Items.AddPiece(got, s.TrunkWood!.Value, trunk[^1]);
            trunk.RemoveAt(trunk.Count - 1);
        }
        if (trunk.Count > 0) return new(got, cameDown, false);
        s.Trunk = null;
        s.TrunkWood = null;
        s.TrunkPieces = 0;
        s.MinutesWorked = 0;
        return new(got, cameDown, true);
    }

    static void Fall(World world, PoolId id, TreePool def, TreeState s, Rng rng, Inventory got)
    {
        if (def.Trees is int max && Standing(world, def, s, max) <= 0) throw new InvalidOperationException($"Pool {id} has no tree to fell");
        var f = Felled;
        var wood = def.Wood ?? f.MixedWoodAt(rng.NextDouble());
        double pieceKg = f.FirewoodKg[wood], spread = f.FirewoodKgSpreadPct;
        int count = Between(rng, f.Firewood.Count[0], f.Firewood.Count[1] + 1);
        var trunk = new List<double>(count);
        for (int i = 0; i < count; i++) trunk.Add(pieceKg * ((1 - spread) + rng.NextDouble() * (2 * spread)));
        foreach (var (resource, pieces) in new[] { (Resource.Stick, f.Sticks), (Resource.Tinder, f.Tinder) })
        {
            int n = Between(rng, pieces.Count[0], pieces.Count[1] + 1);
            for (int i = 0; i < n; i++)
            {
                double kg = pieces.Kg![0] + rng.NextDouble() * (pieces.Kg[1] - pieces.Kg[0]);
                Items.AddUnit(got, resource, kg);
            }
        }
        s.Trunk = trunk;
        s.TrunkWood = wood;
        s.TrunkPieces = count;
        if (def.Trees is not int stand) s.Felled++;
        else if (s.Felled >= stand) s.ClearedMinute = world.Minute; // the regrown one, felled: the clock starts again
        else if (++s.Felled >= stand) s.ClearedMinute = world.Minute;
    }

    /// Units of each item now, regrowth included.
    public static int[] UnitsNow(World world, PoolId id)
    {
        var def = (StockPool)Def(world, id);
        if (StateOf(world, id) is not StockState s) return def.Items.Select(i => i.Units).ToArray();
        var units = new int[def.Items.Count];
        for (int i = 0; i < units.Length; i++)
        {
            var item = def.Items[i];
            long regrown = item.RespawnHoursPerUnit > 0 ? Regrown(world, def, item, s.Units[i], s.LastTakenMinute[i]) : 0;
            units[i] = (int)Math.Min(item.Units, s.Units[i] + regrown);
        }
        return units;
    }

    /// A dormant stock's count stops once the item is full rather than walking every day since.
    static long Regrown(World world, StockPool def, StockItem item, int units, long since)
    {
        double each = RegrowMinutes(item.RespawnHoursPerUnit);
        if (!def.DormantInIceSeason) return (long)Math.Floor((world.Minute - since) / each);
        if (units >= item.Units || GrownBy(def, since, (long)Math.Ceiling((item.Units - units) * each)) <= world.Minute) return item.Units - units;
        return (long)Math.Floor(Weather.MinutesOnDays(since, world.Minute, IsGrowingDay) / each);
    }

    static bool IsGrowingDay(int dayOfYear) => !Map.IsIceDay(dayOfYear);

    static long GrownBy(StockPool def, long since, long minutes) =>
        def.DormantInIceSeason ? Weather.MinuteAfterDays(since, minutes, IsGrowingDay) : since + minutes;

    public static bool IsDormant(World world, StockPool def) => def.DormantInIceSeason && Map.IsIceSeason(world.Minute);

    public static bool HasStock(World world, PoolId id) => UnitsNow(world, id).Any(u => u > 0);

    public static bool Spent(World world, PoolId id) =>
        !HasStock(world, id) && ((StockPool)Def(world, id)).Items.All(i => i.RespawnHoursPerUnit <= 0);

    /// Units left that this worker can take: an item needing no tool, or one whose tool is in the pack.
    public static bool HasStock(World world, PoolId id, Inventory pack) => ItemsLeft(world, id).Any(i => CanWork(i, pack));

    public static bool CanWork(StockItem item, Inventory? pack) => ToolOf(item) is not ToolType t || pack != null && Items.Tool(pack, t) != null;

    /// Water is carried off only in a water container; drinking where it lies needs none.
    public static ToolType? ToolOf(StockItem item) => item.RequiresTool ?? (Items.InContainers(item.Resource) ? ToolType.WaterContainer : null);

    public static bool WaterFull(World world, PoolId id, Inventory pack) =>
        Items.WaterIsFull(pack) && ItemsLeft(world, id).Where(i => CanWork(i, pack)).All(i => Items.InContainers(i.Resource));

    /// The tool this worker lacks, when only items needing it are left.
    public static ToolType? MissingTool(World world, PoolId id, Inventory pack) =>
        HasStock(world, id, pack) ? null : ItemsLeft(world, id).Select(ToolOf).FirstOrDefault(t => t != null);

    public static bool WorksWith(World world, PoolId id, Inventory pack, ToolType tool) =>
        ItemsLeft(world, id).Any(i => ToolOf(i) == tool && CanWork(i, pack));

    static IEnumerable<StockItem> ItemsLeft(World world, PoolId id)
    {
        var def = (StockPool)Def(world, id);
        var units = UnitsNow(world, id);
        return def.Items.Where((_, i) => units[i] > 0);
    }

    /// Gear in a salvage comes with the first cycle. Each cycle gives a unit of every item the worker can take.
    public static Inventory WorkStock(World world, PoolId id, double minutes, Inventory? pack)
    {
        var def = (StockPool)Def(world, id);
        var now = UnitsNow(world, id);
        var s = StateFor(world, id, () => new StockState { Units = (int[])now.Clone(), LastTakenMinute = new long[def.Items.Count] });
        // Regrowth UnitsNow counted goes into Units, and its clock moves past it, so it counts once.
        for (int i = 0; i < now.Length; i++)
        {
            if (now[i] == s.Units[i]) continue;
            s.LastTakenMinute[i] = now[i] >= def.Items[i].Units ? world.Minute
                : GrownBy(def, s.LastTakenMinute[i], (long)Math.Round((now[i] - s.Units[i]) * RegrowMinutes(def.Items[i].RespawnHoursPerUnit)));
            s.Units[i] = now[i];
        }
        var got = new Inventory();
        s.MinutesWorked += minutes;
        bool Workable(int i) => now[i] > 0 && CanWork(def.Items[i], pack);
        while (s.MinutesWorked >= def.MinutesPerUnit - 1e-9 && Enumerable.Range(0, now.Length).Any(Workable))
        {
            s.MinutesWorked -= def.MinutesPerUnit;
            for (int i = 0; i < now.Length; i++)
            {
                if (!Workable(i)) continue;
                AddUnit(got, def.Items[i]);
                now[i]--;
                s.LastTakenMinute[i] = world.Minute;
            }
            if (!s.GearTaken && def.Gear is { Count: > 0 } gear)
            {
                got.Gear.AddRange(gear.Select(g => new Gear { Kind = g.Kind, Durability = g.Durability, MaxDurability = g.MaxDurability }));
                s.GearTaken = true;
            }
        }
        for (int i = 0; i < now.Length; i++) s.Units[i] = now[i];
        if (!Enumerable.Range(0, now.Length).Any(Workable)) s.MinutesWorked = 0;
        if (DrawsStagnant(world, id) && Items.Have(got, Resource.Water) > 0)
            Items.SetAmountEffects(got, Resource.Water, [new HeldEffect(EffectKind.Stagnant, 1, false)]);
        return got;
    }

    /// Discovery is the agent's memory, not the tile's. Forage, timber and a named site's stock in
    /// plain sight are not hidden; every other stock and every other find is.
    public static bool IsHidden(PoolDef def) => def is StockPool { RevealAtHours: > 0 } or ShelterFind or CarcassFind or PileFind or SmallGameFind or SmallGameDen;

    /// Whether finding this pool lays a feature on the tile in its place: once found, it is that location feature, not a pool.
    public static bool LaysItsOwnFeature(PoolDef def) => def is CarcassFind or PileFind;

    static (double RevealAtHours, double PlacementHeightM) Hiding(PoolDef def) => def switch
    {
        StockPool s => (s.RevealAtHours, s.PlacementHeightM),
        ShelterFind f => (f.RevealAtHours, f.PlacementHeightM),
        CarcassFind f => (f.RevealAtHours, f.PlacementHeightM),
        PileFind f => (f.RevealAtHours, f.PlacementHeightM),
        SmallGameFind f => (f.RevealAtHours, f.PlacementHeightM),
        SmallGameDen f => (f.RevealAtHours, f.PlacementHeightM),
        _ => throw new InvalidOperationException($"{def.Name} is not hidden"),
    };

    public static bool Knows(World world, AgentId who, PoolId id) =>
        !IsHidden(Def(world, id)) || (world.Agent(who).Mind.Memory as Memory)?.Discovered.Contains(id) == true;

    public static void Search(World world, Agent agent, double perceptionWeightedHours, List<WorldEvent> events) =>
        Search(world, agent, agent.Tile, perceptionWeightedHours, events);

    /// Effort reaches every hidden pool on the tile searched, the agent's own or one it is walking onto, slowed per
    /// pool by how far snow covers it, and is remembered.
    public static void Search(World world, Agent agent, TileId tile, double perceptionWeightedHours, List<WorldEvent> events)
    {
        if (agent.Mind.Memory is not Memory memory) return;
        if (!memory.Places.TryGetValue(tile, out var place)) memory.Places[tile] = place = new TileMemory { SeenMinute = world.Minute };
        place.SearchedHours += perceptionWeightedHours;
        var pools = At(world, tile);
        for (int i = 0; i < pools.Count; i++)
        {
            if (!IsHidden(pools[i])) continue;
            var id = new PoolId(tile, i);
            if (memory.Discovered.Contains(id)) continue;
            var (revealAt, height) = Hiding(pools[i]);
            double hours = memory.SearchHours.GetValueOrDefault(id)
                + perceptionWeightedHours * Ground.Underfoot(world, tile).SearchFactor(0, height);
            if (hours >= revealAt)
            {
                memory.SearchHours.Remove(id);
                memory.Discovered.Add(id);
                events.Add(new PoolDiscovered(world.Minute, agent.Id, id, NameOf(world, id)));
                switch (pools[i])
                {
                    case ShelterFind find: Shelters.Found(world, id, find); break;
                    case CarcassFind find: LayCarcass(world, id, find); break;
                    case PileFind find: LayPile(world, id, find); break;
                }
            }
            else memory.SearchHours[id] = hours;
        }
    }

    /// The one carcass a find holds, laid down once, whoever finds it first; a find someone has already made lies there already.
    static void LayCarcass(World world, PoolId id, CarcassFind find)
    {
        if (FoundByAnyoneElse(world, id)) return;
        var c = FoundCarcasses.Lay(world, id.Tile, find.Animal, find.EatenPct, $"carcass find {id}");
        if (find.Frozen) Carcasses.FreezeThrough(c);
    }

    static void LayPile(World world, PoolId id, PileFind find)
    {
        if (FoundByAnyoneElse(world, id)) return;
        var pile = Items.PileAt(world, id.Tile, new Cause(null, $"hidden in the {Names.Lower(find.Name)}"));
        foreach (var item in find.Items) for (int u = 0; u < item.Units; u++) AddUnit(pile, item);
        pile.Gear.AddRange(find.Gear.Select(g => new Gear { Kind = g.Kind, Durability = g.Durability, MaxDurability = g.MaxDurability }));
    }

    static bool FoundByAnyoneElse(World world, PoolId id)
    {
        if (StateOf(world, id) is LaidState) return true;
        StateFor(world, id, () => new LaidState());
        return false;
    }
}
