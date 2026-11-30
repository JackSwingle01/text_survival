namespace Survival;

/// Fuels are resources too (Fire.Props says how they burn): a branch is one thing in a pack, on a pile or on the fire.
/// Firewood comes only from axe work (felling, and the axe items of a wood find), never from foraging or loot.
public enum Resource
{
    Tinder, BirchBark, Amadou, Usnea, Chaga, Stick, PineBranch, BirchBranch, OakBranch, PineFirewood, BirchFirewood, OakFirewood, Bone, Peat,
    RawMeat, CookedMeat, DriedMeat, RawFish, CookedFish, DriedFish, Berries, DriedBerries, Nuts, Roots, Honey,
    Water,
    Stone, Hide, PlantFiber, Sinew, Obsidian, Flint, Pyrite, ScrapedHide, CuredHide, RawFat, Tallow, Charcoal, Rope,
    Ivory, MammothHide, Feather,
    BirchPolypore, RoseHip, JuniperBerry, WillowBark, PineNeedles, PineResin, SphagnumMoss,
    ResinTinder,
    HideStrip, ScrapedMammothHide, CuredMammothHide,
    FibreWrap, PolyporePoultice, MossBandage, SealedBandage,
    UsneaPoultice, ResinSeal,
    WillowBarkTea, ChagaTea, PineNeedleTea,
}

public enum ResourceCategory { Fuel, Food, Water, Medicine, Material }

public enum GearCategory { Tool, Clothing, Accessory }

public enum ToolType { Axe, Knife, FireStriker, HandDrill, BowDrill, WaterContainer, Spear, Club, Torch, Needle, Shovel, Tent }

public enum EquipSlot { Head, Chest, Legs, Feet, Hands }

public enum WeaponClass { Blade, Blunt, Pierce, Claw, Unarmed }

/// Damage is in units of tissue condition (DamageInfo). Thrown is null for what is not made to be thrown.
public sealed record Weapon(double Damage, WeaponClass Class, double BlockChance, double ReachM, ThrownWeapon? Thrown = null);

public sealed record ThrownWeapon(double RangeM, double Accuracy, double Damage);

public enum ResourceForm { Discrete, Continuous }

/// GLOSSARY: Resource, Piece. Form is null only in a row the loader refuses.
/// ScentLevel: what a kilo of it gives off to an animal's nose (Scent), stated for every food and nothing else.
public sealed record ResourceDef(ResourceCategory Category, double KcalPerKg = 0, double HydrationMlPerKg = 0,
    ResourceForm? Form = null, PieceRange? PieceKg = null, double? ScentLevel = null, DressingDef? Dressing = null,
    double NauseaChance = 0, DraughtDef? Draught = null)
{
    public bool Discrete => Form == ResourceForm.Discrete;
    public double MinPieceKg => PieceKg?.Min ?? double.NaN;
    public double MaxPieceKg => PieceKg?.Max ?? double.NaN;
}

public readonly record struct PieceRange(double Min, double Max);

/// A remedy on one open injury: a dressing, or a cleanser (GLOSSARY, Remedy). StanchLevel: the share of its injury's
/// bleeding stopped at once. CleanseLevel: the infection taken off at once. InfectionFactor: of an undressed wound's
/// infection build, what still builds while it is dressed (Infection). DoseKg: one use of a continuous remedy; a discrete one is a piece.
public sealed record DressingDef(double StanchLevel, double DressedHours, bool StaysOnWhenWet = false, double? DoseKg = null,
    double CleanseLevel = 0, double InfectionFactor = 0);

/// A remedy drunk or chewed, acting on the whole body (GLOSSARY, Remedy). SeverityDeltas: taken off effects the body has.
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

/// Instances carry only their kind and wear. Insulation is in tenths of a clo over the covered part of the body.
/// Capabilities is what carrying it lets someone do to a thing (Survival.Capabilities), stated on every row.
/// BurnMinutes is how long a torch burns once lit.
/// ChopFactor: how fast an axe fells and cuts up a tree, the ground stone axe's being 1; every axe states it, and nothing else.
public sealed record GearDef(
    string Name, GearCategory Category, double BaseWeightKg, int MaxDurability, IReadOnlyList<Capability> Capabilities,
    ToolType? Tool = null, Weapon? Weapon = null, EquipSlot? Slot = null,
    double Insulation = 0, double Cushioning = 0, double Toughness = 0, double WaterproofLevel = 0,
    double CapacityBonusKg = 0, double BurnMinutes = 0, double? ChopFactor = null)
{
    /// Here, not on Items: Content's validation calls it, and on wasm any call into Items runs Items' initializer, which reads Content.
    public bool CanBeWornTo(int durability) => MaxDurability > 0 && durability >= 0 && durability <= MaxDurability;
}

/// One discrete item. Durability -1 never wears out; 0 is broken.
public sealed class Gear
{
    public required string Kind { get; init; }
    public int Durability { get; set; } = -1;
    public int MaxDurability { get; init; } = -1;
    /// Minutes of use not yet charged to Durability (Items.UseFor).
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double UseMinutes { get; set; }
    /// A packed tent keeps the levels it stood at, so it pitches again as it was.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ShelterCover? TentLevels { get; set; }
    /// The parts record: the actual pieces and amounts that went in (Making). Null for things found or brought.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Inventory? MadeOf { get; set; }
}

/// A recipe worked on and not finished (GLOSSARY: Project); its materials went in when the work began.
public sealed class MakeProject
{
    public required string Recipe { get; init; }
    /// A repair's gear kind; the piece itself is in Materials until the work ends.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; init; }
    /// The repaired piece was worn, and goes back on when the work ends.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Worn { get; init; }
    /// As a whole, warm, dry person would count them (Recipe.Minutes is the total).
    public double MinutesDone { get; set; }
    public Inventory Materials { get; init; } = new();
}

/// What one agent carries, or a pile on a tile.
public sealed class Inventory
{
    /// Continuous, kilos by resource. Sorted: a Dictionary's order after Remove-then-Add differs from its order freshly loaded.
    public SortedDictionary<Resource, double> Amounts { get; init; } = [];
    /// Discrete: each piece's kilos, lightest first, never an empty list. Both are changed only through Items.
    public SortedDictionary<Resource, List<double>> Pieces { get; init; } = [];
    /// Each piece's decay (GLOSSARY) at its index in Pieces, kept only for a resource with some; null for none.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<Resource, List<double>>? DecayLevels { get; set; }
    public List<Gear> Gear { get; init; } = [];
    /// One per recipe, and per target of a repair; null when there are none.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<MakeProject>? Projects { get; set; }
}

public readonly record struct Piece(double Kg, double DecayLevel = 0);

public static class Items
{
    public const double BaseCapacityKg = 15;
    const double CloPerInsulationPoint = 10.0;

    public static readonly IReadOnlyDictionary<Resource, ResourceDef> Resources = Content.Tables.Resources;

    public static readonly IReadOnlyDictionary<string, GearDef> GearKinds = Content.Tables.Gear;

    /// Sums to 1.
    public static readonly IReadOnlyDictionary<EquipSlot, double> SlotCoverage = Content.Tables.SlotCoverage;

    public static GearDef Def(Gear g) =>
        GearKinds.TryGetValue(g.Kind, out var d) ? d : throw new KeyNotFoundException($"No gear kind '{g.Kind}'");

    /// A piece of a kind, whole or worn to the durability given; a worn piece keeps its kind's maximum.
    public static Gear Make(string kind, int? durability = null)
    {
        if (!GearKinds.TryGetValue(kind, out var d)) throw new KeyNotFoundException($"No gear kind '{kind}'");
        if (durability is int n && !d.CanBeWornTo(n))
            throw new ArgumentOutOfRangeException(nameof(durability), n, $"{kind} wears from {d.MaxDurability} to 0");
        return new Gear { Kind = kind, Durability = durability ?? d.MaxDurability, MaxDurability = d.MaxDurability };
    }


    public static double ConditionPct(Gear g) => g.MaxDurability <= 0 ? 1.0 : g.Durability <= 0 ? 0.0 : (double)g.Durability / g.MaxDurability;
    public static bool Works(Gear g) => g.Durability != 0;
    /// Worn things lose a quarter of their weight as they fall apart.
    public static double WeightKg(Gear g) => Def(g).BaseWeightKg * (0.75 + 0.25 * ConditionPct(g));
    /// Returns whether the tool still works afterwards.
    public static bool Use(Gear g)
    {
        if (g.Durability == -1) return true;
        if (g.Durability == 0) return false;
        g.Durability--;
        return g.Durability > 0;
    }

    /// One Use every minutesPerUse, so splitting a job into sessions cannot change what it costs the tool.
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

    /// The clo of what is worn in one slot, over that slot's own skin (not weighted by SlotCoverage).
    public static double SlotClo(IEnumerable<Gear> worn, EquipSlot slot) => worn.Where(g => Def(g).Slot == slot).Sum(CloValue);

    /// Area-weighted: a bare slot costs its share.
    public static double ClothingClo(IEnumerable<Gear> worn) => worn.Sum(g => SlotCoverage[Def(g).Slot!.Value] * CloValue(g));
    /// The thermal mass that holds warmth.
    public static double ClothingWeightKg(IEnumerable<Gear> worn) => worn.Sum(WeightKg);

    public static bool IsDiscrete(Resource r) => Resources[r].Discrete;

    public static double Have(Inventory inv, Resource r) =>
        inv.Pieces.TryGetValue(r, out var pieces) ? pieces.Sum() : inv.Amounts.GetValueOrDefault(r);

    /// Pieces of a discrete r held; 0 for a continuous one.
    public static int Count(Inventory inv, Resource r) => inv.Pieces.TryGetValue(r, out var pieces) ? pieces.Count : 0;

    public static double? LightestKg(Inventory inv, Resource r) => inv.Pieces.TryGetValue(r, out var pieces) ? pieces[0] : null;

    /// Every resource held with its kilos, in resource order, discrete and continuous alike.
    public static IEnumerable<(Resource Resource, double Kg)> Totals(Inventory inv) =>
        inv.Amounts.Select(kv => (kv.Key, kv.Value)).Concat(inv.Pieces.Select(kv => (kv.Key, kv.Value.Sum()))).OrderBy(x => x.Item1);

    public static SortedDictionary<Resource, double> KgByResource(Inventory inv) => new(Totals(inv).ToDictionary(x => x.Resource, x => x.Kg));

    public static bool HasResources(Inventory inv) => inv.Amounts.Count > 0 || inv.Pieces.Count > 0;

    /// No resources and no gear (projects aside).
    public static bool IsEmpty(Inventory inv) => !HasResources(inv) && inv.Gear.Count == 0;

    /// A continuous amount. A discrete resource comes in pieces (AddPiece).
    public static void Add(Inventory inv, Resource r, double kg)
    {
        if (IsDiscrete(r)) throw new InvalidOperationException($"{r} is discrete: add it piece by piece");
        if (kg < 0 || double.IsNaN(kg)) throw new ArgumentOutOfRangeException(nameof(kg), kg, $"Cannot add {kg} kg of {r}");
        if (kg == 0) return;
        inv.Amounts[r] = inv.Amounts.GetValueOrDefault(r) + kg;
    }

    const double RangeSlackKg = 1e-9;

    public static bool InRange(Resource r, double kg) =>
        Resources[r] is { Discrete: true } d && kg >= d.MinPieceKg - RangeSlackKg && kg <= d.MaxPieceKg + RangeSlackKg;

    public static void AddPiece(Inventory inv, Resource r, double kg, double decay = 0)
    {
        if (!IsDiscrete(r)) throw new InvalidOperationException($"{r} is continuous: it has no pieces");
        if (!InRange(r, kg)) throw new ArgumentOutOfRangeException(nameof(kg), kg, $"A piece of {r} weighs {Resources[r].MinPieceKg}-{Resources[r].MaxPieceKg} kg");
        if (decay < 0 || decay > 1 || double.IsNaN(decay)) throw new ArgumentOutOfRangeException(nameof(decay), decay, "Decay runs from 0 to 1");
        if (!inv.Pieces.TryGetValue(r, out var pieces)) inv.Pieces[r] = pieces = [];
        int at = pieces.BinarySearch(kg);
        at = at < 0 ? ~at : at;
        var decays = inv.DecayLevels?.GetValueOrDefault(r);
        if (decays == null && decay > 0) (inv.DecayLevels ??= [])[r] = decays = [.. Enumerable.Repeat(0.0, pieces.Count)];
        pieces.Insert(at, kg);
        decays?.Insert(at, decay);
    }

    public static void AddPiece(Inventory inv, Resource r, Piece piece) => AddPiece(inv, r, piece.Kg, piece.DecayLevel);

    public static IEnumerable<Piece> PiecesOf(Inventory inv, Resource r)
    {
        if (!inv.Pieces.TryGetValue(r, out var pieces)) yield break;
        var decays = inv.DecayLevels?.GetValueOrDefault(r);
        for (int i = 0; i < pieces.Count; i++) yield return new(pieces[i], decays?[i] ?? 0);
    }

    public static double MeanDecayLevel(Inventory inv, Resource r) =>
        PiecesOf(inv, r).ToList() is { Count: > 0 } all ? all.Sum(p => p.Kg * p.DecayLevel) / all.Sum(p => p.Kg) : 0;

    /// The one way pieces leave an inventory.
    static List<Piece> RemovePieces(Inventory inv, Resource r, int at, int n)
    {
        var pieces = inv.Pieces[r];
        var decays = inv.DecayLevels?.GetValueOrDefault(r);
        var taken = Enumerable.Range(at, n).Select(i => new Piece(pieces[i], decays?[i] ?? 0)).ToList();
        pieces.RemoveRange(at, n);
        decays?.RemoveRange(at, n);
        if (pieces.Count == 0) inv.Pieces.Remove(r);
        if (decays != null && decays.TrueForAll(d => d == 0)) inv.DecayLevels!.Remove(r);
        if (inv.DecayLevels is { Count: 0 }) inv.DecayLevels = null;
        return taken;
    }

    /// A weight of r as it would be fetched: a continuous amount, or the largest pieces r comes in, the last what is
    /// left raised to the least piece. Returns the kilos added, which may exceed kg by less than a least piece.
    public static double AddKg(Inventory inv, Resource r, double kg)
    {
        if (!IsDiscrete(r))
        {
            Add(inv, r, kg);
            return kg;
        }
        var def = Resources[r];
        double added = 0;
        while (kg - added > RangeSlackKg)
        {
            double piece = Math.Max(def.MinPieceKg, Math.Min(def.MaxPieceKg, kg - added));
            AddPiece(inv, r, piece);
            added += piece;
        }
        return added;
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
    public static double Take(Inventory inv, Resource r, double kg)
    {
        if (IsDiscrete(r)) throw new InvalidOperationException($"{r} is discrete: take it by the piece");
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot take a negative amount");
        double have = inv.Amounts.GetValueOrDefault(r);
        double taken = Math.Min(have, kg);
        if (have - taken <= SliverKg) { inv.Amounts.Remove(r); return have; }
        inv.Amounts[r] = have - taken;
        return taken;
    }

    public static List<double> TakePieces(Inventory inv, Resource r, int n) => [.. TakeLightest(inv, r, n).Select(p => p.Kg)];

    static List<Piece> TakeLightest(Inventory inv, Resource r, int n) =>
        !inv.Pieces.TryGetValue(r, out var pieces) || n <= 0 ? [] : RemovePieces(inv, r, 0, Math.Min(n, pieces.Count));

    public static (int Count, double Kg) MovePieces(Inventory from, Inventory to, Resource r, int n)
    {
        var moved = TakeLightest(from, r, n);
        AddPieces(to, r, moved);
        return (moved.Count, moved.Sum(p => p.Kg));
    }

    /// The one rule for taking by weight. A continuous amount moves min(kg, limitKg, held). A discrete one moves
    /// whole pieces, lightest first: always the lightest if it fits limitKg (so asking for less than a piece
    /// gives one piece), then more while the load stays within both kg and limitKg. Returns the kilos moved.
    public static double Move(Inventory from, Inventory to, Resource r, double kg, double limitKg = double.PositiveInfinity)
    {
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot move a negative amount");
        if (!IsDiscrete(r))
        {
            double amount = Math.Min(kg, Math.Max(0, limitKg));
            if (amount <= 0 || Have(from, r) <= 0) return 0;
            double taken = Take(from, r, amount);
            Add(to, r, taken);
            return taken;
        }
        if (kg <= 0 || !from.Pieces.TryGetValue(r, out var pieces)) return 0;
        int n = 0;
        double load = 0;
        while (n < pieces.Count && load + pieces[n] <= limitKg + RangeSlackKg && (n == 0 || load + pieces[n] <= kg + RangeSlackKg))
            load += pieces[n++];
        MovePieces(from, to, r, n);
        return load;
    }

    public static double MoveAll(Inventory from, Inventory to, Resource r) => Move(from, to, r, double.PositiveInfinity);

    /// What Move(kg, limitKg) would move, moving nothing.
    public static double WouldMoveKg(Inventory from, Resource r, double kg, double limitKg = double.PositiveInfinity) =>
        Have(WouldMove(from, r, kg, limitKg), r);

    /// The pieces Move(kg, limitKg) would move; 0 for a continuous resource.
    public static int WouldMovePieces(Inventory from, Resource r, double kg, double limitKg = double.PositiveInfinity) =>
        Count(WouldMove(from, r, kg, limitKg), r);

    static Inventory WouldMove(Inventory from, Resource r, double kg, double limitKg)
    {
        var copy = new Inventory();
        if (from.Pieces.ContainsKey(r)) AddPieces(copy, r, PiecesOf(from, r));
        else if (from.Amounts.TryGetValue(r, out var amount)) copy.Amounts[r] = amount;
        var moved = new Inventory();
        Move(copy, moved, r, kg, limitKg);
        return moved;
    }

    /// What is left of all once part, moved out of it, is taken away: part's very pieces, and its amounts.
    public static Inventory Without(Inventory all, Inventory part)
    {
        var left = CopyResources(all);
        foreach (var (r, kg) in part.Amounts) Take(left, r, kg);
        foreach (var r in part.Pieces.Keys)
            foreach (var p in PiecesOf(part, r).ToList())
                RemovePieces(left, r, PiecesOf(left, r).ToList().IndexOf(p), 1);
        return left;
    }

    public static void AddAll(Inventory to, Inventory from)
    {
        foreach (var (r, kg) in from.Amounts.OrderBy(kv => kv.Key)) Add(to, r, kg);
        foreach (var r in from.Pieces.Keys.ToList()) AddPieces(to, r, PiecesOf(from, r).ToList());
        to.Gear.AddRange(from.Gear);
        // A dead person's half-made spear lies on their pile.
        if (from.Projects is { Count: > 0 } projects) (to.Projects ??= []).AddRange(projects);
    }

    public static Inventory CopyResources(Inventory inv) => new()
    {
        Amounts = new SortedDictionary<Resource, double>(inv.Amounts),
        Pieces = new SortedDictionary<Resource, List<double>>(inv.Pieces.ToDictionary(kv => kv.Key, kv => kv.Value.ToList())),
        DecayLevels = inv.DecayLevels == null ? null : new SortedDictionary<Resource, List<double>>(inv.DecayLevels.ToDictionary(kv => kv.Key, kv => kv.Value.ToList())),
    };

    public static Gear? Tool(Inventory inv, ToolType type) =>
        inv.Gear.FirstOrDefault(g => Def(g).Tool == type && Works(g));

    public static bool HasCuttingTool(Inventory inv) => Capabilities.Of(inv).HasFlag(Capability.Cutting);

    /// The working axe that chops fastest, the first of those if two match: the one felling picks up.
    public static Gear? Axe(Inventory inv) =>
        inv.Gear.Where(g => Def(g).Tool == ToolType.Axe && Works(g)).OrderByDescending(ChopFactor).FirstOrDefault();

    /// How fast an axe chops, against the ground stone axe's 1 (items.json chopFactor); 1 for no axe.
    public static double ChopFactor(Gear? axe) => axe == null ? 1 : Def(axe).ChopFactor ?? 1;

    public static double WeightKg(Inventory inv) =>
        Totals(inv).Sum(x => x.Kg) + inv.Gear.Sum(WeightKg) + (inv.Projects?.Sum(p => WeightKg(p.Materials)) ?? 0);

    /// Null for an agent that carries nothing (a herd).
    public static Inventory? PackOf(Agent agent) => (agent.Mind as PersonMind)?.Pack;

    public static Inventory Pack(World world, AgentId who) =>
        PackOf(world.Agent(who)) ?? throw new InvalidOperationException($"{who} carries nothing");

    public static double CapacityKg(Inventory pack) =>
        BaseCapacityKg + pack.Gear.Where(g => Def(g).Category == GearCategory.Accessory).Sum(g => Def(g).CapacityBonusKg);

    /// Worn clothing included.
    public static double CarriedKg(Agent agent) =>
        (PackOf(agent) is { } pack ? WeightKg(pack) : 0) + agent.Members.Sum(b => ClothingWeightKg(b.Worn));

    public static double EncumbrancePct(Agent agent) =>
        PackOf(agent) is { } pack ? CarriedKg(agent) / CapacityKg(pack) : 0;

    /// What does not fit drops on the tile's pile, or with dropExcess false is only handed back. Null events reports nothing.
    /// Returns what did not fit.
    public static Inventory Receive(World world, Agent agent, Inventory gained, List<WorldEvent>? events, bool dropExcess = true)
    {
        var pack = PackOf(agent) ?? throw new InvalidOperationException($"{agent.Id} carries nothing");
        var dropped = new Inventory();
        var rest = CopyResources(gained);
        foreach (var (r, kg) in Totals(gained).ToList())
        {
            double room = Math.Max(0, CapacityKg(pack) - CarriedKg(agent));
            // A sliver over capacity rides with the rest of an amount; a piece fits whole or not at all.
            Move(rest, pack, r, kg, IsDiscrete(r) ? room : kg - room <= SliverKg ? kg : room);
            MoveAll(rest, dropped, r);
        }
        foreach (var g in gained.Gear)
        {
            if (CarriedKg(agent) + WeightKg(g) <= CapacityKg(pack)) pack.Gear.Add(g);
            else dropped.Gear.Add(g);
        }
        if (dropExcess && !IsEmpty(dropped))
        {
            AddAll(PileAt(world, agent.Tile, new Cause(agent.Id, $"dropped by {Cause.Describe(world, agent.Id)}, pack full")), dropped);
            events?.Add(new Dropped(world.Minute, agent.Id, agent.Tile, Describe(dropped)));
        }
        return dropped;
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

    /// For setting a scene (tests): the game puts things down through PileAt with a cause.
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

    /// Index over World.Tiles, built on first use after a load and kept by PileOrNew and TidyPile, the only ways a pile comes or goes.
    /// What looks for piles across many tiles walks this, not the map.
    public static IReadOnlyCollection<TileId> PileTilesOf(World world) => PileTiles(world);

    static SortedSet<TileId> PileTiles(World world) =>
        world.PileTiles ??= [.. world.Tiles.Where(t => t.Value.Pile != null).Select(t => t.Key)];

    /// The one way anything leaves a pile or a cache (from), for people and animals alike, raising PickedUp with who took it.
    /// Into a pack (into): Move's rule, within limitKg. Into a mouth (into null): kg torn off the lightest pieces, what would
    /// be left under a least piece going too, then (a pile) off the tile's stations (Stations.Eat). Taken: not at the taker's own camp.
    public static double TakeFrom(World world, AgentId who, CacheId? from, Resource r, double kg, List<WorldEvent> events,
        Inventory? into = null, double limitKg = double.PositiveInfinity)
    {
        var taker = world.Agent(who);
        var tile = taker.Tile;
        bool taken = taker.Mind is not PersonMind || Memories.CampOf(world, taker) != tile;
        var by = new Cause(who, $"taken by {Cause.Describe(world, who)}");
        double moved = 0;
        var pile = from is CacheId id ? Caches.Find(world, id) is { } c && c.Tile == tile ? c.Contents : null : world.Tiles.GetValueOrDefault(tile)?.Pile;
        if (pile != null)
        {
            var to = into ?? new Inventory();
            int had = Count(pile, r);
            moved = into == null && IsDiscrete(r) ? Bite(pile, to, r, kg) : Move(pile, to, r, kg, into == null ? kg : limitKg);
            int pieces = Math.Max(0, had - Count(pile, r));
            if (from is CacheId emptied) Caches.Tidy(world, emptied);
            else TidyPile(world, tile);
            if (moved > 0) events.Add(new PickedUp(world.Minute, who, tile, r, moved, taken, into == null ? 0 : pieces, by));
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
        if (InRange(r, piece.Kg - bite)) AddPiece(from, r, piece.Kg - bite, piece.DecayLevel);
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
            .Concat(inv.Gear.Select(g => Def(g).Name)));

    /// New items each call, as is StartingPack.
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

    /// The firewood lying at a new run's camp (items.json startingCamp), on the camp's pile.
    internal static void LayStartingCamp(World world, TileId camp)
    {
        var pile = PileAt(world, camp, new Cause(null, StartingCampCause));
        foreach (var (r, pieces) in Content.Tables.StartingCamp) AddPieces(pile, r, pieces);
    }

    public const string StartingCampCause = "left at camp";
}
