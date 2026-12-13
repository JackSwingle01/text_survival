using System.Text.Json.Serialization;

namespace Survival;

/// The world as an agent knows it, read by every source listing and the planner: its memory (IMemory), through the rules of its
/// mind (how near a threat it keeps off, what it reads where it stands).
public class WorldView(World world, IMemory memory)
{
    IReadOnlyList<(TileId At, int Reach)>? threats;

    protected World World => world;

    /// How near a known threat it keeps off: the planner, the routes and the flee all read threats at this reach.
    protected virtual int ReachOf(Sighting threat) => 1;

    protected virtual IReadOnlyList<(TileId At, int Reach)> Threats => threats ??= Reaches(memory.Threats());

    protected IReadOnlyList<(TileId At, int Reach)> Reaches(IEnumerable<Sighting> threats)
    {
        List<(TileId, int)>? tiles = null;
        foreach (var s in threats) (tiles ??= []).Add((s.Tile, ReachOf(s)));
        return tiles ?? (IReadOnlyList<(TileId, int)>)[];
    }

    /// A tile a threat within reach keeps off (an NPC's fire where it stands).
    protected virtual bool Deterred(TileId tile) => false;

    public int? NearestThreatTiles(TileId tile) => Nearest(tile)?.Tiles;

    public bool Threat(TileId tile) => Nearest(tile) != null;

    public TileId? ThreatTo(TileId tile) => Nearest(tile)?.At;

    /// No source within reach of a threat, but where it stands: leaving that is the flee's.
    public bool RefusesSource(TileId tile, TileId here) => tile != here && Threat(tile);

    /// A way from here won't go onto a tile it is held off, or within reach of a threat unless farther from one than here.
    public bool Avoids(TileId tile, TileId here) => Avoids(tile, here, NearestThreatTiles(here));

    public Func<TileId, bool> Avoiding(TileId here)
    {
        int? hereTiles = NearestThreatTiles(here);
        return t => Avoids(t, here, hereTiles);
    }

    bool Avoids(TileId tile, TileId here, int? hereTiles) =>
        tile != here && (HeldOff(tile) || NearestThreatTiles(tile) is int d && (hereTiles is not int h || d <= h));

    protected virtual bool HeldOff(TileId tile) => false;

    (TileId At, int Tiles)? Nearest(TileId tile)
    {
        (TileId At, int Tiles)? nearest = null;
        var known = Threats;
        for (int i = 0; i < known.Count; i++)
            if (MapGen.Manhattan(known[i].At, tile) is var d && d <= known[i].Reach
                && (nearest is not { } n || d < n.Tiles || d == n.Tiles && known[i].At.CompareTo(n.At) < 0)) nearest = (known[i].At, d);
        return nearest == null || Deterred(tile) ? null : nearest;
    }

    public virtual bool OpenWater(TileId tile) => memory.OpenWater(world, tile);

    public virtual GroundSeen Ground(TileId tile) => memory.Ground(world, tile);

    public virtual bool InRange(TileId tile) => true;
}

public readonly record struct GroundSeen(double SnowDepthM, double PondLiquidM);

/// A forecast of what a source pays: units a minute (ml of water, sleep debt minutes repaid), kcal a unit, and minutes of work before it pays (a break-in), charged as travel.
public readonly record struct Source(double PerMinute, double KcalPerUnit = 0, int SetupMinutes = 0);

public sealed record Asking(Goal Goal, Priority Priority, double Amount, double EarnKcalPerMinute, double Cohesion, Func<TileId, bool> CompanyAt,
    double BestPerMinute = double.PositiveInfinity, double Noise = Planner.Noise);

/// The planner's answer: the source's tile, the tiles walked onto to it (none: here), the minutes walking there and what it pays; none: nothing pays.
public sealed record Pick(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Goal>))] Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    TileId? At, List<TileId> Route, double PerMinute = 0, double Minutes = 0);

/// The ladder picks the goal, its owner lists sources, Trip.Routes finds ways; here they are weighed in minutes.
public static class Planner
{
    public const double StayFactor = 1.25;

    public const int MaxRouteMinutes = 1440;

    /// Each total x 1 ± up to this, so agents with the same view don't all choose alike in one minute.
    public const double Noise = 0.05;

    /// travel + amount ÷ rate + kcal ÷ the earning rate, x ask's noise, x (1 + cohesion) with no kin there; a source the view refuses
    /// and ground out of range refused; only there, if given; accept (an NPC's warmth filter) passes the source taken, staying too.
    public static Pick Choose(World world, AgentId who, WorldView view, Asking ask, Func<TileId, Source?> sourceAt, bool routeAway = true,
        TileId? only = null, Func<TileId, bool>? accept = null)
    {
        var agent = world.Agent(who);
        var here = agent.Tile;
        double kcalPerMinute = Traversal.KcalPerMinute(world, agent);
        var rng = world.Rng("planner", who);
        double Total(TileId t, int minutes)
        {
            if (view.RefusesSource(t, here) || sourceAt(t) is not { } s || s.PerMinute <= 0) return double.PositiveInfinity;
            int working = minutes + s.SetupMinutes;
            double total = working + ask.Amount / s.PerMinute + (working * kcalPerMinute + ask.Amount * s.KcalPerUnit) / ask.EarnKcalPerMinute;
            if (ask.Noise > 0) total *= 1 + ask.Noise * (2 * rng.NextDouble() - 1);
            return ask.CompanyAt(t) ? total : total * (1 + ask.Cohesion);
        }
        double stay = Total(here, 0);
        if (accept != null && !double.IsInfinity(stay) && !accept(here)) stay = double.PositiveInfinity;
        Pick Stay() => double.IsInfinity(stay) ? new Pick(ask.Goal, ask.Priority, null, []) : new Pick(ask.Goal, ask.Priority, here, [], sourceAt(here)!.Value.PerMinute);
        if (!routeAway) return Stay();
        double best = double.PositiveInfinity, bestMinutes = 0;
        TileId? bestTile = null;
        var routes = Trip.Routes(world, who, MaxRouteMinutes, refused: Closed(view, here), until: (t, minutes) =>
        {
            if ((minutes + ask.Amount / ask.BestPerMinute) * (1 - ask.Noise) >= Math.Min(best, stay / StayFactor)) return true;
            if (t == here || only is TileId o && t != o) return false;
            double total = Total(t, minutes);
            if ((total < best || total == best && bestTile is { } b && t.CompareTo(b) < 0) && accept?.Invoke(t) != false) (best, bestTile, bestMinutes) = (total, t, minutes);
            return only != null;
        });
        if (bestTile is TileId source && best * StayFactor < stay)
            return new Pick(ask.Goal, ask.Priority, source, [.. routes.RouteTo(source)], sourceAt(source)!.Value.PerMinute, bestMinutes);
        return Stay();
    }

    public static Pick? Toward(World world, AgentId who, WorldView view, Goal goal, Priority priority, TileId to)
    {
        var here = world.Agent(who).Tile;
        if (here == to) return null;
        bool reached = false;
        int walk = 0;
        var routes = Trip.Routes(world, who, MaxRouteMinutes, refused: Closed(view, here),
            until: (t, minutes) =>
            {
                if (t != to) return false;
                (reached, walk) = (true, minutes);
                return true;
            });
        return reached ? new Pick(goal, priority, to, [.. routes.RouteTo(to)], Minutes: walk) : null;
    }

    static Func<TileId, bool> Closed(WorldView view, TileId here)
    {
        var avoiding = view.Avoiding(here);
        return t => !view.InRange(t) || avoiding(t);
    }
}
