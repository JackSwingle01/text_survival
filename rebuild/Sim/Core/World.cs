using System.Text.Json.Serialization;

namespace Survival;

/// The whole game state and the save format: public members are saved, internal ones are caches derived
/// from Seed or the sky (the serializer skips them). Entities refer to each other by ID.
public sealed class World
{
    public required int Seed { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public long PlayerBeganMinute { get; set; }
    /// Tests pin the sky here; null (the game) means Weather.At derives it. Fixed before the clock starts:
    /// Ground and Tracks derive the past from it. Declared before Minute so a load sets it while Minute is 0.
    public WeatherSample? FixedWeather
    {
        get;
        set
        {
            if (Minute != 0 && !Nullable.Equals(field, value))
                throw new InvalidOperationException($"FixedWeather changed at minute {Minute}: the sky is pinned before the clock starts");
            if (!Nullable.Equals(field, value)) (GroundCache, SurfaceCache) = (null, null);
            field = value;
        }
    }
    /// Tests close the valley here, and no herd comes in from outside it. The game's is always open.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool ValleyClosed { get; set; }
    public long Minute { get; set; }
    internal WeatherTimeline? WeatherCache;
    /// Owned by Tracks.
    internal SkyTimeline? ErosionCache, SnowfallCache;
    /// By what a tile lets in of the sky.
    internal Dictionary<Exposure.SkyReachOf, SkyTimeline> WeatheringCaches = [];
    internal GeneratedMap? GeneratedMap;
    // Sorted: a Dictionary's order after Remove-then-Add differs from freshly loaded, so a loaded save would diverge.
    public SortedDictionary<TileId, TileState> Tiles { get; init; } = []; // only tiles that differ from generation
    public SortedDictionary<AgentId, Agent> Agents { get; init; } = [];
    public SortedDictionary<StreamName, Rng> Rngs { get; init; } = [];
    /// Owned by Fire.
    public SortedDictionary<FireId, FireState> Fires { get; init; } = [];
    public int NextFireId { get; set; }
    public int NextAgentId { get; set; } = 1;
    /// Owned by Combat; a fight stays here from Combat.Create until its aftermath.
    public List<Encounter> Encounters { get; init; } = [];
    /// Each edge's trodden amount, only on edges something has walked. Owned by Tracks.
    public SortedDictionary<EdgeId, EdgeTrodden> Trails { get; init; } = [];
    /// The clock hour of the last sweep of faded tracks. Owned by Tracks.
    public long TracksSweptHour { get; set; } = -1;
    public int NextCarcassId { get; set; }
    /// Never reused, so a ref held to one never points at a later one on the same tile (LocationFeature). Owned by Items and Shelters.
    public int NextPileId { get; set; }
    public int NextShelterId { get; set; }
    /// Owned by Shelters.
    public SortedDictionary<TileId, ShelterState> Shelters { get; init; } = [];
    /// Owned by Shelters.
    public SortedDictionary<TileId, BeddingState> Beddings { get; init; } = [];
    /// Placed recipes' unfinished work. Owned by Making.
    public SortedDictionary<TileId, TileProject> Projects { get; init; } = [];
    /// What is at each fire working as a station: only fires with something on them. Owned by Stations.
    public SortedDictionary<FireId, StationState> Stations { get; init; } = [];
    public SortedDictionary<RackId, RackState> Racks { get; init; } = [];
    public int NextRackId { get; set; }
    /// Owned by Caches.
    public SortedDictionary<CacheId, CacheState> Caches { get; init; } = [];
    public int NextCacheId { get; set; }
    /// Owned by Snares.
    public SortedDictionary<SnareId, SnareState> Snares { get; init; } = [];
    public int NextSnareId { get; set; }
    /// By who lies in it. Owned by Remains.
    public SortedDictionary<AgentId, Grave> Graves { get; init; } = [];
    /// Shelter finds waiting for a taken tile: the index of the pool (Pools.At). Owned by Shelters.
    public SortedDictionary<TileId, int> WaitingShelters { get; init; } = [];
    /// Owned by Journal.
    public SortedDictionary<TileId, List<WorldEvent>> Journal { get; init; } = [];
    /// The tutorials the player has been shown (Tutorials.Show): each once a game.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SortedSet<Tutorial>? Tutorials { get; set; }
    /// Owned by Pools.
    internal Dictionary<TileId, IReadOnlyList<PoolDef>>? PoolCache;
    /// Read by the food chain bench (IntakeSinkTests); null in play, never saved.
    internal IIntakeSink? Intake;
    /// Every event Journal.File passes, for the CLI's --dev record; null in play, never saved.
    internal List<WorldEvent>? Tap;
    internal Dictionary<GroundClass, GroundState>? GroundCache;
    internal (long Minute, Dictionary<GroundClass, Surface> ByClass)? SurfaceCache;
    internal Dictionary<Species, double>? ValleyForageCache;
    internal List<TileId>? OpenLandCache;
    internal double? MeanForageDensityCache;
    internal SortedSet<TileId>? CarcassTiles;
    internal Dictionary<AgentId, (TileId Tile, int Carcass)>? PeoplesBones;
    internal SortedSet<TileId>? PileTiles;
    internal NearbyIndex? Nearby;
    internal (long Minute, double Level)? StrongestScentCache;
    /// Owned by Trip.Routes: one search's working state, reused by the next.
    internal Trip.RouteScratch? RouteScratch;
    internal HashSet<EdgeId>? TroddenEdges;
    internal (long Minute, Dictionary<(AgentId Who, TileId From, TileId To), (int Minutes, double EncumbrancePct, double Speed)> Minutes)? StepMinutesCache;
    /// The settling pass under way; null once the player's game has begun, and so in every save.
    internal SettlingPass? Settling;

    public static World New(int seed) => New(seed, null);

    /// A run as the player starts it, with one other at the camp, in summer.
    public static World Start(int seed) => Start(new GameStart(seed));

    /// A run as the player starts it: the world made on its season's morning, the people
    /// chosen at the camp; all look around again, each knowing the others are there. World.New is the bare world tests,
    /// benches and the observer build on.
    public static World Start(GameStart start) => Arrive(New(start.Seed, Weather.StartMinute(start.Season), null), start.AtCamp);

    /// Those who made it through the crossing with the player: each a companion, and each thinks of the others as of the
    /// player, since they crossed together.
    internal static World Arrive(World world, int atCamp)
    {
        var companions = new List<AgentId>();
        while (companions.Count < atCamp)
        {
            var id = Npc.Companion(world);
            if (companions.Any(o => Names.Person(world, o) == Names.Person(world, id))) Survival.Agents.Remove(world, id);
            else companions.Add(id);
        }
        Npc.Acquaint(world, companions);
        Memories.Glance(world, world.Agents[AgentId.Player]);
        foreach (var id in companions) Memories.Glance(world, world.Agent(id));
        return world;
    }

    internal static World New(int seed, Action<World>? beforeAnimals) => New(seed, 0, beforeAnimals);

    /// minute: the world's first, and the player's. beforeAnimals: run on the laid land before any animal is placed on it,
    /// as the haul report lays old forage under its herds.
    internal static World New(int seed, long minute, Action<World>? beforeAnimals)
    {
        var map = Map.Generate(seed);
        var world = new World { Seed = seed, GeneratedMap = map, Minute = minute, PlayerBeganMinute = minute };
        world.Agents[AgentId.Player] = NewPlayer(world);
        Survival.Shelters.Place(world, map.Camp, Survival.Shelters.CampOverhang);
        Survival.Shelters.PlaceBedding(world, map.Camp, BeddingKind.Camp, new Cause(null, Items.StartingCampCause));
        Items.LayStartingCamp(world, map.Camp);
        Map.PlaceSiteShelters(world);
        Survival.Caches.PlaceSites(world);
        beforeAnimals?.Invoke(world);
        Population.Populate(world);
        // The map opens on what is in view, not on nothing.
        Memories.Glance(world, world.Agents[AgentId.Player]);
        return world;
    }

    internal static Agent NewPlayer(World world) => new()
    {
        Id = AgentId.Player,
        Tile = Map.Of(world).Camp,
        Members = [SpeciesTable.NewBody(Species.Human, world.Birth("person", AgentId.Player))],
        Mind = new Mind { FromInput = true, Pack = Items.StartingPack(), Camp = Map.Of(world).Camp, Memory = new Memory() },
    };

    public Agent Agent(AgentId id) =>
        Agents.TryGetValue(id, out var agent) ? agent : throw new KeyNotFoundException($"No agent {id} in world");

    /// The named system's stream, created from Seed on first use; for making the world.
    public Rng Rng(StreamName system)
    {
        if (!Rngs.TryGetValue(system, out var rng))
            Rngs[system] = rng = Survival.Rng.ForSystem(Seed, system.Value);
        return rng;
    }

    /// Own stream per agent, so one agent's rolls never hang on another's (a far herd fighting leaves the player's injuries as they were).
    public Rng Rng(string system, AgentId who) =>
        Agents.ContainsKey(who) ? Rng(StreamName.Of(system, who)) : throw new InvalidOperationException($"{who} is not in the world to roll on {system}");

    /// Derived from Seed and the agent, never saved, since no id is made twice.
    public Rng Birth(string system, AgentId who) => Survival.Rng.ForSystem(Seed, "born " + StreamName.Of(system, who).Value);
}
