using System.Text.Json.Serialization;

namespace Survival;

/// What an agent knows (GLOSSARY "Memory"): written only by perception (Memories), read by every mind and the planner. Set when
/// the agent is made, never read off its kind: a person's full Memory, or NativeMemory for one that knows the land.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Memory), "full")]
[JsonDerivedType(typeof(NativeMemory), "native")]
public interface IMemory
{
    bool OpenWater(World world, TileId tile);

    GroundSeen Ground(World world, TileId tile);

    bool KnowsGround(TileId tile);

    [JsonIgnore] bool KnowsAllGround { get; }

    [JsonIgnore] int GroundSeenCount { get; }

    TileMemory? Place(World world, TileId tile);

    IEnumerable<KeyValuePair<AgentId, Sighting>> Sightings { get; }

    IEnumerable<Sighting> Threats();

    SortedDictionary<AgentId, SeenLast>? LastSeen { get; set; }

    IEnumerable<(TileId Tile, int Id)> Carcasses { get; }

    bool KnowsCarcass(TileId tile);

    IEnumerable<TileId> FoodTiles { get; }

    bool KnowsStore(TileId tile);

    bool KnowsPile(TileId tile);

    bool KnowsCache(TileId tile, CacheId cache);

    TileId? LookedFrom { get; set; }

    /// Replaces what it held of any of the group; returns what it replaced. Matters: a threat or its quarry.
    IReadOnlyList<Sighting> Sighted(IReadOnlyList<AgentId> group, Sighting sighting, bool matters);

    void SawGone(World world, Agent self, Noticing noticing, IReadOnlyCollection<(TileId Tile, Species Species)> herds);

    void SawLand(World world, Agent self, Noticing noticing);

    Receipt Visit(World world, Agent self, Noticing noticing);

    void SawCarcass(World world, TileId tile, Carcass carcass);

    void SawPile(TileId tile, long minute);

    void SawCache(CacheId cache, TileId tile, long minute);

    void Heard(World world, TileId tile, WorldEvent e);

    void Hurt(TileId tile, long minute);
}
