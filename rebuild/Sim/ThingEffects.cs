namespace Survival;

/// Effects on things (GLOSSARY: Effect, Piece, Stack): every piece and continuous amount a pack, pile, cache or station
/// holds steps once a world minute through the one kernel (Effects.Next), under the air where it is
/// (decisions/2026-11-21-item-effects-tick-every-minute.md).
public static class ThingEffects
{
    static readonly EffectGrowth[] NoGrowth = [];

    /// A thing's effects with Spoiling at a level; none at 0.
    public static HeldEffect[] Spoiled(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    /// One pass, after the stations have worked and before anyone lives the minute (Scheduler.Minute), so a thing handed
    /// over this minute, or finished at a station, is stepped exactly once. A holder with nothing to change reads no air.
    internal static void Minute(World world, List<WorldEvent> events)
    {
        foreach (var agent in world.Agents.Values)
            if (agent.Mind is PersonMind person && Changes(person.Pack))
                Step(person.Pack, PackedAirF(world, agent, events));
        foreach (var tile in Items.PileTilesOf(world))
            if (world.Tiles[tile].Pile is { } pile && Changes(pile))
                Step(pile, StandingAirF(world, tile, events));
        foreach (var c in world.Caches.Values)
            if (Changes(c.Contents)) Step(c.Contents, Exposure.InCache(world, c, world.Minute).ThingAirF);
        foreach (var (id, s) in world.Stations)
            if (Changes(s)) Step(s, StandingAirF(world, world.Fires[id].Tile, events));
        foreach (var rack in world.Racks.Values)
            if (Changes(rack.Work)) Step(rack.Work, StandingAirF(world, rack.Tile, events));
    }

    /// The carrier's air, a fire beside them warming it, caught up first as the body's step does.
    static double PackedAirF(World world, Agent carrier, List<WorldEvent> events)
    {
        Fire.CatchUpAround(world, carrier, events);
        return Exposure.At(world, carrier.Tile, Cover.Packed(carrier.Id)).ThingAirF;
    }

    /// As standing things read their tile (a rack): the site's air, and the tile's pit warming it.
    static double StandingAirF(World world, TileId tile, List<WorldEvent> events)
    {
        FireState? pit = null;
        if (Fire.PitAt(world, tile) is FireId id)
        {
            Fire.CatchUp(world, id, events);
            pit = world.Fires.GetValueOrDefault(id);
        }
        return Exposure.Standing(world, tile, world.Minute, pit, Shelters.CoverNow(world, tile, stationary: true)).ThingAirF;
    }

    static bool Changes(Inventory inv)
    {
        foreach (var (r, _) in inv.Pieces)
            if (Items.PiecesOf(inv, r).Any(p => Changes(r, p.Effects))) return true;
        foreach (var (r, _) in inv.Amounts)
            if (Changes(r, Items.AmountEffectsOf(inv, r))) return true;
        return false;
    }

    static bool Changes(StationState s) => Changes(s.Ready) || s.Working.Exists(t => Changes(t.Input, t.InputEffects ?? []));

    /// Whether a minute could change a thing's effects: one grows on it and is not yet whole, or one it holds fades.
    static bool Changes(Resource r, HeldEffect[] effects)
    {
        if (Items.Resources[r].SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1) return true;
        foreach (var e in effects) if (Effects.SeverityPerHour(e.Kind) != 0) return true;
        return false;
    }

    static void Step(Inventory inv, double airF) =>
        Items.StepEffects(inv, (r, effects) => Changes(r, effects) ? Next(r, effects, airF) : null);

    static void Step(StationState s, double airF)
    {
        Step(s.Ready, airF);
        foreach (var t in s.Working)
            if (Changes(t.Input, t.InputEffects ?? [])) t.InputEffects = Next(t.Input, t.InputEffects ?? [], airF);
    }

    /// One minute of a thing of r's effects in this air.
    internal static HeldEffect[] Next(Resource r, HeldEffect[] effects, double airF)
    {
        double factor = Items.Resources[r].SpoilingRateFactor;
        var growths = factor > 0 ? [new EffectGrowth(EffectKind.Spoiling, factor)] : NoGrowth;
        return Normal(Effects.Next(EffectHolder.Item, effects, [], 1, airF: airF, growths: growths));
    }

    /// In kind order, so two things holding the same effects hold them alike, however they came by them.
    static HeldEffect[] Normal(IReadOnlyList<HeldEffect> effects)
    {
        var all = effects.ToArray();
        if (all.Length > 1) Array.Sort(all, (a, b) => a.Kind.CompareTo(b.Kind));
        return all;
    }

    /// Two amounts' effects joined by weight: an effect one lacks counts as none in its kilos.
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
