using System.Text.Json.Serialization;

namespace Survival;

/// The memory of an agent that knows the land (IMemory): it reads the slow world as it is (terrain, water, ground, grazing),
/// and keeps only what moves: the agents that matter to it for KeepMinutes, where it last saw its kind, the food it noticed
/// until it sees it gone, and where it stood within the hour. So the save stays small (decision 2026-11-22-animals-read-the-slow-world-true).
public sealed class NativeMemory : IMemory
{
    public const long KeepMinutes = 180;
    const long VisitKeepMinutes = 60;

    /// Its threats and quarry, under each herd's first member's id, without the rest of the herd's ids.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<AgentId, Sighting>? Sightings { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<AgentId, SeenLast>? LastSeen { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenFood>? Food { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<TileId, long>? Visits { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TileId? LookedFrom { get; set; }

    // ---- read: the land, as it is ----

    public bool OpenWater(World world, TileId tile) => Work.HasUnfrozenWater(world, tile);

    public GroundSeen Ground(World world, TileId tile)
    {
        var surface = Survival.Ground.Underfoot(world, tile);
        return new GroundSeen(surface.SnowDepthM, surface.DrinkableWaterM);
    }

    public bool KnowsGround(TileId tile) => true;

    /// The slow parts as they are, where it stood, and a pile it knows of as it is.
    public TileMemory? Place(World world, TileId tile)
    {
        var pools = Pools.At(world, tile);
        var place = new TileMemory
        {
            SeenMinute = world.Minute,
            VisitedMinute = Visits != null && Visits.TryGetValue(tile, out long v) ? v : null,
            Trees = Pools.HasStandingTrees(world, tile),
            Water = OpenWater(world, tile),
            ForageDensity = pools.Count > 0 && pools[0] is ForagePool ? Pools.ForageDensity(world, new PoolId(tile, 0)) : 0,
        };
        if (KnowsPile(tile) && world.Tiles.GetValueOrDefault(tile)?.Pile is { } pile) place.Pile = new(Items.KgByResource(pile));
        return place;
    }

    // ---- read: what moves ----

    IEnumerable<KeyValuePair<AgentId, Sighting>> IMemory.Sightings => Sightings ?? [];

    public IEnumerable<Sighting> Threats(long minute)
    {
        if (Sightings == null) yield break;
        foreach (var s in Sightings.Values)
            if (s.Threat) yield return s;
    }

    [JsonIgnore]
    public IEnumerable<(TileId Tile, int Id)> Carcasses
    {
        get
        {
            foreach (var f in Food ?? [])
                if (f.Carcass is int id) yield return (f.Tile, id);
        }
    }

    [JsonIgnore] public IEnumerable<TileId> FoodTiles => Food?.Select(f => f.Tile).Distinct() ?? [];

    // Read per tile and per minute by the planner: loops, not lambdas, which cost an object each.
    public bool KnowsCarcass(TileId tile)
    {
        if (Food is not { } food) return false;
        for (int i = 0; i < food.Count; i++)
            if (food[i].Tile == tile && food[i].Carcass != null) return true;
        return false;
    }

    public bool KnowsStore(TileId tile)
    {
        if (Food is not { } food) return false;
        for (int i = 0; i < food.Count; i++)
            if (food[i].Tile == tile && food[i].Carcass == null) return true;
        return false;
    }

    public bool KnowsPile(TileId tile)
    {
        if (Food is not { } food) return false;
        for (int i = 0; i < food.Count; i++)
            if (food[i].Tile == tile && food[i] is { Carcass: null, Cache: null }) return true;
        return false;
    }

    public bool KnowsCache(TileId tile, CacheId cache)
    {
        if (Food is not { } food) return false;
        for (int i = 0; i < food.Count; i++)
            if (food[i].Tile == tile && food[i].Cache == cache) return true;
        return false;
    }

    // ---- write ----

    public IReadOnlyList<Sighting> Sighted(IReadOnlyList<AgentId> group, Sighting sighting, bool matters)
    {
        List<Sighting>? was = null;
        if (Sightings != null)
            foreach (var (id, s) in Sightings.ToList())
                if (group.Contains(id) || s.Tile == sighting.Tile && s.Species == sighting.Species)
                {
                    (was ??= []).Add(s);
                    Sightings.Remove(id);
                }
        if (matters) (Sightings ??= [])[group[0]] = sighting with { Others = null, Activity = null };
        Tidy();
        return was ?? (IReadOnlyList<Sighting>)[];
    }

    /// A herd it would notice there and does not, food it would see is gone or bare of what it eats, a cache gone or shut to it.
    public void SawGone(World world, Agent self, Noticing noticing, IReadOnlyCollection<(TileId Tile, Species Species)> herds)
    {
        if (Sightings != null)
            foreach (var (id, s) in Sightings.ToList())
                if (!herds.Contains((s.Tile, s.Species)) && noticing.WouldNotice(s.Tile, s.Species)) Sightings.Remove(id);
        Food?.RemoveAll(f => f switch
        {
            { Carcass: int c } => noticing.Sees(f.Tile) && !HasMeat(world, f.Tile, c),
            { Cache: CacheId id } => Caches.Find(world, id) is not { } cache
                || Conditions.Blocked(world, self.Id, new LocationFeature(LocationFeatureKind.Cache, cache.Tile, id.Value))
                || noticing.Sees(cache.Tile) && !Fauna.EatsFrom(cache.Contents, self),
            _ => noticing.Sees(f.Tile) && !Fauna.EatsFrom(Fauna.StoreContents(world, f.Tile, null), self),
        });
        Tidy();
    }

    public void Forget(long minute)
    {
        if (Sightings != null)
            foreach (var (id, s) in Sightings.ToList())
                if (minute - s.Minute > KeepMinutes) Sightings.Remove(id);
        if (Visits != null)
            foreach (var (tile, v) in Visits.ToList())
                if (minute - v > VisitKeepMinutes) Visits.Remove(tile);
        Tidy();
    }

    public void SawLand(World world, Agent self, Noticing noticing) { }

    /// Where it stands now, and the carcasses there; it is told nothing of what changed.
    public Receipt Visit(World world, Agent self, Noticing noticing)
    {
        long? since = Visits != null && Visits.TryGetValue(self.Tile, out long v) ? v : null;
        (Visits ??= [])[self.Tile] = world.Minute;
        foreach (var c in world.Tiles.GetValueOrDefault(self.Tile)?.Carcasses ?? []) SawCarcass(world, self.Tile, c);
        return new Receipt(self.Id, self.Tile, since, false, [], []);
    }

    public void SawCarcass(World world, TileId tile, Carcass carcass)
    {
        if (!HasMeat(world, tile, carcass.Id))
        {
            Food?.RemoveAll(f => f.Carcass == carcass.Id);
            Tidy();
            return;
        }
        if (Food?.Exists(f => f.Carcass == carcass.Id) == true) return;
        (Food ??= []).Add(new SeenFood(tile, world.Minute, Carcass: carcass.Id));
    }

    public void SawPile(TileId tile, long minute)
    {
        if (!KnowsPile(tile)) (Food ??= []).Add(new SeenFood(tile, minute));
    }

    public void SawCache(CacheId cache, TileId tile, long minute)
    {
        if (!KnowsCache(tile, cache)) (Food ??= []).Add(new SeenFood(tile, minute, Cache: cache));
    }

    public void Heard(World world, TileId tile, WorldEvent e) { }

    public void Hurt(TileId tile, long minute) { }

    static bool HasMeat(World world, TileId tile, int carcass) =>
        world.Tiles.GetValueOrDefault(tile)?.Carcasses?.Find(c => c.Id == carcass) is { } c && Remains.MeatKg(world, tile, c) > 0;

    void Tidy()
    {
        if (Sightings?.Count == 0) Sightings = null;
        if (Food?.Count == 0) Food = null;
        if (Visits?.Count == 0) Visits = null;
    }
}
