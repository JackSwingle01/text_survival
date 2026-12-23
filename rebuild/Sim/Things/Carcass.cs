namespace Survival;

public enum ButcherMode { QuickStrip, Careful, FullProcessing }

/// Authored in Content/butchering.json. Yield factors per resource; anything not named takes 1.
public sealed record ButcherModeProps(double TimeFactor, IReadOnlyDictionary<Resource, double> YieldFactor, double ScentIncrease, double BloodySeverity);

/// A dead animal on a tile, as a tile delta. Its yields are what is left of it.
public sealed class Carcass
{
    public required int Id { get; init; }
    public required string Animal { get; init; }
    public required double BodyWeightKg { get; init; }
    public required long DiedMinute { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Cause? Cause { get; init; }
    /// Whose bones these are: a person's body scattered to them. An animal's dead keep no id.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AgentId? Person { get; init; }
    /// What a finder reads (Remains.ReadingOf), where Cause is what the world knows.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WoundMaker[]? Wounds { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DeathLook? Look { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Species>? EatenBy { get; set; }
    /// Hours dead, each weighted by the air's rot factor: what its staging reads (Remains.StageOf).
    public double EffectiveHours { get; set; }
    /// Its Spoiling and Frozen: the meat cut from it starts here.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public HeldEffect[] Effects { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? LooseMinute { get; set; }
    public Dictionary<Resource, double> Remaining { get; init; } = [];
    /// Meat and fat when it died: how stripped it is now is the share of this left, and a stripped carcass goes to bones sooner.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public double FleshAtDeathKg { get; init; }
    public ButcherMode? Mode { get; set; }
    public double ScentBonus { get; set; }
    /// Minutes of the setup done, before the mode's time factor. Setup is paid once per carcass.
    public double SetupMinutes { get; set; }
    public SortedDictionary<Resource, double> CutKg { get; init; } = [];
    /// Kg yielded so far: what the scrap minimum and meat floor judge.
    public SortedDictionary<Resource, double> YieldKg { get; init; } = [];
    /// Kg yielded but not yet carried off: under the minimum so far, or no room in the pack. It spoils with the carcass.
    public SortedDictionary<Resource, double> Pending { get; init; } = [];
}

public static class Carcasses
{
    const double BaseButcheringMinutes = 30.0, MinutesPerKgYield = 2.75;

    /// Yields relative to a careful butcher's, over a ledger of what full processing recovers: never more than was cut.
    static readonly IReadOnlyDictionary<ButcherMode, ButcherModeProps> Rows = Content.Tables.Butchering;

    public static double ThoroughFactor(Resource r) => Rows[ButcherMode.FullProcessing].YieldFactor.GetValueOrDefault(r, 1);

    static IReadOnlyDictionary<Resource, double> Recovered(IReadOnlyDictionary<Resource, double> careful) =>
        Enum.GetValues<Resource>().Where(r => careful.ContainsKey(r) || Rows[ButcherMode.FullProcessing].YieldFactor.ContainsKey(r))
            .ToDictionary(r => r, r => careful.GetValueOrDefault(r, 1) / ThoroughFactor(r)).AsReadOnly();

    static readonly IReadOnlyDictionary<ButcherMode, ButcherModeProps> Modes =
        Enum.GetValues<ButcherMode>().ToDictionary(m => m, m => Rows[m] with { YieldFactor = Recovered(Rows[m].YieldFactor) }).AsReadOnly();

    public static ButcherModeProps ModeProps(ButcherMode mode) =>
        Modes.TryGetValue(mode, out var props) ? props : throw new ArgumentOutOfRangeException(nameof(mode), mode, null);

    const double MeatOfMusclePct = 0.65;

    internal const double MegafaunaKg = 500;

    /// The meat a carcass of a body with this much muscle holds (before a megafauna's cap): a hunt's forecast reads it too.
    public static double MeatKgOf(double muscleKg) => muscleKg * MeatOfMusclePct;

    /// The meat a kill of the species leaves, on its average build: a forecast's worth of one (Create's rule).
    public static double MeatKcalOf(Species s) =>
        MeatKgOf(SpeciesTable.Of(s).WeightKg * SpeciesTable.Of(s).MusclePct) * Items.Resources[Resource.RawMeat].KcalPerKg;

    /// A forecast: butchering a fresh kill of the species' average build. Kept per species, as every hunt forecast reads it.
    public static int ButcherMinutesOf(Species s, ButcherMode mode) =>
        ForecastMinutes.GetOrAdd((s, mode), static k => AverageButcherMinutes(k.Item1, k.Item2));

    static readonly System.Collections.Concurrent.ConcurrentDictionary<(Species, ButcherMode), int> ForecastMinutes = [];

    static int AverageButcherMinutes(Species s, ButcherMode mode)
    {
        var body = SpeciesTable.Average(s);
        double kg = Yields(body, body.WeightKg > MegafaunaKg, SpeciesTable.Of(s).SpecialYieldsKg).Values.Sum();
        return ButcherMinutes(0, kg, mode);
    }

    static int ButcherMinutes(double setupDoneMinutes, double workKg, ButcherMode mode) =>
        (int)Math.Ceiling((Math.Max(0, BaseButcheringMinutes - setupDoneMinutes) + workKg * MinutesPerKgYield) * ModeProps(mode).TimeFactor);

    static readonly Resource[] Coverings = [Resource.Hide, Resource.MammothHide, Resource.Feather];

    static Dictionary<Resource, double> Yields(BodyState body, bool isMegafauna, IReadOnlyDictionary<Resource, double>? special)
    {
        var y = new Dictionary<Resource, double>();
        bool coveringNamed = special?.Keys.Any(Coverings.Contains) == true;
        foreach (var (r, kg) in special ?? new Dictionary<Resource, double>()) y[r] = kg;
        y[Resource.RawMeat] = MeatKgOf(body.MuscleKg);
        y[Resource.RawFat] = body.FatKg * 0.6;
        y[Resource.Bone] = (body.WeightKg - body.MuscleKg - body.FatKg) * 0.25;
        y[Resource.Sinew] = body.WeightKg * 0.05;
        if (!coveringNamed) y[Resource.Hide] = body.WeightKg * 0.10;
        if (isMegafauna)
        {
            y[Resource.RawMeat] = Math.Min(y[Resource.RawMeat], 80);
            y[Resource.RawFat] = Math.Min(y[Resource.RawFat], 15);
            y[Resource.Bone] = Math.Min(y[Resource.Bone], 8);
            if (y.ContainsKey(Resource.Hide)) y[Resource.Hide] = Math.Min(y[Resource.Hide], 12);
        }
        return y;
    }

    public static Carcass Create(World world, TileId tile, string animal, BodyState body, long diedMinute,
        bool isMegafauna = false, IReadOnlyDictionary<Resource, double>? special = null, Cause? cause = null)
    {
        var y = Yields(body, isMegafauna, special);
        foreach (var r in y.Keys.ToList()) y[r] *= ThoroughFactor(r);
        var c = new Carcass
        {
            Id = world.NextCarcassId++,
            Animal = animal,
            BodyWeightKg = body.WeightKg,
            DiedMinute = diedMinute,
            Remaining = y,
            Cause = cause,
            Wounds = Remains.WoundsOf(body),
            Look = Remains.LookOf(body.DeathCause ?? cause),
            FleshAtDeathKg = y[Resource.RawMeat] + y[Resource.RawFat],
        };
        return Put(world, tile, c);
    }

    /// Bones only, already effectiveHours rotted: what a scattered skeleton leaves. Old bones keep the cause of death.
    public static Carcass Bones(World world, TileId tile, string animal, double bodyWeightKg, double boneKg, long diedMinute, Cause cause, double effectiveHours,
        AgentId? person = null) =>
        Put(world, tile, new Carcass
        {
            Id = world.NextCarcassId++,
            Person = person,
            Animal = animal,
            BodyWeightKg = bodyWeightKg,
            DiedMinute = diedMinute,
            Cause = cause,
            EffectiveHours = effectiveHours,
            Remaining = new() { [Resource.Bone] = boneKg },
        });

    static Carcass Put(World world, TileId tile, Carcass c)
    {
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        (state.Carcasses ??= []).Add(c);
        world.CarcassTiles?.Add(tile);
        if (c.Person != null) world.PeoplesBones = null;
        return c;
    }

    /// Built on first use after a load and kept by Put and Remove, so a search for meat need not walk the map.
    public static IReadOnlyCollection<TileId> TilesWith(World world) =>
        world.CarcassTiles ??= [.. world.Tiles.Where(t => t.Value.Carcasses != null).Select(t => t.Key)];

    /// Everything that rots; what is left once it is gone is bone (and ivory).
    static readonly Resource[] SoftTissue = [Resource.RawMeat, Resource.RawFat, Resource.Hide, Resource.Sinew, Resource.Feather, Resource.MammothHide];

    public static double FleshKg(Carcass c) => c.Remaining.GetValueOrDefault(Resource.RawMeat) + c.Remaining.GetValueOrDefault(Resource.RawFat);

    public static double CutFleshKg(Carcass c) => c.CutKg.GetValueOrDefault(Resource.RawMeat) + c.CutKg.GetValueOrDefault(Resource.RawFat);

    public static bool HasSoftTissue(Carcass c) => HasUncutSoftTissue(c) || SoftTissue.Any(r => c.Pending.GetValueOrDefault(r) > 0);

    public static bool HasUncutSoftTissue(Carcass c) => SoftTissue.Any(r => c.Remaining.GetValueOrDefault(r) > 0);

    /// Cut pieces waiting are already someone's yield, so they stay until the carcass is gone.
    public static void RotAway(Carcass c)
    {
        foreach (var r in SoftTissue)
            if (c.Remaining.ContainsKey(r)) c.Remaining[r] = 0;
    }

    public static void Remove(World world, TileId tile, Carcass c)
    {
        var state = world.Tiles.GetValueOrDefault(tile);
        if (state?.Carcasses?.Remove(c) != true) throw new InvalidOperationException($"Carcass {c.Id} is not on {tile}");
        if (c.Person != null) world.PeoplesBones = null;
        if (state.Carcasses.Count > 0) return;
        state.Carcasses = null;
        world.CarcassTiles?.Remove(tile);
        Map.Tidy(world, tile);
    }

    /// Indexed on first use, and the index dropped whenever a person's bones come or go.
    public static (TileId Tile, Carcass Carcass)? BonesOf(World world, AgentId person)
    {
        world.PeoplesBones ??= TilesWith(world).SelectMany(t => world.Tiles[t].Carcasses!.Where(c => c.Person != null).Select(c => (c.Person!.Value, (t, c.Id))))
            .ToDictionary(x => x.Item1, x => x.Item2);
        return world.PeoplesBones.TryGetValue(person, out var at) ? (at.Tile, Find(world, at.Tile, at.Carcass)!) : null;
    }

    public static Carcass? Find(World world, TileId tile, int id) =>
        world.Tiles.TryGetValue(tile, out var t) ? t.Carcasses?.FirstOrDefault(c => c.Id == id) : null;

    public static double Spoiling(Carcass c) => Effects.Severity(c.Effects, EffectKind.Spoiling);

    public static double Frozen(Carcass c) => Effects.Severity(c.Effects, EffectKind.Frozen);

    /// One minute lived: its Spoiling and Frozen by the raw meat's rule, so the carcass and the meat cut from it never
    /// disagree. Its staging hours, like its Spoiling, stand still while frozen.
    internal static void Step(Carcass c, ItemEffects.ItemAir air)
    {
        var growths = ItemEffects.Growths(Resource.RawMeat, LyingKg(c), 0, air, spoils: HasSoftTissue(c) && Spoiling(c) < 1);
        c.EffectiveHours += Remains.HoursPerMinute(air.AirF) * ItemEffects.StepMinutes * (1 - Effects.MeanSeverity(c.Effects, EffectKind.Frozen, growths, air.AirF, ItemEffects.StepMinutes));
        c.Effects = ItemEffects.Next(c.Effects, growths, air.AirF);
    }

    public static double LyingKg(Carcass c) => TotalRemainingKg(c) + c.Pending.Values.Sum();

    public static void FreezeThrough(Carcass c) =>
        c.Effects = [.. c.Effects.Where(e => e.Kind != EffectKind.Frozen).Append(new HeldEffect(EffectKind.Frozen, 1, false)).OrderBy(e => e.Kind)];

    public static double FrozenTimeFactor(Carcass c) => ItemEffects.FrozenSlowing(ItemEffects.Freezing.ButcherFactor, Frozen(c));

    public static double RawHours(World world, Carcass c) => (world.Minute - c.DiedMinute) / 60.0;

    public static double Scent(World world, Carcass c)
    {
        double h = RawHours(world, c);
        double baseScent = h < 2 ? 0.8 : h < 6 ? 0.6 : h < 12 ? 0.4 : h < 24 ? 0.2 : 0.1;
        return Math.Min(1.0, baseScent + c.ScentBonus) * Survival.Scent.SpoilingFactor(Spoiling(c));
    }

    /// In careful kilograms, as a butcher would cut: the ledger's scale cannot change how long a carcass feeds a pack.
    public static double EatMeat(Carcass c, Species eater, double kg)
    {
        if (kg < 0) throw new ArgumentOutOfRangeException(nameof(kg), kg, "Cannot eat a negative amount");
        double meat = MeatKg(c), bite = Math.Min(meat, kg);
        if (bite <= 0) return 0;
        c.Remaining[Resource.RawMeat] = bite >= meat ? 0 : c.Remaining[Resource.RawMeat] - bite * ThoroughFactor(Resource.RawMeat);
        c.EatenBy = Remains.WithEater(c.EatenBy, eater);
        return bite;
    }

    public static double MeatKg(Carcass c) => c.Remaining.GetValueOrDefault(Resource.RawMeat) / ThoroughFactor(Resource.RawMeat);

    public static double TotalRemainingKg(Carcass c) => c.Remaining.Values.Sum();
    public const double AllCutBelowKg = 0.01;
    public static bool AllCut(Carcass c) => TotalRemainingKg(c) < AllCutBelowKg;

    public static bool CanCut(Resource r, bool hasCuttingTool) => hasCuttingTool || r is not (Resource.Ivory or Resource.MammothHide);

    public static bool AllCut(Carcass c, bool hasCuttingTool) =>
        c.Remaining.Where(x => CanCut(x.Key, hasCuttingTool)).Sum(x => x.Value) < AllCutBelowKg;
    public static bool IsButchered(Carcass c) => AllCut(c) && c.Pending.Count == 0;

    public static int RemainingMinutes(Carcass c, ButcherMode mode, bool hasCuttingTool = true) =>
        ButcherMinutes(c.SetupMinutes, WorkKg(c, hasCuttingTool), mode);

    /// Charged at a careful butcher's yield, so the ledger's scale (ThoroughFactor) takes no longer.
    static double WorkKg(Carcass c, bool hasCuttingTool) =>
        c.Remaining.Where(x => CanCut(x.Key, hasCuttingTool)).Sum(x => x.Value / ThoroughFactor(x.Key));

    public static double Prepare(Carcass c, double minutes, ButcherMode mode)
    {
        double tf = ModeProps(mode).TimeFactor;
        double setup = Math.Min(minutes, Math.Max(0, BaseButcheringMinutes - c.SetupMinutes) * tf);
        c.SetupMinutes = BaseButcheringMinutes - c.SetupMinutes - setup / tf < 1e-9 ? BaseButcheringMinutes : c.SetupMinutes + setup / tf;
        return minutes - setup;
    }

    /// Kilograms removed are linear in minutes, so cutting a minute at a time takes what one long cut does.
    /// skillFactor wins back what clumsy hands and spoiling meat would lose, never more than the method recovers clean.
    public static void Cut(Carcass c, double minutes, bool hasCuttingTool, bool handsImpaired, ButcherMode mode, double skillFactor = 1.0)
    {
        if (minutes <= 0 || AllCut(c, hasCuttingTool)) return;
        var props = ModeProps(mode);
        double fraction = Math.Min(1.0, minutes / (WorkKg(c, hasCuttingTool) * MinutesPerKgYield * props.TimeFactor));
        double handsPct = handsImpaired ? 0.8 : 1.0;
        double meatSpoiledPct = 1.0 - Spoiling(c) * 0.8;
        foreach (var r in c.Remaining.Keys.ToList())
        {
            if (!CanCut(r, hasCuttingTool)) continue;
            double take = c.Remaining[r] * fraction;
            // Steady hands and fresh meat, less the bare-handed tear: a blade never wastes more than hands in the same mode.
            double clean = take * props.YieldFactor.GetValueOrDefault(r, 1) * (hasCuttingTool ? 1 : BareHandsPct(r));
            double penaltyPct = handsPct * (r == Resource.RawMeat ? meatSpoiledPct : 1);
            double kg = Math.Min(clean, clean * penaltyPct * skillFactor);
            c.CutKg[r] = c.CutKg.GetValueOrDefault(r) + take;
            c.Remaining[r] = Math.Max(0, c.Remaining[r] - take);
            if (kg <= 0) continue;
            c.YieldKg[r] = c.YieldKg.GetValueOrDefault(r) + kg;
            AddPending(c, r, kg);
        }
        if (AllCut(c, hasCuttingTool)) Settle(c);
    }

    static void AddPending(Carcass c, Resource r, double kg) => c.Pending[r] = c.Pending.GetValueOrDefault(r) + kg;

    static double BareHandsPct(Resource r) => r switch
    {
        Resource.RawMeat => 0.5,
        Resource.Bone => 0.67,
        Resource.Tinder or Resource.BirchBark or Resource.Amadou or Resource.Usnea or Resource.Chaga or Resource.Stick or Resource.PineBranch or Resource.BirchBranch or Resource.OakBranch or Resource.PineFirewood or Resource.BirchFirewood or Resource.OakFirewood or Resource.Peat or Resource.CookedMeat or Resource.DriedMeat or Resource.RawFish or Resource.CookedFish or Resource.DriedFish or Resource.Berries or Resource.DriedBerries or Resource.Nuts or Resource.Roots or Resource.Honey or Resource.Water or Resource.Stone or Resource.Hide or Resource.PlantFiber or Resource.Sinew or Resource.Obsidian or Resource.Flint or Resource.Pyrite or Resource.ScrapedHide or Resource.CuredHide or Resource.RawFat or Resource.Tallow or Resource.Charcoal or Resource.Rope or Resource.Ivory or Resource.MammothHide or Resource.Feather or Resource.Beeswax or Resource.BirchPolypore or Resource.RoseHip or Resource.JuniperBerry or Resource.WillowBark or Resource.PineNeedles or Resource.PineResin or Resource.SphagnumMoss or Resource.ResinTinder or Resource.HideStrip or Resource.ScrapedMammothHide or Resource.CuredMammothHide or Resource.FibreWrap or Resource.PolyporePoultice or Resource.MossBandage or Resource.SealedBandage or Resource.UsneaPoultice or Resource.ResinSeal or Resource.WillowBarkTea or Resource.ChagaTea or Resource.PineNeedleTea => 0
    };

    /// Judged on everything the carcass gave, never one session's share, so how the work was split cannot change the yield.
    static void Settle(Carcass c)
    {
        // A little meat even from a ptarmigan, if there was that much to begin with.
        double meat = c.YieldKg.GetValueOrDefault(Resource.RawMeat);
        if (meat > 0 && meat < 0.1 && c.CutKg.GetValueOrDefault(Resource.RawMeat) >= 0.1)
        {
            AddPending(c, Resource.RawMeat, 0.1 - meat);
            c.YieldKg[Resource.RawMeat] = 0.1;
        }
        foreach (var (r, kg) in c.YieldKg.ToList())
        {
            if (kg >= MinimumKg(r)) continue;
            c.YieldKg.Remove(r);
            c.Pending.Remove(r);
        }
    }

    /// Waits until a resource has given a keepable piece. The last of it comes in even pieces once none is left to
    /// cut, so a hide comes off whole.

    public static Inventory TakeReady(Carcass c)
    {
        var ready = new Inventory();
        foreach (var (r, kg) in c.Pending.ToList())
        {
            if (c.YieldKg[r] < MinimumKg(r)) continue;
            if (!Items.IsDiscrete(r))
            {
                Items.Add(ready, r, kg);
                c.Pending.Remove(r);
                continue;
            }
            var def = Items.Resources[r];
            var effects = ItemEffects.CutFrom(c.Effects, r);
            double left = kg;
            while (left >= 2 * def.MaxPieceKg)
            {
                Items.AddPiece(ready, r, def.MaxPieceKg, effects);
                left -= def.MaxPieceKg;
            }
            if (c.Remaining.GetValueOrDefault(r) < AllCutBelowKg)
            {
                int n = (int)Math.Ceiling(left / def.MaxPieceKg - 1e-9);
                if (left >= def.MinPieceKg) for (int i = 0; i < n; i++) Items.AddPiece(ready, r, left / n, effects);
                else c.YieldKg[r] -= left;
                left = 0;
            }
            if (left > 1e-12) c.Pending[r] = left;
            else c.Pending.Remove(r);
        }
        return ready;
    }

    /// Already yielded: the next session carries them without cutting or scaling them again. Taken off this minute, at
    /// the carcass's Spoiling, they lose none of it.
    public static void PutBack(Carcass c, Inventory leftovers)
    {
        foreach (var (r, kg) in Items.Totals(leftovers)) AddPending(c, r, kg);
    }

    static double MinimumKg(Resource r) => Items.Resources[r].Discrete ? Items.Resources[r].MinPieceKg : r switch
    {
        Resource.Feather => 0.02 + 1e-12,
        Resource.Tinder or Resource.BirchBark or Resource.Amadou or Resource.Usnea or Resource.Chaga or Resource.Stick or Resource.PineBranch or
            Resource.BirchBranch or Resource.OakBranch or Resource.PineFirewood or Resource.BirchFirewood or Resource.OakFirewood or Resource.Bone or
            Resource.Peat or Resource.RawMeat or Resource.CookedMeat or Resource.DriedMeat or Resource.RawFish or Resource.CookedFish or
            Resource.DriedFish or Resource.Berries or Resource.DriedBerries or Resource.Nuts or Resource.Roots or Resource.Honey or Resource.Water or
            Resource.Stone or Resource.Hide or Resource.PlantFiber or Resource.Sinew or Resource.Obsidian or Resource.Flint or Resource.Pyrite or
            Resource.ScrapedHide or Resource.CuredHide or Resource.RawFat or Resource.Tallow or Resource.Charcoal or Resource.Rope or
            Resource.Ivory or Resource.MammothHide or Resource.Beeswax or Resource.BirchPolypore or Resource.RoseHip or Resource.JuniperBerry or Resource.WillowBark or
            Resource.PineNeedles or Resource.PineResin or Resource.SphagnumMoss or Resource.ResinTinder or Resource.HideStrip or
            Resource.ScrapedMammothHide or Resource.CuredMammothHide or Resource.FibreWrap or Resource.PolyporePoultice or Resource.MossBandage or
            Resource.SealedBandage or Resource.UsneaPoultice or Resource.ResinSeal or Resource.WillowBarkTea or Resource.ChagaTea or
            Resource.PineNeedleTea => 1e-12,
    };
}
