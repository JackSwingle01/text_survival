namespace Survival;

/// Every piece and amount a pack, pile, cache, station or project's materials holds, and every carcass, steps every StepMinutes on the
/// world clock through the one kernel (Effects.Next), in the air, weather and ground where it is (decisions/2026-12-22-calm-animals-and-things-step-five-minutes-at-once.md).
public static class ItemEffects
{
    /// On the clock and never from when a thing was made or moved, so every way of stepping the world agrees.
    public const int StepMinutes = 5;

    static readonly EffectGrowth[] NoGrowth = [];
    static readonly EffectDrive[] NoDrive = [];

    /// Spoiling's curve and air bands (effects.json): a carcass's staging hours age by the same bands.
    internal static GrowthDef SpoilingGrowth => Content.Tables.Effects[EffectKind.Spoiling].Growth!;

    public static HeldEffect[] SpoilingAt(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    public static FreezingDef Freezing => Content.Tables.Effects[EffectKind.Frozen].Freezing!;

    internal readonly record struct ItemAir(double AirF, double HeatedAirF, double InsulationLevel)
    {
        public static ItemAir Of(StandingExposure e) => new(e.ItemAirF, e.HeatedAirF, e.InsulationLevel);
    }

    /// After the fires and stations step and before anyone lives the minute (Scheduler.Minute), so a thing handed over or
    /// finished this minute is stepped at most once. A holder reads where it is only when something in it may change.
    internal static void Minute(World world)
    {
        if (world.Minute % StepMinutes != 0) return;
        foreach (var agent in world.Agents.Values)
            if (Items.PackOf(agent) is { } pack)
            {
                Func<StandingExposure> packed = () => Exposure.At(world, agent.Tile, Cover.Packed(agent.Id)).Packed(Sim.FireProximityFactor(world, agent));
                Step(pack, packed, packed: true);
                foreach (var project in pack.Projects ?? [])
                    Step(project.Materials, packed, packed: true);
            }
        foreach (var tile in Items.PileTilesOf(world))
            if (world.Tiles[tile].Pile is { } pile) Step(pile, () => Standing(world, tile, onGround: true));
        foreach (var (tile, project) in world.Projects)
            Step(project.Materials, () => Standing(world, tile, onGround: true));
        foreach (var c in world.Caches.Values)
            Step(c.Contents, () => Exposure.InCache(world, c, world.Minute));
        foreach (var (id, s) in world.Stations)
            Step(s, () => Standing(world, world.Fires[id].Tile, onGround: false));
        foreach (var rack in world.Racks.Values)
            Step(rack.Work, () => Standing(world, rack.Tile, onGround: false));
        foreach (var tile in Carcasses.TilesWith(world))
        {
            var air = StandingAir(world, tile);
            foreach (var c in world.Tiles[tile].Carcasses!) Carcasses.Step(c, air);
        }
    }

    static StandingExposure Standing(World world, TileId tile, bool onGround) =>
        Exposure.Standing(world, tile, world.Minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true), onGround);

    internal static double StandingAirF(World world, TileId tile) => StandingAir(world, tile).AirF;

    internal static ItemAir StandingAir(World world, TileId tile) => ItemAir.Of(Standing(world, tile, onGround: false));

    /// packed: nothing wets it, so a dry thing reads nothing of where it is.
    static void Step(Inventory inv, Func<StandingExposure> where, bool packed = false)
    {
        StandingExposure? here = null;
        StandingExposure Here() => here ??= where();
        Items.StepEffects(inv, (r, kg, effects) => Next(r, kg, effects, Here, packed));
    }

    static void Step(StationState s, Func<StandingExposure> where)
    {
        StandingExposure? here = null;
        StandingExposure Here() => here ??= where();
        Step(s.Ready, Here);
        foreach (var t in s.Working) Step(t.Put, Here);
    }

    static HeldEffect[]? Next(Resource r, double kg, HeldEffect[] effects, Func<StandingExposure> where, bool packed = false)
    {
        var def = Items.Resources[r];
        bool spoils = def.SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1;
        bool fades = effects.Any(e => Effects.SeverityPerHour(e.Kind) != 0);
        double wet = Effects.Severity(effects, EffectKind.Wet);
        bool wets = def.SoaksUpPerKg > 0 && (wet > 0 || !packed && Wetness.ItemWettingPerMinute(where()) > 0);
        if (def.WaterPct <= 0 && !spoils && !fades && !wets) return null;
        var here = where();
        var water = Wetness.ItemNext(new(wet, Effects.Severity(effects, EffectKind.Frozen)), here, StepMinutes, r, kg);
        return Next(effects, Growths(r, kg, wet, ItemAir.Of(here)), here.ItemAirF,
            [EffectDrive.Level(EffectKind.Wet, water.WetLevel), EffectDrive.Level(EffectKind.Frozen, water.FrozenLevel)]);
    }

    internal static EffectGrowth[] Growths(Resource r, double kg, double wet, ItemAir air, bool spoils = true)
    {
        var def = Items.Resources[r];
        var growths = new List<EffectGrowth>(2);
        if (spoils && def.SpoilingRateFactor > 0) growths.Add(new(EffectKind.Spoiling, def.SpoilingRateFactor));
        if (Freezes(r, wet)) growths.Add(new(EffectKind.Frozen, FreezingRate(r, kg, wet, air.InsulationLevel), air.HeatedAirF));
        return growths.Count == 0 ? NoGrowth : [.. growths];
    }

    public static bool Freezes(Resource r, double wet) => Items.Resources[r].WaterAt(wet) >= Freezing.FromWaterPct - 1e-9;

    internal static double FreezingPerMinute(Resource r, double kg, double wet, StandingExposure e) =>
        Effects.FreezingPerMinute(Freezing, e.HeatedAirF, FreezingRate(r, kg, wet, e.InsulationLevel));

    /// Slower by the weight to the two thirds (conduction scales with size squared), by the water there is to freeze and by insulation.
    static double FreezingRate(Resource r, double kg, double wet, double insulationLevel) =>
        (1 - Math.Clamp(insulationLevel, 0, Exposure.MaxInsulationLevel)) / Math.Pow(Math.Max(kg, 1e-3) / Freezing.AtKg, 2.0 / 3)
        * Freezing.AtWaterPct / Math.Max(Items.Resources[r].WaterAt(wet), Freezing.FromWaterPct);

    internal static HeldEffect[] Next(HeldEffect[] effects, EffectGrowth[] growths, double airF, EffectDrive[]? drives = null)
    {
        var next = Effects.Next(EffectHolder.Item, effects, drives ?? NoDrive, StepMinutes, airF: airF, growths: growths).ToArray();
        if (next.Length > 1) Array.Sort(next, (a, b) => a.Kind.CompareTo(b.Kind));
        return next;
    }

    /// What of a thing's effects what is made of it can hold too; heat thaws it, and clears Stagnant, as boiling would.
    public static HeldEffect[]? MadeFrom(HeldEffect[]? input, Resource made, bool heated) =>
        input == null ? null : EffectsOrNull(input.Where(e =>
            !(heated && (e.Kind is EffectKind.Frozen or EffectKind.Stagnant)) && (e.Kind != EffectKind.Frozen || Freezes(made, Effects.Severity(input, EffectKind.Wet)))));

    public static HeldEffect[] CutFrom(HeldEffect[] carcass, Resource r)
    {
        var def = Items.Resources[r];
        return [.. carcass.Where(e => e.Kind == EffectKind.Spoiling && def.SpoilingRateFactor > 0 || e.Kind == EffectKind.Frozen && Freezes(r, 0))];
    }

    /// A frozen thing's work, slower by how frozen it is, up to the factor when frozen through.
    public static double FrozenSlowing(double factor, double frozen) => 1 + (factor - 1) * frozen;

    public static double FrozenKg(Inventory inv, Resource r) => Items.Have(inv, r) * Effects.Severity(Items.MixedEffects(inv, r), EffectKind.Frozen);

    public static double LiquidWaterKg(Inventory inv) => Items.Have(inv, Resource.Water) - FrozenKg(inv, Resource.Water);

    /// Water runs out from around its ice, so what is liquid comes away first. Ice: how much of what was taken was frozen.
    internal static (double Kg, double IceKg) TakeWater(Inventory inv, double kg)
    {
        double ice = FrozenKg(inv, Resource.Water), iceTaken = Math.Clamp(kg - LiquidWaterKg(inv), 0, ice);
        double taken = Items.Take(inv, Resource.Water, kg), left = Items.Have(inv, Resource.Water);
        if (ice > 0 && left > 0)
            Items.SetAmountEffects(inv, Resource.Water, [.. Items.AmountEffectsOf(inv, Resource.Water)
                .Select(e => e.Kind == EffectKind.Frozen ? e with { Severity = Math.Clamp((ice - iceTaken) / left, 0, 1) } : e).Where(e => e.Severity > 0)]);
        return (taken, iceTaken);
    }

    internal static HeldEffect[]? EffectsOrNull(IEnumerable<HeldEffect> effects) => effects.ToArray() is { Length: > 0 } a ? a : null;

    /// Joined by weight: an effect one lacks counts as none in its kilos.
    public static HeldEffect[] Mix(HeldEffect[] a, double aKg, HeldEffect[] b, double bKg)
    {
        if (a.Length == 0 && b.Length == 0) return [];
        double kg = aKg + bKg;
        if (kg <= 0) return a.Length > 0 ? a : b;
        var mixed = new List<HeldEffect>();
        foreach (var kind in a.Concat(b).Select(e => e.Kind).Distinct().Order())
        {
            double severity = Math.Clamp((aKg * Effects.Severity(a, kind) + bKg * Effects.Severity(b, kind)) / kg, 0, 1);
            if (severity > 0) mixed.Add(new HeldEffect(kind, severity, false));
        }
        return [.. mixed];
    }
}
