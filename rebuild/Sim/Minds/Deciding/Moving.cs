using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    // ---- moving ----

    RouteMap FromHere() => Runner.FromHere();

    RouteMap ToSite(TileId site) => Runner.ToSite(site);

    Next? WalkTo(TileId target) => ToNext(Runner.WalkTo(target));


    /// Toward a far edge of explored ground: the most unseen ground near it (within UnseenTiles) for the walk there and
    /// back, back before dark where any edge allows, on the last hop's heading where any edge is, and not back onto the
    /// tile it just left while any other way leads to one. Done on arrival, or
    /// once the tile is an edge no longer: it need not stand on an edge to see past it, and one at a dead end means stepping back.
    Next? Explore()
    {
        int lightLeft = Weather.MinutesUntilDark(world, world.Minute);
        if (Weather.IsDarkOut(world, world.Minute)) return null;
        var routes = FromHere();
        var home = ToSite(Camp);
        var edges = routes.Minutes.Where(x => x.Key != Here && IsEdge(x.Key))
            .Select(x => (Tile: x.Key, Minutes: x.Value + home.MinutesTo(x.Key, x.Value), Unseen: Unseen(x.Key))).ToList();
        if (edges.Exists(e => e.Minutes <= lightLeft)) edges.RemoveAll(e => e.Minutes > lightLeft);
        if (mind.Steps is [{ Verb: StepVerb.Explore, From: TileId from } hop, ..])
        {
            bool Ahead(TileId t) => (t.X - Here.X) * (hop.At.X - from.X) + (t.Y - Here.Y) * (hop.At.Y - from.Y) > 0;
            if (edges.Exists(e => Ahead(e.Tile))) edges.RemoveAll(e => !Ahead(e.Tile));
        }
        bool Back(TileId t) => routes.FirstStep(t) is Direction d && Map.Step(Here, d) == JustLeft();
        if (edges.Exists(e => !Back(e.Tile))) edges.RemoveAll(e => Back(e.Tile));
        var edge = edges.OrderByDescending(e => e.Unseen / Math.Max(1, e.Minutes)).ThenBy(e => e.Tile)
            .Select(e => e.Tile).Where(t => Survives(t, 0, Activities.HoldOf<Wait>(), Camp)).Cast<TileId?>().FirstOrDefault();
        if (edge is not TileId e || WalkTo(e) is not { } go) return null;
        return go with { At = e, ForecastMinutes = routes.Minutes[e] + home.MinutesTo(e, routes.Minutes[e]), Steps = [new PlanStep(StepVerb.Explore, e, From: Here)] };
    }

    const int UnseenTiles = 3;

    /// The tile it stepped off to stand here, as its memory has it: the neighbour visited last, within a turnaround's minutes.
    TileId? JustLeft() => justLeft ??= MapGen.Neighbors(Here).Where(n => memory.Place(world, n)?.VisitedMinute is long v && world.Minute - v <= TurnaroundMinutes)
        .OrderByDescending(n => memory.Place(world, n)!.VisitedMinute).ThenBy(n => n).Cast<TileId?>().FirstOrDefault();

    const int TurnaroundMinutes = 30;
    TileId? justLeft;

    /// A tile never stood on with a neighbour unknown and open to it: one stood on shows nothing more from there.
    bool IsEdge(TileId t) => memory.Place(world, t)?.Visited != true
        && MapGen.Neighbors(t).Any(n => map.InBounds(n) && !memory.KnowsGround(n) && Map.Blocked(map, t, n) == null);

    int Unseen(TileId t)
    {
        int unseen = 0;
        for (int dx = -UnseenTiles; dx <= UnseenTiles; dx++)
            for (int dy = Math.Abs(dx) - UnseenTiles; dy <= UnseenTiles - Math.Abs(dx); dy++)
                if (new TileId(t.X + dx, t.Y + dy) is var n && map.InBounds(n) && !memory.KnowsGround(n)) unseen++;
        return unseen;
    }
}
