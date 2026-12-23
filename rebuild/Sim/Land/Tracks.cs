namespace Survival;

/// Derived from the edge's trodden amount. The world never stores it; a person's memory keeps the tier they saw (GroundMemory).
public enum TrailTier { None, Trace, Path, Trail }

public enum TrafficPattern { Heading, NorthSouth, EastWest, Mixed }

/// Totals are as of the last passage (Minute), with what the weather had left of earlier ones; Tracks.Fade fades them since.
/// SnowFallenM is Ground.SnowFallenM at that passage.
public sealed record Track(long Minute, Direction Heading, double Traffic, double HeaviestIndividual,
    double DirectionX, double DirectionY, double NorthSouthTraffic, double EastWestTraffic, double SnowFallenM);

/// How packed an edge's snow is, 0 to 1, as of its last stamp (Minute); the settling since is derived on read.
public sealed record EdgeTrodden(double Amount, long Minute);

/// How packed a tile's snow is by time spent on it, 0 to 1, an average over the tile, as of its last stamp (Minute).
public sealed record TileTrodden(double Amount, long Minute);

/// Traffic and Depth are what the weather has left; FreshnessPct is the share of the depth left.
public readonly record struct TrackSign(Species Maker, double FreshnessPct, int Traffic, TrafficPattern Pattern,
    Direction Heading, long AgeMinutes, double Depth, int NorthSouthTraffic, int EastWestTraffic);

/// Footprints, faded by their tile's ground's snow and by weathering, and trodden edges and tiles, settling and buried
/// by snowfall. The sky is a pure function of (seed, minute), so its clocks are derived (WeatheringAt,
/// SnowfallWeAt), never ticked or saved; prints and edges store the minute they
/// were last added to and catch up on read.
public static class Tracks
{
    // ---- erosion ----

    /// Weathering a Depth-1 print survives.
    public const double BaseLifespanUnits = 2880;
    /// Snow a print survives per unit of Depth: a boot sinks about 5 cm into loose snow.
    public const double PrintDepthPerUnitM = 0.05;
    // A person's prints: ~4 days in dead calm cold, 2.5 to 10 hours of light snow, about an hour of blizzard.
    const double StillAirUnits = 0.5, PrecipitationUnits = 6.0, WindUnits = 3.0, ThawUnits = 2.0;
    public const double ThawAboveF = 34;

    public static double ErosionPerMinute(WeatherSample s) =>
        StillAirUnits + s.PrecipitationPct * PrecipitationUnits + s.WindLevel * WindUnits + (s.TemperatureF > ThawAboveF ? ThawUnits : 0);

    /// Erosion less falling snow, which buries prints on the ground instead.
    public static double WeatheringPerMinute(WeatherSample s) =>
        ErosionPerMinute(s) - (s.SnowfallWeMPerMinute > 0 ? s.PrecipitationPct * PrecipitationUnits : 0);

    /// Total weathering of a print on tile over minutes 1..minute: the sky as the tile lets it in (Exposure.ReachingTile).
    public static double WeatheringAt(World world, TileId tile, long minute)
    {
        if (minute < 0) throw new ArgumentOutOfRangeException(nameof(minute), minute, "The sky's clocks start at minute 0");
        var reach = Exposure.SkyReach(world, tile);
        double PerMinute(WeatherSample s) => WeatheringPerMinute(Exposure.ReachingTile(s, reach));
        if (world.FixedWeather is WeatherSample sky) return PerMinute(sky) * minute;
        // Tiles with the same reach share a clock.
        if (!world.WeatheringCaches.TryGetValue(reach, out var cache)) world.WeatheringCaches[reach] = cache = new SkyTimeline(PerMinute);
        return cache.At(world, minute);
    }

    /// Snow fallen on open ground over minutes 1..minute, metres water-equivalent. Monotonic.
    public static double SnowfallWeAt(World world, long minute)
    {
        if (minute < 0) throw new ArgumentOutOfRangeException(nameof(minute), minute, "Snowfall is counted from minute 0");
        if (world.FixedWeather is WeatherSample sky) return sky.SnowfallWeMPerMinute * minute;
        return (world.SnowfallCache ??= new SkyTimeline(s => s.SnowfallWeMPerMinute)).At(world, minute);
    }

    // ---- footprints ----

    /// An agent's completed crossing: each walker marks the ground by its own weight; a flyer touches nothing on the way.
    public static void RecordMove(World world, Agent agent, TileId from, TileId to)
    {
        if (Traversal.FlightMinutesPerTile(agent) != null) return;
        foreach (var _ in agent.Members) RecordMove(world, from, to, agent.Species, IndividualDepth(agent.Species));
    }

    /// The single seam for a completed crossing, one walker at a time; an adult human's individualDepth is 1.0.
    public static void RecordMove(World world, TileId from, TileId to, Species maker, double individualDepth = 1.0)
    {
        if (from == to) return;
        if (individualDepth <= 0) throw new ArgumentOutOfRangeException(nameof(individualDepth), individualDepth, "a move needs feet");
        long now = world.Minute;
        SweepHourly(world, now);
        var heading = Map.HeadingTo(from, to);
        Stamp(world, from, maker, heading, 1, individualDepth, now);
        Stamp(world, to, maker, heading, 1, individualDepth, now);

        // Only neighbours share an edge: crediting one arbitrary edge for a multi-tile hop would pack a route nothing walked.
        if (MapGen.Manhattan(from, to) != 1) return;
        // Saturating, as grazing does: the first crossings pack the most, and each packs a share of what is still loose.
        var edge = new EdgeId(from, to);
        double settled = TroddenAt(world, edge, now);
        var trodden = TroddenEdges(world); // before the write: after it, the count differs
        world.Trails[edge] = new EdgeTrodden(settled + (1 - settled) * Math.Min(1, StampPct * individualDepth), now);
        trodden.Add(edge);
        Trip.Forget(world, from, to);
    }

    /// At most hourly: with herds walking, a sweep per stamp dominates a long run's cost.
    static void SweepHourly(World world, long now)
    {
        if (now / 60 == world.TracksSweptHour) return;
        world.TracksSweptHour = now / 60;
        Sweep(world, now);
    }

    // ---- time on a tile ----

    /// Activity is stamped in lots of this many minutes, on the clock.
    public const int ActivityLotMinutes = 15;
    /// The share of a tile's loose snow an hour of one adult human's time packs: twenty caribou bedded 3 hours pass TroddenTileAt.
    public const double TileStampPctPerHour = 0.004;
    /// A lot's prints per head: an hour on a tile reads as one more passage.
    const double ActivityTrafficPerLot = 0.25;

    /// The one seam for time on a tile: each lot, every agent not on its way (a flyer on the wing is) stamps its tile's
    /// trodden amount and prints, each member by its weight, so every way of stepping the world stamps alike.
    public static void RecordActivity(World world)
    {
        long now = world.Minute;
        if (now % ActivityLotMinutes != 0) return;
        var lots = new Dictionary<(TileId Tile, Species Maker), (int Heads, double Heaviest, double LoosePct)>();
        foreach (var agent in world.Agents.Values)
        {
            if (!Sim.InTheWorld(world, agent) || Sim.ActivityOf(agent) is Travel) continue;
            var key = (agent.Tile, agent.Species);
            double depth = IndividualDepth(agent.Species);
            double stampPct = Math.Min(1, TileStampPctPerHour * ActivityLotMinutes / 60 * depth);
            var lot = lots.GetValueOrDefault(key, (0, 0, 1));
            foreach (var member in agent.Members)
                if (Body.IsAlive(member)) lot = (lot.Heads + 1, Math.Max(lot.Heaviest, depth), lot.LoosePct * (1 - stampPct));
            lots[key] = lot;
        }
        if (lots.Count == 0) return;
        SweepHourly(world, now);
        foreach (var ((tile, maker), (heads, heaviest, loosePct)) in lots)
        {
            if (heads == 0) continue;
            Stamp(world, tile, maker, null, heads * ActivityTrafficPerLot, heaviest, now);
            var state = world.Tiles[tile];
            double settled = SettledAmount(state.Trodden, now);
            state.Trodden = new TileTrodden(1 - (1 - settled) * loosePct, now);
        }
    }

    /// Freshest first.
    public static IReadOnlyList<TrackSign> Read(World world, TileId tile)
    {
        if (!world.Tiles.TryGetValue(tile, out var state) || state.Tracks == null) return [];
        double snowFallenM = Ground.SnowFallenM(world, tile);
        var signs = new List<TrackSign>();
        foreach (var (maker, t) in state.Tracks)
            if (Fade(world, t, tile, world.Minute, snowFallenM) is var (faded, depth, freshnessPct))
                signs.Add(Sign(maker, faded, depth, freshnessPct, world.Minute));
        signs.Sort((a, b) => b.FreshnessPct != a.FreshnessPct ? b.FreshnessPct.CompareTo(a.FreshnessPct) : a.Maker.CompareTo(b.Maker));
        return signs;
    }

    const double CrowdRootFactor = 0.4;

    /// The depth traffic leaves, against one walker's.
    static double DepthFactorOf(double traffic) => traffic < 1 ? traffic : 1 + CrowdRootFactor * (Math.Sqrt(traffic) - 1);

    static double TrafficAt(double depthFactor) => depthFactor < 1 ? depthFactor : Math.Pow(1 + (depthFactor - 1) / CrowdRootFactor, 2);

    /// No shallower than one walker, however short its stay; a bird's unfloored.
    static double StampedDepth(Track t) =>
        Math.Clamp(t.HeaviestIndividual * Math.Max(1, DepthFactorOf(t.Traffic)), t.HeaviestIndividual < LightestWalkerDepth ? t.HeaviestIndividual : 0.5, 3.0);

    /// The track as the weather has left it, or null once gone. Wear takes depth, so the depth left is the life left, and
    /// the traffic left is what would tread that deep. Snow is floored at none: a test seam can reset a class's ground.
    static (Track Faded, double Depth, double FreshnessPct)? Fade(World world, Track t, TileId tile, long now, double snowFallenNowM)
    {
        double stampedDepth = StampedDepth(t);
        double wornDepth = Math.Max(0, snowFallenNowM - t.SnowFallenM) / PrintDepthPerUnitM
            + (WeatheringAt(world, tile, now) - WeatheringAt(world, tile, t.Minute)) / BaseLifespanUnits;
        // The traffic curve and its inverse do not cancel to the last bit.
        if (wornDepth <= 0) return (t, stampedDepth, 1);
        double depth = stampedDepth - wornDepth;
        if (depth <= 0) return null;
        double freshnessPct = depth / stampedDepth;
        double trafficPct = TrafficAt(DepthFactorOf(t.Traffic) * freshnessPct) / t.Traffic;
        var faded = t with
        {
            Traffic = t.Traffic * trafficPct,
            DirectionX = t.DirectionX * trafficPct,
            DirectionY = t.DirectionY * trafficPct,
            NorthSouthTraffic = t.NorthSouthTraffic * trafficPct,
            EastWestTraffic = t.EastWestTraffic * trafficPct,
        };
        return (faded, depth, freshnessPct);
    }

    /// No heading for time spent on the tile.
    static void Stamp(World world, TileId tile, Species maker, Direction? heading, double traffic, double individualDepth, long now)
    {
        if (!world.Tiles.TryGetValue(tile, out var state)) world.Tiles[tile] = state = new TileState();
        state.Tracks ??= [];
        double snowFallenM = Ground.SnowFallenM(world, tile);
        double heaviest = individualDepth, dx = 0, dy = 0, ns = 0, ew = 0;
        var lastHeading = heading ?? Direction.North;
        // What the weather left of the earlier sign carries over: daily routes read busier, yet nothing piles up forever.
        if (state.Tracks.TryGetValue(maker, out var stamped) && Fade(world, stamped, tile, now, snowFallenM) is var (old, _, _))
        {
            traffic += old.Traffic;
            heaviest = Math.Max(heaviest, old.HeaviestIndividual);
            lastHeading = heading ?? old.Heading;
            (dx, dy, ns, ew) = (old.DirectionX, old.DirectionY, old.NorthSouthTraffic, old.EastWestTraffic);
        }
        switch (heading)
        {
            case Direction.North: dy -= 1; ns += 1; break;
            case Direction.South: dy += 1; ns += 1; break;
            case Direction.East: dx += 1; ew += 1; break;
            case Direction.West: dx -= 1; ew += 1; break;
        }
        state.Tracks[maker] = new Track(now, lastHeading, traffic, heaviest, dx, dy, ns, ew, snowFallenM);
    }

    static Direction DominantHeading(Track t)
    {
        if (Math.Abs(t.DirectionX) < double.Epsilon && Math.Abs(t.DirectionY) < double.Epsilon) return t.Heading;
        if (Math.Abs(t.DirectionX) >= Math.Abs(t.DirectionY)) return t.DirectionX >= 0 ? Direction.East : Direction.West;
        return t.DirectionY >= 0 ? Direction.South : Direction.North;
    }

    static int Readable(double traffic) => traffic <= 0 ? 0 : Math.Max(1, (int)Math.Round(traffic));

    /// An axis dominates at 1.5x the other, and within it the leading way dominates at 1.5x the opposing; milling is mixed.
    static TrackSign Sign(Species maker, Track t, double depth, double freshnessPct, long now)
    {
        double ns = t.NorthSouthTraffic, ew = t.EastWestTraffic;
        bool crossed = ns + ew > 0;
        bool nsDominant = crossed && ns >= ew * 1.5, ewDominant = crossed && ew >= ns * 1.5;
        var pattern = TrafficPattern.Mixed;
        if (nsDominant || ewDominant)
        {
            double axis = nsDominant ? ns : ew;
            double net = Math.Abs(nsDominant ? t.DirectionY : t.DirectionX);
            double opposing = Math.Max(0, axis - net) / 2, leading = (axis + net) / 2;
            pattern = opposing <= 0 || leading >= opposing * 1.5 ? TrafficPattern.Heading
                : nsDominant ? TrafficPattern.NorthSouth : TrafficPattern.EastWest;
        }
        return new TrackSign(maker, freshnessPct, Readable(t.Traffic), pattern, DominantHeading(t), now - t.Minute, depth,
            Readable(ns), Readable(ew));
    }

    /// Drop what the weather has finished with, and grazing and small game that have grown back (Pools and SmallGame.DropRegrown), so the
    /// save holds only what is there; every clock only rises, so dropping a dead sign changes no reading.
    /// O(tiles + edges), hence the hourly cap.
    static void Sweep(World world, long now)
    {
        foreach (var (tile, state) in world.Tiles.ToList())
        {
            // Grazing that has grown back goes on the same round as prints the weather has finished with.
            Pools.DropRegrown(world, state);
            SmallGame.DropRegrown(world, state);
            if (state.Tracks != null)
            {
                double snowFallenM = Ground.SnowFallenM(world, tile);
                foreach (var (maker, t) in state.Tracks.ToList())
                    if (Fade(world, t, tile, now, snowFallenM) == null) state.Tracks.Remove(maker);
                if (state.Tracks.Count == 0) state.Tracks = null;
            }
            if (state.Trodden != null && SettledAmount(state.Trodden, now) <= 0) state.Trodden = null;
            // Ground never lets go of a tile it has observed; worked pools, piles and carcasses are kept too.
            Map.Tidy(world, tile);
        }
        var trodden = TroddenEdges(world);
        foreach (var (edge, _) in world.Trails.ToList())
            if (TroddenAt(world, edge, now) <= 0)
            {
                world.Trails.Remove(edge);
                trodden.Remove(edge);
            }
    }

    // ---- trodden edges ----

    /// Trodden amount for each tier: about 5, 14 and 32 adult human crossings in a row.
    public const double TraceAt = 0.2, PathAt = 0.5, TrailAt = 0.8;
    /// The share of an edge's still-loose snow one adult human's crossing packs; IndividualDepth scales it.
    public const double StampPct = 0.05;
    /// Settling and regrowth, whatever the sky: a saturated edge is gone in 35 days, a Trail in four weeks.
    const double SettlingPerMinute = 1.0 / (35 * 1440);
    const double MinimumTrodden = 0.01;

    /// Settled since its last stamp; snow fallen on it does not lower it.
    public static double TroddenAt(World world, TileId a, TileId b) => TroddenAt(world, new EdgeId(a, b), world.Minute);

    /// Whether anything has walked the edge between neighbours a and b: only then does its half of a tile read differently.
    public static bool IsTrodden(World world, TileId a, TileId b) =>
        MapGen.Manhattan(a, b) == 1 && TroddenEdges(world).Contains(new EdgeId(a, b));

    /// Trails' edges, never saved: a SortedDictionary lookup boxes its key until the JIT optimises it. A write from
    /// outside Tracks is caught by the count, so a remove and an add with no read between would not be.
    static HashSet<EdgeId> TroddenEdges(World world)
    {
        var edges = world.TroddenEdges ??= [];
        if (edges.Count != world.Trails.Count)
        {
            edges.Clear();
            edges.UnionWith(world.Trails.Keys);
        }
        return edges;
    }

    static double TroddenAt(World world, EdgeId edge, long now)
    {
        return world.Trails.TryGetValue(edge, out var t) ? TroddenAt(t, now) : 0;
    }

    static double TroddenAt(EdgeTrodden t, long now)
    {
        double amount = t.Amount - (now - t.Minute) * SettlingPerMinute;
        return amount < MinimumTrodden ? 0 : amount;
    }

    /// At tile's half: the trodden amount, less the share of tile's snow fallen since the last stamp.
    public static double TroddenLevel(World world, TileId tile, TileId other, double snowDepthM)
    {
        var edge = new EdgeId(tile, other);
        if (snowDepthM <= 0 || !world.Trails.TryGetValue(edge, out var t)) return 0;
        double amount = TroddenAt(t, world.Minute);
        return amount <= 0 ? 0 : Buried(world, tile, t.Minute, amount, snowDepthM);
    }

    public static TrailTier TierFor(double trodden) => trodden switch
    {
        >= TrailAt => TrailTier.Trail,
        >= PathAt => TrailTier.Path,
        >= TraceAt => TrailTier.Trace,
        _ => TrailTier.None,
    };

    public static TrailTier TierOf(World world, TileId a, TileId b) => IsTrodden(world, a, b) ? TierFor(TroddenAt(world, a, b)) : TrailTier.None;

    /// In any season, beside the snow it packs: the share of terrain hazard, mud and water's slowdown an edge takes off a crossing.
    public static (double EaseLevel, int ShortestMinutes) Eases(TrailTier tier) => tier switch
    {
        TrailTier.Trail => (0.75, 3),
        TrailTier.Path => (0.5, 4),
        TrailTier.Trace => (0.25, 4),
        TrailTier.None => (0, Traversal.MinimumCrossingMinutes),
    };

    // ---- trodden tiles ----

    public const double TroddenTileAt = 0.2;
    // A yard settles sooner than a trail: a saturated one is gone in a fortnight.
    const double TileSettlingPerMinute = 1.0 / (14 * 1440);

    /// Unfloored, so many small stamps add up.
    static double SettledAmount(TileTrodden? t, long now) => t == null ? 0 : Math.Max(0, t.Amount - (now - t.Minute) * TileSettlingPerMinute);

    public static double TroddenAt(World world, TileId tile)
    {
        double amount = SettledAmount(world.Tiles.GetValueOrDefault(tile)?.Trodden, world.Minute);
        return amount < MinimumTrodden ? 0 : amount;
    }

    /// Less the share of the tile's snow fallen since the last stamp; bare ground keeps it, trampled.
    public static double TroddenLevel(World world, TileId tile, double snowDepthM)
    {
        if (world.Tiles.GetValueOrDefault(tile)?.Trodden is not { } t) return 0;
        double amount = TroddenAt(world, tile);
        return amount <= 0 || snowDepthM <= 0 ? amount : Buried(world, tile, t.Minute, amount, snowDepthM);
    }

    static double Buried(World world, TileId tile, long stampMinute, double amount, double snowDepthM)
    {
        double fallenM = Ground.FreshSnowDepthM(Exposure.SnowfallWeSince(world, tile, stampMinute));
        return amount * (1 - Math.Min(1, fallenM / snowDepthM));
    }

    // ---- how deep a print ----

    const double LightestWalkerDepth = 0.4;

    /// Square root of body mass, so a mammoth prints far deeper than a fox, not seventy times.
    public static double IndividualDepth(Species species)
    {
        if (species == Species.Human) return 1.0;
        var row = SpeciesTable.Of(species);
        double byMass = Math.Sqrt(row.WeightKg / 70.0);
        return row.FlightMinutesPerTile != null ? Math.Min(byMass, 3.0) : Math.Clamp(byMass, LightestWalkerDepth, 3.0);
    }
}

/// Prefix sums of a per-minute rate of the sky.
internal sealed class SkyTimeline(Func<WeatherSample, double> ratePerMinute)
{
    const int KeptEveryMinutes = 60;
    readonly List<double> before = [0];
    /// By minute, the sum from its hour's start up to it: every route over a trodden edge reads two.
    readonly List<double> withinHour = [];

    public double At(World world, long minute) => Before(world, minute + 1) - Before(world, 1);

    double Before(World world, long minute)
    {
        for (long m = withinHour.Count; m <= minute; m++)
        {
            double sum = m == 0 ? 0 : withinHour[(int)m - 1] + ratePerMinute(Weather.At(world, m - 1));
            bool hourBegins = m % KeptEveryMinutes == 0;
            if (hourBegins && m > 0) before.Add(before[^1] + sum);
            withinHour.Add(hourBegins ? 0 : sum);
        }
        return before[(int)(minute / KeptEveryMinutes)] + withinHour[(int)minute];
    }
}
