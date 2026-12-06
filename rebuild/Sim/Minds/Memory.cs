using System.Text.Json.Serialization;

namespace Survival;

// ---- what a person remembers ----

/// What a person remembers of the world: the player's and an NPC's are one structure, kept by one set
/// of rules (Memories). What hidden pools they have found, the search put into the rest, every tile
/// they have seen with anything worth remembering on it, and the animals and people they have seen.
/// Never copies of world objects: a summary of what was notable, as it was when seen.
public sealed class Memory
{
    public List<PoolId> Discovered { get; init; } = [];
    /// Perception-weighted hours spent searching for each hidden pool still unfound.
    /// Sorted for the same reason as Inventory.Kg: found pools are removed from it.
    public SortedDictionary<PoolId, double> SearchHours { get; init; } = [];
    /// Tiles stood on, and tiles seen with something notable (trees, open water, a fire, a shelter,
    /// a den). A bare tile seen from a distance is not kept: the save stays small.
    public SortedDictionary<TileId, TileMemory> Places { get; init; } = [];
    /// The last place each herd or person was seen, predator or not, keyed by its first animal (Sighting).
    /// Forgotten after Memories.SightingMemoryMinutes.
    public SortedDictionary<AgentId, Sighting> Sightings { get; init; } = [];
    /// Every tile ever in view (Sight.Visible), whether or not anything was there, with its ground and
    /// the routes worn between them as last seen: what the map draws as known rather than unexplored,
    /// and the snow, mud, ice and routes it draws there out of sight. Null until the first look. The
    /// tiles only grow; a route seen gone is forgotten.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GroundMemory? Explored { get; set; }
    /// What is in view from where the person stands, with the budget it was cast with: the same tile
    /// and budget give the same view (terrain never changes), so it is cast again only when either
    /// moves. Never saved: after a load the first look casts it afresh, to the same tiles.
    internal SightView? View;
}

/// What one tile looked like when last seen. From a distance a person sees the trees, open water,
/// the fire's flame or smoke (and a pit they knew of, gone cold), a shelter and a den; standing on it,
/// everything (VisitedMinute).
public sealed class TileMemory
{
    public long SeenMinute { get; set; }
    /// When they last stood here and took it all in: what a receipt counts from (Memories.Receipt).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? VisitedMinute { get; set; }
    /// When they last heard something happen here, asleep (Memories.Hear): a receipt leaves out what was heard.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? HeardMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Trees { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Water { get; set; }
    /// How picked-over the ground was, as of VisitedMinute. 0 with no forage.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? ForageDensity { get; set; }
    /// The pit's phase as seen; null when there was no pit.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FirePhase? Fire { get; set; }
    /// Hours the fire will burn (Fire.HoursItWillBurn), as of VisitedMinute: only someone beside it judges the fuel; null when
    /// not burning. From a distance (Memories.Glance) a person sees whether it burns, not how much is on it: seen out, null;
    /// seen burning, the reckoning from beside it stands (LitHoursLeftAt ages it).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FireHours { get; set; }
    /// FireHours aged from VisitedMinute to minute; below zero once it would have burned out.
    public double? LitHoursLeftAt(long minute) => FireHours is double h && VisitedMinute is long v ? h - (minute - v) / 60.0 : null;
    /// What was at the tile's stations (its fire and racks), as of VisitedMinute (Stations.MarkAt): seen beside them, never from afar.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StationMark? Station { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenCarcass>? Carcasses { get; set; }
    /// The dead people lying here, flesh or skeleton (scattered, they are a carcass's bones).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenBody>? Bodies { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Rack { get; set; }
    /// A cache in plain sight, or one under snow this person made.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Cache { get; set; }
    /// The pile by resource, to a tenth of a kilo.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? Pile { get; set; }
    /// The lightest piece of each discrete resource on the pile: whether a piece of it fits in the pack.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? PileLightestKg { get; set; }
    /// How wet each resource on the pile is, to a tenth, where it is wet at all: whether its tinder takes a spark.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? PileWet { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Shelter { get; set; }
    /// The bedding's name, as of VisitedMinute: seen beside it, never from afar.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Bedding { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public Danger Danger { get; set; }
    /// Perception-weighted hours spent searching here, foraging or walking through (Pools.Search): effort, whatever was found.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double SearchedHours { get; set; }
    /// The person's own snare here as they last left it (Snares): never read live, so a catch since shows only on checking.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SnareSeen? Snare { get; set; }
    /// Foraged here at least once: the ground's quality word is known.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Foraged { get; set; }
    /// The small game as last hunted here; null until then. Only a hunt renews it, so a drop since is not known (SmallGame.Learn).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SmallGameSeen? SmallGame { get; set; }
    /// The signs noticed here, each as read when last made out (Memories.Look).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenSign>? Signs { get; set; }
    [JsonIgnore] public bool Visited => VisitedMinute != null;
}

/// A sign as a person read it (Noticing.Notices(Sign)): the location feature it is a sign of, its kind, its clock and the
/// facts of its trace. Never its cause: what made it is for the reader to work out.
public sealed record SeenSign(LocationFeature LocationFeature, SignKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? MadeMinute = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TrackSign? Prints { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TrailTier? Tier { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Stumps { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Name { get; init; }
    /// How much of the ground was used, to hundredths (Sign.Level).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Level { get; init; }

    public static SeenSign Of(Sign s) => new(s.LocationFeature, s.Kind, s.MadeMinute)
        { Prints = s.Prints, Tier = s.Tier, Stumps = s.Stumps, Name = s.Name, Level = s.Level is double l ? Math.Round(l, 2) : null };

    /// The same trace: a carcass's sign stays its sign as it turns to bones; a pool gives one sign of each kind.
    public bool IsOf(LocationFeature feature, SignKind kind) =>
        LocationFeature == feature && (Kind == kind || feature.Kind != LocationFeatureKind.Pool);
}

public readonly record struct SeenCarcass(int Id, string Animal, long DiedMinute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Bones = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RemainsReading? Read = null);

/// A dead person as seen: what their flesh showed, null once a skeleton.
public readonly record struct SeenBody(long DiedMinute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RemainsReading? Read = null);

public readonly record struct Glimpsed(bool Trees, bool Water, FirePhase? Fire, string? Shelter, bool Den)
{
    public bool IsBare => !Trees && !Water && !Den && Fire == null && Shelter == null;
}

/// A herd or a person, seen on Tile at Minute: how many, of what kind, and what a herd was doing (Fauna.ActivityOf;
/// null for a person). Kept under its first animal's id; Others are the rest of the herd, so seeing any of them again
/// updates this one sighting.
public sealed record Sighting(TileId Tile, Species Species, int Count, long Minute)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public HerdActivity? Activity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<AgentId>? Others { get; init; }
}

/// What a person learned to fear about a place.
[Flags]
public enum Danger
{
    None = 0,
    /// It was hurt here (an Injured event of its own).
    Hurt = 1,
    /// A predator's den: the first tile of a predator herd's land.
    Den = 2,
}

// ---- what a receipt says ----

public enum ChangeKind { Fire, Pile, Carcass, Shelter }

/// One difference between memory and what is there now. Was or Now is null for something that
/// appeared or went: a carcass, a shelter, a resource in the pile, a fire pit.
public sealed record Change(ChangeKind Kind, string Subject, string? Was, string? Now);

/// "What happened here since you last saw it". Happened is the tile's
/// journal over the time away, only at camp, where allies tell you everything (Full). Changes are
/// memory against what is there now. In the field there is no one to tell you: only the changes. The
/// signs noticed are held in memory (TileMemory.Signs) and told by no line.
public sealed record Receipt(AgentId Who, TileId Tile, long? SinceMinute, bool Full,
    IReadOnlyList<WorldEvent> Happened, IReadOnlyList<Change> Changes)
{
    [JsonIgnore] public bool IsEmpty => Happened.Count == 0 && Changes.Count == 0;
}

/// The one set of rules every person's memory is kept by. It changes by looking: the player looks
/// every minute they are awake (Witness), an NPC whenever it decides (Observe). Asleep, the player
/// only hears what happens where they lie (Hear); away, memory stands still, and the map drawn from
/// it shows things as last seen.
public static class Memories
{
    /// How often a person awake looks around at the tiles in sight, on the clock. They also look
    /// on arriving somewhere or waking. The tile underfoot is taken in every minute.
    public const int GlanceMinutes = 15;
    public const long SightingMemoryMinutes = 3 * 1440;
    /// A pile is remembered to this, so what is there may be up to half of it less.
    public const double PilePrecisionKg = 0.1;

    public static Memory Of(Agent agent) =>
        (agent.Mind as PersonMind ?? throw new ArgumentException($"{agent.Id} is not a person and remembers nothing", nameof(agent))).Memory;

    /// The camp a person reports back to: where allies tell everything they did.
    public static TileId CampOf(World world, Agent agent) => agent.Mind switch
    {
        NpcMind npc => npc.Camp,
        PlayerMind => Map.Of(world).Camp,
        _ => throw new ArgumentException($"{agent.Id} is not a person and has no camp", nameof(agent)),
    };

    /// The player's minute of looking, while awake: a look around when due, the minute's events filed, and the tile underfoot taken in. Coming back to a tile it
    /// remembers (or waking on one) with something to tell, it adds a Noticed event with the receipt (the minutes before this
    /// one); what others did underfoot this minute, a Witnessed event.
    public static bool Witness(World world, Agent agent, List<WorldEvent> events, ref int filed)
    {
        var mem = Of(agent).Places.GetValueOrDefault(agent.Tile);
        bool back = mem?.VisitedMinute != world.Minute - 1;
        bool knew = mem?.VisitedMinute != null;
        bool nearer = (back || world.Minute % GlanceMinutes == 0) && Glance(world, agent);
        var seen = events.Skip(filed).Where(e => e.Minute == world.Minute && e.Tile == agent.Tile && Onlooked(e)).ToList();
        Journal.File(world, events, ref filed); // what this minute told is in the journal before the receipt reads it
        var receipt = Receipt(world, agent, agent.Tile);
        if (back && knew && !receipt.IsEmpty) events.Add(new Noticed(world.Minute, agent.Id, agent.Tile, receipt));
        if (seen.Count > 0) events.Add(new Witnessed(world.Minute, agent.Id, agent.Tile, seen));
        return nearer;
    }

    /// Another's everyday doing, seen by one who stands there (Memories.Witness).
    public static bool Onlooked(WorldEvent e) => e switch
    {
        FireLit x => Other(x.By),
        FuelAdded x => Other(x.By),
        Gathered x => Other(x.Who) && x.What.Length > 0,
        PutOnPile x => Other(x.Who),
        PickedUp x => Other(x.Who),
        Ate x => Other(x.Who),
        Drank x => Other(x.Who),
        Washed x => Other(x.Who),
        UsedRemedy x => Other(x.Who),
        Butchered x => Other(x.Who) && x.Finished,
        Built x => Other(x.Who),
        Made x => Other(x.Who),
        ProjectAbandoned x => Other(x.Who),
        TreeFelled x => Other(x.Who),
        Scavenged x => Other(x.Who),
        _ => false,
    };

    static bool Other(AgentId who) => who != AgentId.Player;

    /// What anyone on the tile hears of, awake or asleep.
    public static bool Audible(WorldEvent e) =>
        e is FireBurnedToEmbers or FireDied or ShelterCollapsed or TransformationFinished or TransformationStopped or Died or WoundedEscaped;

    /// The player's minute asleep: what they hear where they lie (events[from..]) is taken in, so waking does not tell it again.
    public static void Hear(World world, Agent agent, List<WorldEvent> events, int from)
    {
        var mem = Of(agent).Places.GetValueOrDefault(agent.Tile);
        if (mem == null) return; // a first visit's receipt is empty anyway
        for (int i = from; i < events.Count; i++)
        {
            var e = events[i];
            if (e.Tile != agent.Tile || !Audible(e)) continue;
            mem.HeardMinute = e.Minute;
            if (e is FireBurnedToEmbers or FireDied)
            {
                mem.Fire = Fire.PitAt(world, agent.Tile) is FireId pit ? Fire.Phase(world.Fires[pit]) : null;
                if (!Fire.Burns(mem.Fire)) mem.FireHours = null;
            }
            if (e is ShelterCollapsed) mem.Shelter = Shelters.At(world, agent.Tile)?.Name;
        }
    }

    /// An NPC's look about while it keeps at something, as often as the player looks.
    public static bool Watch(World world, Agent agent) =>
        world.Minute % GlanceMinutes == 0 && Glance(world, agent);

    /// When the person last saw this agent, alone or in its herd, while they remember it.
    public static long? LastSeenMinute(Agent person, AgentId other) =>
        Of(person).Sightings.Where(s => Holds(s, other)).Select(s => (long?)s.Value.Minute).FirstOrDefault();

    /// The herds and people this person knows of: those noticed as they are this minute, the rest as last
    /// seen. Memory takes a look only every GlanceMinutes (Witness), while a map shows the ground in view as
    /// it is now; drawn from memory alone, someone standing in plain sight would read as seen minutes ago.
    /// Nothing is remembered here: what a look would note is answered, and the next look notes it.
    public static List<KeyValuePair<AgentId, Sighting>> Seen(World world, Agent person)
    {
        var now = Noticed(world, person, Noticing.Of(world, person)).Select(g => KeyValuePair.Create(g[0].Id, SightingOf(g, world.Minute))).ToList();
        var inView = now.SelectMany(s => s.Value.Others is { } others ? others.Prepend(s.Key) : [s.Key]).ToHashSet();
        return [.. Of(person).Sightings.Where(s => s.Key != person.Id && !inView.Any(id => Holds(s, id))).Concat(now).OrderBy(s => s.Key)];
    }

    static Sighting SightingOf(List<Agent> group, long minute) =>
        new(group[0].Tile, group[0].Species, group.Count, minute)
        {
            Activity = group[0].Mind is HerdMind herd ? Fauna.ActivityOf(herd) : null,
            Others = group.Count > 1 ? [.. group.Skip(1).Select(a => a.Id)] : null,
        };

    static bool Holds(KeyValuePair<AgentId, Sighting> sighting, AgentId id) => sighting.Key == id || sighting.Value.Others?.Contains(id) == true;

    /// An NPC's look as it decides: around it, then the tile underfoot. Nothing reads an NPC's receipts yet.
    public static void Observe(World world, Agent agent)
    {
        Glance(world, agent);
        Receipt(world, agent, agent.Tile);
    }

    /// Looks at every tile in sight but the one underfoot: what can be told from a distance.
    /// True when a predator came into sight, or nearer than where it was last seen.
    public static bool Glance(World world, Agent agent)
    {
        var memory = Of(agent);
        var m = Map.Of(world);
        long now = world.Minute;
        var view = Sight.ViewOf(world, agent);
        Explore(world, memory, view);
        var pits = new Dictionary<TileId, FireId>();
        foreach (var (id, f) in world.Fires)
            if (f.CarriedBy == null && f.Tile != agent.Tile && view.Set.Contains(f.Tile))
                pits.TryAdd(f.Tile, id);
        var dens = Dens(world);
        var noticing = Noticing.Of(world, agent);
        var signTiles = Signs.TilesWith(world);
        // Only tiles with something to note, or a memory to bring up to date: every other tile in view
        // would be passed over (nothing seen, nothing remembered), so it is not visited at all.
        view.TreesOrWater ??= [.. view.Tiles.Where(t => HasTreePool(world, t) || m.TerrainAt(t).IsPassable() && Work.HasOpenWater(world, t))];
        var look = new SortedSet<TileId>(view.TreesOrWater);
        look.UnionWith(view.Tiles.Where(signTiles.Contains));
        look.UnionWith(pits.Keys);
        look.UnionWith(dens.Where(view.Set.Contains));
        look.UnionWith(world.Shelters.Keys.Where(view.Set.Contains));
        look.UnionWith(memory.Places.Keys.Where(view.Set.Contains));
        foreach (var t in look)
        {
            if (t == agent.Tile) continue;
            var mem = memory.Places.GetValueOrDefault(t);
            var signs = Look(world, noticing, t, mem?.Signs);
            bool knowsPit = mem?.Fire != null || signs?.Any(s => s.Kind == SignKind.FirePit) == true;
            var glimpse = Glimpse(world, t, pits.TryGetValue(t, out var pit) ? pit : null, dens, knowsPit);
            if (mem == null && glimpse.IsBare && signs == null) continue;
            if (mem == null) memory.Places[t] = mem = new TileMemory();
            mem.SeenMinute = now;
            mem.Signs = signs;
            (mem.Trees, mem.Water, mem.Fire, mem.Shelter) = (glimpse.Trees, glimpse.Water, glimpse.Fire, glimpse.Shelter);
            if (!Fire.Burns(glimpse.Fire)) mem.FireHours = null;
            mem.Danger = glimpse.Den ? mem.Danger | Danger.Den : mem.Danger & ~Danger.Den;
        }
        bool nearer = false;
        var seen = memory.Sightings;
        foreach (var group in Noticed(world, agent, noticing))
        {
            var first = group[0];
            // What it remembered of any of them is this sighting now, wherever and however many they were then.
            var was = seen.Where(s => group.Any(a => Holds(s, a.Id))).ToList();
            foreach (var (id, _) in was) seen.Remove(id);
            // Both measured from where the person stands now: walking up to a pack is not the pack coming on.
            if (first.Mind is HerdMind && Fauna.IsPredator(first.Species)
                && (was.Count == 0 || MapGen.Manhattan(first.Tile, agent.Tile) < was.Min(s => MapGen.Manhattan(s.Value.Tile, agent.Tile))))
                nearer = true;
            seen[first.Id] = SightingOf(group, now);
        }
        foreach (var (id, s) in seen.ToList())
            if (now - s.Minute > SightingMemoryMinutes) seen.Remove(id);
        return nearer;
    }

    /// Every tile in view is explored, and its ground as it is now remembered, and the trails worn
    /// between it and its seen neighbours. Each trail once: one between two tiles in view is read from
    /// its east or south end.
    static void Explore(World world, Memory memory, SightView view)
    {
        var m = Map.Of(world);
        memory.Explored ??= new GroundMemory(m.Width, m.Height);
        var explored = memory.Explored;
        if ((explored.Width, explored.Height) != (m.Width, m.Height))
            throw new InvalidOperationException($"Explored ground is {explored.Width}x{explored.Height}, the map {m.Width}x{m.Height}");
        foreach (var t in view.Tiles) explored.Remember(t, SeenSurface.Of(Ground.Within(world, t)), world.Minute);
        foreach (var t in view.Tiles)
            foreach (var n in SeenNeighbours(m, explored, t))
                if (n.X >= t.X && n.Y >= t.Y || !view.Set.Contains(n))
                    explored.RememberTrailTier(t, n, Tracks.TierOf(world, t, n));
    }

    /// The trails a person knows of, between tiles they have seen, in edge order: those touching a tile
    /// in sight as they are now, the rest as last seen. What a map drawn from memory shows.
    public static IReadOnlyList<(EdgeId Edge, TrailTier Tier)> Trails(World world, Agent person, IReadOnlySet<TileId> inSight)
    {
        var known = new SortedDictionary<EdgeId, TrailTier>();
        if (Of(person).Explored is not { } explored) return [];
        foreach (var (a, b, tier) in explored.Trails())
            if (!inSight.Contains(a) && !inSight.Contains(b)) known[new EdgeId(a, b)] = tier;
        var m = Map.Of(world);
        foreach (var t in inSight)
        {
            if (!explored.Contains(t)) continue;
            foreach (var n in SeenNeighbours(m, explored, t))
                if (Tracks.TierOf(world, t, n) is var tier and not TrailTier.None) known[new EdgeId(t, n)] = tier;
        }
        return [.. known.Select(k => (k.Key, k.Value))];
    }

    static IEnumerable<TileId> SeenNeighbours(GeneratedMap m, GroundMemory explored, TileId t)
    {
        foreach (var dir in new[] { Direction.East, Direction.South, Direction.West, Direction.North })
        {
            var n = Map.Step(t, dir);
            if (m.InBounds(n) && explored.Contains(n)) yield return n;
        }
    }

    /// What changed on this tile since the person last stood on it, and then their memory of it,
    /// brought up to now. The tile is the one they stand on.
    /// Coming back for the first time there is nothing to compare: the receipt is empty.
    public static Receipt Receipt(World world, Agent agent, TileId tile)
    {
        if (tile != agent.Tile) throw new ArgumentException($"{agent.Id} stands on {agent.Tile}, not {tile}: a receipt is for where you stand", nameof(tile));
        var memory = Of(agent);
        long now = world.Minute;
        var mem = memory.Places.GetValueOrDefault(tile);
        long? since = mem?.VisitedMinute;

        // The tile as it is now.
        var pitId = Fire.PitAt(world, tile);
        var pit = pitId is FireId pid ? world.Fires[pid] : null;
        FirePhase? fire = pit != null ? Fire.Phase(pit) : null;
        var state = world.Tiles.GetValueOrDefault(tile);
        var carcasses = state?.Carcasses?.Where(c => Snares.Holding(world, tile, c.Id) == null).ToList() is { Count: > 0 } cs
            ? cs.Select(c => new SeenCarcass(c.Id, c.Animal, c.DiedMinute, Remains.StageOf(world, tile, c) == RemainsStage.Bones,
                Remains.ReadingOf(world, tile, c))).OrderBy(c => c.Id).ToList() : null;
        SortedDictionary<Resource, double>? pile = null, lightest = null, wet = null;
        if (state?.Pile is { } st)
            foreach (var (r, kg) in Items.Totals(st))
                if (Math.Round(kg / PilePrecisionKg) > 0)
                {
                    (pile ??= [])[r] = Math.Round(kg / PilePrecisionKg) * PilePrecisionKg;
                    if (Items.LightestKg(st, r) is double piece) (lightest ??= [])[r] = piece;
                    if (Math.Round(Wetness.Of(st, r), 1) is var w and > 0) (wet ??= [])[r] = w;
                }
        string? shelter = Shelters.At(world, tile)?.Name;

        var happened = new List<WorldEvent>();
        var changes = new List<Change>();
        bool full = tile == CampOf(world, agent);
        if (mem != null && since is long s)
        {
            if (mem.Fire != fire) changes.Add(new Change(ChangeKind.Fire, "fire", mem.Fire?.ToString(), fire?.ToString()));
            foreach (var r in (mem.Pile?.Keys ?? Enumerable.Empty<Resource>()).Union(pile?.Keys ?? Enumerable.Empty<Resource>()).Order())
            {
                double was = mem.Pile?.GetValueOrDefault(r) ?? 0, nowKg = pile?.GetValueOrDefault(r) ?? 0;
                if (Math.Abs(was - nowKg) >= 0.1 - 1e-9)
                    changes.Add(new Change(ChangeKind.Pile, r.ToString(), was > 0 ? Kg(was) : null, nowKg > 0 ? Kg(nowKg) : null));
            }
            var before = mem.Carcasses ?? [];
            var after = carcasses ?? [];
            foreach (var c in before.Where(c => after.All(a => a.Id != c.Id))) changes.Add(new Change(ChangeKind.Carcass, c.Animal, "there", null));
            foreach (var c in after.Where(c => before.All(b => b.Id != c.Id))) changes.Add(new Change(ChangeKind.Carcass, c.Animal, null, "there"));
            if (mem.Shelter != shelter) changes.Add(new Change(ChangeKind.Shelter, "shelter", mem.Shelter, shelter));
            // Only the time away: what happened this minute, they saw happen, and what they heard lying here, they were told.
            if (full) happened.AddRange(Journal.Between(world, tile, s, now).Where(e => !(Audible(e) && e.Minute <= mem.HeardMinute)));
        }

        if (mem == null) memory.Places[tile] = mem = new TileMemory();
        var pools = Pools.At(world, tile);
        mem.SeenMinute = now;
        mem.VisitedMinute = now;
        mem.Trees = Pools.HasStandingTrees(world, tile);
        mem.Water = Work.HasOpenWater(world, tile);
        mem.ForageDensity = pools.Count > 0 && pools[0] is ForagePool ? Pools.ForageDensity(world, new PoolId(tile, 0)) : 0;
        mem.Fire = fire;
        mem.FireHours = pit != null && Fire.IsActive(pit) ? Math.Round(Fire.HoursItWillBurn(pit), 1) : null;
        mem.Station = Stations.MarkAt(world, tile);
        mem.Carcasses = carcasses;
        var bodies = Nearby.At(world, tile).Where(a => a.Mind is PersonMind && a.Id != agent.Id && !Sim.IsAlive(a)).OrderBy(a => a.Id)
            .Select(a => new SeenBody(a.Body.DiedMinute ?? now, Remains.ReadingOf(world, a))).ToList(); // dead this minute: MarkDead comes with its survival step
        mem.Bodies = bodies.Count > 0 ? bodies : null;
        mem.Rack = Stations.RacksAt(world, tile).Any();
        mem.Cache = Caches.At(world, tile).Select(id => world.Caches[id])
            .Any(c => Caches.SnowOverM(world, c) == null || c.Cause?.Who == agent.Id);
        mem.Pile = pile;
        mem.PileLightestKg = lightest;
        mem.PileWet = wet;
        mem.Shelter = shelter;
        mem.Bedding = Shelters.BeddingOn(world, tile)?.Name;
        mem.Danger = Dens(world).Contains(tile) ? mem.Danger | Danger.Den : mem.Danger & ~Danger.Den;
        mem.Signs = Look(world, Noticing.Of(world, agent), tile, mem.Signs);
        return new Receipt(agent.Id, tile, since, full, happened, changes);
    }

    /// What a person set, checked or took up of their own snare here: null once it is gone from the tile.
    internal static void KnowSnare(World world, Agent agent, TileId tile, SnareSeen? seen)
    {
        var places = Of(agent).Places;
        if (!places.TryGetValue(tile, out var mem)) places[tile] = mem = new TileMemory { SeenMinute = world.Minute };
        mem.Snare = seen;
    }

    /// The person was hurt here: a place to fear (from the event stream, Journal.File).
    internal static void Hurt(Agent agent, TileId tile, long minute)
    {
        var memory = Of(agent);
        if (!memory.Places.TryGetValue(tile, out var mem)) memory.Places[tile] = mem = new TileMemory { SeenMinute = minute };
        mem.Danger |= Danger.Hurt;
    }

    static bool HasTreePool(World world, TileId t) => Pools.At(world, t).Any(p => p is TreePool);

    /// The living herds and people this person notices (Noticing), as Fauna.GroupsAt groups them, the looker left out.
    static IEnumerable<List<Agent>> Noticed(World world, Agent person, Noticing noticing) =>
        noticing.Agents(a => a.Id != person.Id && Sim.IsAlive(a)).Select(a => a.Tile).Distinct().Order()
            .SelectMany(t => Fauna.GroupsAt(world, t)).Where(g => g[0].Id != person.Id && Sim.IsAlive(g[0]) && noticing.Notices(g[0]));

    /// A look at a tile's signs: each noticed now is held as read now; a held one not made out from here stays as read,
    /// unless its trace is gone. Null when none is held. Not looking (asleep), nothing changes.
    static List<SeenSign>? Look(World world, Noticing noticing, TileId tile, List<SeenSign>? held)
    {
        if (!noticing.Attends) return held;
        var there = Signs.At(world, tile).ToList();
        var signs = there.Where(noticing.Notices).Select(SeenSign.Of).ToList();
        foreach (var h in held ?? [])
            if (!signs.Any(s => s.IsOf(h.LocationFeature, h.Kind)) && there.Any(s => h.IsOf(s.LocationFeature, s.Kind))) signs.Add(h);
        signs.Sort((a, b) => a.LocationFeature.CompareTo(b.LocationFeature) is int c and not 0 ? c : a.Kind.CompareTo(b.Kind));
        return signs.Count > 0 ? signs : null;
    }


    /// What a look from a distance takes in of a tile in sight now (Glance notes the same): its trees, open water, fire, shelter and den.
    public static Glimpsed Glimpse(World world, TileId t, bool knowsPit) => Glimpse(world, t, Fire.PitAt(world, t), Dens(world), knowsPit);

    /// A pit gone cold is seen from afar only by someone who knew of it (knowsPit).
    static Glimpsed Glimpse(World world, TileId t, FireId? pit, HashSet<TileId> dens, bool knowsPit) =>
        new(Pools.HasStandingTrees(world, t), Map.Of(world).TerrainAt(t).IsPassable() && Work.HasOpenWater(world, t),
            pit is FireId p && Fire.Phase(world.Fires[p]) is var phase && (phase != FirePhase.Cold || knowsPit) ? phase : null,
            Shelters.At(world, t)?.Name, dens.Contains(t));

    static HashSet<TileId> Dens(World world) =>
        world.Agents.Values.Where(a => a.Mind is HerdMind { Den: not null } && Fauna.IsPredator(a.Species))
            .Select(a => ((HerdMind)a.Mind).Den!.Value).ToHashSet();

    static string Kg(double kg) => kg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}

/// A bounded per-tile list of world events, kept only for tiles someone has a stake in: a camp, a
/// fire pit, a pile, a shelter or project of their own making, a carcass a person knows of.
/// Written from the event stream, a minute at a time (Sim), so how steps are chunked cannot change it.
public static class Journal
{
    public const int MaxEntriesPerTile = 32;
    public const long KeepMinutes = 7 * 1440;

    /// What is worth telling: things that happened to the place, not a body's own changes, a walk
    /// through, or a step's tally (which depends on how the work was chunked into steps).
    public static bool Files(WorldEvent e) => e is not (Moved or PlanRefused or NeedDropped or NeedStuck or EffectStarted or EffectEnded or BleedingStarted or BleedingStopped or Frostbitten or DeprivationStarted or DeprivationEnded or Exhausted
        or FullyRested or Gathered or Dropped or LeftBehind or Butchered or Drank or Washed or SkillLeveledUp or Noticed or Witnessed);

    /// Files events[filed..] and moves filed past them. Once a day it forgets what is older than KeepMinutes.
    public static void File(World world, List<WorldEvent> events, ref int filed)
    {
        for (; filed < events.Count; filed++)
        {
            var e = events[filed];
            world.Tap?.Add(e);
            if (e is Injured hurt && world.Agents.TryGetValue(hurt.Who, out var who) && who.Mind is PersonMind)
                Memories.Hurt(who, hurt.Tile, hurt.Minute);
            if (!Files(e) || !Staked(world, e.Tile)) continue;
            if (!world.Journal.TryGetValue(e.Tile, out var list)) world.Journal[e.Tile] = list = [];
            // An animal feeding takes a little each minute: its run of takes of one thing is one entry, kept from its first minute.
            if (e is PickedUp u && list is [.., PickedUp last] && last.Who == u.Who && last.Resource == u.Resource && last.From == u.From
                && world.Agents.GetValueOrDefault(u.Who)?.Mind is HerdMind)
            {
                list[^1] = last with { Kg = last.Kg + u.Kg, Pieces = last.Pieces + u.Pieces };
                continue;
            }
            list.Add(e);
            if (list.Count > MaxEntriesPerTile) list.RemoveAt(Evicted(world, list));
        }
        if (world.Minute % 1440 == 0 && world.Journal.Count > 0) Forget(world);
    }

    /// What a place's story is made of: its fire going out, its shelter coming down, a death, a wound,
    /// a kill (a carcass appearing), a fight, a wounded animal getting away, something built, the pass
    /// crossed, and its pile taken by someone whose camp it is not. Everything else - feeding the fire,
    /// putting down, eating, cooking, strikes that failed, a fire lit - makes way for these, so no amount of
    /// it can push out the fire going out.
    // A carcass going (butchered away) has no filed event: Butchered is a step's tally (Files).
    public static bool IsNotable(World world, WorldEvent e) => e switch
    {
        FireDied or FireBurnedToEmbers or ShelterCollapsed or Died or Injured or Killed or EncounterEnded or WoundedEscaped
            or Built or CrossedThePass => true,
        // Whose camp it was when it was taken, not when the entry is weighed: a camp that moves on does not
        // turn its owner's old chores into thefts.
        PickedUp u => u.Taken,
        _ => false,
    };

    /// Which entry a full journal lets go: the earliest-happened entry that is not notable, or failing
    /// that the earliest-happened entry. By minute, not by filing order: catch-up files what happened
    /// hours ago after what happened just now. Ties go to the first filed.
    static int Evicted(World world, List<WorldEvent> list)
    {
        int oldest = -1;
        bool ordinary = list.Any(e => !IsNotable(world, e));
        for (int i = 0; i < list.Count; i++)
            if ((!ordinary || !IsNotable(world, list[i])) && (oldest < 0 || list[i].Minute < list[oldest].Minute)) oldest = i;
        return oldest;
    }

    /// The tile's entries strictly after one minute and strictly before another, in the order filed.
    public static IReadOnlyList<WorldEvent> Between(World world, TileId tile, long afterMinute, long beforeMinute) =>
        world.Journal.TryGetValue(tile, out var list) ? list.Where(e => e.Minute > afterMinute && e.Minute < beforeMinute).ToList() : [];

    public static bool Staked(World world, TileId tile)
    {
        if (tile == Map.Of(world).Camp || Fire.PitAt(world, tile) != null || world.Projects.ContainsKey(tile)) return true;
        if (world.Tiles.TryGetValue(tile, out var state) && state.Pile is { } pile && !Items.IsEmpty(pile)) return true;
        if (world.Shelters.TryGetValue(tile, out var shelter) && !Shelters.Kinds[shelter.Kind].IsNatural) return true;
        foreach (var a in world.Agents.Values)
        {
            if (a.Mind is not PersonMind p) continue;
            if (a.Mind is NpcMind npc && npc.Camp == tile) return true;
            if (p.Memory.Places.TryGetValue(tile, out var mem) && mem.Carcasses is { Count: > 0 }) return true;
        }
        return false;
    }

    static void Forget(World world)
    {
        long cutoff = world.Minute - KeepMinutes;
        foreach (var (tile, list) in world.Journal.ToList())
        {
            list.RemoveAll(e => e.Minute < cutoff);
            if (list.Count == 0) world.Journal.Remove(tile);
        }
    }
}
