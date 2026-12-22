namespace Survival;

/// Every piece and amount a pack, pile, cache, station or project's materials holds, and every carcass, steps once a world minute through the
/// one kernel (Effects.Next), in the air, weather and ground where it is (decisions/2026-11-21-item-effects-tick-every-minute.md).
public static class ItemEffects
{
    static readonly EffectGrowth[] NoGrowth = [];
    static readonly EffectDrive[] NoDrive = [];

    /// Spoiling's curve and air bands (effects.json): a carcass's staging hours age by the same bands.
    internal static GrowthDef SpoilingGrowth => Content.Tables.Effects[EffectKind.Spoiling].Growth!;

    public static HeldEffect[] SpoilingAt(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    public static FreezingDef Freezing => Content.Tables.Effects[EffectKind.Frozen].Freezing!;

    internal readonly record struct ItemAir(double AirF, double InsulationLevel)
    {
        public static ItemAir Of(StandingExposure e) => new(e.ItemAirF, e.InsulationLevel);
    }

    /// After the fires and stations step and before anyone lives the minute (Scheduler.Minute), so a thing handed over or
    /// finished this minute is stepped exactly once. A holder reads where it is only when something in it may change.
    internal static void Minute(World world)
    {
        foreach (var agent in world.Agents.Values)
            if (Items.PackOf(agent) is { } pack)
            {
                Func<StandingExposure> packed = () => Exposure.At(world, agent.Tile, Cover.Packed(agent.Id)).Packed;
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
        foreach (var t in s.Working)
            if (Next(t.Input, t.InputKg, t.InputEffects ?? [], Here) is { } next) t.InputEffects = next;
    }

    static HeldEffect[]? Next(Resource r, double kg, HeldEffect[] effects, Func<StandingExposure> where, bool packed = false)
    {
        var def = Items.Resources[r];
        bool spoils = def.SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1;
        bool fades = effects.Any(e => Effects.SeverityPerHour(e.Kind) != 0);
        double wet = Effects.Severity(effects, EffectKind.Wet);
        bool wets = def.GetsWet && (wet > 0 || !packed && Wetness.ItemWettingPerMinute(where()) > 0);
        if (!def.Freezes && !spoils && !fades && !wets) return null;
        var here = where();
        var growths = Growths(r, kg, here.InsulationLevel);
        if (!wets) return Next(effects, growths, here.ItemAirF, NoDrive);
        var water = Wetness.ItemNext(new(wet, Effects.Severity(effects, EffectKind.Frozen)), here, 1, r, kg);
        return Next(effects, growths, here.ItemAirF, [EffectDrive.Level(EffectKind.Wet, water.WetLevel), EffectDrive.Level(EffectKind.Frozen, water.FrozenLevel)]);
    }

    /// Frozen is slower by the weight to the two thirds (conduction scales with size squared) and by insulation.
    internal static EffectGrowth[] Growths(Resource r, double kg, double insulationLevel, bool spoils = true)
    {
        var def = Items.Resources[r];
        var growths = new List<EffectGrowth>(2);
        if (spoils && def.SpoilingRateFactor > 0) growths.Add(new(EffectKind.Spoiling, def.SpoilingRateFactor));
        if (def.Freezes)
            growths.Add(new(EffectKind.Frozen, FreezingRate(kg, insulationLevel)));
        return growths.Count == 0 ? NoGrowth : [.. growths];
    }

    internal static double FrozenNext(double frozen, StandingExposure e, double kg, int minutes) =>
        Math.Clamp(frozen + Effects.FreezingPerMinute(Freezing, e.HeatedAirF, FreezingRate(kg, e.InsulationLevel)) * minutes, 0, 1);

    internal static double FreezingRate(double kg, double insulationLevel) =>
        (1 - Math.Clamp(insulationLevel, 0, Exposure.MaxInsulationLevel)) / Math.Pow(Math.Max(kg, 1e-3) / Freezing.AtKg, 2.0 / 3);

    internal static HeldEffect[] Next(HeldEffect[] effects, EffectGrowth[] growths, double airF, EffectDrive[]? drives = null)
    {
        var next = Effects.Next(EffectHolder.Item, effects, drives ?? NoDrive, 1, airF: airF, growths: growths).ToArray();
        if (next.Length > 1) Array.Sort(next, (a, b) => a.Kind.CompareTo(b.Kind));
        return next;
    }

    /// Frozen is kept only if the made thing freezes too and no heat made it; heat clears Stagnant, as boiling would.
    public static HeldEffect[]? MadeFrom(HeldEffect[]? input, Resource made, bool heated) =>
        input == null || ((Items.Resources[made].Freezes || Items.Resources[made].GetsWet) && !heated) ? input
        : EffectsOrNull(input.Where(e => e.Kind != EffectKind.Frozen && !(heated && e.Kind == EffectKind.Stagnant)));

    public static HeldEffect[] CutFrom(HeldEffect[] carcass, Resource r)
    {
        var def = Items.Resources[r];
        return [.. carcass.Where(e => e.Kind == EffectKind.Spoiling && def.SpoilingRateFactor > 0 || e.Kind == EffectKind.Frozen && def.Freezes)];
    }

    /// A frozen thing's work, slower by how frozen it is, up to the factor when frozen through.
    public static double FrozenSlowing(double factor, double frozen) => 1 + (factor - 1) * frozen;

    public static double FrozenKg(Inventory inv, Resource r) => Items.Have(inv, r) * Effects.Severity(Items.MixedEffects(inv, r), EffectKind.Frozen);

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
