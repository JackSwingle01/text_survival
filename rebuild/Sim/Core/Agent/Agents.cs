namespace Survival;

/// A herd is never stored: it is the animals of one species on one tile (Combat.Side).
public static class Agents
{
    public static AgentId Spawn(World world, Species species, TileId tile, TileId? den = null)
    {
        var id = NewId(world);
        var rng = world.Birth("fauna", id);
        world.Agents[id] = new Agent
        {
            Id = id,
            Tile = tile,
            Species = species,
            Mind = Fauna.NewMind(world, species, tile, den),
            Members = [SpeciesTable.NewBody(species, rng)],
        };
        return id;
    }

    public static List<AgentId> SpawnGroup(World world, Species species, TileId tile, int count, TileId? den = null)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "A group has at least one animal");
        var ids = Enumerable.Range(0, count).Select(_ => Spawn(world, species, tile, den)).ToList();
        Opinion.Acquaint(world, ids);
        return ids;
    }

    /// Drops its rng streams too: ids are never made twice (NewId), so a save need not carry them, and what others hold of it
    /// is harmless where it stays: it fades as any opinion apart does.
    public static void Remove(World world, AgentId id)
    {
        if (!world.Agents.Remove(id)) throw new InvalidOperationException($"No agent {id} to remove");
        Travelling.Forget(world, id);
        Proposals.Forget(world, id);
        foreach (var name in world.Rngs.Keys.Where(k => k.IsFor(id)).ToList()) world.Rngs.Remove(name);
    }

    static AgentId NewId(World world)
    {
        var id = new AgentId(world.NextAgentId++);
        if (world.Agents.ContainsKey(id)) throw new InvalidOperationException($"Agent id {id} is already taken");
        return id;
    }
}
