namespace Survival;

/// What a person can see from where they stand: one model for the explored map, place memory, sightings and NPC decisions.
public static class Sight
{
    public const int OpenGroundTiles = 11, MaxVantageBonusTiles = 8, CaveTiles = 6;
    public const int MaxTiles = OpenGroundTiles + MaxVantageBonusTiles;
    /// What whole eyes always see, whatever the light, weather or trees: the eight tiles around.
    public const double FloorTiles = 1.5;

    /// Every tile in view of this person now, from the view their memory keeps.
    public static IReadOnlyList<TileId> InView(World world, Agent agent) => ViewOf(world, agent).Tiles;

    public static bool InSight(World world, Agent agent, TileId tile) => ViewOf(world, agent).Set.Contains(tile);

    /// Cast again only when the tile, the reach, whether it sees at all, the season or the light around change.
    internal static SightView ViewOf(World world, Agent agent)
    {
        double vision = Body.Vision(agent.Body);
        var reach = ReachFrom(world, agent.Tile, vision, agent.Species);
        var light = Weather.LightNow(world);
        var around = light.Around(agent.Tile, reach.MostTiles);
        var memory = agent.Mind.Memory as Memory;
        bool ice = Map.IsIceSeason(world.Minute), sees = vision > 0;
        if (memory?.View is { } kept && kept.From == agent.Tile && kept.Reach == reach && kept.Sees == sees && kept.IceSeason == ice
            && kept.DayLevel == around.DayLevel && kept.Flames.SequenceEqual(around.Flames))
            return kept;
        var view = new SightView(agent.Tile, reach, sees, ice, around.DayLevel, around.Flames, sees ? Visible(world, agent.Tile, reach, light) : []);
        if (memory != null) memory.View = view;
        return view;
    }

    // Regional weather elevation is not a heightmap, so it gives no local vantage.
    public static int RangeTiles(GeneratedMap m, TileId from, double vision = 1)
    {
        if (m.CaveAt(from) == Cave.Floor) return (int)Math.Round(CaveTiles * Math.Clamp(vision, 0, 1));
        double hills = m.TerrainAt(from) == Terrain.Hills ? Terrain.Hills.Row().Visibility : 0;
        return VantageRangeTiles(Math.Max(Map.Visibility(m, from), hills), vision);
    }

    public static int VantageRangeTiles(double vantageVisibility, double vision = 1)
    {
        double bonus = Math.Clamp((vantageVisibility - 1.3) * 20, 0, MaxVantageBonusTiles);
        return (int)Math.Round((OpenGroundTiles + bonus) * Math.Clamp(vision, 0, 1));
    }

    public static double BudgetTiles(World world, TileId from, double vision = 1) =>
        RangeTiles(Map.Of(world), from, vision) * Weather.At(world, world.Minute).VisibilityFactor;

    public static SightReach ReachFrom(World world, TileId from, double vision, Species kind) =>
        new(BudgetTiles(world, from, vision), FloorTiles * Math.Clamp(vision, 0, 1), SpeciesTable.Of(kind).DarkSightPct);

    /// Every tile a person here has in view, by column then row. At vision zero, blind or out cold, nothing is, the tile underfoot included.
    public static IReadOnlyList<TileId> Visible(World world, TileId from, double vision = 1) =>
        vision <= 0 ? [] : Visible(world, from, ReachFrom(world, from, vision, Species.Human), Weather.LightNow(world));

    static List<TileId> Visible(World world, TileId from, SightReach reach, LightNow light)
    {
        var m = Map.Of(world);
        int range = (int)Math.Ceiling(reach.MostTiles);
        var seen = new List<TileId>();
        for (int x = Math.Max(0, from.X - range); x <= Math.Min(m.Width - 1, from.X + range); x++)
            for (int y = Math.Max(0, from.Y - range); y <= Math.Min(m.Height - 1, from.Y + range); y++)
            {
                var t = new TileId(x, y);
                if (Sees(world, from, t, reach, light)) seen.Add(t);
            }
        return seen;
    }

    /// By the light on the tile looked at, not on the watcher; within the floor, only a wall hides it.
    public static bool Sees(World world, TileId from, TileId to, SightReach reach, LightNow light)
    {
        if (to == from) return true;
        double tiles = MapGen.StraightLine(from, to);
        if (tiles > reach.MostTiles) return false;
        var m = Map.Of(world);
        return CanSee(m, from, to, reach.BudgetAt(light.ShownPct(to))) || tiles <= reach.FloorTiles && NoWallBetween(m, from, to);
    }

    internal static bool NoWallBetween(GeneratedMap m, TileId from, TileId to) => CanSee(m, from, to, double.MaxValue);

    static bool InCave(GeneratedMap m, TileId t) => m.CaveAt(t) == Cave.Floor;

    /// Infinite through a mountain, through nothing to see through, and through another cave's floor.
    static double Absorption(GeneratedMap m, TileId t, int? caveId)
    {
        double v = Map.Visibility(m, t);
        return m.TerrainAt(t) == Terrain.Mountain || v <= 0 || InCave(m, t) && m.CaveIdAt(t) != caveId
            ? double.PositiveInfinity
            : Math.Max(1, 1 / (v * v));
    }

    static bool Opaque(GeneratedMap m, TileId t, int? caveId) => !m.InBounds(t) || double.IsPositiveInfinity(Absorption(m, t, caveId));

    /// The target itself is never charged, so a wall is seen though nothing behind it is.
    static bool CanSee(GeneratedMap m, TileId from, TileId to, double budget)
    {
        if (to == from) return true;
        int? caveId = m.CaveIdAt(from);
        if (InCave(m, to) && m.CaveIdAt(to) != caveId) return false;
        int dx = to.X - from.X, dy = to.Y - from.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (budget <= 0 || distance > budget) return false;

        int stepX = Math.Sign(dx), stepY = Math.Sign(dy);
        double strideX = dx == 0 ? double.PositiveInfinity : distance / Math.Abs(dx);
        double strideY = dy == 0 ? double.PositiveInfinity : distance / Math.Abs(dy);
        double nextX = strideX / 2, nextY = strideY / 2, travelled = 0;
        int x = from.X, y = from.Y;
        while (x != to.X || y != to.Y)
        {
            var here = new TileId(x, y);
            double exit = Math.Min(nextX, nextY);
            budget -= (exit - travelled) * Absorption(m, here, caveId);
            if (budget <= 0) return false;
            travelled = exit;
            bool crossX = nextX <= exit + 1e-9, crossY = nextY <= exit + 1e-9;
            // A diagonal cannot peek through the seam between two opaque tiles.
            if (crossX && crossY && Opaque(m, new TileId(x + stepX, y), caveId) && Opaque(m, new TileId(x, y + stepY), caveId)) return false;
            if (crossX) { x += stepX; nextX += strideX; }
            if (crossY) { y += stepY; nextY += strideY; }
            var entered = new TileId(x, y);
            // Out of a cave's floor, sight goes only along that cave's floor and to its mouth.
            if (InCave(m, here) && m.TerrainAt(entered).IsPassable() && (m.CaveIdAt(entered) != m.CaveIdAt(here) || m.CaveAt(entered) == Cave.None))
                return false;
        }
        return true;
    }
}

sealed class SightView(TileId from, SightReach reach, bool sees, bool iceSeason, double dayLevel, IReadOnlyList<Firelight> flames, IReadOnlyList<TileId> tiles)
{
    public bool IceSeason { get; } = iceSeason;
    /// At a reach of none a body still sees its own tile; out cold it sees nothing.
    public bool Sees { get; } = sees;
    public TileId From { get; } = from;
    public SightReach Reach { get; } = reach;
    public double DayLevel { get; } = dayLevel;
    public IReadOnlyList<Firelight> Flames { get; } = flames;
    public IReadOnlyList<TileId> Tiles { get; } = tiles;
    public HashSet<TileId> Set { get; } = [.. tiles];
    public HashSet<TileId>? TreesOrWater;
}
