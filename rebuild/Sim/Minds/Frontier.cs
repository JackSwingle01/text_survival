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

    /// The nearest reached from here with a way on into camp, the walk there and home fitting minutesLeft.
    public static TileId? Next(World world, IMemory memory, TileId here, RouteMap fromHere, RouteMap toCamp, double minutesLeft) =>
        fromHere.Minutes.Where(x => x.Key != here && toCamp.Reaches(x.Key) && x.Value + toCamp.MinutesTo(x.Key) <= minutesLeft && Is(world, memory, x.Key))
            .OrderBy(x => x.Value).ThenBy(x => x.Key).Select(x => (TileId?)x.Key).FirstOrDefault();
}
