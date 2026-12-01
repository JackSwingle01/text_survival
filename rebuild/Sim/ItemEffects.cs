namespace Survival;

/// Every piece and amount a pack, pile, cache or station holds, and every carcass, steps once a world minute through the
/// one kernel (Effects.Next), in the air, weather and ground where it is (decisions/2026-11-21-item-effects-tick-every-minute.md).
public static class ItemEffects
{
    static readonly EffectGrowth[] NoGrowth = [];
    static readonly EffectDrive[] NoDrive = [];

    /// Spoiling's curve and air bands (effects.json): a carcass's staging hours age by the same bands.
    internal static GrowthDef SpoilingGrowth => Content.Tables.Effects[EffectKind.Spoiling].Growth!;

    public static HeldEffect[] SpoilingAt(double level) => level > 0 ? [new(EffectKind.Spoiling, level, false)] : [];

    /// After the fires and stations step and before anyone lives the minute (Scheduler.Minute), so a thing handed over or
    /// finished this minute is stepped exactly once. A holder reads where it is only when something in it may change.
    internal static void Minute(World world)
    {
        foreach (var agent in world.Agents.Values)
            if (agent.Mind is PersonMind person)
                Step(person.Pack, () => Exposure.At(world, agent.Tile, Cover.Packed(agent.Id)).Packed, packed: true);
        foreach (var tile in Items.PileTilesOf(world))
            if (world.Tiles[tile].Pile is { } pile) Step(pile, () => Standing(world, tile, onGround: true));
        foreach (var c in world.Caches.Values)
            Step(c.Contents, () => Exposure.InCache(world, c, world.Minute));
        foreach (var (id, s) in world.Stations)
            Step(s, () => Standing(world, world.Fires[id].Tile, onGround: false));
        foreach (var rack in world.Racks.Values)
            Step(rack.Work, () => Standing(world, rack.Tile, onGround: false));
        foreach (var tile in Carcasses.TilesWith(world))
        {
            double airF = StandingAirF(world, tile);
            foreach (var c in world.Tiles[tile].Carcasses!) Carcasses.Step(c, airF);
        }
    }

    static StandingExposure Standing(World world, TileId tile, bool onGround) =>
        Exposure.Standing(world, tile, world.Minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true), onGround);

    internal static double StandingAirF(World world, TileId tile) => Standing(world, tile, onGround: false).ItemAirF;

    /// packed: nothing wets it, so a dry thing reads nothing of where it is.
    static void Step(Inventory inv, Func<StandingExposure> where, bool packed = false)
    {
        StandingExposure? here = null;
        StandingExposure Here() => here ??= where();
        Items.StepEffects(inv, (r, effects) => Next(r, effects, Here, packed));
    }

    static void Step(StationState s, Func<StandingExposure> where)
    {
        StandingExposure? here = null;
        StandingExposure Here() => here ??= where();
        Step(s.Ready, Here);
        foreach (var t in s.Working)
            if (Next(t.Input, t.InputEffects ?? [], Here) is { } next) t.InputEffects = next;
    }

    static HeldEffect[]? Next(Resource r, HeldEffect[] effects, Func<StandingExposure> where, bool packed = false)
    {
        var def = Items.Resources[r];
        bool spoils = def.SpoilingRateFactor > 0 && Effects.Severity(effects, EffectKind.Spoiling) < 1;
        bool fades = effects.Any(e => Effects.SeverityPerHour(e.Kind) != 0);
        double wet = Effects.Severity(effects, EffectKind.Wet);
        bool wets = def.GetsWet && (wet > 0 || !packed && Wetness.ItemWettingPerMinute(where()) > 0);
        if (!spoils && !fades && !wets) return null;
        var here = where();
        var growths = spoils ? [new EffectGrowth(EffectKind.Spoiling, def.SpoilingRateFactor)] : NoGrowth;
        var drives = wets ? [EffectDrive.Level(EffectKind.Wet, Wetness.ItemNext(wet, here, 1))] : NoDrive;
        var next = Effects.Next(EffectHolder.Item, effects, drives, 1, airF: here.ItemAirF, growths: growths).ToArray();
        // In kind order, so two things holding the same effects hold them alike, however they came by them.
        if (next.Length > 1) Array.Sort(next, (a, b) => a.Kind.CompareTo(b.Kind));
        return next;
    }

    /// A carcass: ages by the air alone (nothing wets it here).
    internal static HeldEffect[] Next(Resource r, HeldEffect[] effects, double airF)
    {
        double factor = Items.Resources[r].SpoilingRateFactor;
        var growths = factor > 0 ? [new EffectGrowth(EffectKind.Spoiling, factor)] : NoGrowth;
        var next = Effects.Next(EffectHolder.Item, effects, [], 1, airF: airF, growths: growths).ToArray();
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
