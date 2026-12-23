using System.Text;

namespace Survival.Web;

/// MapDto, the map the page's renderer draws, from one of two sides. Remembered: a person's memory, what
/// the player's page shows (the map never reads the truth about a place out of sight: clean-room
/// decision 7). Truth: every tile explored and in sight, what observer mode shows. Both sides answer
/// the same per-tile rules here (terrain codes, ground, frozen water, edges, names), so anything the map
/// gains reaches both.
static class MapView
{
    /// The terrain codes of MapDto.Known: one character each.
    public const string TerrainCodes = "FCPHWMRXD"; // Forest Clearing Plain Hills Water Marsh Rock Mountain DeepWater
    public const char CaveFloorCode = 'c', CaveMouthCode = 'e', UnknownCode = '.';

    /// A person's name, for a sighting of one; null for a herd. From the sighting alone, so it holds once they are gone.
    public static string? PersonSeen(World world, AgentId id, Sighting s) => s.Species == Species.Human ? Names.Person(world, id) : null;

    /// A tile the person has seen, or stands on.
    public static bool Explored(World world, Agent person, TileId t) =>
        t == person.Tile || Memory.Of(person).Explored is { } e && Map.Of(world).InBounds(t) && e.Contains(t);

    /// The map as this person knows it.
    public static MapDto Remembered(World world, Agent person)
    {
        var m = Map.Of(world);
        var memory = Memory.Of(person);
        bool explored(TileId t) => Explored(world, person, t);
        var visible = Sight.InView(world, person); // the view the person's looks already cast
        var inSight = visible.ToHashSet();

        var places = new List<PlaceMarkDto>();
        // The fire underfoot is the one the fire panel shows (FireHere): memory catches up with it only on
        // the next minute awake, so on waking it would still hold the fire slept beside.
        var pitIdHere = Fire.PitAt(world, person.Tile);
        var pitHere = pitIdHere is FireId pid ? world.Fires[pid] : null;
        var stationHere = Stations.MarkAt(world, person.Tile);
        // A discovery stays where it was made: its def is the map's, not the world's state, and an emptied one is not known to be.
        var discoveries = memory.Discovered.Where(id => Pools.Def(world, id) is StockPool or SmallGameFind or SmallGameDen).Select(id => id.Tile).ToHashSet();
        string? beddingHere = Shelters.BeddingOn(world, person.Tile)?.Name;
        foreach (var (t, mem) in memory.Places)
        {
            bool underfoot = t == person.Tile;
            var fire = underfoot ? (pitHere is { } ph ? Fire.Phase(ph) : null) : mem.Fire;
            var station = underfoot ? stationHere : mem.Station;
            var bedding = underfoot ? beddingHere : mem.Bedding;
            bool discovery = discoveries.Contains(t);
            bool grave = mem.Signs?.Any(s => s.Kind == SignKind.Grave) == true;
            bool notable = fire != null || station != null || mem.Shelter != null || bedding != null || mem.Carcasses is { Count: > 0 } || mem.Pile is { Count: > 0 } || mem.Danger != Danger.None
                || mem.Foraged || mem.SmallGame != null || mem.Bodies != null || mem.Rack || mem.Cache || mem.Snare != null || discovery || grave;
            if (!notable) continue;
            double? hoursLeft = underfoot ? (pitHere != null && Fire.IsActive(pitHere) ? Math.Round(Fire.HoursItWillBurn(world, pitHere), 1) : null)
                : mem.LitHoursLeftAt(world.Minute) is double h ? Math.Max(0, Math.Round(h, 1)) : null;
            places.Add(new PlaceMarkDto(t.X, t.Y, underfoot ? world.Minute : mem.SeenMinute, fire is { } f ? Names.Title(f) : null, hoursLeft, mem.Shelter,
                mem.Carcasses?.Any(c => !c.Bones) == true, mem.Pile is { Count: > 0 }, mem.Danger.HasFlag(Danger.Den), mem.Danger.HasFlag(Danger.Hurt), station is { } sm ? Words.Code(sm.Stage) : null,
                mem.Foraged && mem.ForageDensity is double density ? Pools.QualityWord(density) : null,
                Bones: mem.Carcasses?.Any(c => c.Bones) == true, Body: mem.Bodies != null, Rack: mem.Rack, Cache: mem.Cache, Discovery: discovery, Bedding: bedding,
                SmallGame: mem.SmallGame is { } game ? Pools.QualityWord(game.Density) : null, SmallGameMinute: mem.SmallGame?.Minute, Snare: mem.Snare != null,
                StationWhat: station is { } sw ? Names.Title(sw.What) : null, StationIcon: station is { } si ? Words.ResourceIcon(si.What) : null, Grave: grave,
                FireLightTiles: inSight.Contains(t) && Fire.CurrentPitAt(world, t) is { } pit ? Fire.LightTiles(pit) : 0));
        }
        var camp = Memories.CampOf(world, person);
        // Only of someone in sight now: a sighting out of sight says where they were, and never what they hold since.
        double TorchSeen(AgentId id, Sighting s) => s.Minute == world.Minute && inSight.Contains(s.Tile)
            && world.Agents.TryGetValue(id, out var a) && a.Tile == s.Tile ? Fire.TorchLightTiles(world, id) : 0;
        var sightings = Memories.Seen(world, person)
            .Select(s => new SightingDto(s.Value.Tile.X, s.Value.Tile.Y, Words.SpeciesIcon(s.Value.Species), s.Value.Count, s.Value.Minute,
                PersonSeen(world, s.Key, s.Value), Names.Doing(s.Value), Words.ActivityIcon(s.Value), TorchSeen(s.Key, s.Value))).ToList();

        // The prints on tiles in sight, as last noticed there.
        var tracks = new List<TrackDto>();
        foreach (var t in visible)
            foreach (var sign in memory.Places.GetValueOrDefault(t)?.Signs ?? [])
                if (sign.Prints is { } p) tracks.Add(TrackOf(t, p with { AgeMinutes = world.Minute - sign.MadeMinute!.Value }));

        // In sight, the ground as it is; out of sight, as the person last saw it.
        RememberedGround seen(TileId t) => memory.Explored?.At(t) ?? throw new InvalidOperationException($"Tile {t} is out of sight and was never seen");
        long minuteOf(TileId t) => inSight.Contains(t) ? world.Minute : seen(t).SeenMinute;
        SeenSurface groundOf(TileId t) => inSight.Contains(t) ? SeenSurface.Of(Ground.Within(world, t)) : seen(t).Surface;
        UsedGround usedOf(TileId t) => UsedOf(memory.Places.GetValueOrDefault(t)?.Signs?.Select(s => (s.Kind, s.Level)) ?? []);
        var trails = Memory.Trails(world, person, inSight).Select(t => Trail(t.Edge, t.Tier)).ToList();
        return Build(world, camp, explored, minuteOf, groundOf, usedOf, [.. visible.Select(t => t.Y * m.Width + t.X).Order()], places, sightings, tracks, trails);
    }

    /// The map as a band knows it: every tile one of them has seen, as the one who saw it last remembers it; what any of them
    /// sees now, as it is.
    public static MapDto Band(World world, IReadOnlyList<Agent> people)
    {
        var m = Map.Of(world);
        var inSight = people.Where(Sim.IsAlive).SelectMany(p => Sight.InView(world, p)).ToHashSet();
        RememberedGround? latest(TileId t) => people.Select(p => Memory.Of(p).Explored?.At(t)).OfType<RememberedGround>().MaxBy(g => g.SeenMinute);
        bool explored(TileId t) => inSight.Contains(t) || people.Any(p => Explored(world, p, t));
        long minuteOf(TileId t) => inSight.Contains(t) ? world.Minute : latest(t)?.SeenMinute ?? world.Minute;
        SeenSurface groundOf(TileId t) => !inSight.Contains(t) && latest(t) is { } g ? g.Surface : SeenSurface.Of(Ground.Within(world, t));
        return Build(world, m.Camp, explored, minuteOf, groundOf, _ => default, [.. inSight.Select(t => t.Y * m.Width + t.X).Order()], [], [], [], []);
    }

    /// The map as it truly is: every tile explored and in sight, every print readable, every worn route.
    /// No places and no sightings: an observer's places and actors come with its view (Observer), which
    /// changes by the minute while this map goes with the ground.
    public static MapDto Truth(World world)
    {
        var m = Map.Of(world);
        var tracks = new List<TrackDto>();
        foreach (var (t, s) in world.Tiles)
            if (s.Tracks != null) tracks.AddRange(TracksOn(world, t));
        var trails = new List<TrailDto>();
        foreach (var edge in world.Trails.Keys) // edge order: Trails is sorted
            if (Tracks.TierOf(world, edge.A, edge.B) is var tier and not TrailTier.None) trails.Add(Trail(edge, tier));
        var signed = Signs.TilesWith(world);
        UsedGround usedOf(TileId t) => signed.Contains(t) ? UsedOf(Signs.At(world, t).Select(s => (s.Kind, s.Level))) : default;
        return Build(world, m.Camp, _ => true, _ => world.Minute, t => SeenSurface.Of(Ground.Within(world, t)), usedOf, [.. Enumerable.Range(0, m.Width * m.Height)],
            [], [], tracks, trails);
    }

    /// The per-tile rules both sides share. explored: whether the tile is on the map at all; minuteOf: the
    /// minute it is drawn as of (now, or when last seen); groundOf: its ground as of then, and usedOf its used ground,
    /// asked only of passable tiles.
    static MapDto Build(World world, TileId? camp, Func<TileId, bool> explored, Func<TileId, long> minuteOf, Func<TileId, SeenSurface> groundOf,
        Func<TileId, UsedGround> usedOf, IReadOnlyList<int> visible,
        List<PlaceMarkDto> places, List<SightingDto> sightings, List<TrackDto> tracks, List<TrailDto> trails)
    {
        var m = Map.Of(world);
        var known = new StringBuilder(m.Width * m.Height);
        var surface = new List<SurfaceDto>();
        var frozen = new List<int>();
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x < m.Width; x++)
            {
                var t = new TileId(x, y);
                if (!explored(t)) { known.Append(UnknownCode); continue; }
                known.Append(TerrainCode(m, t));
                if (m.TerrainAt(t) is Terrain.Water or Terrain.DeepWater && m.CaveAt(t) == Cave.None && Map.IsFrozen(m, t, minuteOf(t)))
                    frozen.Add(y * m.Width + x);
                if (m.TerrainAt(t).IsPassable() && SurfaceOf(groundOf(t), usedOf(t), y * m.Width + x) is { } s) surface.Add(s);
            }

        var named = new List<NamedDto>();
        foreach (var (t, site) in m.Sites) if (explored(t)) named.Add(new NamedDto(t.X, t.Y, site.Name));
        foreach (var (t, i) in m.PassStageIndex) if (explored(t)) named.Add(new NamedDto(t.X, t.Y, Map.PassStages[i].Name));
        named.Add(new NamedDto(m.Camp.X, m.Camp.Y, Map.Describe(m, m.Camp, minuteOf(m.Camp))));

        var edges = new List<EdgeDto>();
        foreach (var ((a, b), e) in m.Edges)
            if (e.IsBlocking() && (explored(a) || explored(b)))
                edges.Add(new EdgeDto(a.X, a.Y, b.X, b.Y, Words.Code(e)));
        edges.Sort((p, q) => (p.Ay, p.Ax, p.By, p.Bx).CompareTo((q.Ay, q.Ax, q.By, q.Bx)));

        return new MapDto(m.Width, m.Height, known.ToString(), visible, camp?.X, camp?.Y,
            places, sightings, tracks, named, surface, frozen, edges, trails);
    }

    static IEnumerable<TrackDto> TracksOn(World world, TileId t) => Tracks.Read(world, t).Select(s => TrackOf(t, s));

    static TrackDto TrackOf(TileId t, TrackSign s) =>
        new(t.X, t.Y, Names.Of(s.Maker), Words.PrintOf(s.Maker), Narration.Reading(s), s.AgeMinutes, s.Traffic, Words.Code(s.Heading), Words.Code(s.Pattern),
            Math.Round(s.FreshnessPct, 2));

    static TrailDto Trail(EdgeId e, TrailTier tier) => new(e.A.X, e.A.Y, e.B.X, e.B.Y, Words.Code(tier));

    /// A tile's code in MapDto.Known: a cave's floor or mouth, else its terrain.
    static char TerrainCode(GeneratedMap m, TileId t) =>
        m.CaveAt(t) == Cave.Floor ? CaveFloorCode : m.CaveAt(t) == Cave.Entrance ? CaveMouthCode : TerrainCodes[(int)m.TerrainAt(t)];

    /// A tile's worked, grazed, felled and picked ground, 0-1 each: the most of each kind among its signs (one a pool).
    readonly record struct UsedGround(double Worked, double Grazed, double Felled, double Picked)
    {
        public bool Any => Worked > 0 || Grazed > 0 || Felled > 0 || Picked > 0;
    }

    static UsedGround UsedOf(IEnumerable<(SignKind Kind, double? Level)> signs)
    {
        var u = default(UsedGround);
        foreach (var (kind, level) in signs)
        {
            if (level is not double l) continue;
            l = Math.Round(l, 2);
            u = kind switch
            {
                SignKind.WorkedGround => u with { Worked = Math.Max(u.Worked, l) },
                SignKind.Grazed => u with { Grazed = Math.Max(u.Grazed, l) },
                SignKind.Felled => u with { Felled = Math.Max(u.Felled, l) },
                SignKind.Picked => u with { Picked = Math.Max(u.Picked, l) },
                SignKind.Body or SignKind.Carcass or SignKind.Pile or SignKind.FirePit or SignKind.Shelter or SignKind.Prints or SignKind.Trail
                    or SignKind.Bones or SignKind.Trodden or SignKind.Bedding or SignKind.Grave => u,
            };
        }
        return u;
    }

    /// A tile's ground as the page draws it, or null for bare, dry, untrodden, unused ground (left out of MapDto.Surface).
    static SurfaceDto? SurfaceOf(SeenSurface g, UsedGround used, int index)
    {
        double snowCm = Math.Round(g.SnowDepthM * 100, 1), waterCm = Math.Round(g.WaterDepthM * 100, 1), mud = Math.Round(g.MudLevel, 2);
        double trodden = g.TroddenLevel >= Tracks.TroddenTileAt ? Math.Round(g.TroddenLevel, 2) : 0;
        return snowCm > 0 || waterCm > 0 || mud > 0 || trodden > 0 || used.Any
            ? new SurfaceDto(index, snowCm, g.Crusted, mud, waterCm, g.Iced, trodden, used.Worked, used.Grazed, used.Felled, used.Picked) : null;
    }
}
