namespace Survival;

/// Firewood comes only from axe work, never from foraging or loot.
public enum Resource
{
    Tinder, BirchBark, Amadou, Usnea, Chaga, Stick, PineBranch, BirchBranch, OakBranch, PineFirewood, BirchFirewood, OakFirewood, Bone, Peat,
    RawMeat, CookedMeat, DriedMeat, RawFish, CookedFish, DriedFish, Berries, DriedBerries, Nuts, Roots, Honey,
    Water,
    Stone, Hide, PlantFiber, Sinew, Obsidian, Flint, Pyrite, ScrapedHide, CuredHide, RawFat, Tallow, Charcoal, Rope,
    Ivory, MammothHide, Feather, Beeswax,
    BirchPolypore, RoseHip, JuniperBerry, WillowBark, PineNeedles, PineResin, SphagnumMoss,
    ResinTinder,
    HideStrip, ScrapedMammothHide, CuredMammothHide,
    FibreWrap, PolyporePoultice, MossBandage, SealedBandage,
    UsneaPoultice, ResinSeal,
    WillowBarkTea, ChagaTea, PineNeedleTea,
}

public enum ResourceCategory { Fuel, Food, Water, Medicine, Material }

public enum GearCategory { Tool, Clothing, Accessory }

public enum ToolType { Axe, Knife, FireStriker, HandDrill, BowDrill, WaterContainer, Spear, Club, Torch, Needle, Shovel, Tent, Snare }

public enum EquipSlot { Head, Chest, Legs, Feet, Hands }

public enum WeaponClass { Blade, Blunt, Pierce, Claw, Unarmed }

/// Damage is in units of tissue condition. Thrown is null for what is not made to be thrown.
public sealed record Weapon(double Damage, WeaponClass Class, double BlockChance, double ReachM, ThrownWeapon? Thrown = null);

public sealed record ThrownWeapon(double RangeM, double Accuracy, double Damage);

public enum ResourceForm { Discrete, Continuous }

/// Form is null only in a row the loader refuses. ScentLevel: what a kilo gives off to an animal's nose, on every food only.
/// EatenRawFrom: the least food priority at which an eater who cooks eats it raw; null for food eaten as it comes.
public sealed record ResourceDef(ResourceCategory Category, double KcalPerKg = 0, double HydrationMlPerKg = 0,
    ResourceForm? Form = null, PieceRange? PieceKg = null, double? ScentLevel = null, DressingDef? Dressing = null,
    double NauseaChance = 0, DraughtDef? Draught = null, double SpoilingRateFactor = 0, double WaterPct = 0, double SoaksUpPerKg = 0,
    Priority? EatenRawFrom = null, bool Wood = false)
{
    public bool Discrete => Form == ResourceForm.Discrete;
    /// The water in it at that wet, over its own weight: what it is made of and what it has soaked up.
    public double WaterAt(double wetLevel) => WaterPct + SoaksUpPerKg * wetLevel;
    public double MinPieceKg => PieceKg?.Min ?? double.NaN;
    public double MaxPieceKg => PieceKg?.Max ?? double.NaN;
}

public readonly record struct PieceRange(double Min, double Max);

/// StanchLevel: the share of its injury's bleeding stopped at once; CleanseLevel: the infection taken off at once. InfectionFactor:
/// of an undressed wound's infection build, what still builds while dressed. DoseKg: a continuous remedy's one use; a discrete one's is a piece.
public sealed record DressingDef(double StanchLevel, double DressedHours, bool StaysOnWhenWet = false, double? DoseKg = null,
    double CleanseLevel = 0, double InfectionFactor = 0);

/// A remedy drunk or chewed, acting on the whole body. SeverityDeltas: taken off effects the body has.
/// Gives: effects it leaves, each at a severity for hours. DrinkMl: the water it counts as. DoseKg: one use of a continuous one; a discrete one is a piece.
public sealed record DraughtDef(double? DoseKg = null, IReadOnlyDictionary<EffectKind, double>? SeverityDeltas = null,
    IReadOnlyDictionary<EffectKind, GivenEffect>? Gives = null, double DrinkMl = 0)
{
    /// By content: two loads of one file give equal rows.
    public bool Equals(DraughtDef? other) => other is not null && DoseKg == other.DoseKg && DrinkMl == other.DrinkMl
        && Same(SeverityDeltas, other.SeverityDeltas) && Same(Gives, other.Gives);

    static bool Same<T>(IReadOnlyDictionary<EffectKind, T>? a, IReadOnlyDictionary<EffectKind, T>? b) =>
        (a?.Count ?? 0) == (b?.Count ?? 0) && (a ?? new Dictionary<EffectKind, T>()).All(e => b != null && b.TryGetValue(e.Key, out var v) && Equals(v, e.Value));

    public override int GetHashCode() => HashCode.Combine(DoseKg, DrinkMl, SeverityDeltas?.Count, Gives?.Count);
}

public sealed record GivenEffect(double Severity, double Hours);

/// Insulation is in tenths of a clo over the covered part of the body. ChopFactor: how fast an axe fells and cuts up
/// a tree, the ground stone axe's being 1; every axe states it, and nothing else.
public sealed record GearDef(
    string Name, GearCategory Category, double BaseWeightKg, int MaxDurability, IReadOnlyList<Capability> Capabilities,
    ToolType? Tool = null, Weapon? Weapon = null, EquipSlot? Slot = null,
    double Insulation = 0, double Cushioning = 0, double Toughness = 0, double WaterproofLevel = 0,
    double CapacityBonusKg = 0, double BurnMinutes = 0, double? ChopFactor = null, SnareDef? Snare = null, double WaterLiters = 0)
{
    /// Here, not on Items: Content's validation calls it, and on wasm any call into Items runs Items' initializer, which reads Content.
    public bool CanBeWornTo(int durability) => MaxDurability > 0 && durability >= 0 && durability <= MaxDurability;
}

public sealed record SnareDef(double HoldKg);

/// One discrete item. Durability -1 never wears out; 0 is broken.
public sealed class Gear
{
    public required string Kind { get; init; }
    public int Durability { get; set; } = -1;
    public int MaxDurability { get; init; } = -1;
    /// Minutes of use not yet charged to Durability.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double UseMinutes { get; set; }
    /// A packed tent keeps the levels it stood at, so it pitches again as it was.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ShelterCover? TentLevels { get; set; }
    /// The parts record: the actual pieces and amounts that went in. Null for things found or brought.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Inventory? MadeOf { get; set; }
}

/// A recipe worked on and not finished; its materials went in when the work began.
public sealed class MakeProject
{
    public required string Recipe { get; init; }
    /// A repair's gear kind; the piece itself is in Materials until the work ends.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; init; }
    /// The repaired piece goes back on when the work ends.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Worn { get; init; }
    /// As a whole, warm, dry person would count them.
    public double MinutesDone { get; set; }
    public Inventory Materials { get; init; } = new();
}

public sealed class Inventory
{
    /// Continuous, kilos by resource. Sorted: a Dictionary's order after Remove-then-Add differs from its order freshly loaded.
    public SortedDictionary<Resource, double> Amounts { get; init; } = [];
    /// Discrete: each piece's kilos, lightest first, never an empty list. Both are changed only through Items.
    public SortedDictionary<Resource, List<double>> Pieces { get; init; } = [];
    /// At each piece's index in Pieces. Each array is replaced, never changed, so copies may share it.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<Resource, List<HeldEffect[]>>? PieceEffects { get; set; }
    /// Each continuous amount's effects, mixed by weight as amounts join it; kept only for an amount with some; null for none.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<Resource, HeldEffect[]>? AmountEffects { get; set; }
    public List<Gear> Gear { get; init; } = [];
    /// In a pack, one per recipe, and per target of a repair; a pile may hold several people's. Null when there are none.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<MakeProject>? Projects { get; set; }
}

public readonly record struct Piece(double Kg, HeldEffect[]? Effects = null)
{
    readonly HeldEffect[]? effects = Effects;

    /// Never null, even on a default Piece.
    public HeldEffect[] Effects { get => effects ?? []; init => effects = value; }

    public double Severity(EffectKind kind) => Survival.Effects.Severity(Effects, kind);

    public bool Equals(Piece other) => Kg == other.Kg && Effects.AsSpan().SequenceEqual(other.Effects);

    public override int GetHashCode() => HashCode.Combine(Kg, Effects.Length);
}

/// The pieces a person names, as they saw them; null on an activity is the lightest first. Matched by kilos and nearest
/// effects, which step on every minute. Equal when the pieces are, so the same choice is the same held work.
public sealed record ChosenPieces(IReadOnlyList<Piece> Pieces)
{
    public bool Equals(ChosenPieces? other) => other is not null && Pieces.SequenceEqual(other.Pieces);

    public override int GetHashCode() => Pieces.Aggregate(Pieces.Count, HashCode.Combine);

    public double SumKg() => Pieces.Sum(p => p.Kg);
}

public sealed record Fact(string Label, string Value);

/// What carried gear lets someone do to a location feature. Each gear row in Content/items.json lists its own.
[Flags]
public enum Capability
{
    None = 0,
    Cutting = 1 << 0, Striking = 1 << 1, Prying = 1 << 2, Digging = 1 << 3, Smoke = 1 << 4, Light = 1 << 5,
    Reaching = 1 << 6, Bait = 1 << 7, Spark = 1 << 8, Binding = 1 << 9, Carrying = 1 << 10, Piercing = 1 << 11, Sewing = 1 << 12,
    WaterContainer = 1 << 13,
}

public static class Capabilities
{
    // Light and Bait are not gear rows; they join when verbs need them.
    public static Capability Of(Inventory pack)
    {
        var caps = Capability.None;
        foreach (var g in pack.Gear)
            if (Items.Works(g))
                foreach (var c in Items.Def(g).Capabilities) caps |= c;
        return caps;
    }
}

public static class Items
{
    /// Read from the systems that own each number; nothing written by hand.
    public static IReadOnlyList<Fact> Facts(Resource r)
    {
        var def = Resources[r];
        var facts = new List<Fact> { new("Kind", Names.Title(def.Category)) };
        if (def.PieceKg is { } piece) facts.Add(new("A piece", piece.Min == piece.Max ? Names.Kg(piece.Min) : $"{Names.Kg(piece.Min)} to {Names.Kg(piece.Max)}"));
        if (def.KcalPerKg > 0) facts.Add(new("Food", $"{def.KcalPerKg:0} kcal a kg"));
        if (def.HydrationMlPerKg > 0) facts.Add(new("Water", $"{def.HydrationMlPerKg:0} ml a kg"));
        if (def.NauseaChance > 0) facts.Add(new("Turns the stomach", Names.Pct(def.NauseaChance)));
        facts.AddRange(Fire.Facts(r));
        facts.AddRange(Shelters.Facts(r));
        facts.AddRange(Remedies.Facts(r));
        return facts;
    }

    public static IReadOnlyList<Fact> Facts(Gear g)
    {
        var def = Def(g);
        var facts = new List<Fact> { new("Weight", Names.Kg(WeightKg(g))) };
        if (g.MaxDurability > 0) facts.Add(new("Wear", $"{Math.Max(0, g.Durability)} of {g.MaxDurability} uses left"));
        if (def.Capabilities.Count > 0) facts.Add(new("Good for", string.Join(", ", def.Capabilities.Select(c => Names.Of(c)))));
        if (def.ChopFactor is double chop) facts.Add(new("Chopping", $"×{chop:0.##}"));
        if (def.Weapon is { } w)
        {
            facts.Add(new("Blow", $"{w.Damage:0.##}, reach {w.ReachM:0.#} m"));
            if (w.BlockChance > 0) facts.Add(new("Blocks", Names.Pct(w.BlockChance)));
            if (w.Thrown is { } t) facts.Add(new("Thrown", $"to {t.RangeM:0} m, hits {Names.Pct(t.Accuracy)}"));
        }
        if (def.Insulation > 0) facts.Add(new("Warmth", $"{CloValue(g):0.##} clo"));
        if (def.WaterproofLevel > 0) facts.Add(new("Keeps out wet", Names.Pct(def.WaterproofLevel)));
        if (def.CapacityBonusKg > 0) facts.Add(new("Carries", $"+{Names.Kg(def.CapacityBonusKg)}"));
        if (def.BurnMinutes > 0) facts.Add(new("Burns", Names.Hours(def.BurnMinutes / 60)));
        return facts;
    }

    public const double BaseCapacityKg = 15;
    const double CloPerInsulationPoint = 10.0;

    public static readonly IReadOnlyDictionary<Resource, ResourceDef> Resources = Content.Tables.Resources;

    public static readonly IReadOnlyDictionary<string, GearDef> GearKinds = Content.Tables.Gear;

    /// Sums to 1.
    public static readonly IReadOnlyDictionary<EquipSlot, double> SlotCoverage = Content.Tables.SlotCoverage;

    /// Worn clothes take no pack room; the load limit allows for the starting outfit, so dressed so, a full pack is a full load.
    public static readonly double ClothingAllowanceKg = ClothingWeightKg(StartingClothes());

    public static GearDef Def(Gear g) =>
        GearKinds.TryGetValue(g.Kind, out var d) ? d : throw new KeyNotFoundException($"No gear kind '{g.Kind}'");

    public static Gear Make(string kind, int? durability = null)
    {
        if (!GearKinds.TryGetValue(kind, out var d)) throw new KeyNotFoundException($"No gear kind '{kind}'");
        if (durability is int n && !d.CanBeWornTo(n))
            throw new ArgumentOutOfRangeException(nameof(durability), n, $"{kind} wears from {d.MaxDurability} to 0");
        return new Gear { Kind = kind, Durability = durability ?? d.MaxDurability, MaxDurability = d.MaxDurability };
    }


    public static double ConditionPct(Gear g) => g.MaxDurability <= 0 ? 1.0 : g.Durability <= 0 ? 0.0 : (double)g.Durability / g.MaxDurability;
    public static bool Works(Gear g) => g.Durability != 0;
    public static double WeightKg(Gear g) => Def(g).BaseWeightKg * (0.75 + 0.25 * ConditionPct(g));
    public static bool Use(Gear g)
    {
        if (g.Durability == -1) return true;
        if (g.Durability == 0) return false;
        g.Durability--;
        return g.Durability > 0;
    }

    /// One Use every minutesPerUse, so splitting work into sessions cannot change what it costs the tool.
    public static void UseFor(Gear g, double minutes, double minutesPerUse)
    {
        g.UseMinutes += minutes;
        while (g.UseMinutes >= minutesPerUse - 1e-9)
        {
            g.UseMinutes -= minutesPerUse;
            Use(g);
        }
    }

    public static double CloValue(Gear g) => Def(g).Insulation * CloPerInsulationPoint * ConditionPct(g);

    /// The clo of what is worn in one slot, over that slot's own skin rather than the whole body.
    public static double SlotClo(IEnumerable<Gear> worn, EquipSlot slot) => worn.Where(g => Def(g).Slot == slot).Sum(CloValue);

    public static double ClothingClo(IEnumerable<Gear> worn) => worn.Sum(g => SlotCoverage[Def(g).Slot!.Value] * CloValue(g));
    public static double ClothingWeightKg(IEnumerable<Gear> worn) => worn.Sum(WeightKg);

    public static bool IsDiscrete(Resource r) => Resources[r].Discrete;

    public static double Have(Inventory inv, Resource r) =>
        inv.Pieces.TryGetValue(r, out var pieces) ? pieces.Sum() : inv.Amounts.GetValueOrDefault(r);

    public static int Count(Inventory inv, Resource r) => inv.Pieces.TryGetValue(r, out var pieces) ? pieces.Count : 0;

    public static double? LightestKg(Inventory inv, Resource r) => inv.Pieces.TryGetValue(r, out var pieces) ? pieces[0] : null;

    public static IEnumerable<(Resource Resource, double Kg)> Totals(Inventory inv) =>
        inv.Amounts.Select(kv => (kv.Key, kv.Value)).Concat(inv.Pieces.Select(kv => (kv.Key, kv.Value.Sum()))).OrderBy(x => x.Item1);

    public static SortedDictionary<Resource, double> KgByResource(Inventory inv) => new(Totals(inv).ToDictionary(x => x.Resource, x => x.Kg));

    public static bool HasResources(Inventory inv) => inv.Amounts.Count > 0 || inv.Pieces.Count > 0;

    public static bool IsEmpty(Inventory inv) => !HasResources(inv) && inv.Gear.Count == 0 && inv.Projects is not { Count: > 0 };

    /// A continuous amount, with its effects mixed into what is held by weight. A discrete resource comes in pieces.
    public static void Add(Inventory inv, Resource r, double kg, HeldEffect[]? effects = null)
    {
        if (IsDiscrete(r)) throw new InvalidOperationException($"{r} is discrete: add it piece by piece");
        if (kg < 0 || double.IsNaN(kg)) throw new ArgumentOutOfRangeException(nameof(kg), kg, $"Cannot add {kg} kg of {r}");
        CheckEffects(effects ?? []);
        if (kg == 0) return;
        double have = inv.Amounts.GetValueOrDefault(r);
        inv.Amounts[r] = have + kg;
        SetAmountEffects(inv, r, ItemEffects.Mix(AmountEffectsOf(inv, r), have, effects ?? [], kg));
    }

    public static HeldEffect[] AmountEffectsOf(Inventory inv, Resource r) => inv.AmountEffects?.GetValueOrDefault(r) ?? [];

    internal static void SetAmountEffects(Inventory inv, Resource r, HeldEffect[] effects)
    {
        if (effects.Length > 0 && inv.Amounts.ContainsKey(r)) (inv.AmountEffects ??= [])[r] = effects;
        else if (inv.AmountEffects?.Remove(r) == true && inv.AmountEffects.Count == 0) inv.AmountEffects = null;
    }

    /// next gives a thing's effects after the minute, or null where nothing changes.
    internal static void StepEffects(Inventory inv, Func<Resource, double, HeldEffect[], HeldEffect[]?> next)
    {
        foreach (var (r, pieces) in inv.Pieces)
        {
            var all = inv.PieceEffects?.GetValueOrDefault(r);
            for (int i = 0; i < pieces.Count; i++)
            {
                if (next(r, pieces[i], all?[i] ?? []) is not { } stepped) continue;
                if (all == null)
                {
                    if (stepped.Length == 0) continue;
                    (inv.PieceEffects ??= [])[r] = all = [.. Enumerable.Repeat(Array.Empty<HeldEffect>(), pieces.Count)];
                }
                all[i] = stepped;
            }
            DropEmptyEffects(inv, r);
        }
        foreach (var (r, kg) in inv.Amounts)
            if (next(r, kg, AmountEffectsOf(inv, r)) is { } stepped) SetAmountEffects(inv, r, stepped);
    }

    static void DropEmptyEffects(Inventory inv, Resource r)
    {
        if (inv.PieceEffects?.GetValueOrDefault(r) is { } all && all.TrueForAll(e => e.Length == 0)) inv.PieceEffects.Remove(r);
        if (inv.PieceEffects is { Count: 0 }) inv.PieceEffects = null;
    }

    static void CheckEffects(HeldEffect[] effects)
    {
        foreach (var e in effects)
            if (!(e.Severity is > 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(effects), e.Severity, $"A held {e.Kind} runs above 0 to 1");
    }

    const double RangeSlackKg = 1e-9;

    public static bool InRange(Resource r, double kg) =>
        Resources[r] is { Discrete: true } d && kg >= d.MinPieceKg - RangeSlackKg && kg <= d.MaxPieceKg + RangeSlackKg;

    /// One unit of a resource in its own form: a piece when discrete, an amount when continuous.
    public static void AddUnit(Inventory inv, Resource r, double kg, HeldEffect[]? effects = null)
    {
        if (IsDiscrete(r)) AddPiece(inv, r, kg, effects);
        else Add(inv, r, kg, effects);
    }

    public static void AddPiece(Inventory inv, Resource r, double kg, HeldEffect[]? effects = null)
    {
        if (!IsDiscrete(r)) throw new InvalidOperationException($"{r} is continuous: it has no pieces");
        if (!InRange(r, kg)) throw new ArgumentOutOfRangeException(nameof(kg), kg, $"A piece of {r} weighs {Resources[r].MinPieceKg}-{Resources[r].MaxPieceKg} kg");
        effects ??= [];
        CheckEffects(effects);
        if (!inv.Pieces.TryGetValue(r, out var pieces)) inv.Pieces[r] = pieces = [];
        int at = pieces.BinarySearch(kg);
        at = at < 0 ? ~at : at;
        var all = inv.PieceEffects?.GetValueOrDefault(r);
        if (all == null && effects.Length > 0) (inv.PieceEffects ??= [])[r] = all = [.. Enumerable.Repeat(Array.Empty<HeldEffect>(), pieces.Count)];
        pieces.Insert(at, kg);
        all?.Insert(at, effects);
    }

    public static void AddPiece(Inventory inv, Resource r, Piece piece) => AddPiece(inv, r, piece.Kg, piece.Effects);

    public static IEnumerable<Piece> PiecesOf(Inventory inv, Resource r)
    {
        if (!inv.Pieces.TryGetValue(r, out var pieces)) yield break;
        var all = inv.PieceEffects?.GetValueOrDefault(r);
        for (int i = 0; i < pieces.Count; i++) yield return new(pieces[i], all?[i]);
    }

    public static IEnumerable<double> SeveritiesOf(Inventory inv, Resource r, EffectKind kind) =>
        IsDiscrete(r) ? PiecesOf(inv, r).Select(p => p.Severity(kind))
        : inv.Amounts.ContainsKey(r) ? [Effects.Severity(AmountEffectsOf(inv, r), kind)] : [];

    /// The pieces' effects mixed by weight, as one amount of them would hold.
    public static HeldEffect[] MixedEffects(Inventory inv, Resource r) =>
        IsDiscrete(r)
            ? PiecesOf(inv, r).Aggregate((Kg: 0.0, Effects: Array.Empty<HeldEffect>()), (all, p) => (all.Kg + p.Kg, ItemEffects.Mix(all.Effects, all.Kg, p.Effects, p.Kg))).Effects
            : AmountEffectsOf(inv, r);

    /// The one way pieces leave an inventory.
    static List<Piece> RemovePieces(Inventory inv, Resource r, int at, int n)
    {
        var pieces = inv.Pieces[r];
        var all = inv.PieceEffects?.GetValueOrDefault(r);
        var taken = Enumerable.Range(at, n).Select(i => new Piece(pieces[i], all?[i])).ToList();
        pieces.RemoveRange(at, n);
        all?.RemoveRange(at, n);
        if (pieces.Count == 0) inv.Pieces.Remove(r);
        DropEmptyEffects(inv, r);
        return taken;
    }

    /// A weight of a discrete r as the fewest even pieces it comes in, one of less than a least piece raised to it.
    public static IReadOnlyList<double> Split(Resource r, double kg)
    {
        var def = Resources[r];
        if (kg <= RangeSlackKg) return [];
        int n = Math.Max(1, (int)Math.Ceiling(kg / def.MaxPieceKg - RangeSlackKg));
        return [.. Enumerable.Repeat(Math.Max(def.MinPieceKg, kg / n), n)];
    }

    /// A weight of r in its own form. Returns the kilos added, which exceed kg only where Split raised a piece to the least.
    public static double AddKg(Inventory inv, Resource r, double kg, HeldEffect[]? effects = null)
    {
        if (!IsDiscrete(r))
        {
            Add(inv, r, kg, effects);
            return kg;
        }
        var pieces = Split(r, kg);
        foreach (double piece in pieces) AddPiece(inv, r, piece, effects);
        return pieces.Sum();
    }

    public static void AddPieces(Inventory inv, Resource r, IEnumerable<double> pieces)
    {
        foreach (var kg in pieces) AddPiece(inv, r, kg);
    }

    public static void AddPieces(Inventory inv, Resource r, IEnumerable<Piece> pieces)
    {
        foreach (var p in pieces) AddPiece(inv, r, p);
    }

    /// Below this, what is left of an amount or of a load is a rounding sliver that goes with the rest.
    public const double SliverKg = 1e-9;

    /// A continuous amount: returns what was taken; a sliver left behind is taken too, so it may exceed kg by up to SliverKg.
    public static double Take(Inventory inv, Resource r, double kg) => Take(inv, r, kg, out _);

    /// Take, also handing back the effects that leave the stack with the amount, for whatever it joins next.
    public static double Take(Inventory inv, Resource r, double kg, out HeldEffect[] effects)
    {
        if (IsDiscrete(r)) throw new InvalidOperationException($"{r} is discrete: take it by the piece");
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot take a negative amount");
        double have = inv.Amounts.GetValueOrDefault(r);
        double taken = Math.Min(have, kg);
        effects = AmountEffectsOf(inv, r);
        if (have - taken <= SliverKg)
        {
            inv.Amounts.Remove(r);
            SetAmountEffects(inv, r, []);
            return have;
        }
        inv.Amounts[r] = have - taken;
        return taken;
    }

    public static List<double> TakePieces(Inventory inv, Resource r, int n) => [.. TakeLightest(inv, r, n).Select(p => p.Kg)];

    static List<Piece> TakeLightest(Inventory inv, Resource r, int n) =>
        !inv.Pieces.TryGetValue(r, out var pieces) || n <= 0 ? [] : RemovePieces(inv, r, 0, Math.Min(n, pieces.Count));

    /// Indexes, lightest first; null when one is not held. Each is of its very kilos, nearest in effects, none twice.
    static List<int>? Match(Inventory inv, Resource r, ChosenPieces chosen)
    {
        var held = PiecesOf(inv, r).ToList();
        var matched = new List<int>();
        foreach (var named in chosen.Pieces)
        {
            int best = -1;
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < held.Count; i++)
                if (!matched.Contains(i) && Math.Abs(held[i].Kg - named.Kg) <= RangeSlackKg && EffectsApart(held[i], named) < nearest)
                    (best, nearest) = (i, EffectsApart(held[i], named));
            if (best < 0) return null;
            matched.Add(best);
        }
        matched.Sort();
        return matched;
    }

    static double EffectsApart(Piece a, Piece b) =>
        a.Effects.Select(e => e.Kind).Union(b.Effects.Select(e => e.Kind)).Sum(k => Math.Abs(a.Severity(k) - b.Severity(k)));

    public static bool Holds(Inventory inv, Resource r, ChosenPieces? chosen) => chosen == null || Match(inv, r, chosen) != null;

    public static double? LightestKg(Inventory inv, Resource r, ChosenPieces? chosen) =>
        chosen == null ? LightestKg(inv, r) : Match(inv, r, chosen) is [int first, ..] ? inv.Pieces[r][first] : null;

    public static (int Count, double Kg) MovePieces(Inventory from, Inventory to, Resource r, int n)
    {
        var moved = TakeLightest(from, r, n);
        AddPieces(to, r, moved);
        return (moved.Count, moved.Sum(p => p.Kg));
    }

    /// The one rule for taking by weight. Discrete: whole pieces, lightest first or in order; the first piece moves if
    /// it fits limitKg, even when kg asks for less than it, then more within both kg and limitKg. Chosen pieces
    /// move instead, kg aside, while they fit limitKg.
    public static double Move(Inventory from, Inventory to, Resource r, double kg, double limitKg = double.PositiveInfinity,
        Func<IEnumerable<Piece>, IEnumerable<Piece>>? order = null, ChosenPieces? chosen = null)
    {
        if (chosen != null && IsDiscrete(r)) return MoveChosen(from, to, r, chosen, limitKg);
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot move a negative amount");
        if (!IsDiscrete(r))
        {
            double amount = Math.Min(kg, Math.Max(0, limitKg));
            if (amount <= 0 || Have(from, r) <= 0) return 0;
            double taken = Take(from, r, amount, out var effects);
            Add(to, r, taken, effects);
            return taken;
        }
        if (kg <= 0 || !from.Pieces.TryGetValue(r, out var pieces)) return 0;
        var ordered = order == null ? null : order(PiecesOf(from, r)).ToList();
        var (n, load) = FirstThatFit(ordered?.ConvertAll(p => p.Kg) ?? pieces, kg, limitKg);
        if (ordered == null) MovePieces(from, to, r, n);
        else
            foreach (var p in ordered.Take(n))
                AddPiece(to, r, RemovePieces(from, r, PiecesOf(from, r).ToList().IndexOf(p), 1)[0]);
        return load;
    }

    /// Move's count by weight: the first piece if it fits limitKg, then more while within both kg and limitKg.
    static (int Count, double LoadKg) FirstThatFit(List<double> kgs, double kg, double limitKg)
    {
        int n = 0;
        double load = 0;
        while (n < kgs.Count && load + kgs[n] <= limitKg + RangeSlackKg && (n == 0 || load + kgs[n] <= kg + RangeSlackKg))
            load += kgs[n++];
        return (n, load);
    }

    static double MoveChosen(Inventory from, Inventory to, Resource r, ChosenPieces chosen, double limitKg)
    {
        var fits = new List<int>();
        double load = 0;
        foreach (int i in Match(from, r, chosen) ?? throw new InvalidOperationException($"A chosen piece of {r} is not held: refuse it first"))
        {
            if (load + from.Pieces[r][i] > limitKg + RangeSlackKg) break;
            load += from.Pieces[r][i];
            fits.Add(i);
        }
        // Highest index first, so each removal leaves the next one's index where it was.
        var moved = Enumerable.Reverse(fits).Select(i => RemovePieces(from, r, i, 1)[0]).ToList();
        AddPieces(to, r, moved);
        return load;
    }

    public static double MoveAll(Inventory from, Inventory to, Resource r) => Move(from, to, r, double.PositiveInfinity);

    /// What Move(kg, limitKg) would move, moving nothing.
    public static double WouldMoveKg(Inventory from, Resource r, double kg, double limitKg = double.PositiveInfinity) =>
        IsDiscrete(r) && kg > 0 && from.Pieces.TryGetValue(r, out var pieces) ? FirstThatFit(pieces, kg, limitKg).LoadKg
        : Have(WouldMove(from, r, kg, limitKg), r);

    public static int WouldMovePieces(Inventory from, Resource r, double kg, double limitKg = double.PositiveInfinity) =>
        Count(WouldMove(from, r, kg, limitKg), r);

    static Inventory WouldMove(Inventory from, Resource r, double kg, double limitKg, ChosenPieces? chosen = null)
    {
        var copy = new Inventory();
        if (from.Pieces.ContainsKey(r)) AddPieces(copy, r, PiecesOf(from, r));
        else if (from.Amounts.TryGetValue(r, out var amount)) Add(copy, r, amount, AmountEffectsOf(from, r));
        var moved = new Inventory();
        Move(copy, moved, r, kg, limitKg, chosen: chosen);
        return moved;
    }

    /// What is left of all once part, moved out of it, is taken away: part's very pieces, its amounts and its gear.
    public static Inventory Without(Inventory all, Inventory part)
    {
        var left = CopyResources(all);
        foreach (var (r, kg) in part.Amounts) Take(left, r, kg);
        foreach (var r in part.Pieces.Keys)
            foreach (var p in PiecesOf(part, r).ToList())
                RemovePieces(left, r, PiecesOf(left, r).ToList().IndexOf(p), 1);
        left.Gear.AddRange(all.Gear.Except(part.Gear));
        return left;
    }

    public static void AddAll(Inventory to, Inventory from)
    {
        foreach (var (r, kg) in from.Amounts.OrderBy(kv => kv.Key)) Add(to, r, kg, AmountEffectsOf(from, r));
        foreach (var r in from.Pieces.Keys.ToList()) AddPieces(to, r, PiecesOf(from, r).ToList());
        to.Gear.AddRange(from.Gear);
        // A dead person's half-made spear lies on their pile.
        if (from.Projects is { Count: > 0 } projects) (to.Projects ??= []).AddRange(projects);
    }

    /// Everything in it, moved into a new inventory: it is left empty.
    public static Inventory TakeEverything(Inventory inv)
    {
        var all = new Inventory();
        AddAll(all, inv);
        inv.Amounts.Clear();
        inv.Pieces.Clear();
        inv.PieceEffects = null;
        inv.AmountEffects = null;
        inv.Gear.Clear();
        inv.Projects = null;
        return all;
    }

    public static Inventory CopyResources(Inventory inv) => new()
    {
        Amounts = new SortedDictionary<Resource, double>(inv.Amounts),
        Pieces = new SortedDictionary<Resource, List<double>>(inv.Pieces.ToDictionary(kv => kv.Key, kv => kv.Value.ToList())),
        PieceEffects = inv.PieceEffects == null ? null : new SortedDictionary<Resource, List<HeldEffect[]>>(inv.PieceEffects.ToDictionary(kv => kv.Key, kv => kv.Value.ToList())),
        AmountEffects = inv.AmountEffects == null ? null : new SortedDictionary<Resource, HeldEffect[]>(inv.AmountEffects),
    };

    public static Gear? Tool(Inventory inv, ToolType type) =>
        inv.Gear.FirstOrDefault(g => Def(g).Tool == type && Works(g));

    public static bool HasCuttingTool(Inventory inv) => Capabilities.Of(inv).HasFlag(Capability.Cutting);

    /// The working axe that chops fastest, the first of those if two match: the one felling picks up.
    public static Gear? Axe(Inventory inv) =>
        inv.Gear.Where(g => Def(g).Tool == ToolType.Axe && Works(g)).OrderByDescending(ChopFactor).FirstOrDefault();

    public static double ChopFactor(Gear? axe) => axe == null ? 1 : Def(axe).ChopFactor ?? 1;

    public static double WeightKg(Inventory inv)
    {
        double gear = 0, projects = 0;
        foreach (var g in inv.Gear) gear += WeightKg(g);
        if (inv.Projects is { } made)
            foreach (var p in made) projects += WeightKg(p.Materials);
        return ResourcesKg(inv) + gear + projects;
    }

    /// Totals summed in its order, without the query: every step and every forecast weighs the pack.
    static double ResourcesKg(Inventory inv)
    {
        if (!HasResources(inv)) return 0;
        double sum = 0;
        using var pieces = inv.Pieces.GetEnumerator();
        bool more = pieces.MoveNext();
        foreach (var (r, kg) in inv.Amounts)
        {
            for (; more && pieces.Current.Key < r; more = pieces.MoveNext()) sum += pieces.Current.Value.Sum();
            sum += kg;
        }
        for (; more; more = pieces.MoveNext()) sum += pieces.Current.Value.Sum();
        return sum;
    }

    /// Null for an agent without hands.
    public static Inventory? PackOf(Agent agent) => Fauna.HasHands(agent) ? agent.Mind.Pack : null;

    public static Inventory Pack(World world, AgentId who) =>
        PackOf(world.Agent(who)) ?? throw new InvalidOperationException($"{who} carries nothing");

    public static double CapacityKg(Inventory pack) =>
        BaseCapacityKg + pack.Gear.Where(g => Def(g).Category == GearCategory.Accessory).Sum(g => Def(g).CapacityBonusKg);

    public static double CarriedKg(Agent agent) =>
        (PackOf(agent) is { } pack ? WeightKg(pack) : 0) + agent.Members.Sum(b => ClothingWeightKg(b.Worn));

    /// Carried only in the water containers, which hang apart from the pack: WaterRoomKg keeps it within them.
    public static bool InContainers(Resource r) => r == Resource.Water;

    public static double PackLoadKg(Inventory pack) => WeightKg(pack) - Have(pack, Resource.Water);

    public static double PackRoomKg(Inventory pack) => CapacityKg(pack) - PackLoadKg(pack);

    public static double WaterCapacityL(Inventory pack) => pack.Gear.Where(Works).Sum(g => Def(g).WaterLiters);

    public static double WaterRoomKg(Inventory pack) => WaterCapacityL(pack) - Have(pack, Resource.Water);

    public static bool WaterIsFull(Inventory pack) => WaterRoomKg(pack) <= SliverKg;

    public static double RoomKg(Inventory pack, Resource r) => InContainers(r) ? WaterRoomKg(pack) : PackRoomKg(pack);

    /// The water shared out over the containers in pack order: carried water is one amount.
    public static IReadOnlyList<(Gear Container, double Liters)> WaterIn(Inventory pack)
    {
        double left = Have(pack, Resource.Water);
        var held = new List<(Gear, double)>();
        foreach (var g in pack.Gear.Where(g => Works(g) && Def(g).WaterLiters > 0))
        {
            double l = Math.Min(left, Def(g).WaterLiters);
            held.Add((g, l));
            left -= l;
        }
        return held;
    }

    public static IReadOnlyList<Gear> WaterContainers(Inventory pack) => [.. WaterIn(pack).Select(x => x.Container)];

    public static double LoadLimitKg(Inventory pack) => CapacityKg(pack) + ClothingAllowanceKg;

    public static double EncumbrancePct(Agent agent) =>
        PackOf(agent) is { } pack ? CarriedKg(agent) / LoadLimitKg(pack) : 0;

    /// Returns what did not fit, dropped on the tile's pile unless dropExcess is false.
    public static Inventory Receive(World world, Agent agent, Inventory gained, List<WorldEvent>? events, bool dropExcess = true)
    {
        var pack = PackOf(agent) ?? throw new InvalidOperationException($"{agent.Id} carries nothing");
        var dropped = new Inventory();
        var rest = CopyResources(gained);
        foreach (var (r, kg) in Totals(gained).ToList())
        {
            double room = Math.Max(0, RoomKg(pack, r));
            // A sliver over capacity rides with the rest of an amount; a piece fits whole or not at all.
            Move(rest, pack, r, kg, IsDiscrete(r) ? room : kg - room <= SliverKg ? kg : room);
            MoveAll(rest, dropped, r);
        }
        foreach (var g in gained.Gear)
        {
            if (WeightKg(g) <= PackRoomKg(pack)) pack.Gear.Add(g);
            else dropped.Gear.Add(g);
        }
        if (dropExcess && !IsEmpty(dropped))
        {
            AddAll(PileAt(world, agent.Tile, new Cause(agent.Id, $"dropped by {Cause.Describe(world, agent.Id)}, pack full")), dropped);
            events?.Add(new Dropped(world.Minute, agent.Id, agent.Tile, Describe(dropped)));
        }
        return dropped;
    }

    /// Receives gained and tells it: what went into the pack as gathered, then what did not as dropped, never both.
    public static void ReceiveAndTell(World world, Agent agent, Inventory gained, List<WorldEvent> events) =>
        TellReceived(world, agent, gained, Receive(world, agent, gained, events: null), events);

    public static void TellReceived(World world, Agent agent, Inventory got, Inventory left, List<WorldEvent> events,
        double? density = null)
    {
        var kept = Without(got, left);
        if (!IsEmpty(kept)) events.Add(new Gathered(world.Minute, agent.Id, agent.Tile, Describe(kept), density));
        if (!IsEmpty(left)) events.Add(new Dropped(world.Minute, agent.Id, agent.Tile, Describe(left)));
    }

    /// Camp storage and dropped things are the same pile: unlimited. The first thing put on an empty pile begins a new pile with this cause and its own id.
    public static Inventory PileAt(World world, TileId tile, Cause made)
    {
        var pile = PileOrNew(world, tile, out var state);
        if (IsEmpty(pile))
        {
            state.PileCause = made;
            state.PileId = world.NextPileId++;
        }
        return pile;
    }

    /// Tests set a scene with this; the game puts things down through PileAt with a cause.
    public static Inventory PileAt(World world, TileId tile)
    {
        var pile = PileOrNew(world, tile, out var state);
        state.PileId ??= world.NextPileId++;
        return pile;
    }

    static Inventory PileOrNew(World world, TileId tile, out TileState state)
    {
        if (!world.Tiles.TryGetValue(tile, out state!)) world.Tiles[tile] = state = new TileState();
        if (state.Pile == null) PileTiles(world).Add(tile);
        return state.Pile ??= new Inventory();
    }

    /// Kept by PileOrNew and TidyPile, the only ways a pile comes or goes; a search across many tiles walks this, not the map.
    public static IReadOnlyCollection<TileId> PileTilesOf(World world) => PileTiles(world);

    static SortedSet<TileId> PileTiles(World world) =>
        world.PileTiles ??= [.. world.Tiles.Where(t => t.Value.Pile != null).Select(t => t.Key)];

    /// The one way anything leaves a pile or a cache, for people and animals alike. Into a pack: Move's rule. With
    /// no pack to go into, it is eaten: bitten, then off the tile's stations. Taken: not at the taker's own camp.
    public static double TakeFrom(World world, AgentId who, CacheId? from, Resource r, double kg, List<WorldEvent> events,
        Inventory? into = null, double limitKg = double.PositiveInfinity, ChosenPieces? chosen = null)
    {
        var taker = world.Agent(who);
        var tile = taker.Tile;
        bool taken = PackOf(taker) == null || taker.Mind.Camp != tile;
        var by = new Cause(who, $"taken by {Cause.Describe(world, who)}");
        double moved = 0;
        var cache = from is CacheId id && Caches.Find(world, id) is { } c && c.Tile == tile ? c : null;
        var pile = from != null ? cache?.Contents : world.Tiles.GetValueOrDefault(tile)?.Pile;
        if (pile != null)
        {
            var to = into ?? new Inventory();
            int had = Count(pile, r);
            var roomToSpare = into != null && !double.IsPositiveInfinity(limitKg) ? WouldMove(pile, r, kg, kg, chosen) : new Inventory();
            moved = into == null && IsDiscrete(r) ? Bite(pile, to, r, kg) : Move(pile, to, r, kg, into == null ? kg : limitKg, chosen: into == null ? null : chosen);
            int pieces = Math.Max(0, had - Count(pile, r));
            if (from is CacheId emptied) Caches.Tidy(world, emptied);
            else TidyPile(world, tile);
            if (moved > 0) events.Add(new PickedUp(world.Minute, who, tile, r, moved, taken, into == null ? 0 : pieces, by));
            if (Have(roomToSpare, r) - moved > SliverKg)
                events.Add(new LeftBehind(world.Minute, who, tile, r, Have(roomToSpare, r) - moved, Count(roomToSpare, r) - pieces, cache?.Kind));
        }
        if (into != null || from != null || kg - moved <= SliverKg) return moved;
        foreach (var (at, ate) in Stations.Eat(world, tile, r, kg - moved))
        {
            events.Add(new PickedUp(world.Minute, who, tile, r, ate, taken, 0, by, at));
            moved += ate;
        }
        return moved;
    }

    /// Whole pieces while they fit, then the rest off the next lightest; what that would leave under a least piece goes too.
    internal static double Bite(Inventory from, Inventory to, Resource r, double kg)
    {
        double moved = Move(from, to, r, kg, kg);
        if (kg - moved <= RangeSlackKg || !from.Pieces.ContainsKey(r)) return moved;
        var piece = TakeLightest(from, r, 1)[0];
        double bite = kg - moved;
        if (InRange(r, piece.Kg - bite)) AddPiece(from, r, piece.Kg - bite, piece.Effects);
        else bite = piece.Kg;
        return moved + bite;
    }

    public static void TidyPile(World world, TileId tile)
    {
        if (world.Tiles.GetValueOrDefault(tile) is not { Pile: Inventory pile } state || !IsEmpty(pile)) return;
        state.Pile = null;
        state.PileCause = null;
        state.PileId = null;
        world.PileTiles?.Remove(tile);
        Map.Tidy(world, tile);
    }

    public static string Describe(Inventory inv) =>
        string.Join(", ", Totals(inv).Select(x => Names.Held(inv, x.Resource))
            .Concat(inv.Gear.Select(g => Def(g).Name))
            .Concat((inv.Projects ?? []).Select(Making.UnfinishedLabel)));

    public static List<Gear> StartingClothes() => [.. Content.Tables.StartingClothes.Select(Make)];

    public static Inventory StartingPack()
    {
        var kit = Content.Tables.StartingPack;
        var pack = new Inventory { Gear = [.. kit.Gear.Select(Make)] };
        foreach (var (r, pieces) in kit.Kg)
            if (IsDiscrete(r)) AddPieces(pack, r, pieces);
            else Add(pack, r, pieces.Aggregate(0.0, (kg, piece) => kg + piece));
        return pack;
    }

    static Gear Make(KitGear k) => Make(k.Kind, k.Durability);

    public const string StartingCampCause = "left at camp";
}
