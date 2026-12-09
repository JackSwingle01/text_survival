using System.Text.Json.Serialization;

namespace Survival;

public enum ShelterKind { LeanTo, BranchHut, RockOverhang, Cave, DenseThicket, FallenTree, SnowShelter, HideTent, NaturalShelter }

public enum ShelterStat { Insulation, Overhead, Wind }

public sealed record ShelterKindProps(double Insulation, double Overhead, double Wind,
    double InsulationCap, double OverheadCap, double WindCap, bool IsNatural, bool IsSnow);

/// Levels and caps left null are the kind's.
public sealed record ShelterDef(string Name, ShelterKind Kind,
    double? Insulation = null, double? Overhead = null, double? Wind = null,
    double? InsulationCap = null, double? OverheadCap = null, double? WindCap = null);

/// A shelter standing on a tile. Levels are 0-1. Owned by Shelters.
public sealed class ShelterState
{
    /// Its own id, never reused (World.NextShelterId): a ref held to it never points at a later one.
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required ShelterKind Kind { get; init; }
    public double InsulationLevel { get; set; }
    public double OverheadLevel { get; set; }
    public double WindLevel { get; set; }
    public required double InsulationCap { get; init; }
    public required double OverheadCap { get; init; }
    public required double WindCap { get; init; }
    /// Saved with the shelter, so a loaded tent can still be packed.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Gear? Tent { get; init; }
    /// Built from pieces: those pieces, given back whole when it is taken down to build over it (Shelters.TakeDown).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Inventory? Materials { get; init; }
    /// Snow only: it stood when this clock hour began, so the hour's melt comes at its end (Shelters.Melt).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool MeltsThisHour { get; set; }
    /// A find standing: the index of its pool on this tile (Pools.At), which is what it is, whatever it is called.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? FromFind { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? Cause { get; init; }
    /// A discrete material goes in a whole piece at a time: the piece being worked in, and the share of its work left.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Resource? WorkingPiece { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double WorkingPieceLeftPct { get; set; }
    /// The stat that piece is being worked into: its rest goes there if the work turns elsewhere.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShelterStat? WorkingPieceStat { get; set; }
}

/// For someone keeping still in it this minute; default (nothing) is also what it does for someone walking about.
public readonly record struct ShelterCover(double InsulationLevel, double OverheadLevel, double WindLevel);

public enum BeddingKind { Camp, Makeshift, Padded, MossPadded, SleepingBag }

/// Quality is sleep efficiency and keeps you off wet ground; warmth is felt asleep.
public sealed record BeddingProps(string Name, double QualityPct, double WarmthBonusF);

/// The bedding on a tile, at most one (World.Beddings), and who made it. Owned by Shelters.
public sealed record BeddingState(BeddingKind Kind, Cause Cause);

/// Shelter false is a material recipes use that cannot be worked into a shelter (sinew: sewing only).
/// Item counts become kilos through a nominal piece (PieceKg).
public sealed record ShelterMaterial(double PieceKg, double Insulating, double Waterproof, double Structural, bool Shelter = true);

public sealed record ShelterCollapsed(long Minute, TileId Tile, string Name) : WorldEvent(Minute, Tile);

public sealed record ShelterTakenDown(long Minute, AgentId Who, TileId Tile, string Name, SortedDictionary<Resource, double> Returned) : WorldEvent(Minute, Tile);

public static class Shelters
{
    /// A material as a shelter takes it: how well it insulates and keeps out the wet.
    public static IEnumerable<Fact> Facts(Resource r)
    {
        if (!Materials.TryGetValue(r, out var m) || !m.Shelter) yield break;
        yield return new("Builds shelter", $"insulates {Names.Pct(m.Insulating)}, keeps out wet {Names.Pct(m.Waterproof)}");
    }

    public static readonly IReadOnlyDictionary<ShelterKind, ShelterKindProps> Kinds = Content.Tables.ShelterKinds;

    // The camp is not a content site yet, so its shelter and bedding are code (see documentation/review/2026-11-20-rebuild-deferred.md).
    public static readonly ShelterDef CampOverhang = new("Overhang", ShelterKind.NaturalShelter, 0.55, 0.3, 0.4, 0.70, 0.50, 0.55);

    public static readonly IReadOnlyDictionary<string, ShelterDef> Tents = Content.Tables.Tents;

    /// Natural shelters only; built ones are placed when their work is done, with who built them.
    public static ShelterState Place(World world, TileId tile, ShelterDef def) => Place(world, tile, def, null, NaturalCause);

    static readonly Cause NaturalCause = new(null, Cause.Natural);

    internal static ShelterState Place(World world, TileId tile, ShelterDef def, Gear? tent, Cause cause, int? fromFind = null, Inventory? materials = null)
    {
        if (world.Shelters.ContainsKey(tile)) throw new InvalidOperationException($"{tile} already has a shelter");
        var s = New(world, def, tent, cause, fromFind, world.NextShelterId++, materials);
        world.Shelters[tile] = s;
        // A shelter here for good (a frame finished over a find): the find will never have the tile.
        if (!IsTemporary(s)) world.WaitingShelters.Remove(tile);
        return s;
    }

    /// A tent comes down when packed and snow melts; everything else stands for good.
    static bool IsTemporary(ShelterState s) => s.Tent != null || Kinds[s.Kind].IsSnow;

    /// id: the shelter's own (World.NextShelterId).
    static ShelterState New(World world, ShelterDef def, Gear? tent, Cause cause, int? fromFind, int id, Inventory? materials = null)
    {
        var k = Kinds[def.Kind];
        var levels = tent?.TentLevels ?? new ShelterCover(def.Insulation ?? k.Insulation, def.Overhead ?? k.Overhead, def.Wind ?? k.Wind);
        var s = new ShelterState
        {
            Id = id,
            Name = def.Name,
            Kind = def.Kind,
            Tent = tent,
            Materials = materials,
            FromFind = fromFind,
            Cause = cause,
            InsulationLevel = levels.InsulationLevel,
            OverheadLevel = levels.OverheadLevel,
            WindLevel = levels.WindLevel,
            InsulationCap = def.InsulationCap ?? k.InsulationCap,
            OverheadCap = def.OverheadCap ?? k.OverheadCap,
            WindCap = def.WindCap ?? k.WindCap,
            MeltsThisHour = k.IsSnow && world.Minute % 60 == 0,
        };
        foreach (var stat in Enum.GetValues<ShelterStat>())
            if (Level(s, stat) > Cap(s, stat) + 1e-9)
                throw new ArgumentException($"{def.Name}: {stat} {Level(s, stat)} is above its cap {Cap(s, stat)}", nameof(def));
        return s;
    }

    public static ShelterState? At(World world, TileId tile) => world.Shelters.GetValueOrDefault(tile);

    public static ShelterState? Remove(World world, TileId tile)
    {
        world.Shelters.Remove(tile, out var s);
        StandWaiting(world, tile);
        return s;
    }

    public static bool ReplacedBy(ShelterState standing, ShelterKind? replaces) =>
        standing.Kind == replaces && standing.FromFind == null && standing.Materials != null;

    internal static void TakeDown(World world, Agent by, TileId tile, List<WorldEvent> events)
    {
        world.Shelters.Remove(tile, out var s);
        var back = s?.Materials ?? throw new InvalidOperationException($"{tile}: no built shelter to take down");
        var returned = Items.KgByResource(back);
        events.Add(new ShelterTakenDown(world.Minute, by.Id, tile, s.Name, returned));
        Items.Receive(world, by, back, events);
    }

    /// One shelter to a tile, and nothing is pushed off it. Behind a tent, a snow shelter or one being
    /// built, the find waits (World.WaitingShelters) and stands once the tile is free. A half-built
    /// frame is finished, never stranded; finished, it stands for good, and so does a natural shelter:
    /// behind one the find is only discovered. Repeat finds and repeat discoverers add nothing.
    public static void Found(World world, PoolId id, ShelterFind find)
    {
        var standing = At(world, id.Tile);
        if (standing?.FromFind == id.Index) return;
        bool building = BuildingShelter(world, id.Tile);
        if (standing == null && !building) Place(world, id.Tile, find.Shelter, null, NaturalCause, id.Index);
        else if (standing == null || IsTemporary(standing)) world.WaitingShelters.TryAdd(id.Tile, id.Index);
    }

    static bool BuildingShelter(World world, TileId tile) =>
        world.Projects.TryGetValue(tile, out var p) && Recipes.Get(p.Recipe).Result.Shelter != null;

    static (ShelterDef Def, int Index)? Waiting(World world, TileId tile) =>
        world.WaitingShelters.TryGetValue(tile, out int index) && !BuildingShelter(world, tile)
            ? (((ShelterFind)Pools.At(world, tile)[index]).Shelter, index) : null;

    static void StandWaiting(World world, TileId tile)
    {
        if (Waiting(world, tile) is not var (def, index)) return;
        world.WaitingShelters.Remove(tile);
        Place(world, tile, def, null, NaturalCause, index);
    }

    public static double Quality(ShelterState s) => (s.InsulationLevel + s.OverheadLevel + s.WindLevel) / 3.0;
    public static bool IsDestroyed(ShelterState s) => Quality(s) <= 0.05;

    public static ShelterCover CoverNow(World world, TileId tile, bool stationary) =>
        stationary && At(world, tile) is { } s ? new(s.InsulationLevel, s.OverheadLevel, s.WindLevel) : default;

    public static void Damage(ShelterState s, double amount)
    {
        s.InsulationLevel = Math.Max(0, s.InsulationLevel - amount);
        s.OverheadLevel = Math.Max(0, s.OverheadLevel - amount);
        s.WindLevel = Math.Max(0, s.WindLevel - amount);
    }

    public static void Repair(ShelterState s, double amount)
    {
        s.InsulationLevel = Math.Min(s.InsulationCap, s.InsulationLevel + amount);
        s.OverheadLevel = Math.Min(s.OverheadCap, s.OverheadLevel + amount);
        s.WindLevel = Math.Min(s.WindCap, s.WindLevel + amount);
    }

    public static double Level(ShelterState s, ShelterStat stat) => stat switch
    {
        ShelterStat.Insulation => s.InsulationLevel,
        ShelterStat.Overhead => s.OverheadLevel,
        _ => s.WindLevel,
    };

    public static double Cap(ShelterState s, ShelterStat stat) => stat switch
    {
        ShelterStat.Insulation => s.InsulationCap,
        ShelterStat.Overhead => s.OverheadCap,
        _ => s.WindCap,
    };

    /// Gain is 0.05 x effectiveness x room left under the cap, per piece.
    public static double Improve(ShelterState s, ShelterStat stat, Resource material, double pieces)
    {
        double cur = Level(s, stat), cap = Cap(s, stat);
        double gain = Math.Min(cap - cur, 0.05 * Effectiveness(material, stat) * Math.Max(0, 1 - cur / cap) * pieces);
        gain = Math.Max(0, gain);
        switch (stat)
        {
            case ShelterStat.Insulation: s.InsulationLevel += gain; break;
            case ShelterStat.Overhead: s.OverheadLevel += gain; break;
            default: s.WindLevel += gain; break;
        }
        return gain;
    }

    // Invented: about a day at 35 °F, an afternoon at 50 °F. A fire inside does not melt it.
    const double MeltPerHourPerF = 0.01;

    /// Before anyone lives the minute, so every reader sees the shelter as it is. Wind chill is felt by a
    /// body, it does not melt snow, hence Exposure.Surface.
    public static void Melt(World world, List<WorldEvent> events)
    {
        if (world.Minute % 60 != 0) return;
        foreach (var (tile, s) in world.Shelters.Where(kv => Kinds[kv.Value.Kind].IsSnow).ToList())
        {
            bool stoodAllHour = s.MeltsThisHour;
            s.MeltsThisHour = true;
            if (!stoodAllHour) continue;
            double airF = Exposure.Surface(world, tile, world.Minute - 60).AirTemperatureF;
            if (airF > 32) Damage(s, MeltPerHourPerF * (airF - 32));
            if (!IsDestroyed(s)) continue;
            world.Shelters.Remove(tile);
            events.Add(new ShelterCollapsed(world.Minute, tile, s.Name));
            StandWaiting(world, tile);
        }
    }

    public static readonly IReadOnlyDictionary<Resource, ShelterMaterial> Materials = Content.Tables.ShelterMaterials;

    static readonly Resource[] ShelterMaterials = [.. Materials.Where(m => m.Value.Shelter).Select(m => m.Key)];

    public static double Effectiveness(Resource r, ShelterStat stat)
    {
        var m = Materials.TryGetValue(r, out var v) ? v : throw new KeyNotFoundException($"{r} is not a shelter material");
        return stat switch { ShelterStat.Insulation => m.Insulating, ShelterStat.Overhead => m.Waterproof, _ => m.Structural };
    }

    public static readonly IReadOnlyDictionary<BeddingKind, BeddingProps> Beddings = Content.Tables.Beddings;
    // Bedding has no wind or ground flags: ground protection comes from quality alone.

    /// Replaces the bed there, never with one of its own kind: the kind is the feature's index (LocationFeatures.BeddingAt).
    public static void PlaceBedding(World world, TileId tile, BeddingKind kind, Cause cause)
    {
        if (world.Beddings.TryGetValue(tile, out var was) && was.Kind == kind) throw new InvalidOperationException($"{tile} already has {kind} bedding");
        world.Beddings[tile] = new(kind, cause);
    }

    /// The bedding on the tile, read through its location feature.
    public static BeddingProps? BeddingOn(World world, TileId tile) =>
        LocationFeatures.BeddingAt(world, tile) is { } bedding ? Bedding(world, bedding) : null;

    public static BeddingProps Bedding(World world, LocationFeature bedding)
    {
        LocationFeatures.Require(world, bedding);
        return Beddings[world.Beddings[bedding.Tile].Kind];
    }

    public static double GroundProtectionLevel(BeddingProps? bedding) => bedding == null ? 0 : Math.Clamp(0.5 + bedding.QualityPct * 0.4, 0, 0.95);

    /// Work on the shelter here, a minute at a time.
    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<ImproveShelter>("improveshelter")
        {
            Refuse = Refusal,
            Begin = (world, a, _) => { Begin(world, a); return default; },
            Minute = (world, agent, d, events) => Minute(world, agent, d.Activity, events),
            Holds = Hold.Busy,
            Chunking = Chunking.InChunks,
            Page = _ => "improve",
            Seen = SeenActivity.Building,
            Offer = (world, agent, i, v) => v with
            {
                Resource = i.Material,
                Variants = Verbs.Ways(world, Verbs.ShelterMaterials(Items.Totals(Items.PackOf(agent)!).Select(x => x.Resource))
                    .Select(r => ($"with {Names.Of(r)}", (Activity)(i with { Material = r }))), v.Minutes),
            },
        },
        new ActivityDef<PackTent>("packtent")
        {
            Refuse = Refusal,
            Begin = (world, a, _) => { Begin(world, a); return default; },
            Minute = (world, agent, d, events) => Minute(world, agent, d.Activity, events),
            Holds = Hold.Busy,
            Page = _ => "pack",
            Seen = SeenActivity.Packing,
        },
    ];

    public static readonly StopReason BuiltReason = StopReason.Finished("built"), Packed = StopReason.Finished("packed"),
        AsGoodAsItGets = StopReason.Finished("as good as it gets");

    /// Building something placed, as Make's placed recipes: on the legs and with the hands.
    static Refusal? BodyRefusal(World world, Agent agent) => Crippled.Refusal(world, agent, Faculty.Speed, Faculty.Dexterity);

    public static Refusal? Refusal(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        if (activity is ImproveShelter && BodyRefusal(world, agent) is { } crippled) return crippled;
        var pack = Items.Pack(world, agent.Id);
        var tile = agent.Tile;
        switch (activity)
        {
            case ImproveShelter i:
                {
                    if (Work.TooDarkToWork(world, agent)) return Work.Dark;
                    if (At(world, tile) is not { } s || IsDestroyed(s)) return new("there's no shelter here to improve", new MissingState(Lack.Shelter));
                    if (Conditions.Refusal(world, agent.Id, LocationFeatures.ShelterAt(world, tile)!.Value) is { } barred) return barred;
                    if (!ShelterMaterials.Contains(i.Material)) return new($"{Names.Cap(Names.Of(i.Material))} is no use on a shelter");
                    if (Items.Have(pack, i.Material) <= 0 && !IsWorking(s, i))
                        return new($"you have no {Names.Of(i.Material)}", new MissingResource(i.Material, Materials[i.Material].PieceKg));
                    if (Cap(s, i.Stat) - Level(s, i.Stat) < 1e-9) return new($"this {s.Name.ToLowerInvariant()}'s {Names.Of(i.Stat)} can't be improved further");
                    return null;
                }
            case PackTent:
                if (At(world, tile)?.Tent == null) return new("there's no tent to pack up here");
                return Conditions.Refusal(world, agent.Id, LocationFeatures.ShelterAt(world, tile)!.Value);
            default: throw new NotSupportedException(activity.GetType().Name);
        }
    }

    /// The piece this improvement is part-way through: its material, going into its stat.
    static bool IsWorking(ShelterState s, ImproveShelter i) =>
        s.WorkingPiece == i.Material && s.WorkingPieceStat == i.Stat && s.WorkingPieceLeftPct > 1e-9;

    public static Gear? CarriedTent(Inventory pack) => pack.Gear.FirstOrDefault(g => Tents.ContainsKey(g.Kind));

    public static void Begin(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        var pack = Items.Pack(world, agent.Id);
        if (activity is PackTent)
        {
            var s = Remove(world, agent.Tile)!;
            s.Tent!.TentLevels = new ShelterCover(s.InsulationLevel, s.OverheadLevel, s.WindLevel);
            pack.Gear.Add(s.Tent);
        }
    }

    /// Returns why the work stops, if it does.
    public static StopReason? Minute(World world, Agent agent, Activity activity, List<WorldEvent> events)
    {
        var tile = agent.Tile;
        switch (activity)
        {
            case ImproveShelter i:
                {
                    if (Work.TooDarkToWork(world, agent)) return Work.TooDarkStop;
                    if (BodyRefusal(world, agent) is { } crippled) return StopReason.Interrupted(crippled.Reason);
                    if (At(world, tile) is not { } s) return StopReason.Interrupted("the shelter is gone");
                    var pack = Items.Pack(world, agent.Id);
                    double pieces = 1.0 / 10 / Work.BodyTimeFactor(world, agent, tile, i) / Work.LightTimeFactor(world, tile);
                    if (!Items.IsDiscrete(i.Material)) pieces = Items.Take(pack, i.Material, Materials[i.Material].PieceKg * pieces) / Materials[i.Material].PieceKg;
                    else
                    {
                        // A whole piece comes out of the pack when its work begins, and is worked in over the minutes after.
                        if (!IsWorking(s, i))
                        {
                            // A piece left part-worked for another stat or of another material is already in the shelter:
                            // its rest counts in full, for the stat it was going into.
                            if (s.WorkingPiece is Resource other && s.WorkingPieceStat is ShelterStat was && s.WorkingPieceLeftPct > 1e-9)
                                Improve(s, was, other, s.WorkingPieceLeftPct);
                            Items.TakePieces(pack, i.Material, 1);
                            (s.WorkingPiece, s.WorkingPieceStat, s.WorkingPieceLeftPct) = (i.Material, i.Stat, 1);
                        }
                        pieces = Math.Min(pieces, s.WorkingPieceLeftPct);
                        s.WorkingPieceLeftPct -= pieces;
                        if (s.WorkingPieceLeftPct <= 1e-9) (s.WorkingPiece, s.WorkingPieceStat) = (null, null);
                    }
                    Improve(s, i.Stat, i.Material, pieces);
                    if (Items.Have(pack, i.Material) <= 0 && !IsWorking(s, i)) return StopReason.Interrupted($"out of {Names.Of(i.Material)}");
                    return Cap(s, i.Stat) - Level(s, i.Stat) < 1e-9 ? AsGoodAsItGets : null;
                }
            case PackTent: return Packed;
            default: throw new NotSupportedException(activity.GetType().Name);
        }
    }
}
