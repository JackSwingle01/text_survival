namespace Survival;

/// GLOSSARY: Frontier. The edge of what an agent has seen, judged by its own memory alone, never by the world: a tile whose
/// ground it knows, that it has not stood on, beside a tile it has never seen. Exploring walks to one a leg at a time.
public static class Frontier
{
    public static bool Is(World world, IMemory memory, TileId t)
    {
        if (!memory.KnowsGround(t) || memory.Place(world, t)?.Visited == true) return false;
        var map = Map.Of(world);
        foreach (var n in MapGen.Neighbors(t))
            if (map.InBounds(n) && !memory.KnowsGround(n)) return true;
        return false;
    }

    /// The next leg: of the frontier tiles reached from here, the nearest by the walk whose walk there and on into camp takes no
    /// more than minutesLeft; ties to the lower tile. None such, null.
    public static TileId? Next(World world, IMemory memory, TileId here, RouteMap fromHere, RouteMap toCamp, double minutesLeft)
    {
        TileId? best = null;
        int bestMinutes = int.MaxValue;
        foreach (var (t, minutes) in fromHere.Minutes)
        {
            if (t == here || minutes > bestMinutes || minutes == bestMinutes && best is TileId b && b.CompareTo(t) < 0) continue;
            if (minutes + toCamp.MinutesTo(t) > minutesLeft || !Is(world, memory, t)) continue;
            (best, bestMinutes) = (t, minutes);
        }
        return best;
    }
}
