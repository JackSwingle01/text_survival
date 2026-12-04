using System.Text.Json.Serialization;

namespace Survival;

/// The world as an agent knows it, read by every source listing and the planner: the slow world plus sensing for animals.
public abstract class WorldView
{
    /// How near a known threat its reflex flees: the planner, the routes and the reflex all read threats at this reach.
    protected abstract int ThreatReachTiles { get; }

    protected abstract IReadOnlyList<TileId> Threats { get; }

    /// A tile a threat within reach keeps off (an NPC's fire where it stands).
    protected virtual bool Deterred(TileId tile) => false;

    public int? NearestThreatTiles(TileId tile) => Nearest(tile)?.Tiles;

    public bool Threat(TileId tile) => Nearest(tile) != null;

    /// The nearest known threat within reach of the tile, ties to the lower tile: what the reflex flees.
    public TileId? ThreatTo(TileId tile) => Nearest(tile)?.At;

    /// A way from here won't go onto a tile within reach of a threat, unless farther from one than here, so a way out stays open.
    public bool Refused(TileId tile, TileId here) => Refused(tile, here, NearestThreatTiles(here));

    public Func<TileId, bool> Refusing(TileId here)
    {
        int? hereTiles = NearestThreatTiles(here);
        return t => Refused(t, here, hereTiles);
    }

    bool Refused(TileId tile, TileId here, int? hereTiles) => tile != here && NearestThreatTiles(tile) is int d && (hereTiles is not int h || d <= h);

    (TileId At, int Tiles)? Nearest(TileId tile)
    {
        (TileId At, int Tiles)? nearest = null;
        var threats = Threats;
        for (int i = 0; i < threats.Count; i++)
            if (MapGen.Manhattan(threats[i], tile) is var d && d <= ThreatReachTiles
                && (nearest is not { } n || d < n.Tiles || d == n.Tiles && threats[i].CompareTo(n.At) < 0)) nearest = (threats[i], d);
        return nearest == null || Deterred(tile) ? null : nearest;
    }

    public abstract bool OpenWater(TileId tile);

    public abstract GroundSeen Ground(TileId tile);

    public virtual bool InRange(TileId tile) => true;
}

public readonly record struct GroundSeen(double SnowDepthM, double PondLiquidM);

/// A forecast of what a source pays: units a minute (ml of water, sleep debt minutes repaid), kcal a unit, and minutes of work before it pays (a break-in), charged as travel.
public readonly record struct Source(double PerMinute, double KcalPerUnit = 0, int SetupMinutes = 0);

public sealed record Asking(Stat Stat, Priority Priority, double Amount, double EarnKcalPerMinute, double Cohesion, Func<TileId, bool> KinAt,
    double BestPerMinute = double.PositiveInfinity, double Noise = Planner.Noise);

/// The source's tile, the tiles walked onto to it (none: here), and what it pays; none: nothing pays, so it stays put until it plans again.
public sealed record Plan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    TileId? At, List<TileId> Route, double PerMinute = 0);

/// Priorities.Top picks the stat, its owner lists sources, Trip.Routes finds ways; here they are weighed in minutes.
public static class Planner
{
    public const double StayFactor = 1.25;

    public const int MaxRouteMinutes = 1440;

    /// Each total x 1 ± up to this, so agents with the same view don't all choose alike in one minute.
    public const double Noise = 0.05;

    /// travel + amount ÷ rate + kcal ÷ the earning rate, x ask's noise, x (1 + cohesion) with no kin there; threats refused below
    /// Critical, ground out of range always; only there, if given; accept (an NPC's warmth filter) passes the source taken, staying too.
    public static Plan Choose(World world, AgentId who, WorldView view, Asking ask, Func<TileId, Source?> sourceAt, bool routeAway = true,
        TileId? only = null, Func<TileId, bool>? accept = null)
    {
        var agent = world.Agent(who);
        var here = agent.Tile;
        bool careless = ask.Priority == Priority.Critical;
        double kcalPerMinute = Traversal.KcalPerMinute(world, agent);
        var rng = world.Rng("planner", who);
        double Total(TileId t, int minutes)
        {
            if (!careless && view.Threat(t) || sourceAt(t) is not { } s || s.PerMinute <= 0) return double.PositiveInfinity;
            int working = minutes + s.SetupMinutes;
            double total = working + ask.Amount / s.PerMinute + (working * kcalPerMinute + ask.Amount * s.KcalPerUnit) / ask.EarnKcalPerMinute;
            if (ask.Noise > 0) total *= 1 + ask.Noise * (2 * rng.NextDouble() - 1);
            return ask.KinAt(t) ? total : total * (1 + ask.Cohesion);
        }
        double stay = Total(here, 0);
        if (accept != null && !double.IsInfinity(stay) && !accept(here)) stay = double.PositiveInfinity;
        Plan Stay() => double.IsInfinity(stay) ? new Plan(ask.Stat, ask.Priority, null, []) : new Plan(ask.Stat, ask.Priority, here, [], sourceAt(here)!.Value.PerMinute);
        if (!routeAway) return Stay();
        double best = double.PositiveInfinity;
        TileId? bestTile = null;
        var routes = Trip.Routes(world, who, MaxRouteMinutes, refused: Closed(view, careless, here), until: (t, minutes) =>
        {
            if ((minutes + ask.Amount / ask.BestPerMinute) * (1 - ask.Noise) >= Math.Min(best, stay / StayFactor)) return true;
            if (t == here || only is TileId o && t != o) return false;
            double total = Total(t, minutes);
            if ((total < best || total == best && bestTile is { } b && t.CompareTo(b) < 0) && accept?.Invoke(t) != false) (best, bestTile) = (total, t);
            return only != null;
        });
        if (bestTile is TileId source && best * StayFactor < stay)
            return new Plan(ask.Stat, ask.Priority, source, [.. routes.RouteTo(source)], sourceAt(source)!.Value.PerMinute);
        return Stay();
    }

    public static Plan? Toward(World world, AgentId who, WorldView view, Stat stat, Priority priority, TileId to)
    {
        var here = world.Agent(who).Tile;
        if (here == to) return null;
        bool reached = false;
        var routes = Trip.Routes(world, who, MaxRouteMinutes, refused: Closed(view, priority == Priority.Critical, here),
            until: (t, _) => reached = t == to);
        return reached ? new Plan(stat, priority, to, [.. routes.RouteTo(to)]) : null;
    }

    static Func<TileId, bool> Closed(WorldView view, bool careless, TileId here)
    {
        if (careless) return t => !view.InRange(t);
        var refusing = view.Refusing(here);
        return t => !view.InRange(t) || refusing(t);
    }
}
