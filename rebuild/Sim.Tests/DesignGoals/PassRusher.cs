using Survival;

/// A player who only knows the pass is east: it heads there by the shortest way it can hope for, drinks when thirsty
/// beside water, and never eats, sleeps or lights a fire. It knows the ground near where it has stood and hopes the rest is open.
static class PassRusher
{
    const int SeesTiles = 3;
    const double ThirstyPct = 0.5;

    public static RunOutcome Run(World w, long untilMinute)
    {
        var map = Map.Of(w);
        var p = w.Agent(AgentId.Player);
        var seen = new HashSet<TileId>();
        while (Map.Outcome(w) == RunOutcome.Surviving && Sim.IsAlive(p) && w.Minute < untilMinute)
        {
            for (int x = -SeesTiles; x <= SeesTiles; x++)
                for (int y = -SeesTiles; y <= SeesTiles; y++) seen.Add(new(p.Tile.X + x, p.Tile.Y + y));
            var (activity, minutes) = Next(w, map, p, seen);
            Sim.Step(w, activity, minutes);
        }
        return Map.Outcome(w);
    }

    static (Activity, int Minutes) Next(World w, GeneratedMap map, Agent p, HashSet<TileId> seen)
    {
        bool Can(Activity a) => Sim.Refusal(w, a) == null;
        if (p.Body.HydrationPct < ThirstyPct && Can(new Drink(p.Id))) return (new Drink(p.Id), 1);
        if (WayEast(map, p.Tile, seen) is { } way && Can(new Travel(p.Id, way))) return (new Travel(p.Id, way), 60);
        return Can(new Wait(p.Id)) ? (new Wait(p.Id), 10) : (new Fight(p.Id, CombatAction.Wait), 1);
    }

    static Direction? WayEast(GeneratedMap map, TileId from, HashSet<TileId> seen)
    {
        var steps = new Dictionary<TileId, int> { [from] = 0 };
        var first = new Dictionary<TileId, Direction>();
        var open = new PriorityQueue<TileId, int>([(from, 0)]);
        while (open.TryDequeue(out var t, out _))
        {
            if (t.X >= map.Exit.X) return first.TryGetValue(t, out var way) ? way : null;
            foreach (var d in Enum.GetValues<Direction>())
            {
                var next = Map.Step(t, d);
                if (!map.InBounds(next) || (seen.Contains(t) && seen.Contains(next) && Map.Blocked(map, t, next) != null)) continue;
                int cost = steps[t] + 1;
                if (steps.TryGetValue(next, out int known) && known <= cost) continue;
                steps[next] = cost;
                first[next] = t == from ? d : first[t];
                open.Enqueue(next, cost + (map.Exit.X - next.X));
            }
        }
        return null;
    }
}
