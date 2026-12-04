namespace Survival;

/// What a person can see from where they stand: the sight rays.
/// One model for everything that sees: the explored map, place memory, sightings and NPC decisions
/// (InSight) all read the same view.
public static class Sight
{
    /// The sight budget over open ground, in tiles; a vantage adds up to MaxVantageBonusTiles more.
    public const int OpenGroundTiles = 11, MaxVantageBonusTiles = 8, CaveTiles = 6;
    /// The farthest anyone can see: open ground from the best vantage, on a clear day.
    public const int MaxTiles = OpenGroundTiles + MaxVantageBonusTiles;

    /// Every tile in view of this person now (Visible's order), from the view their looks keep: cast
    /// again only when their tile, vision or the sky's visibility change.
    public static IReadOnlyList<TileId> InView(World world, Agent agent) => ViewOf(world, agent).Tiles;

    /// Whether the tile is in view of this person now.
    public static bool InSight(World world, Agent agent, TileId tile) => ViewOf(world, agent).Set.Contains(tile);

    /// What this person has in view now, cast from their tile with their vision and today's sky; kept on
    /// their memory while tile, budget, whether it sees at all, and the season hold.
    internal static SightView ViewOf(World world, Agent agent)
    {
        double vision = Body.Vision(agent.Body);
        double budget = BudgetTiles(world, agent.Tile, vision);
        var memory = (agent.Mind as PersonMind)?.Memory;
        bool ice = Map.IsIceSeason(world.Minute), sees = vision > 0;
        if (memory?.View is { } kept && kept.From == agent.Tile && kept.BudgetTiles == budget && kept.Sees == sees && kept.IceSeason == ice)
            return kept;
        var view = new SightView(agent.Tile, budget, sees, ice, Visible(world, agent.Tile, vision));
        if (memory != null) memory.View = view;
        return view;
    }

    /// The sight budget from a tile on a clear day with whole vision: 6 in a cave, otherwise open
    /// ground plus the tile's vantage (its own visibility, or the hills' if it stands on hills).
    // Regional weather elevation is not a heightmap, so it gives no local vantage.
    public static int RangeTiles(GeneratedMap m, TileId from, double vision = 1)
    {
        if (m.CaveAt(from) == Cave.Floor) return (int)Math.Round(CaveTiles * Math.Clamp(vision, 0, 1));
        double hills = m.TerrainAt(from) == Terrain.Hills ? Terrain.Hills.Row().Visibility : 0;
        return VantageRangeTiles(Math.Max(Map.Visibility(m, from), hills), vision);
    }

    /// Open ground's budget, plus (vantage - 1.3) x 20 tiles for a high place, at most 8 more.
    public static int VantageRangeTiles(double vantageVisibility, double vision = 1)
    {
        double bonus = Math.Clamp((vantageVisibility - 1.3) * 20, 0, MaxVantageBonusTiles);
        return (int)Math.Round((OpenGroundTiles + bonus) * Math.Clamp(vision, 0, 1));
    }

    /// The budget now: the range, cut by the weather's visibility.
    public static double BudgetTiles(World world, TileId from, double vision = 1) =>
        RangeTiles(Map.Of(world), from, vision) * Weather.At(world, world.Minute).VisibilityFactor;

    /// Every tile in view from here now, by column then row, for a body of this vision (Body.Vision). At
    /// vision zero, blind or out cold, nothing is in view, the tile underfoot included.
    public static IReadOnlyList<TileId> Visible(World world, TileId from, double vision = 1)
    {
        if (vision <= 0) return [];
        var m = Map.Of(world);
        double budget = BudgetTiles(world, from, vision);
        int range = (int)Math.Ceiling(budget);
        var seen = new List<TileId>();
        for (int x = Math.Max(0, from.X - range); x <= Math.Min(m.Width - 1, from.X + range); x++)
            for (int y = Math.Max(0, from.Y - range); y <= Math.Min(m.Height - 1, from.Y + range); y++)
            {
                var t = new TileId(x, y);
                if (CanSee(m, from, t, budget)) seen.Add(t);
            }
        return seen;
    }

    /// One ray of the view: whether a tile is seen from another with this budget (BudgetTiles).
    public static bool Sees(World world, TileId from, TileId to, double budgetTiles) => CanSee(Map.Of(world), from, to, budgetTiles);

    static bool InCave(GeneratedMap m, TileId t) => m.CaveAt(t) == Cave.Floor;

    /// Budget a tile takes per tile-length of ray: infinite through a mountain, through nothing to see
    /// through, and through another cave's floor; otherwise 1/visibility², and never less than 1.
    static double Absorption(GeneratedMap m, TileId t, int? caveId)
    {
        double v = Map.Visibility(m, t);
        return m.TerrainAt(t) == Terrain.Mountain || v <= 0 || InCave(m, t) && m.CaveIdAt(t) != caveId
            ? double.PositiveInfinity
            : Math.Max(1, 1 / (v * v));
    }

    static bool Opaque(GeneratedMap m, TileId t, int? caveId) => !m.InBounds(t) || double.IsPositiveInfinity(Absorption(m, t, caveId));

    /// Walks every cell a centre-to-centre ray crosses, charging each its exact segment length; the
    /// target itself is never charged, so a wall is seen though nothing behind it is.
    static bool CanSee(GeneratedMap m, TileId from, TileId to, double budget)
    {
        if (to == from) return true;
        int? caveId = m.CaveIdAt(from);
        if (InCave(m, to) && m.CaveIdAt(to) != caveId) return false; // a cave's floor is seen only from that cave, its mouth included
        int dx = to.X - from.X, dy = to.Y - from.Y;
        double distance = MapGen.StraightLine(from, to);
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

/// The tiles in view from one tile with one budget (Sight.ViewOf), and the ones among them that a
/// look always has something to note on: standing timber's pools and water to drink, which the ice season changes.
sealed class SightView(TileId from, double budgetTiles, bool sees, bool iceSeason, IReadOnlyList<TileId> tiles)
{
    public bool IceSeason { get; } = iceSeason;
    /// Whether the body had any vision: at a budget of none it still sees its own tile, out cold it sees nothing.
    public bool Sees { get; } = sees;
    public TileId From { get; } = from;
    public double BudgetTiles { get; } = budgetTiles;
    public IReadOnlyList<TileId> Tiles { get; } = tiles;
    public HashSet<TileId> Set { get; } = [.. tiles];
    /// Tiles in view with a tree pool or open water, in view order: where a look may note trees or water.
    public List<TileId>? TreesOrWater;
}
