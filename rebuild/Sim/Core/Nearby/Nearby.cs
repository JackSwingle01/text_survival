namespace Survival;

public static class Nearby
{
    static NearbyIndex Index(World world)
    {
        if (world.Nearby is { } index && index.Fits(world)) return index;
        return world.Nearby = new NearbyIndex(world);
    }

    /// Which agents stand where, as a mark that is unlike any other once one is made, removed or moves.
    internal static (object Index, int Moves) Standing(World world)
    {
        var index = Index(world);
        return (index, index.Moves);
    }

    /// Living or dead, in id order.
    public static IReadOnlyList<Agent> At(World world, TileId tile) => Index(world).At(tile);

    public static IReadOnlyList<Agent> People(World world) => Index(world).People;

    /// Agents within radius tiles (Manhattan), living or dead, in id order.
    public static List<Agent> Within(World world, TileId tile, int radius)
    {
        var index = Index(world);
        var found = new List<Agent>();
        if (2 * radius * (radius + 1) + 1 < index.All.Length)
        {
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = Math.Abs(dx) - radius; dy <= radius - Math.Abs(dx); dy++)
                    found.AddRange(index.At(new TileId(tile.X + dx, tile.Y + dy)));
            found.Sort((a, b) => a.Id.CompareTo(b.Id));
        }
        else
            foreach (var a in index.All)
                if (MapGen.Manhattan(a.Tile, tile) <= radius) found.Add(a);
        return found;
    }

    /// Agents within a straight line of this many tiles, centre to centre (MapGen.StraightLine), living or dead, in id order.
    /// Gathered in the index's scratch and copied out at their count: every look asks it, of hundreds of agents.
    public static List<Agent> InReach(World world, TileId tile, double tiles)
    {
        var index = Index(world);
        var found = index.Scratch;
        found.Clear();
        int r = (int)Math.Floor(tiles);
        if ((2 * r + 1) * (2 * r + 1) < index.All.Length)
        {
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    var t = new TileId(tile.X + dx, tile.Y + dy);
                    if (MapGen.StraightLine(t, tile) <= tiles) found.AddRange(index.At(t));
                }
            found.Sort((a, b) => a.Id.CompareTo(b.Id));
        }
        else
            foreach (var a in index.All)
                if (MapGen.StraightLine(a.Tile, tile) <= tiles) found.Add(a);
        var reached = new List<Agent>(found);
        found.Clear();
        return reached;
    }
}
