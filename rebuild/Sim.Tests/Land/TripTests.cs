namespace Survival.Tests;

/// The trip preview (Trip): a crossing's minutes as the terms that make them, adding up to exactly
/// what the crossing will take (Traversal.CrossingMinutes), read without changing the world.
public class TripTests
{
    static readonly AgentId P = AgentId.Player;

    static int Sum(TripTime t) => t.Terms.Sum(x => x.Minutes);

    /// Across the valley's ground, both paces, a heavy load and a lame body, under the seeded sky:
    /// the terms add up to the total, and the total is the crossing's own.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void TheTerms_AddUpToTheCrossingsOwnMinutes_Everywhere()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var lame = BodyState.BaselineHuman();
        Body.Damage(lame, new DamageInfo(0.5, DamageType.Blunt, BodyTarget.LeftLeg), Rng.ForSystem(1, "lame"));
        int checkedCrossings = 0;
        for (int minute = 0; minute < 3 * 1440; minute += 601)
        {
            w.Minute = minute;
            var sky = Weather.At(w, minute);
            for (int x = 0; x < m.Width; x += 3)
                for (int y = 0; y < m.Height; y += 3)
                {
                    var from = new TileId(x, y);
                    if (!m.TerrainAt(from).IsPassable()) continue;
                    foreach (var dir in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
                    {
                        var to = Map.Step(from, dir);
                        if (Map.Blocked(m, from, to) != null) continue;
                        foreach (var (body, load) in new[] { (BodyState.BaselineHuman(), 0.0), (lame, 1.2) })
                        {
                            var preview = Trip.Terms(w, body, from, to, sky, load);
                            Assert.Equal(preview.TotalMinutes, Sum(preview));
                            Assert.Equal(Traversal.CrossingMinutes(w, body, from, to, sky, load), preview.TotalMinutes);
                            checkedCrossings++;
                        }
                    }
                }
        }
        Assert.True(checkedCrossings > 5000, $"{checkedCrossings} crossings");
    }

    /// A tile's crossing time (Trip.AcrossMinutes) is a crossing between two halves like its own: between two neighbours
    /// alike in their walk and their ground, it is the crossing's own minutes.
    [Fact]
    public void ATilesCrossingTime_IsTheCrossingBetweenTwoTilesLikeIt()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var still = new WeatherSample(w.Minute, default, 0, 0, 0, 0, default);
        var body = BodyState.BaselineHuman();
        double speed = SpeciesTable.WalkingSpeed(Species.Human, body);
        int compared = 0;
        for (int x = 0; x + 1 < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var (a, b) = (new TileId(x, y), new TileId(x + 1, y));
                if (!m.TerrainAt(a).IsPassable() || Map.Blocked(m, a, b) != null || m.EdgeBetween(a, b) != null || Tracks.IsTrodden(w, a, b)) continue;
                double factor = Ground.Underfoot(w, a).TraversalFactor;
                if (Traversal.SegmentMinutes(m, a, speed, still) != Traversal.SegmentMinutes(m, b, speed, still) || Ground.Underfoot(w, b).TraversalFactor != factor) continue;
                Assert.Equal(Trip.Terms(w, body, a, b, still).TotalMinutes, Trip.AcrossMinutes(m, a, w.Minute, speed, factor));
                compared++;
            }
        Assert.True(compared > 20, $"{compared} pairs");
    }

    [Fact]
    public void ThePreview_ChangesNothing()
    {
        var w = TestWorlds.Bare(17);
        Sim.Step(w, new Wait(P), 1);
        string before = Save.ToJson(w);
        foreach (var dir in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
            Trip.Time(w, P, dir);
        Assert.Equal(before, Save.ToJson(w));
    }

    /// Each thing that slows a walk shows as its own term: the ground's shape, a load,
    /// snow, and a beaten path that saves time.
    [Fact]
    public void EachSlowing_ShowsAsItsOwnTerm()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        var calm = new WeatherSample(0, WeatherCondition.Clear, -10, 0, 0, 0, WindDirection.North);
        var body = BodyState.BaselineHuman();
        var (from, to) = (new TileId(2, 33), new TileId(2, 34)); // Forest -> Rock (TravelTests)
        var plain = Trip.Terms(w, body, from, to, calm);
        Assert.Equal(Map.BaseTraversalMinutes(m, from) + Map.BaseTraversalMinutes(m, to), plain.WalkingMinutes);
        Assert.True(plain.TerrainMinutes > 0);
        Assert.True(Trip.Terms(w, body, from, to, calm, encumbrancePct: 1.5).LoadMinutes > 0);

        TestKit.EditGround(w, to, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.6, CompactionPct = 0.1, FrozenFractionPct = 1 }));
        Assert.True(Trip.Terms(w, body, from, to, calm).GroundMinutes > 0);
        Assert.Equal(Traversal.CrossingMinutes(w, body, from, to, calm), Trip.Terms(w, body, from, to, calm).TotalMinutes);

        for (int i = 0; i < 40; i++) Tracks.RecordMove(w, from, to, Species.Human);
        Assert.True(Trip.Terms(w, body, from, to, calm).TrailMinutes < 0);
        Assert.Equal(Traversal.CrossingMinutes(w, body, from, to, calm), Trip.Terms(w, body, from, to, calm).TotalMinutes);
    }

    /// A summer crossing between two forest tiles, its edge trodden to amount; null for the bare edge.
    static int SummerForestCrossing(double? amount)
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        w.Minute = 180 * 1440; // midsummer: no snow, no ice
        var sky = new WeatherSample(w.Minute, WeatherCondition.Clear, 18, 0, 0, 0, WindDirection.North);
        var (from, to) = ForestPair(m);
        foreach (var t in new[] { from, to }) TestKit.EditGround(w, t, (g, _) => g.Layers.RemoveAll(l => l.Material == SurfaceMaterial.Snow));
        Assert.Equal(0, Ground.Underfoot(w, from).SnowDepthM + Ground.Underfoot(w, to).SnowDepthM);
        if (amount is double a) w.Trails[new EdgeId(from, to)] = new EdgeTrodden(a, w.Minute);
        return Trip.Terms(w, BodyState.BaselineHuman(), from, to, sky).TotalMinutes;
    }

    static (TileId From, TileId To) ForestPair(GeneratedMap m)
    {
        for (int x = 0; x < m.Width - 1; x++)
            for (int y = 0; y < m.Height; y++)
            {
                TileId a = new(x, y), b = new(x + 1, y);
                if (m.TerrainAt(a) == Terrain.Forest && m.TerrainAt(b) == Terrain.Forest && m.SiteAt(a) == null && m.SiteAt(b) == null
                    && a != m.Camp && b != m.Camp && Map.Blocked(m, a, b) == null && m.EdgeBetween(a, b) == null && !m.BesideRiver(a) && !m.BesideRiver(b))
                    return (a, b);
            }
        throw new InvalidOperationException("no two forest tiles side by side");
    }

    [Fact]
    public void InSummer_ATroddenEdge_IsQuicker_TrailBeforePathBeforeTrace()
    {
        int bare = SummerForestCrossing(null);
        int trace = SummerForestCrossing(Tracks.TraceAt), path = SummerForestCrossing(Tracks.PathAt), trail = SummerForestCrossing(Tracks.TrailAt);
        Assert.True(trail < path && path <= trace && trace < bare, $"trail {trail}, path {path}, trace {trace}, bare {bare}");
        Assert.Equal(bare, SummerForestCrossing(Tracks.TraceAt / 2)); // walked, but not yet a Trace
    }

    [Fact]
    public void InDeepLooseSnow_ATrail_IsQuickerThanBare_AndNoSlowerThanItsPackedSnowAlone()
    {
        var w = TestWorlds.Bare(17);
        var body = BodyState.BaselineHuman();
        var calm = new WeatherSample(0, WeatherCondition.Clear, -10, 0, 0, 0, WindDirection.North);
        var (from, to) = (new TileId(2, 33), new TileId(2, 34)); // Forest, then Rock
        foreach (var t in new[] { from, to })
            TestKit.EditGround(w, t, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.6, CompactionPct = 0.1, FrozenFractionPct = 1 }));
        int bare = Trip.Terms(w, body, from, to, calm).TotalMinutes;
        w.Trails[new EdgeId(from, to)] = new EdgeTrodden(Tracks.TrailAt, w.Minute);
        var m = Map.Of(w);
        // Before trails eased every season: the snow they pack, each tile's half rounded, floored at the bare floor.
        double Packed(TileId tile, TileId other) => Traversal.SegmentMinutes(m, tile, Body.Speed(body), calm) * Ground.Underfoot(w, tile, other).TraversalFactor;
        int snowAlone = Math.Max(Traversal.MinimumCrossingMinutes, (int)Math.Ceiling(Packed(from, to) + Packed(to, from)));
        var trail = Trip.Terms(w, body, from, to, calm);
        Assert.True(trail.TotalMinutes < bare, $"trail {trail.TotalMinutes} vs bare {bare}");
        Assert.True(trail.TotalMinutes <= snowAlone, $"trail {trail.TotalMinutes} vs its packed snow alone {snowAlone}");
        Assert.Equal(trail.TotalMinutes - bare, trail.TrailMinutes);
    }
}
