using Survival;

/// A player who only knows the pass is east: it heads there by the shortest way it can hope for, drinks when thirsty
/// beside water, and never eats, sleeps or lights a fire. It knows the ground it has seen and hopes the rest is open.
static class PassRusher
{
    const double ThirstyPct = 0.5;

    public static RunOutcome Run(World w, long untilMinute)
    {
        var map = Map.Of(w);
        var p = w.Agent(AgentId.Player);
        var shut = new HashSet<(TileId, Direction)>();
        while (Map.Outcome(w) == RunOutcome.Surviving && Sim.IsAlive(p) && w.Minute < untilMinute)
        {
            // A step it stood beside and could not take stays known, though the ground past it was never seen.
            foreach (var d in Enum.GetValues<Direction>())
                if (map.InBounds(Map.Step(p.Tile, d)) && Map.Blocked(map, p.Tile, Map.Step(p.Tile, d)) != null) shut.Add((p.Tile, d));
            var (activity, minutes) = Next(w, map, p, shut);
            Sim.Step(w, activity, minutes);
        }
        return Map.Outcome(w);
    }

    static (Activity, int Minutes) Next(World w, GeneratedMap map, Agent p, HashSet<(TileId, Direction)> shut)
    {
        bool Can(Activity a) => Sim.Refusal(w, a) == null;
        if (p.Body.HydrationPct < ThirstyPct && Can(new Drink(p.Id))) return (new Drink(p.Id), 1);
        if (WayEast(map, p.Tile, Memory.Of(p), shut) is { } way && Can(new Travel(p.Id, way))) return (new Travel(p.Id, way), 60);
        return Can(new Wait(p.Id)) ? (new Wait(p.Id), 10) : (new Fight(p.Id, CombatAction.Wait), 1);
    }

    static Direction? WayEast(GeneratedMap map, TileId from, Memory memory, HashSet<(TileId, Direction)> shut)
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
                if (!map.InBounds(next) || shut.Contains((t, d)) || (memory.KnowsGround(t) && memory.KnowsGround(next) && Map.Blocked(map, t, next) != null)) continue;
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
