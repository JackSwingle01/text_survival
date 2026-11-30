namespace Survival;

/// Every piece and amount a pack, pile, cache or station holds, and every carcass, steps once a world minute through the
/// one kernel (Effects.Next), in the air where it is; a dead person's rot hours step with them (decisions/2026-11-21-item-effects-tick-every-minute.md).
public static class ItemEffects
{
    static readonly EffectGrowth[] NoGrowth = [];

    /// Spoiling's curve and air bands (effects.json): a carcass's staging hours age by the same bands.
    internal static GrowthDef SpoilingGrowth => Content.Tables.Effects[EffectKind.Spoiling].Growth!;

    public static HeldEffect[] SpoilingAt(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    /// After the fires and stations step and before anyone lives the minute (Scheduler.Minute), so a thing handed over or
    /// finished this minute is stepped exactly once. A holder reads its air only when something in it changes.
    internal static void Minute(World world)
    {
        foreach (var agent in world.Agents.Values)
            if (agent.Mind is PersonMind person)
                Step(person.Pack, () => Exposure.At(world, agent.Tile, Cover.Packed(agent.Id)).ItemAirF);
        foreach (var tile in Items.PileTilesOf(world))
            if (world.Tiles[tile].Pile is { } pile) Step(pile, () => StandingAirF(world, tile));
        foreach (var c in world.Caches.Values)
            Step(c.Contents, () => Exposure.InCache(world, c, world.Minute).ItemAirF);
        foreach (var (id, s) in world.Stations)
            Step(s, () => StandingAirF(world, world.Fires[id].Tile));
        foreach (var rack in world.Racks.Values)
            Step(rack.Work, () => StandingAirF(world, rack.Tile));
        foreach (var tile in Carcasses.TilesWith(world))
        {
            double airF = StandingAirF(world, tile);
            foreach (var c in world.Tiles[tile].Carcasses!) Carcasses.Step(c, airF);
        }
        foreach (var dead in world.Agents.Values)
            if (dead.Mind is PersonMind && dead.Body.DiedMinute != null)
                dead.Body.EffectiveHoursDead += Effects.AirFactor(SpoilingGrowth, StandingAirF(world, dead.Tile)) / 60;
    }

    internal static double StandingAirF(World world, TileId tile) =>
        Exposure.Standing(world, tile, world.Minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true)).ItemAirF;

    static void Step(Inventory inv, Func<double> air)
    {
        double? airF = null;
        Items.StepEffects(inv, (r, effects) => Changes(r, effects) ? Next(r, effects, airF ??= air()) : null);
    }

    static void Step(StationState s, Func<double> air)
    {
        double? airF = null;
        double Air() => airF ??= air();
        Step(s.Ready, Air);
        foreach (var t in s.Working)
            if (Changes(t.Input, t.InputEffects ?? [])) t.InputEffects = Next(t.Input, t.InputEffects ?? [], Air());
    }

    static bool Changes(Resource r, HeldEffect[] effects)
    {
        if (Items.Resources[r].SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1) return true;
        foreach (var e in effects) if (Effects.SeverityPerHour(e.Kind) != 0) return true;
        return false;
    }

    internal static HeldEffect[] Next(Resource r, HeldEffect[] effects, double airF)
    {
        double factor = Items.Resources[r].SpoilingRateFactor;
        var growths = factor > 0 ? [new EffectGrowth(EffectKind.Spoiling, factor)] : NoGrowth;
        var next = Effects.Next(EffectHolder.Item, effects, [], 1, airF: airF, growths: growths).ToArray();
        // In kind order, so two things holding the same effects hold them alike, however they came by them.
        if (next.Length > 1) Array.Sort(next, (a, b) => a.Kind.CompareTo(b.Kind));
        return next;
    }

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
