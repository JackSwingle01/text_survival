namespace Survival;

/// Which agents stand on which tile (emergent-world-design §3.6): an index, never saved, built lazily.
/// Agents report each move (Agent.Tile); agents made or removed force a rebuild (Fits). Replacing one
/// in World.Agents by hand under the same id (tests setting a scene) is the one change it cannot see.
internal sealed class NearbyIndex
{
    readonly Dictionary<TileId, List<Agent>> byTile = [];
    internal readonly Agent[] All;
    internal readonly Agent[] People;
    /// InReach's working list, empty between calls.
    internal readonly List<Agent> Scratch = [];
    readonly int nextAgentId;
    internal int Moves { get; private set; }

    internal NearbyIndex(World world)
    {
        All = [.. world.Agents.Values];
        People = Array.FindAll(All, Fauna.HasHands);
        nextAgentId = world.NextAgentId;
        foreach (var a in All) // id order, so every list starts sorted
        {
            a.Index = this;
            (byTile.TryGetValue(a.Tile, out var list) ? list : byTile[a.Tile] = []).Add(a);
        }
    }

    internal bool Fits(World world) => world.Agents.Count == All.Length && world.NextAgentId == nextAgentId;

    internal IReadOnlyList<Agent> At(TileId tile) => byTile.TryGetValue(tile, out var list) ? list : [];

    internal void Moved(Agent agent, TileId from, TileId to)
    {
        Moves++;
        if (byTile.TryGetValue(from, out var old))
        {
            int i = old.BinarySearch(agent, ById);
            if (i >= 0) old.RemoveAt(i);
            if (old.Count == 0) byTile.Remove(from);
        }
        var list = byTile.TryGetValue(to, out var l) ? l : byTile[to] = [];
        int at = list.BinarySearch(agent, ById);
        if (at < 0) list.Insert(~at, agent);
    }

    static readonly Comparer<Agent> ById = Comparer<Agent>.Create((a, b) => a.Id.CompareTo(b.Id));
}
