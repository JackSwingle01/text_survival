using System.Text.Json.Serialization;

namespace Survival;

/// Switches over it have no default arm and CS8509 is an error in Sim, so a new kind fails the build
/// wherever it is not handled.
[JsonConverter(typeof(JsonStringEnumConverter<LocationFeatureKind>))]
public enum LocationFeatureKind { Agent, Body, Carcass, Pool, Pile, Fire, Shelter, Track, Trodden, Rack, Cache, Bedding, Snare, Grave }

/// Index must survive save and load and never shift when another is removed. Track: (int)Species, or TrailIndexBase + (int)Direction
/// for a desire path named from its west or north end. Bedding: (int)BeddingKind, which a bed made over it
/// always changes (Shelters.PlaceBedding).
public readonly record struct LocationFeature(LocationFeatureKind Kind, TileId Tile, int Index) : IComparable<LocationFeature>
{
    public const int TrailIndexBase = 64;
    public const int NoId = -1;

    public int CompareTo(LocationFeature o) =>
        Tile.CompareTo(o.Tile) is int c and not 0 ? c : Kind.CompareTo(o.Kind) is int k and not 0 ? k : Index.CompareTo(o.Index);

    public static LocationFeature Trail(TileId from, Direction dir) => dir is Direction.West or Direction.North
        ? new(LocationFeatureKind.Track, Map.Step(from, dir), TrailIndexBase + (int)Opposite(dir))
        : new(LocationFeatureKind.Track, from, TrailIndexBase + (int)dir);

    static Direction Opposite(Direction d) => d switch
    {
        Direction.North => Direction.South,
        Direction.South => Direction.North,
        Direction.East => Direction.West,
        Direction.West => Direction.East,
    };

    public Direction? TrailDirection => Kind == LocationFeatureKind.Track && Index >= TrailIndexBase ? (Direction)(Index - TrailIndexBase) : null;

    public override string ToString() => $"{Kind} {TileIdConverter.Format(Tile)}#{Index}";
}

/// One hop of cause (emergent-world-design §3.2). Who may name an agent that has died or left the
/// world: never dereference it as live.
public readonly record struct Cause(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AgentId? Who,
    string What)
{
    public override string ToString() => Who is AgentId who ? $"{What} ({who})" : What;

    public const string Natural = "natural";

    public static string Describe(World world, AgentId who)
    {
        if (who == AgentId.Player) return "the player";
        if (!world.Agents.TryGetValue(who, out var a)) return "someone";
        if (Fauna.HasHands(a)) return Names.Person(world, who);
        // A kind with no word for its group is named one at a time: the verbs after a name agree with one.
        var group = Names.Group(a.Species);
        if (group.Noun is not { } noun || Company.HerdOfKind(world, a).Count <= 1) return Names.A(Names.Of(a.Species));
        return $"{Names.A(noun)} of {group.Plural}";
    }

    public static Cause By(World world, AgentId who) => new(who, Describe(world, who));
}

public static class LocationFeatures
{
    /// Includes hidden pools: this is the world, not anyone's memory.
    public static IEnumerable<LocationFeature> At(World world, TileId tile)
    {
        var found = new List<LocationFeature>();
        foreach (var group in Company.GroupsAt(world, tile)) found.Add(OfAgent(world, group[0].Id));
        var state = world.Tiles.GetValueOrDefault(tile);
        if (state?.Carcasses is { } carcasses)
            foreach (var c in carcasses) found.Add(new(LocationFeatureKind.Carcass, tile, c.Id));
        var pools = Pools.At(world, tile);
        for (int i = 0; i < pools.Count; i++) found.Add(new(LocationFeatureKind.Pool, tile, i));
        if (state != null && PileOf(state, tile) is LocationFeature pile) found.Add(pile);
        foreach (var (id, f) in world.Fires)
            if (f.CarriedBy == null && f.Tile == tile) found.Add(new(LocationFeatureKind.Fire, tile, id.Value));
        foreach (var rack in Stations.RacksAt(world, tile)) found.Add(new(LocationFeatureKind.Rack, tile, rack.Value));
        foreach (var cache in Caches.At(world, tile)) found.Add(new(LocationFeatureKind.Cache, tile, cache.Value));
        foreach (var snare in Snares.At(world, tile)) found.Add(new(LocationFeatureKind.Snare, tile, snare.Value));
        if (ShelterAt(world, tile) is LocationFeature shelter) found.Add(shelter);
        if (BeddingAt(world, tile) is LocationFeature bedding) found.Add(bedding);
        foreach (var (person, grave) in world.Graves)
            if (grave.Tile == tile) found.Add(new(LocationFeatureKind.Grave, tile, person.Value));
        if (state?.Tracks != null)
            foreach (var sign in Tracks.Read(world, tile)) found.Add(new(LocationFeatureKind.Track, tile, (int)sign.Maker));
        foreach (var dir in (ReadOnlySpan<Direction>)[Direction.East, Direction.South])
            if (TrailTo(world, tile, dir) != TrailTier.None) found.Add(LocationFeature.Trail(tile, dir));
        if (state?.Trodden != null && IsTrodden(world, tile)) found.Add(new(LocationFeatureKind.Trodden, tile, 0));
        found.Sort();
        return found;
    }

    public static LocationFeature OfAgent(World world, AgentId id)
    {
        var a = world.Agent(id);
        return new(Sim.IsAlive(a) ? LocationFeatureKind.Agent : LocationFeatureKind.Body, a.Tile, id.Value);
    }

    public static bool Exists(World world, LocationFeature t)
    {
        return t.Kind switch
        {
            LocationFeatureKind.Agent or LocationFeatureKind.Body => world.Agents.TryGetValue(new AgentId(t.Index), out var a) && a.Tile == t.Tile
                && Sim.IsAlive(a) == (t.Kind == LocationFeatureKind.Agent),
            LocationFeatureKind.Carcass => Carcasses.Find(world, t.Tile, t.Index) != null,
            LocationFeatureKind.Pool => t.Index >= 0 && t.Index < Pools.At(world, t.Tile).Count,
            LocationFeatureKind.Pile => PileAt(world, t.Tile) == t,
            LocationFeatureKind.Fire => world.Fires.TryGetValue(new FireId(t.Index), out var f) && f.CarriedBy == null && f.Tile == t.Tile,
            LocationFeatureKind.Shelter => ShelterAt(world, t.Tile) == t,
            LocationFeatureKind.Bedding => BeddingAt(world, t.Tile) == t,
            LocationFeatureKind.Rack => world.Racks.TryGetValue(new RackId(t.Index), out var rack) && rack.Tile == t.Tile,
            LocationFeatureKind.Cache => Caches.Find(world, new CacheId(t.Index))?.Tile == t.Tile,
            LocationFeatureKind.Snare => world.Snares.GetValueOrDefault(new SnareId(t.Index))?.Tile == t.Tile,
            LocationFeatureKind.Track => t.TrailDirection is Direction dir ? LocationFeature.Trail(t.Tile, dir) == t && TrailTo(world, t.Tile, dir) != TrailTier.None
                : Enum.IsDefined((Species)t.Index) && Tracks.Read(world, t.Tile).Any(s => (int)s.Maker == t.Index),
            LocationFeatureKind.Trodden => t.Index == 0 && IsTrodden(world, t.Tile),
            LocationFeatureKind.Grave => world.Graves.GetValueOrDefault(new AgentId(t.Index))?.Tile == t.Tile,
        };
    }

    /// Throws: callers resolve a feature with their own refusal first.
    internal static void Require(World world, LocationFeature t)
    {
        if (!Exists(world, t)) throw new ArgumentException($"No {t} in the world", nameof(t));
    }

    public static LocationFeature? PileAt(World world, TileId tile) =>
        world.Tiles.TryGetValue(tile, out var state) ? PileOf(state, tile) : null;

    static LocationFeature? PileOf(TileState state, TileId tile) =>
        state.Pile is { } s && !Items.IsEmpty(s) ? new(LocationFeatureKind.Pile, tile, state.PileId ?? LocationFeature.NoId) : null;

    public static LocationFeature? ShelterAt(World world, TileId tile) =>
        Shelters.At(world, tile) is { } s ? new(LocationFeatureKind.Shelter, tile, s.Id) : null;

    public static LocationFeature? BeddingAt(World world, TileId tile) =>
        world.Beddings.TryGetValue(tile, out var b) ? new(LocationFeatureKind.Bedding, tile, (int)b.Kind) : null;

    static bool IsTrodden(World world, TileId tile) => Ground.Within(world, tile).TroddenLevel >= Tracks.TroddenTileAt;

    internal static TrailTier TrailTo(World world, TileId tile, Direction dir)
    {
        var to = Map.Step(tile, dir);
        // Most edges were never walked: nothing trodden to read.
        return Map.Of(world).InBounds(to) && world.Trails.ContainsKey(new EdgeId(tile, to)) ? Tracks.TierOf(world, tile, to) : TrailTier.None;
    }
}
