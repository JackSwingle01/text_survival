namespace Survival;

/// A crossing's minutes as terms that add up to the total exactly, so every time in the dock equals the preview.
/// Each slowing is the extra minutes over the stage before it, per segment, rounded as the crossing rounds them.
/// Terrain is the ground's shape, Weather strong wind and heavy precipitation, Pace the body's own speed, negative
/// for a quick one. Edge is an authored edge. Ground is today's snow, water and mud, with the sum's rounding up;
/// Shortest is what the floor on a crossing adds. Those are the crossing over the bare tiles; Trail is what a trodden
/// edge takes off it: its packed snow, its tier's share of the ground's slowdown and its lower floor, as Tracks.Eases gives them.
public sealed record TripTime(int WalkingMinutes, int TerrainMinutes, int WeatherMinutes, int PaceMinutes, int LoadMinutes,
    int EdgeMinutes, int TrailMinutes, int GroundMinutes, int ShortestMinutes)
{
    public int TotalMinutes => WalkingMinutes + TerrainMinutes + WeatherMinutes + PaceMinutes + LoadMinutes + EdgeMinutes + TrailMinutes + GroundMinutes + ShortestMinutes;

    public IReadOnlyList<(string Factor, int Minutes)> Terms =>
    [
        ("Walking", WalkingMinutes), ("Terrain", TerrainMinutes), ("Weather", WeatherMinutes), ("Pace", PaceMinutes),
        ("Load", LoadMinutes), ("Edge", EdgeMinutes), ("Trail", TrailMinutes),
        ("Snow and ground", GroundMinutes), ("Shortest crossing", ShortestMinutes),
    ];
}

/// A crossing as seen before it is made, and the routes made of crossings. Reading the ground writes nothing, so a
/// preview and the crossing itself read the same ground.
// The one copy of the crossing formula: Traversal.CrossingMinutes is Terms(...).TotalMinutes.
public static class Trip
{
    public static TripTime Time(World world, AgentId who, Direction dir)
    {
        var agent = world.Agent(who);
        return Terms(world, Traversal.PaceBody(agent), agent.Tile, Map.Step(agent.Tile, dir), Weather.At(world, world.Minute),
            Items.EncumbrancePct(agent), agent.Species);
    }

    /// species: the walker's, whose fresh body sets the floor under its speed.
    public static TripTime Terms(World world, BodyState body, TileId from, TileId to, WeatherSample sky,
        double encumbrancePct = 0, Species species = Species.Human)
    {
        var m = Map.Of(world);
        double unloaded = SpeciesTable.WalkingSpeed(species, body), speed = SpeciesTable.WalkingSpeed(species, body, encumbrancePct);
        if (!(speed > 0)) throw new InvalidOperationException("A body at speed zero has no crossing time: ask Traversal.CannotWalk first");
        var still = sky with { WindLevel = 0, PrecipitationPct = 0 }; // no wind or precipitation to slow a walk
        var (exit, entry) = (Segment(from), Segment(to));
        int edge = m.EdgeBetween(from, to)?.TraversalMinutes() ?? 0;
        int rounded = Join(HalfOf(world, from, null, speed, sky), HalfOf(world, to, null, speed, sky), edge);
        int bare = Total(rounded);
        int trail = Tracks.IsTrodden(world, from, to) ? TroddenTotal(world, from, to, speed, sky, edge) - bare : 0;
        int whole = exit.Minutes + entry.Minutes + edge;
        return new TripTime(exit.Walking + entry.Walking, exit.Terrain + entry.Terrain, exit.Weather + entry.Weather,
            exit.Pace + entry.Pace, exit.Load + entry.Load, edge, trail,
            GroundMinutes: rounded - whole, ShortestMinutes: Math.Max(0, Traversal.MinimumCrossingMinutes - rounded));

        // Minutes is Traversal.SegmentMinutes itself.
        (int Walking, int Terrain, int Weather, int Pace, int Load, int Minutes) Segment(TileId tile)
        {
            int walking = Map.BaseTraversalMinutes(m, tile);
            int shaped = Traversal.SegmentMinutes(m, tile, 1, still);
            int weathered = Traversal.SegmentMinutes(m, tile, 1, sky);
            int paced = Traversal.SegmentMinutes(m, tile, unloaded, sky);
            int loaded = Traversal.SegmentMinutes(m, tile, speed, sky);
            return (walking, shaped - walking, weathered - shaped, paced - weathered, loaded - paced, loaded);
        }
    }

    /// The minutes to walk into a tile and out the other side over this ground, in still air at
    /// this speed: two of its halves, joined as a crossing joins them. Seen at minute, for the ice the date gives.
    public static int AcrossMinutes(GeneratedMap m, TileId tile, long minute, double speed, double groundFactor)
    {
        var still = new WeatherSample(minute, default, 0, 0, 0, 0, default);
        var half = new Half(Traversal.SegmentMinutes(m, tile, speed, still), groundFactor);
        return Total(Join(half, half, 0));
    }

    /// One tile's half of a crossing: its segment minutes at this speed under this sky, and how much its ground slows that.
    /// A bare tile's minutes are rounded up, as Traversal.SegmentMinutes rounds them.
    internal readonly record struct Half(double Minutes, double GroundFactor);

    /// other: the tile across the edge, for the edge's half of tile; null for the bare tile.
    static Half HalfOf(World world, TileId tile, TileId? other, double speed, WeatherSample sky) =>
        new(Traversal.SegmentMinutes(Map.Of(world), tile, speed, sky), Ground.Underfoot(world, tile, other).TraversalFactor);

    /// The crossing from its two halves: the walk with the ground, rounded up.
    static int Join(Half exit, Half entry, int edgeMinutes)
    {
        double surface = exit.Minutes * (exit.GroundFactor - 1) + entry.Minutes * (entry.GroundFactor - 1);
        return (int)Math.Ceiling(exit.Minutes + entry.Minutes + edgeMinutes + surface);
    }

    static int Total(int rounded) => Math.Max(rounded, Traversal.MinimumCrossingMinutes);

    /// An edge eased by its tier is rounded once, at the join: rounded per tile, a quick tile's share would round away.
    static int TroddenTotal(World world, TileId from, TileId to, double speed, WeatherSample sky, int edge)
    {
        var (exit, entry) = TroddenHalves(world, from, to, speed, sky);
        return Math.Max(Tracks.Eases(Tracks.TierOf(world, from, to)).ShortestMinutes, Join(exit, entry, edge));
    }

    static (Half Exit, Half Entry) TroddenHalves(World world, TileId from, TileId to, double speed, WeatherSample sky)
    {
        double easeLevel = Tracks.Eases(Tracks.TierOf(world, from, to)).EaseLevel;
        if (easeLevel <= 0) return (HalfOf(world, from, to, speed, sky), HalfOf(world, to, from, speed, sky));
        return (Eased(from, to), Eased(to, from));

        Half Eased(TileId tile, TileId other) =>
            new(Traversal.ExactSegmentMinutes(Map.Of(world), tile, speed, sky, easeLevel), Ground.Underfoot(world, tile, other).EasedTraversalFactor(easeLevel));
    }

    /// Prices one agent's crossings under one sky: the same total Terms gives, without its breakdown. Given a
    /// search's scratch, each bare tile's half is priced once however many crossings share it, and searches after it
    /// at the same minute, speed and sky price none again; a trodden edge's halves are priced each time.
    sealed class Pricer(World world, Agent agent, WeatherSample sky, RouteScratch? scratch = null)
    {
        double? speed;
        double Speed => speed ??= SpeciesTable.WalkingSpeed(agent.Species, Traversal.PaceBody(agent), Items.EncumbrancePct(agent));
        readonly int? flight = Traversal.FlightMinutesPerTile(agent);
        bool keyed;

        public bool Flies => flight != null;

        public int Minutes(TileId from, TileId to) => Minutes(from, to, Traversal.EdgeMinutes(world, from, to));

        public int Minutes(TileId from, TileId to, int edge)
        {
            if (flight is int flat) return flat;
            if (Tracks.IsTrodden(world, from, to)) return TroddenTotal(world, from, to, Speed, sky, edge);
            return Total(Join(HalfAt(from), HalfAt(to), edge));
        }

        /// The share of the crossing walked on the tile left: its half's minutes with the ground, over the whole, from
        /// the halves Minutes joins; an edge's minutes go with the entry. A body that cannot walk now covers nothing,
        /// so its share only holds the switch where it was: it is priced at a pace of 1, whose ratio is near enough.
        public double ExitShare(TileId from, TileId to)
        {
            double pace = Speed > 0 ? Speed : 1;
            var (exit, entry) = Tracks.IsTrodden(world, from, to) ? TroddenHalves(world, from, to, pace, sky)
                : (HalfOf(world, from, null, pace, sky), HalfOf(world, to, null, pace, sky));
            double exitMinutes = exit.Minutes * exit.GroundFactor;
            return exitMinutes / (exitMinutes + entry.Minutes * entry.GroundFactor + Traversal.EdgeMinutes(world, from, to));
        }

        Half HalfAt(TileId tile)
        {
            if (scratch == null) return HalfOf(world, tile, null, Speed, sky);
            if (!keyed)
            {
                scratch.PriceHalves(new HalvesKey(world.Minute, Speed, sky, Ground.SurfacesNow(world)));
                keyed = true;
            }
            int i = scratch.Index(tile);
            if (scratch.HalfStamp[i] != scratch.HalfGeneration)
                (scratch.Halves[i], scratch.HalfStamp[i]) = (HalfOf(world, tile, null, Speed, sky), scratch.HalfGeneration);
            return scratch.Halves[i];
        }
    }

    /// What a bare tile's half is priced from, beside the tile: the minute, which sets the ground's step and open water; the
    /// walker's speed; the sky; and the ground's surfaces as Ground keeps them, which only a test seam replaces mid-step.
    internal readonly record struct HalvesKey(long Minute, double Speed, WeatherSample Sky, Dictionary<GroundClass, Surface> Ground);

    /// One search's working state, flat by tile and kept on World between searches, never saved.
    /// A cell counts for this search only where its stamp is this search's Generation, so starting a search clears nothing.
    /// Halves are stamped apart, by HalfGeneration: they hold for every search priced from the same HalvesKey.
    internal sealed class RouteScratch(int width, int height)
    {
        public readonly int Width = width;
        public int Generation, HalfGeneration;
        HalvesKey? halvesOf;
        public readonly int[] Minutes = new int[width * height], Previous = new int[width * height];
        public readonly int[] ReachedStamp = new int[width * height], SettledStamp = new int[width * height], HalfStamp = new int[width * height];
        /// Tiles this search may enter, or may not: asked once a tile, however many neighbours lead onto it.
        public readonly int[] OpenStamp = new int[width * height], ShutStamp = new int[width * height];
        public readonly Half[] Halves = new Half[width * height];
        public readonly List<int> Settled = [];
        public readonly int[] Position = new int[width * height];
        public readonly PriorityQueue<int, long> Queue = new();

        public bool Fits(GeneratedMap m) => Width == m.Width && Minutes.Length == m.Width * m.Height;
        public int Index(TileId t) => t.Y * Width + t.X;
        public TileId Tile(int i) => new(i % Width, i / Width);

        /// Orders by minutes, then as TileId.CompareTo does.
        public static long Key(int minutes, TileId t) => (long)minutes << 32 | (long)t.X << 16 | (long)t.Y;

        public void Begin()
        {
            if (Generation == int.MaxValue)
            {
                Array.Clear(ReachedStamp); Array.Clear(SettledStamp); Array.Clear(OpenStamp); Array.Clear(ShutStamp);
                Generation = 0;
            }
            Generation++;
            Settled.Clear();
            Queue.Clear();
        }

        /// Keeps the halves priced so far when they were priced from this key, and starts afresh when not.
        public void PriceHalves(HalvesKey key)
        {
            if (halvesOf == key) return;
            if (HalfGeneration == int.MaxValue)
            {
                Array.Clear(HalfStamp);
                HalfGeneration = 0;
            }
            halvesOf = key;
            HalfGeneration++;
        }
    }

    /// A forecast for planners: the minutes who's crossing from a tile to its neighbour takes now, by the rule
    /// Traversal.Begin crosses by. Kept for the minute, so a route search pays
    /// for each crossing once however often it asks, and the answer is the same after a load.
    public static int StepMinutes(World world, AgentId who, TileId from, TileId to)
    {
        var agent = world.Agent(who);
        double encumbrancePct = Items.EncumbrancePct(agent), speed = SpeciesTable.WalkingSpeed(agent.Species, Traversal.PaceBody(agent), encumbrancePct);
        if (!(speed > 0)) throw new ArgumentException($"No crossing from {from} to {to}: {Traversal.CannotWalk(agent)?.Reason}");
        if (world.StepMinutesCache is not { } cache || cache.Minute != world.Minute) world.StepMinutesCache = cache = (world.Minute, []);
        if (cache.Minutes.TryGetValue((who, from, to), out var kept) && kept.EncumbrancePct == encumbrancePct && kept.Speed == speed)
            return kept.Minutes;
        if (Traversal.Blocked(world, agent, from, to) is string blocked) throw new ArgumentException($"No crossing from {from} to {to}: {blocked}");
        int minutes = MinutesNow(world, agent, from, to);
        cache.Minutes[(who, from, to)] = (minutes, encumbrancePct, speed);
        return minutes;
    }

    /// The minutes the whole crossing would take at this minute's body, load and sky: what each minute of a crossing
    /// covers one over, and what StepMinutes forecasts. Asks nothing of the way being open: a
    /// crossing under way finishes.
    internal static int MinutesNow(World world, Agent agent, TileId from, TileId to) => PricerNow(world, agent).Minutes(from, to);

    /// The share of a crossing walked on the tile left, at this minute's body, load and sky.
    internal static double ExitShare(World world, Agent agent, TileId from, TileId to) => PricerNow(world, agent).ExitShare(from, to);

    static Pricer PricerNow(World world, Agent agent) => new(world, agent, Weather.At(world, world.Minute));

    /// A crossing of this edge priced this minute was priced before it was trodden: only its prices go.
    internal static void Forget(World world, TileId a, TileId b)
    {
        if (world.StepMinutesCache is not { } cache) return;
        foreach (var key in cache.Minutes.Keys.Where(k => (k.From == a && k.To == b) || (k.From == b && k.To == a)).ToList())
            cache.Minutes.Remove(key);
    }

    /// The one route search, for people and animals alike: a Dijkstra from who's tile on StepMinutes' prices, so it
    /// agrees with the walk Travel then makes. A person routes over the ground it has explored, an animal over any.
    /// Tiles settle in order of minutes, then tile id, and of two equal ways in the one through
    /// the tile settled first is kept, so the answer never depends on the order anything was looked at.
    /// maxMinutes: nothing farther is reached. until: told each tile as it settles, with its minutes; true ends the
    /// search there.
    /// A lame agent reaches only the origin. refused: tiles the caller won't route through; the origin is never refused. into: route into this tile from
    /// everywhere instead, each crossing priced in the direction it would be walked. anyGround: a person routes over ground it has not seen.
    public static RouteMap Routes(World world, AgentId who, int maxMinutes = int.MaxValue, Func<TileId, int, bool>? until = null,
        Func<TileId, bool>? refused = null, TileId? into = null, bool anyGround = false)
    {
        var agent = world.Agent(who);
        var m = Map.Of(world);
        // Taken off World while in use: a search started from inside this one's callbacks gets its own.
        var scratch = world.RouteScratch is { } kept && kept.Fits(m) ? kept : new RouteScratch(m.Width, m.Height);
        world.RouteScratch = null;
        scratch.Begin();
        int search = scratch.Generation;
        var pricer = new Pricer(world, agent, Weather.At(world, world.Minute), scratch);
        var origin = into ?? agent.Tile;
        // Ground it does not know it plans no way over: with none known yet, it reaches only where it stands.
        var memory = agent.Mind.Memory;
        bool Open(TileId t, int i)
        {
            if (scratch.OpenStamp[i] == search) return true;
            if (scratch.ShutStamp[i] == search) return false;
            bool open = (anyGround || t == agent.Tile || memory.KnowsGround(t)) && refused?.Invoke(t) != true;
            (open ? scratch.OpenStamp : scratch.ShutStamp)[i] = search;
            return open;
        }
        bool lame = Traversal.CannotWalk(agent) != null;
        int start = scratch.Index(origin);
        (scratch.Minutes[start], scratch.ReachedStamp[start]) = (0, search);
        scratch.Queue.Enqueue(start, RouteScratch.Key(0, origin));
        while (scratch.Queue.TryDequeue(out var i, out _))
        {
            if (scratch.SettledStamp[i] == search) continue;
            scratch.SettledStamp[i] = search;
            scratch.Position[i] = scratch.Settled.Count;
            scratch.Settled.Add(i);
            var t = scratch.Tile(i);
            int walked = scratch.Minutes[i];
            if (until?.Invoke(t, walked) == true || lame) break;
            for (int way = 0; way < MapGen.NeighborSteps.Length; way++) // MapGen.Neighbors' order, without an array a tile
            {
                var n = new TileId(t.X + MapGen.NeighborSteps[way].Dx, t.Y + MapGen.NeighborSteps[way].Dy);
                if (!m.InBounds(n)) continue;
                int ni = scratch.Index(n);
                if (scratch.SettledStamp[ni] == search) continue;
                var step = into == null ? m.StepFrom(t, way) : m.StepFrom(n, way ^ 2); // the way back is two steps round
                if (!(pricer.Flies ? step.InFlight : step.OnFoot) || !Open(n, ni)) continue;
                var (from, to) = into == null ? (t, n) : (n, t);
                long reach = (long)walked + pricer.Minutes(from, to, step.EdgeMinutes);
                if (reach > maxMinutes) continue;
                int nd = (int)reach;
                if (scratch.ReachedStamp[ni] == search && nd >= scratch.Minutes[ni]) continue;
                (scratch.Minutes[ni], scratch.Previous[ni], scratch.ReachedStamp[ni]) = (nd, i, search);
                scratch.Queue.Enqueue(ni, RouteScratch.Key(nd, n));
            }
        }
        // The map owns a copy of what it reads, in settle order, so it stays true through later searches.
        int count = scratch.Settled.Count;
        var settled = new int[count];
        var minutes = new int[count];
        var previous = new int[count];
        for (int k = 0; k < count; k++)
        {
            int i = scratch.Settled[k];
            settled[k] = i;
            minutes[k] = scratch.Minutes[i];
            previous[k] = i == start ? -1 : scratch.Position[scratch.Previous[i]];
        }
        world.RouteScratch = scratch;
        return new RouteMap(origin, into != null, m.Width, settled, minutes, previous, Traversal.KcalPerMinute(world, agent));
    }

    /// False when Routes, asked the same, could not reach the tile however far it looked: ground it does not know, a tile it is
    /// refused, or one the map's barriers cut off. Asked before a search for one tile, which would flood everything else to learn it.
    public static bool MayReach(World world, Agent agent, TileId to, Func<TileId, bool>? refused = null)
    {
        if (to == agent.Tile) return true;
        var m = Map.Of(world);
        if (!m.InBounds(to) || !agent.Mind.Memory.KnowsGround(to) || refused?.Invoke(to) == true) return false;
        return Traversal.FlightMinutesPerTile(agent) != null ? m.TerrainAt(to) != Terrain.Mountain : m.FootRegion(agent.Tile) == m.FootRegion(to);
    }

    /// The odds of the one roll, on the tile walked onto, that Traversal.Begin would fix now, from the ground looked at.
    public static Odds Risk(World world, AgentId who, Direction dir)
    {
        var agent = world.Agent(who);
        // A crossing under way this way keeps the risk fixed when it began.
        if (agent.Crossing is { } c && c.Dir == dir && c.From == agent.Tile)
            return new Odds("As you set out", c.RiskPct, []);
        return Traversal.InjuryOdds(Traversal.EffectiveHazardLevel(world, Map.Step(agent.Tile, dir), agent.Tile), Traversal.PaceBody(agent), Weather.At(world, world.Minute));
    }
}

/// What Trip.Routes found: the minutes to every tile it settled, the calories the walk burns, and the way.
/// Routes into a site run backward: each leads from a tile to the site.
/// Held as arrays in settle order: settled holds tile indexes, previous the position the way came from, -1 at the origin.
public sealed class RouteMap(TileId origin, bool into, int width, int[] settled, int[] minutes, int[] previous, double kcalPerMinute)
{
    /// Most maps are read once for one route: scanning is cheaper than an index until a map is asked this often.
    const int ScansBeforeIndex = 4;

    Dictionary<int, int>? positions;
    Dictionary<TileId, int>? byTile;
    int scans;

    public bool Into => into;
    /// Settled tiles only: each is the least minutes there is.
    public IReadOnlyDictionary<TileId, int> Minutes => byTile ??= Enumerable.Range(0, settled.Length).ToDictionary(k => TileOf(settled[k]), k => minutes[k]);
    public IEnumerable<TileId> Reached => Minutes.Keys;
    /// Nearest first, ties by tile id: the order the search settled them.
    public IEnumerable<(TileId Tile, int Minutes)> NearestFirst()
    {
        for (int k = 0; k < settled.Length; k++) yield return (TileOf(settled[k]), minutes[k]);
    }
    public bool Reaches(TileId t) => PositionOf(t) >= 0;
    /// The minutes to a tile; otherwise, where the search did not reach.
    public double MinutesTo(TileId t, double otherwise = double.PositiveInfinity) => PositionOf(t) is var k and >= 0 ? minutes[k] : otherwise;
    /// The walk's burn at the body's rate now.
    public double? Kcal(TileId t) => PositionOf(t) is var k and >= 0 ? minutes[k] * kcalPerMinute : null;

    TileId TileOf(int i) => new(i % width, i / width);

    int PositionOf(TileId t)
    {
        if (t.X < 0 || t.X >= width || t.Y < 0) return -1;
        int i = t.Y * width + t.X;
        if (positions == null && ++scans <= ScansBeforeIndex) return Array.IndexOf(settled, i);
        positions ??= Enumerable.Range(0, settled.Length).ToDictionary(k => settled[k]);
        return positions.GetValueOrDefault(i, -1);
    }

    /// The tiles walked onto, in order: from the origin to t, or from t into the site. Empty at the origin.
    public IReadOnlyList<TileId> RouteTo(TileId t)
    {
        if (into) return RouteBack(t);
        return RouteBack(t).Prepend(t).SkipLast(1).Reverse().ToList();
    }

    /// The tiles walked onto going back the way the search came, from t to the origin: a forecast for the way
    /// back to where the routes start from, near enough on ground that costs much the same both ways.
    public IReadOnlyList<TileId> RouteBack(TileId t)
    {
        int k = PositionOf(t);
        if (k < 0) throw new ArgumentException($"{t} was not reached from {origin}");
        var chain = new List<TileId>();
        for (; previous[k] >= 0; k = previous[k]) chain.Add(TileOf(settled[previous[k]]));
        return chain;
    }

    /// The first step out of the origin toward t; null at the origin.
    public Direction? FirstStep(TileId t)
    {
        if (into) throw new InvalidOperationException("Routes into a site have no first step out of it");
        var route = RouteTo(t);
        return route.Count == 0 ? null : Enum.GetValues<Direction>().First(d => Map.Step(origin, d) == route[0]);
    }
}
