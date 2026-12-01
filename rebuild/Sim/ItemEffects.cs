namespace Survival;

/// Every piece and amount a pack, pile, cache or station holds, and every carcass, steps once a world minute through the
/// one kernel (Effects.Next), in the air where it is (decisions/2026-11-21-item-effects-tick-every-minute.md).
public static class ItemEffects
{
    static readonly EffectGrowth[] NoGrowth = [];

    /// Spoiling's curve and air bands (effects.json): a carcass's staging hours age by the same bands.
    internal static GrowthDef SpoilingGrowth => Content.Tables.Effects[EffectKind.Spoiling].Growth!;

    public static HeldEffect[] SpoilingAt(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    public static FreezingDef Freezing => Content.Tables.Effects[EffectKind.Frozen].Freezing!;

    internal readonly record struct ItemAir(double AirF, double InsulationLevel)
    {
        public static ItemAir Of(StandingExposure e) => new(e.ItemAirF, e.InsulationLevel);
    }

    /// After the fires and stations step and before anyone lives the minute (Scheduler.Minute), so a thing handed over or
    /// finished this minute is stepped exactly once. A holder reads its air only when something in it changes.
    internal static void Minute(World world)
    {
        foreach (var agent in world.Agents.Values)
            if (agent.Mind is PersonMind person)
                Step(person.Pack, () => new(Exposure.At(world, agent.Tile, Cover.Packed(agent.Id)).ItemAirF, 0));
        foreach (var tile in Items.PileTilesOf(world))
            if (world.Tiles[tile].Pile is { } pile) Step(pile, () => StandingAir(world, tile));
        foreach (var c in world.Caches.Values)
            Step(c.Contents, () => ItemAir.Of(Exposure.InCache(world, c, world.Minute)));
        foreach (var (id, s) in world.Stations)
            Step(s, () => StandingAir(world, world.Fires[id].Tile));
        foreach (var rack in world.Racks.Values)
            Step(rack.Work, () => StandingAir(world, rack.Tile));
        foreach (var tile in Carcasses.TilesWith(world))
        {
            var air = StandingAir(world, tile);
            foreach (var c in world.Tiles[tile].Carcasses!) Carcasses.Step(c, air);
        }
    }

    internal static double StandingAirF(World world, TileId tile) => StandingAir(world, tile).AirF;

    internal static ItemAir StandingAir(World world, TileId tile) =>
        ItemAir.Of(Exposure.Standing(world, tile, world.Minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true)));

    static void Step(Inventory inv, Func<ItemAir> air)
    {
        ItemAir? at = null;
        Items.StepEffects(inv, (r, kg, effects) => Changes(r, effects) ? Next(r, kg, effects, at ??= air()) : null);
    }

    static void Step(StationState s, Func<ItemAir> air)
    {
        ItemAir? at = null;
        ItemAir Air() => at ??= air();
        Step(s.Ready, Air);
        foreach (var t in s.Working)
            if (Changes(t.Input, t.InputEffects ?? [])) t.InputEffects = Next(t.Input, t.InputKg, t.InputEffects ?? [], Air());
    }

    static bool Changes(Resource r, HeldEffect[] effects)
    {
        var def = Items.Resources[r];
        if (def.Freezes || def.SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1) return true;
        foreach (var e in effects) if (Effects.SeverityPerHour(e.Kind) != 0) return true;
        return false;
    }

    internal static HeldEffect[] Next(Resource r, double kg, HeldEffect[] effects, ItemAir air) =>
        Next(effects, Growths(r, kg, air.InsulationLevel), air.AirF);

    /// Frozen is slower by the cube root of the weight and by insulation.
    internal static EffectGrowth[] Growths(Resource r, double kg, double insulationLevel, bool spoils = true)
    {
        var def = Items.Resources[r];
        var growths = new List<EffectGrowth>(2);
        if (spoils && def.SpoilingRateFactor > 0) growths.Add(new(EffectKind.Spoiling, def.SpoilingRateFactor));
        if (def.Freezes)
            growths.Add(new(EffectKind.Frozen, (1 - Math.Clamp(insulationLevel, 0, Exposure.MaxInsulationLevel)) / Math.Cbrt(Math.Max(kg, 1e-3) / Freezing.AtKg)));
        return growths.Count == 0 ? NoGrowth : [.. growths];
    }

    internal static HeldEffect[] Next(HeldEffect[] effects, EffectGrowth[] growths, double airF)
    {
        var next = Effects.Next(EffectHolder.Item, effects, [], 1, airF: airF, growths: growths).ToArray();
        // In kind order, so two things holding the same effects hold them alike, however they came by them.
        if (next.Length > 1) Array.Sort(next, (a, b) => a.Kind.CompareTo(b.Kind));
        return next;
    }

    /// Frozen is kept only if the made thing freezes too and no heat made it.
    public static HeldEffect[]? MadeFrom(HeldEffect[]? input, Resource made, bool heated) =>
        input == null || (Items.Resources[made].Freezes && !heated) ? input : EffectsOrNull(input.Where(e => e.Kind != EffectKind.Frozen));

    public static HeldEffect[] CutFrom(HeldEffect[] carcass, Resource r)
    {
        var def = Items.Resources[r];
        return [.. carcass.Where(e => e.Kind == EffectKind.Spoiling && def.SpoilingRateFactor > 0 || e.Kind == EffectKind.Frozen && def.Freezes)];
    }

    /// A frozen thing's work, slower by how frozen it is, up to the factor when frozen through.
    public static double FrozenSlowing(double factor, double frozen) => 1 + (factor - 1) * frozen;

    public static double FrozenKg(IEnumerable<Piece> pieces) => pieces.Sum(p => p.Kg * p.Severity(EffectKind.Frozen));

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
