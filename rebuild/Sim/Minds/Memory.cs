using System.Text.Json.Serialization;

namespace Survival;

/// A person's full memory: their map, the ground as last seen, piles, fires, dangers, and whom they saw where.
/// Never copies of world objects: a summary of what was notable, as it was when seen.
public sealed class Memory : IMemory
{
    public List<PoolId> Discovered { get; init; } = [];
    /// Sorted for the same reason as Inventory.Kg: found pools are removed from it.
    public SortedDictionary<PoolId, double> SearchHours { get; init; } = [];
    /// A bare tile seen from a distance is not kept: the save stays small.
    public SortedDictionary<TileId, TileMemory> Places { get; init; } = [];
    /// Keyed by a herd's first animal; kept until seen elsewhere or its tile is seen without it.
    public SortedDictionary<AgentId, Sighting> Sightings { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<AgentId, SeenLast>? LastSeen { get; set; }
    /// Every tile ever in view, with its ground and trails as last seen. Tiles only grow; a route seen gone is forgotten.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GroundMemory? Explored { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TileId? LookedFrom { get; set; }
    /// Never saved: the same tile and budget give the same view, so after a load the first look casts it afresh.
    internal SightView? View;
    /// Never saved: every tile a carcass is remembered on, and maybe some it no longer is. Gathered from Places at the first look.
    HashSet<TileId>? carcassTiles;

    /// For what reads a person's detail.
    public static Memory Of(Agent agent) =>
        agent.Mind.Memory as Memory ?? throw new ArgumentException($"{agent.Id} keeps no full memory", nameof(agent));

    public bool OpenWater(World world, TileId tile) => Places.GetValueOrDefault(tile)?.Water == true;

    public GroundSeen Ground(World world, TileId tile) =>
        Explored?.At(tile) is { Surface: var s } ? new GroundSeen(s.SnowDepthM, s.Iced ? 0 : s.WaterDepthM) : default;

    public bool KnowsGround(TileId tile) => Explored?.Contains(tile) ?? false;

    [JsonIgnore] public bool KnowsAllGround => false;

    [JsonIgnore] public int GroundSeenCount => Explored?.Count ?? 0;

    public TileMemory? Place(World world, TileId tile) => Places.GetValueOrDefault(tile);

    IEnumerable<KeyValuePair<AgentId, Sighting>> IMemory.Sightings => Sightings;

    public IEnumerable<Sighting> Threats()
    {
        foreach (var s in Sightings.Values)
            if (s.Threat) yield return s;
    }

    [JsonIgnore]
    public IEnumerable<(TileId Tile, int Id)> Carcasses
    {
        get
        {
            foreach (var (tile, place) in Places)
                if (place.Carcasses is { } carcasses)
                    foreach (var c in carcasses)
                        if (!c.Bones) yield return (tile, c.Id);
        }
    }

    [JsonIgnore]
    public IEnumerable<TileId> FoodTiles
    {
        get
        {
            foreach (var (tile, place) in Places)
                if (place.Carcasses?.Exists(c => !c.Bones) == true || place.Pile is { Count: > 0 } || place.Cache) yield return tile;
        }
    }

    public bool KnowsCarcass(TileId tile) => Places.GetValueOrDefault(tile)?.Carcasses?.Exists(c => !c.Bones) == true;

    public bool KnowsStore(TileId tile) => Places.GetValueOrDefault(tile) is { } p && (p.Pile is { Count: > 0 } || p.Cache);

    public bool KnowsPile(TileId tile) => Places.GetValueOrDefault(tile)?.Pile is { Count: > 0 };

    /// A person knows a cache is on the tile, not which.
    public bool KnowsCache(TileId tile, CacheId cache) => Places.GetValueOrDefault(tile)?.Cache == true;

    public IReadOnlyList<Sighting> Sighted(IReadOnlyList<AgentId> group, Sighting sighting, bool matters)
    {
        List<KeyValuePair<AgentId, Sighting>>? was = null;
        foreach (var s in Sightings)
            foreach (var id in group)
                if (Memories.Holds(s, id))
                {
                    (was ??= []).Add(s);
                    break;
                }
        if (was != null)
            foreach (var (id, _) in was) Sightings.Remove(id);
        Sightings[group[0]] = sighting;
        return was == null ? [] : [.. was.Select(s => s.Value)];
    }

    /// A herd they would notice there and do not, and a carcass they would see and do not, are gone.
    public void SawGone(World world, Agent self, Noticing noticing, IReadOnlyCollection<(TileId Tile, Species Species)> herds)
    {
        Memories.SawHerdsGone(Sightings, noticing, herds);
        carcassTiles ??= [.. Carcasses.Select(c => c.Tile)];
        if (carcassTiles.Count == 0) return;
        carcassTiles.RemoveWhere(tile => Places.GetValueOrDefault(tile)?.Carcasses == null);
        foreach (var tile in carcassTiles)
        {
            if (!noticing.Sees(tile)) continue;
            var place = Places[tile];
            place.Carcasses!.RemoveAll(c => !c.Bones && Survival.Carcasses.Find(world, tile, c.Id) == null);
            if (place.Carcasses.Count == 0) place.Carcasses = null;
        }
    }

    public void SawLand(World world, Agent self, Noticing noticing)
    {
        var m = Map.Of(world);
        long now = world.Minute;
        var view = Sight.ViewOf(world, self);
        Explore(world, view);
        var pits = new Dictionary<TileId, FireId>();
        foreach (var (id, f) in world.Fires)
            if (f.CarriedBy == null && f.Tile != self.Tile && view.Set.Contains(f.Tile))
                pits.TryAdd(f.Tile, id);
        var dens = Memories.Dens(world);
        // Every other tile in view would show nothing to remember, so it is not visited at all.
        view.TreesOrWater ??= [.. view.Tiles.Where(t => Pools.At(world, t).Any(p => p is TreePool) || m.TerrainAt(t).IsPassable() && Work.HasOpenWater(world, t))];
        // Each tile in view asked, not the world's sign tiles or every place remembered: a view is the smaller.
        foreach (var t in view.Tiles)
        {
            if (t == self.Tile) continue;
            var mem = Places.GetValueOrDefault(t);
            bool mayHoldSign = pits.ContainsKey(t) || Signs.MayLieOn(world, t);
            if (mem == null && !mayHoldSign && !view.TreesOrWater.Contains(t) && !dens.Contains(t)) continue;
            var signs = mayHoldSign || !noticing.Attends ? Memories.Look(world, noticing, t, mem?.Signs) : null;
            bool knowsPit = mem?.Fire != null || signs?.Any(s => s.Kind == SignKind.FirePit) == true;
            var glimpse = Memories.Glimpse(world, t, pits.TryGetValue(t, out var pit) ? pit : null, dens, knowsPit);
            if (mem == null && glimpse.IsBare && signs == null) continue;
            if (mem == null) Places[t] = mem = new TileMemory();
            mem.SeenMinute = now;
            mem.Signs = signs;
            (mem.Trees, mem.Water, mem.Fire, mem.Shelter) = (glimpse.Trees, glimpse.Water, glimpse.Fire, glimpse.Shelter);
            if (!Fire.Burns(glimpse.Fire)) mem.FireHours = null;
            mem.Danger = glimpse.Den ? mem.Danger | Danger.Den : mem.Danger & ~Danger.Den;
        }
    }

    /// Every tile in view is explored, with its ground and the trails to its seen neighbours; each trail once, from its east or south end.
    void Explore(World world, SightView view)
    {
        var m = Map.Of(world);
        Explored ??= new GroundMemory(m.Width, m.Height);
        var explored = Explored;
        if ((explored.Width, explored.Height) != (m.Width, m.Height))
            throw new InvalidOperationException($"Explored ground is {explored.Width}x{explored.Height}, the map {m.Width}x{m.Height}");
        foreach (var t in view.Tiles) explored.Remember(t, SeenSurface.Of(Survival.Ground.Within(world, t)), world.Minute);
        foreach (var t in view.Tiles)
            foreach (var n in SeenNeighbours(m, explored, t))
                if (n.X >= t.X && n.Y >= t.Y || !view.Set.Contains(n))
                    explored.RememberTrailTier(t, n, Tracks.TierOf(world, t, n));
    }

    /// The trails a person knows of, in edge order: those touching a tile in sight as now, the rest as last seen.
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

    static readonly Direction[] TrailWays = [Direction.East, Direction.South, Direction.West, Direction.North];

    static IEnumerable<TileId> SeenNeighbours(GeneratedMap m, GroundMemory explored, TileId t)
    {
        foreach (var dir in TrailWays)
        {
            var n = Map.Step(t, dir);
            if (m.InBounds(n) && explored.Contains(n)) yield return n;
        }
    }

    /// What changed on this tile since the person last stood on it, and their memory of it brought up to now. First time there: empty.
    public Receipt Visit(World world, Agent self, Noticing noticing)
    {
        var tile = self.Tile;
        long now = world.Minute;
        var mem = Places.GetValueOrDefault(tile);
        long? since = mem?.VisitedMinute;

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
                if (Math.Round(kg / Memories.PilePrecisionKg) > 0)
                {
                    (pile ??= [])[r] = Math.Round(kg / Memories.PilePrecisionKg) * Memories.PilePrecisionKg;
                    if (Items.LightestKg(st, r) is double piece) (lightest ??= [])[r] = piece;
                    if (Math.Round(Wetness.Of(st, r), 1) is var w and > 0) (wet ??= [])[r] = w;
                }
        string? shelter = Shelters.At(world, tile)?.Name;

        var happened = new List<WorldEvent>();
        var changes = new List<Change>();
        bool full = self.Mind.Camp == tile;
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
            if (full) happened.AddRange(Journal.Between(world, tile, s, now).Where(e => !(Memories.Audible(e) && e.Minute <= mem.HeardMinute)));
        }

        if (mem == null) Places[tile] = mem = new TileMemory();
        var pools = Pools.At(world, tile);
        mem.SeenMinute = now;
        mem.VisitedMinute = now;
        mem.Trees = Pools.HasStandingTrees(world, tile);
        mem.Water = Work.HasOpenWater(world, tile);
        mem.ForageDensity = pools.Count > 0 && pools[0] is ForagePool ? Pools.ForageDensity(world, new PoolId(tile, 0)) : 0;
        mem.Fire = fire;
        mem.FireHours = pit != null && Fire.IsActive(pit) ? Math.Round(Fire.HoursItWillBurn(world, pit), 1) : null;
        mem.Station = Stations.MarkAt(world, tile);
        mem.Carcasses = carcasses;
        if (carcasses != null) carcassTiles?.Add(tile);
        var bodies = Nearby.At(world, tile).Where(a => Fauna.HasHands(a) && a.Id != self.Id && !Sim.IsAlive(a)).OrderBy(a => a.Id)
            .Select(a => new SeenBody(a.Body.DiedMinute ?? now, Remains.ReadingOf(world, a))).ToList(); // dead this minute: MarkDead comes with its survival step
        mem.Bodies = bodies.Count > 0 ? bodies : null;
        mem.Rack = Stations.RacksAt(world, tile).Any();
        mem.Cache = Caches.At(world, tile).Select(id => world.Caches[id])
            .Any(c => Caches.SnowOverM(world, c) == null || c.Cause?.Who == self.Id);
        mem.Pile = pile;
        mem.PileLightestKg = lightest;
        mem.PileWet = wet;
        mem.Shelter = shelter;
        mem.Bedding = Shelters.BeddingOn(world, tile)?.Name;
        mem.Danger = Memories.Dens(world).Contains(tile) ? mem.Danger | Danger.Den : mem.Danger & ~Danger.Den;
        mem.Signs = Memories.Look(world, noticing, tile, mem.Signs);
        return new Receipt(self.Id, tile, since, full, happened, changes);
    }

    /// A carcass noticed from afar: kept as seen, its reading left for standing beside it.
    public void SawCarcass(World world, TileId tile, Carcass carcass)
    {
        if (Snares.Holding(world, tile, carcass.Id) != null) return;
        if (!Places.TryGetValue(tile, out var mem)) Places[tile] = mem = new TileMemory { SeenMinute = world.Minute };
        mem.Carcasses ??= [];
        carcassTiles?.Add(tile);
        int at = mem.Carcasses.FindIndex(c => c.Id == carcass.Id);
        var seen = new SeenCarcass(carcass.Id, carcass.Animal, carcass.DiedMinute, Remains.StageOf(world, tile, carcass) == RemainsStage.Bones,
            at >= 0 ? mem.Carcasses[at].Read : null);
        if (at >= 0) mem.Carcasses[at] = seen;
        else
        {
            mem.Carcasses.Add(seen);
            mem.Carcasses.Sort((a, b) => a.Id.CompareTo(b.Id));
        }
    }

    /// A person learns a pile's or cache's contents standing at it, not by a smell on the wind.
    public void SawPile(TileId tile, long minute) { }

    public void SawCache(CacheId cache, TileId tile, long minute) { }

    public void Heard(World world, TileId tile, WorldEvent e)
    {
        var mem = Places.GetValueOrDefault(tile);
        if (mem == null) return; // a first visit's receipt is empty anyway
        mem.HeardMinute = e.Minute;
        if (e is FireBurnedToEmbers or FireDied)
        {
            mem.Fire = Fire.PitAt(world, tile) is FireId pit ? Fire.Phase(world.Fires[pit]) : null;
            if (!Fire.Burns(mem.Fire)) mem.FireHours = null;
        }
        if (e is ShelterCollapsed) mem.Shelter = Shelters.At(world, tile)?.Name;
    }

    public void Hurt(TileId tile, long minute)
    {
        if (!Places.TryGetValue(tile, out var mem)) Places[tile] = mem = new TileMemory { SeenMinute = minute };
        mem.Danger |= Danger.Hurt;
    }

    internal void KnowSnare(World world, TileId tile, SnareSeen? seen)
    {
        if (!Places.TryGetValue(tile, out var mem)) Places[tile] = mem = new TileMemory { SeenMinute = world.Minute };
        mem.Snare = seen;
    }

    static string Kg(double kg) => kg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}

/// What one tile looked like when last seen: from a distance only what shows from afar, standing on it everything.
public sealed class TileMemory
{
    public long SeenMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? VisitedMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public long? HeardMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Trees { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Water { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? ForageDensity { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FirePhase? Fire { get; set; }
    /// Hours the fire will burn as of VisitedMinute: only someone beside it judges the fuel, so a look from afar leaves it.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FireHours { get; set; }
    public double? LitHoursLeftAt(long minute) => FireHours is double h && VisitedMinute is long v ? h - (minute - v) / 60.0 : null;
    /// What was at the tile's stations as of VisitedMinute: seen beside them, never from afar.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StationMark? Station { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenCarcass>? Carcasses { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenBody>? Bodies { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Rack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Cache { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? Pile { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? PileLightestKg { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<Resource, double>? PileWet { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Shelter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Bedding { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public Danger Danger { get; set; }
    /// Perception-weighted hours spent searching here, foraging or walking through: effort, whatever was found.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double SearchedHours { get; set; }
    /// The person's own snare here as they last left it: never read live, so a catch since shows only on checking.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SnareSeen? Snare { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Foraged { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public SmallGameSeen? SmallGame { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<SeenSign>? Signs { get; set; }
    [JsonIgnore] public bool Visited => VisitedMinute != null;
}

/// A sign as a person read it. Never its cause: what made it is for the reader to work out.
public sealed record SeenSign(LocationFeature LocationFeature, SignKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? MadeMinute = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TrackSign? Prints { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TrailTier? Tier { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Stumps { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Name { get; init; }
    /// How much of the ground was used, to hundredths.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? Level { get; init; }

    public static SeenSign Of(Sign s) => new(s.LocationFeature, s.Kind, s.MadeMinute)
    { Prints = s.Prints, Tier = s.Tier, Stumps = s.Stumps, Name = s.Name, Level = s.Level is double l ? Math.Round(l, 2) : null };

    public bool IsOf(LocationFeature feature, SignKind kind) =>
        LocationFeature == feature && (Kind == kind || feature.Kind != LocationFeatureKind.Pool);
}

public readonly record struct SeenCarcass(int Id, string Animal, long DiedMinute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Bones = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RemainsReading? Read = null);

public readonly record struct SeenBody(long DiedMinute,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RemainsReading? Read = null);

public readonly record struct Glimpsed(bool Trees, bool Water, FirePhase? Fire, string? Shelter, bool Den)
{
    public bool IsBare => !Trees && !Water && !Den && Fire == null && Shelter == null;
}

/// A herd or a person seen on Tile at Minute, kept under its first animal's id; Others are the rest of the herd.
public sealed record Sighting(TileId Tile, Species Species, int Count, long Minute)
{
    /// A threat to the one who saw it, judged as it was seen.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Threat { get; init; }
    /// The goal its plan serves and the step it is on, or with no step to read, its activity's save key: Memories.DoingOf.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public GoalKind? Goal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public StepVerb? Step { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Activity { get; init; }
    /// Where it was headed on the move, shown only as which way.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TileId? Toward { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<AgentId>? Others { get; init; }
}

[Flags]
public enum Danger
{
    None = 0,
    Hurt = 1,
    Den = 2,
}

public enum ChangeKind { Fire, Pile, Carcass, Shelter }

/// A change from memory to now; Was or Now is null for something that appeared or went.
public sealed record Change(ChangeKind Kind, string Subject, string? Was, string? Now);

/// "What happened here since you last saw it": the journal over the time away, told in full only at camp; in the field, only the changes.
public sealed record Receipt(AgentId Who, TileId Tile, long? SinceMinute, bool Full,
    IReadOnlyList<WorldEvent> Happened, IReadOnlyList<Change> Changes)
{
    [JsonIgnore] public bool IsEmpty => Happened.Count == 0 && Changes.Count == 0;
}

/// A bounded per-tile list of world events, kept only for tiles someone has a stake in. Written a minute at a time, so chunking cannot change it.
public static class Journal
{
    public const int MaxEntriesPerTile = 32;
    public const long KeepMinutes = 7 * 1440;

    /// What is worth telling: things that happened to the place, not a body's own changes, a walk through, or a step's tally.
    public static bool Files(WorldEvent e) => e is not (Moved or PlanRefused or NeedDropped or NeedStuck or GoalMet or EffectStarted or EffectEnded or BleedingStarted or BleedingStopped or Frostbitten or DeprivationStarted or DeprivationEnded or Exhausted or SleptLightly or FoundRemains
        or FullyRested or Gathered or Dropped or LeftBehind or Butchered or Drank or Washed or PouredOut or SkillLeveledUp or Noticed or Witnessed or TalkEnded);

    public static void File(World world, List<WorldEvent> events, ref int filed)
    {
        for (; filed < events.Count; filed++)
        {
            var e = events[filed];
            world.Tap?.Add(e);
            if (e is Injured hurt && world.Agents.TryGetValue(hurt.Who, out var who))
                who.Mind.Memory.Hurt(hurt.Tile, hurt.Minute);
            OpinionWriters.Witnessed(world, e);
            AskedGoals.Counted(world, e);
            if (!Files(e) || !Staked(world, e.Tile)) continue;
            if (!world.Journal.TryGetValue(e.Tile, out var list)) world.Journal[e.Tile] = list = [];
            // An animal feeding takes a little each minute: its run of takes of one thing is one entry, kept from its first minute.
            if (e is PickedUp u && list is [.., PickedUp last] && last.Who == u.Who && last.Resource == u.Resource && last.From == u.From
                && world.Agents.GetValueOrDefault(u.Who) is { } taker && !Fauna.HasHands(taker))
            {
                list[^1] = last with { Kg = last.Kg + u.Kg, Pieces = last.Pieces + u.Pieces };
                continue;
            }
            list.Add(e);
            if (list.Count > MaxEntriesPerTile) list.RemoveAt(Evicted(world, list));
        }
        if (world.Minute % 1440 == 0 && world.Journal.Count > 0) Forget(world);
    }

    /// What a place's story is made of; everything else makes way for these, so nothing can push out the fire going out.
    // A carcass butchered away has no filed event: Butchered is a step's tally.
    public static bool IsNotable(World world, WorldEvent e) => e switch
    {
        FireDied or FireBurnedToEmbers or ShelterCollapsed or Died or Injured or Killed or EncounterEnded or WoundedEscaped
            or Built or CrossedThePass => true,
        // Whose camp it was when it was taken, not when the entry is weighed: a camp that moves on does not
        // turn its owner's old chores into thefts.
        PickedUp u => u.Taken,
        _ => false,
    };

    /// Which entry a full journal lets go: the earliest-happened non-notable one, else the earliest. By minute, not filing order:
    /// catch-up files what happened hours ago after what happened just now. Ties go to the first filed.
    static int Evicted(World world, List<WorldEvent> list)
    {
        int oldest = -1;
        bool ordinary = list.Any(e => !IsNotable(world, e));
        for (int i = 0; i < list.Count; i++)
            if ((!ordinary || !IsNotable(world, list[i])) && (oldest < 0 || list[i].Minute < list[oldest].Minute)) oldest = i;
        return oldest;
    }

    public static IReadOnlyList<WorldEvent> Between(World world, TileId tile, long afterMinute, long beforeMinute) =>
        world.Journal.TryGetValue(tile, out var list) ? list.Where(e => e.Minute > afterMinute && e.Minute < beforeMinute).ToList() : [];

    /// A den is not a stake: only people's camps and the carcasses they know keep a tile's journal.
    public static bool Staked(World world, TileId tile)
    {
        if (tile == Map.Of(world).Camp || Fire.PitAt(world, tile) != null || world.Projects.ContainsKey(tile)) return true;
        if (world.Tiles.TryGetValue(tile, out var state) && state.Pile is { } pile && !Items.IsEmpty(pile)) return true;
        if (world.Shelters.TryGetValue(tile, out var shelter) && !Shelters.Kinds[shelter.Kind].IsNatural) return true;
        foreach (var a in world.Agents.Values)
        {
            if (!Fauna.HasHands(a)) continue;
            var p = a.Mind;
            if (p.Camp == tile) return true;
            if (p.Memory is Memory m && m.Places.TryGetValue(tile, out var mem) && mem.Carcasses is { Count: > 0 }) return true;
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
