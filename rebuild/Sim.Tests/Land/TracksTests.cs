namespace Survival.Tests;

/// Footprints and desire paths. Ported from the old TrackAndTrailTests, on a world clock instead of
/// an accumulator: World.Minute moves and erosion is derived from the sky.
public class TracksTests
{
    static readonly WeatherSample CalmCold = new(0, WeatherCondition.Clear, -10, 0, 0, 0, WindDirection.North);
    static readonly WeatherSample Blizzard = new(0, WeatherCondition.Blizzard, -15, 0.8, 0.9, 1, WindDirection.North);
    static readonly WeatherSample SteadySnow = new(0, WeatherCondition.HeavySnow, -10, 0.5, 0.5, 1, WindDirection.North);

    static World Ground(WeatherSample? sky = null, int seed = 17) => new() { Seed = seed, FixedWeather = sky ?? CalmCold };

    static readonly TileId A = new(3, 3), B = new(4, 3);

    static TrackSign? Sign(World w, TileId t, Species maker = Species.Human) =>
        Tracks.Read(w, t).Where(s => s.Maker == maker).Cast<TrackSign?>().FirstOrDefault();

    /// A group crossing together: each walker is its own crossing, in the same minute.
    static void Cross(World w, TileId from, TileId to, Species maker, int walkers, double individualDepth = 1.0)
    {
        for (int i = 0; i < walkers; i++) Tracks.RecordMove(w, from, to, maker, individualDepth);
    }

    static double FreshnessOf(World w, TileId t, Species maker = Species.Human) => Sign(w, t, maker)?.FreshnessPct ?? 0;
    static int TrafficOf(World w, TileId t, Species maker = Species.Human) => Sign(w, t, maker)?.Traffic ?? 0;

    // ---- footprints ----

    /// A print records who made it, not a kind of foot: a hare's prints are a hare's, not a caribou's hooves.
    [Fact]
    public void AHareAndACaribou_OnFreshGround_EachLeavePrintsOfTheirOwnSpecies()
    {
        var w = TestWorlds.New(1);
        var hare = w.Agent(Agents.Spawn(w, Species.Hare, A));
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, A));
        TileId hareTo = new(A.X, A.Y + 1);
        Assert.Empty(Tracks.Read(w, A));
        Tracks.RecordMove(w, hare, A, hareTo);
        Tracks.RecordMove(w, caribou, A, B);
        Assert.Equal([Species.Hare], Tracks.Read(w, hareTo).Select(s => s.Maker));
        Assert.Equal([Species.Caribou], Tracks.Read(w, B).Select(s => s.Maker));
        Assert.Equal([Species.Caribou, Species.Hare], Tracks.Read(w, A).Select(s => s.Maker).Order());
    }

    /// Prints laid in a saved game load back with the species that made them.
    [Fact]
    public void Prints_LoadBackWithTheirSpecies()
    {
        var w = TestWorlds.New(1);
        Tracks.RecordMove(w, A, B, Species.Hare, Tracks.IndividualDepth(Species.Hare));
        Tracks.RecordMove(w, A, B, Species.Raven, Tracks.IndividualDepth(Species.Raven));
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Tracks.Read(w, B), Tracks.Read(loaded, B));
        Assert.Equal([Species.Hare, Species.Raven], Tracks.Read(loaded, B).Select(s => s.Maker).Order());
    }

    /// A location feature's prints are indexed by species, below the desire paths' indices.
    [Fact]
    public void EverySpecies_PrintsIndex_IsBelowTheDesirePaths() =>
        Assert.All(Enum.GetValues<Species>(), s => Assert.True((int)s < LocationFeature.TrailIndexBase, $"{s}"));

    [Fact]
    public void Stamp_MarksBothTilesWithHeading()
    {
        var w = Ground();
        TileId from = new(4, 5), to = new(4, 4); // north
        Tracks.RecordMove(w, from, to, Species.Human);
        Assert.Equal(Direction.North, Assert.Single(Tracks.Read(w, from)).Heading);
        Assert.Equal(Direction.North, Assert.Single(Tracks.Read(w, to)).Heading);
    }

    [Fact]
    public void Stamp_SameTileTwice_RefreshesRatherThanDuplicates()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Wolf);
        w.Minute += 600;
        double afterWait = FreshnessOf(w, A, Species.Wolf);
        Tracks.RecordMove(w, A, B, Species.Wolf);
        Assert.Equal(1.0, Assert.Single(Tracks.Read(w, A)).FreshnessPct, 3);
        Assert.True(afterWait < 1.0, "the first pass should have aged before the second");
    }

    [Fact]
    public void Stamp_DifferentMakers_KeepBoth()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Wolf);
        Tracks.RecordMove(w, A, B, Species.Caribou);
        Assert.Equal(2, Tracks.Read(w, A).Count);
    }

    [Fact]
    public void Stamp_NoMove_RecordsNothing()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, A, Species.Human);
        Assert.Empty(Tracks.Read(w, A));
        Assert.Empty(w.Tiles);
    }

    [Fact]
    public void Freshness_FadesFasterInBadWeather()
    {
        var calm = Ground(CalmCold);
        var storm = Ground(Blizzard);
        Tracks.RecordMove(calm, A, B, Species.Caribou);
        Tracks.RecordMove(storm, A, B, Species.Caribou);
        calm.Minute = storm.Minute = 240;
        Assert.True(FreshnessOf(storm, A, Species.Caribou) < FreshnessOf(calm, A, Species.Caribou));
    }

    [Fact]
    public void Freshness_WeatherWhileAwayCounts_WithoutAnythingTicking()
    {
        // A storm that blew through while nobody looked still erased the prints: seed 2048's
        // weather is asked only at the reading, never minute by minute.
        var w = Ground(sky: null, seed: 2048);
        Tracks.RecordMove(w, A, B, Species.Human);
        w.Minute = 60;
        Assert.True(FreshnessOf(w, A) > 0.9);
        w.Minute = 10 * 1440;
        Assert.Empty(Tracks.Read(w, A));
    }

    [Fact]
    public void Freshness_DeeperTracksOutlastLighterOnes()
    {
        var w = Ground();
        TileId light = new(1, 0), heavy = new(3, 0);
        Tracks.RecordMove(w, light, new(1, 1), Species.Wolf, individualDepth: 0.5);
        Tracks.RecordMove(w, heavy, new(3, 1), Species.Caribou, individualDepth: 2.5);
        w.Minute = 600;
        Assert.True(FreshnessOf(w, heavy, Species.Caribou) > FreshnessOf(w, light, Species.Wolf));
    }

    // ---- prints are buried by the ground's own snow ----

    /// Still, cold, full heavy snow: about 5 cm of fresh snow an hour on open ground.
    static readonly WeatherSample StillHeavySnow = new(0, WeatherCondition.HeavySnow, -10, 0, 1, 1, WindDirection.North);

    static TileId OpenTile(World w)
    {
        var m = Map.Of(w);
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x + 1 < m.Width; x++)
            {
                TileId t = new(x, y), next = new(x + 1, y);
                if (Map.OverheadCover(m, t) == 0 && m.CaveAt(t) == Cave.None && m.StageAt(t) == null && !Map.IsOpenWater(m, t, 0)
                    && Map.OverheadCover(m, next) == 0) return t;
            }
        throw new InvalidOperationException("no open tile");
    }

    // ---- prints are weathered by the tile's exposure ----

    static readonly WeatherSample SteadyRain = new(0, WeatherCondition.Rainy, 1, 0, 0.5, 1, WindDirection.North);

    /// A cave tile whose roof keeps rain off, beside another that is just as covered, so a print can be laid between them.
    static TileId CoveredTile(World w)
    {
        var m = Map.Of(w);
        for (int y = 0; y < m.Height; y++)
            for (int x = 0; x + 1 < m.Width; x++)
            {
                TileId t = new(x, y), next = new(x + 1, y);
                if (m.CaveAt(t) != Cave.None && Map.OverheadCover(m, t) >= 0.8 && Map.OverheadCover(m, next) >= 0.8) return t;
            }
        throw new InvalidOperationException("no covered tile");
    }

    [Fact]
    public void ARain_WearsAPrintInTheOpen_AndLeavesOneInACaveAlmostNew()
    {
        var w = Ground(SteadyRain);
        TileId cave = CoveredTile(w), open = OpenTile(w);
        Tracks.RecordMove(w, cave, new(cave.X + 1, cave.Y), Species.Human);
        Tracks.RecordMove(w, open, new(open.X + 1, open.Y), Species.Human);
        w.Minute = 1440;
        Assert.Null(Sign(w, open));
        Assert.True(FreshnessOf(w, cave) > 0.5, $"{FreshnessOf(w, cave)}");
    }

    [Fact]
    public void AThaw_WearsAPrintOnlyWhereTheTilesOwnAirThaws()
    {
        // Just under freezing in the sky: a tile warmed by its site's delta thaws, an ordinary one does not.
        var sky = CalmCold with { TemperatureC = -0.5 };
        var (w, warm) = Enumerable.Range(1, 60).Select(seed => Ground(sky, seed)).SelectMany(world =>
            Enumerable.Range(0, Map.Of(world).Width).SelectMany(x => Enumerable.Range(0, Map.Of(world).Height).Select(y => new TileId(x, y)))
                .Where(t => Map.TemperatureDeltaF(Map.Of(world), t) >= 5).Select(t => (world, t))).First();
        var m = Map.Of(w);
        double thawF = sky.TemperatureF + Map.TemperatureDeltaF(m, warm);
        Assert.True(thawF > Tracks.ThawAboveF, $"{thawF}");
        Assert.Equal(Tracks.ErosionPerMinute(sky) + 2.0, Tracks.WeatheringAt(w, warm, 100) / 100, 9);
    }

    [Fact]
    public void SnowDeeperThanAPrint_RemovesIt_AndShallowerSnowDoesNot()
    {
        var w = Ground(StillHeavySnow);
        var t = OpenTile(w);
        Tracks.RecordMove(w, t, new(t.X + 1, t.Y), Species.Human); // a person's print: 5 cm
        w.Minute = 45;  // about 3.8 cm fallen
        Assert.NotNull(Sign(w, t));
        w.Minute = 75;  // about 6.3 cm fallen
        Assert.Null(Sign(w, t));
        // The same hour and a quarter under a still, dry sky leaves it nearly new.
        var dry = Ground(CalmCold);
        Tracks.RecordMove(dry, t, new(t.X + 1, t.Y), Species.Human);
        dry.Minute = 75;
        Assert.True(FreshnessOf(dry, t) > 0.95);
    }

    [Fact]
    public void OnBareFrozenGround_UnderAStillDrySky_PrintsOutlastTodaysLightSnowLifetime()
    {
        var w = Ground(CalmCold);
        Tracks.RecordMove(w, A, B, Species.Human);
        w.Minute = 17 * 60; // a person's prints lasted 17 hours in light snow on the sky clock
        Assert.True(FreshnessOf(w, A) > 0.75);
        w.Minute = 3 * 1440;
        Assert.NotNull(Sign(w, A));
        // Still light snow, 1.5 cm an hour, has buried the same print by then; the sky clock gave it 21 hours.
        var snowing = Ground(new WeatherSample(0, WeatherCondition.LightSnow, -10, 0, 0.3, 1, WindDirection.North));
        var t = OpenTile(snowing);
        Tracks.RecordMove(snowing, t, new(t.X + 1, t.Y), Species.Human);
        snowing.Minute = 17 * 60;
        Assert.Null(Sign(snowing, t));
    }

    [Fact]
    public void AMammothsPrints_SurviveASnowfallThatRemovesAFoxs()
    {
        var w = Ground(StillHeavySnow);
        var t = OpenTile(w);
        TileId next = new(t.X + 1, t.Y);
        Tracks.RecordMove(w, t, next, Species.Wolf, individualDepth: Tracks.IndividualDepth(Species.Fox));
        Tracks.RecordMove(w, t, next, Species.Caribou, individualDepth: Tracks.IndividualDepth(Species.Mammoth));
        w.Minute = 120; // about 10 cm
        Assert.Null(Sign(w, t, Species.Wolf));
        Assert.NotNull(Sign(w, t, Species.Caribou));
    }

    [Fact]
    public void DeadTracks_AreNotReadable_AndArePrunedOnTheNextCrossing()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Human);
        w.Minute = 100_000;
        Assert.Empty(Tracks.Read(w, A));
        Assert.Equal(0, FreshnessOf(w, A));
        Tracks.RecordMove(w, new(50, 50), new(51, 50), Species.Human);
        Assert.False(w.Tiles.ContainsKey(A)); // nothing else on it: the tile is pruned whole
        Assert.DoesNotContain(new EdgeId(A, B), w.Trails.Keys);
    }

    [Fact]
    public void DeadSign_PassesNothingOn()
    {
        // A dead sign not yet pruned hands on nothing: how deep the next print is never depends on
        // when the prune last ran.
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Caribou, individualDepth: 3.0);
        w.Minute = (long)(Tracks.BaseLifespanUnits * 3 / 0.5) + 1;  // calm cold: 0.5 units a minute
        Assert.Empty(Tracks.Read(w, A));
        Assert.True(w.Tiles[A].Tracks!.ContainsKey(Species.Caribou)); // dead but unswept, as the old prune window left it
        Tracks.RecordMove(w, A, B, Species.Caribou, individualDepth: 0.5);
        Assert.Equal(0.5, Sign(w, A, Species.Caribou)!.Value.Depth);
    }

    // ---- traffic ----

    [Fact]
    public void Traffic_CountsAWholeHerdFromOnePassage()
    {
        var w = Ground();
        Cross(w, A, B, Species.Caribou, 12, 1.3);
        Assert.Equal(12, TrafficOf(w, A, Species.Caribou));
    }

    /// Nobody walks there again. At the chosen minute still cold has worn twelve walkers' prints to the depth of five's:
    /// from then on the two tracks are the same track.
    [Fact]
    public void AHerdsPassage_DaysLater_IsAsDeepAndLastsAsLongAsTheTrafficItReads()
    {
        const int later = 2829;
        World herd = Ground(), five = Ground();
        Cross(herd, A, B, Species.Human, 12);
        herd.Minute = five.Minute = later;
        Cross(five, A, B, Species.Human, 5);
        foreach (int minute in new[] { later, later + 1440, later + 4320 })
        {
            herd.Minute = five.Minute = minute;
            TrackSign faded = Sign(herd, A)!.Value, stamped = Sign(five, A)!.Value;
            Assert.Equal(stamped.Traffic, faded.Traffic);
            Assert.Equal(stamped.NorthSouthTraffic + stamped.EastWestTraffic, faded.NorthSouthTraffic + faded.EastWestTraffic);
            Assert.Equal(stamped.Depth, faded.Depth, 1e-3);
        }
        Assert.InRange(LastReadableMinute(herd) - LastReadableMinute(five), -2, 2);
    }

    /// Mammoths' prints are as deep as prints get, however many pass, so the herd's depth is worn from there.
    [Fact]
    public void AMammothHerdsPrints_HalfwayThroughTheirLife_AreHalfAsDeep()
    {
        var w = Ground();
        Cross(w, A, B, Species.Mammoth, 12, Tracks.IndividualDepth(Species.Mammoth));
        Assert.Equal(3.0, Sign(w, A, Species.Mammoth)!.Value.Depth);
        long goneAt = (long)(Tracks.BaseLifespanUnits * 3.0 / 0.5);
        w.Minute = goneAt / 2;
        Assert.Equal(1.5, Sign(w, A, Species.Mammoth)!.Value.Depth, 9);
        Assert.InRange(TrafficOf(w, A, Species.Mammoth), 1, 11);
        w.Minute = goneAt - 1;
        Assert.NotNull(Sign(w, A, Species.Mammoth));
        w.Minute = goneAt;
        Assert.Null(Sign(w, A, Species.Mammoth));
    }

    static long LastReadableMinute(World w)
    {
        while (Sign(w, A) != null) w.Minute++;
        return w.Minute - 1;
    }

    [Fact]
    public void Traffic_AccumulatesAcrossPassages()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.Equal(1, TrafficOf(w, A));
        Tracks.RecordMove(w, A, B, Species.Human);
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.Equal(3, TrafficOf(w, A));
    }

    [Fact]
    public void Traffic_SummarizesDirectionAsANetVector()
    {
        var w = Ground();
        for (int i = 0; i < 6; i++) Tracks.RecordMove(w, A, B, Species.Human);
        for (int i = 0; i < 4; i++) Tracks.RecordMove(w, B, A, Species.Human);
        var t = w.Tiles[A].Tracks![Species.Human];
        Assert.Equal(2, t.DirectionX);
        Assert.Equal(10, t.EastWestTraffic);
        Assert.Equal(Direction.East, Sign(w, A)!.Value.Heading);
    }

    [Fact]
    public void Traffic_OldTrafficFadesBeforeNewIsAdded()
    {
        var w = Ground();
        for (int i = 0; i < 10; i++) Tracks.RecordMove(w, A, B, Species.Human);
        Assert.Equal(10, TrafficOf(w, A));
        w.Minute = 4000;
        Tracks.RecordMove(w, A, B, Species.Human);
        int after = TrafficOf(w, A);
        Assert.InRange(after, 1, 9);
    }

    [Fact]
    public void Traffic_FadesAsTheSignAges()
    {
        var w = Ground();
        Cross(w, A, B, Species.Caribou, 12, 1.3);
        w.Minute = 3000;
        Assert.InRange(TrafficOf(w, A, Species.Caribou), 1, 11);
    }

    [Fact]
    public void Depth_AHerdsChurnOutlastsALoneWalker()
    {
        var w = Ground();
        TileId lone = new(6, 6), herd = new(8, 6);
        Cross(w, lone, new(6, 7), Species.Caribou, 1, 1.3);
        Cross(w, herd, new(8, 7), Species.Caribou, 12, 1.3);
        w.Minute = 3000;
        Assert.True(FreshnessOf(w, herd, Species.Caribou) > FreshnessOf(w, lone, Species.Caribou));
    }

    // ---- the seam ----

    [Fact]
    public void RecordMove_FeedsBothTracksAndTheEdge()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.Single(Tracks.Read(w, A));
        Assert.Single(Tracks.Read(w, B));
        Assert.Equal(Tracks.StampPct, Tracks.TroddenAt(w, A, B), 12);
        Assert.Equal(TrailTier.None, Tracks.TierOf(w, A, B)); // one crossing is not a path
    }

    [Fact]
    public void Trodden_IsSharedByBothDirectionsOfTravel()
    {
        var w = Ground();
        for (int i = 0; i < 3; i++)
        {
            Tracks.RecordMove(w, A, B, Species.Human);
            Tracks.RecordMove(w, B, A, Species.Human);
        }
        Assert.Equal(TrailTier.Trace, Tracks.TierOf(w, A, B));
        Assert.Equal(TrailTier.Trace, Tracks.TierOf(w, B, A));
        Assert.Single(w.Trails);
    }

    /// The route search asks this of every crossing it prices.
    [Fact]
    public void IsTrodden_AllocatesNothing()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Human);
        TileId c = new(3, 4);
        Assert.True(Tracks.IsTrodden(w, A, B));
        long before = GC.GetAllocatedBytesForCurrentThread();
        bool trodden = Tracks.IsTrodden(w, B, A), loose = Tracks.IsTrodden(w, A, c);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(trodden);
        Assert.False(loose);
    }

    /// Tests and scenarios write World.Trails by hand; IsTrodden still reads it as it is.
    [Fact]
    public void IsTrodden_FollowsTrailsWrittenDirectly()
    {
        var w = Ground();
        TileId c = new(3, 4);
        Assert.False(Tracks.IsTrodden(w, A, c));
        w.Trails[new EdgeId(A, c)] = new EdgeTrodden(0.5, w.Minute);
        Assert.True(Tracks.IsTrodden(w, c, A));
        w.Trails.Remove(new EdgeId(A, c));
        Assert.False(Tracks.IsTrodden(w, A, c));
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.True(Tracks.IsTrodden(w, A, B));
    }

    /// The sweep drops a faded edge, and IsTrodden with it.
    [Fact]
    public void IsTrodden_EndsWhenTheSweepDropsAFadedEdge()
    {
        var w = Ground();
        TileId c = new(3, 4);
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.True(Tracks.IsTrodden(w, A, B));
        w.Minute += 60 * 24 * 40;
        Tracks.RecordMove(w, A, c, Species.Human); // the hour's sweep runs first
        Assert.False(w.Trails.ContainsKey(new EdgeId(A, B)));
        Assert.False(Tracks.IsTrodden(w, A, B));
        Assert.True(Tracks.IsTrodden(w, A, c));
    }

    [Fact]
    public void NonAdjacentHop_MarksBothEnds_PacksNoEdge()
    {
        var w = Ground();
        TileId far = new(7, 3);
        for (int i = 0; i < 100; i++) Tracks.RecordMove(w, A, far, Species.Caribou);
        Assert.Single(Tracks.Read(w, A));
        Assert.Single(Tracks.Read(w, far));
        Assert.Empty(w.Trails);
    }

    [Fact]
    public void AHerdBeatsInARouteALoneAnimalNeverWould()
    {
        var byHerd = Ground();
        var byLoner = Ground();
        double caribou = Tracks.IndividualDepth(Species.Caribou);
        Cross(byHerd, A, B, Species.Caribou, 12, caribou);
        Cross(byLoner, A, B, Species.Caribou, 1, caribou);
        Assert.Equal(TrailTier.Path, Tracks.TierOf(byHerd, A, B));
        Assert.Equal(TrailTier.None, Tracks.TierOf(byLoner, A, B));
    }

    [Fact]
    public void Trodden_Saturates_TheFirstCrossingsCountMost()
    {
        var w = Ground();
        Tracks.RecordMove(w, A, B, Species.Human);
        double first = Tracks.TroddenAt(w, A, B);
        Cross(w, A, B, Species.Human, 18);
        double before = Tracks.TroddenAt(w, A, B);
        Tracks.RecordMove(w, A, B, Species.Human);
        Assert.True(Tracks.TroddenAt(w, A, B) - before < first / 2, "the twentieth packs under half what the first did");
        Cross(w, A, B, Species.Caribou, 500, 3.0);
        Assert.InRange(Tracks.TroddenAt(w, A, B), 0.999, 1.0);
    }

    [Fact]
    public void Footprints_AgeFasterThanTrails()
    {
        var w = Ground(SteadySnow);
        Cross(w, A, B, Species.Human, 20);
        Assert.Equal(TrailTier.Path, Tracks.TierOf(w, A, B));
        w.Minute = 3 * 1440; // three days of steady snow
        Assert.Empty(Tracks.Read(w, A));
        Assert.Equal(TrailTier.Path, Tracks.TierOf(w, A, B));
    }

    [Fact]
    public void TierFor_DerivesFromTheTroddenAmountAlone()
    {
        Assert.Equal(TrailTier.None, Tracks.TierFor(0));
        Assert.Equal(TrailTier.None, Tracks.TierFor(Tracks.TraceAt - 0.01));
        Assert.Equal(TrailTier.Trace, Tracks.TierFor(Tracks.TraceAt));
        Assert.Equal(TrailTier.Path, Tracks.TierFor(Tracks.PathAt));
        Assert.Equal(TrailTier.Trail, Tracks.TierFor(Tracks.TrailAt));
    }

    [Theory] // adult human crossings in a row: about the old wear's 5, 14 and 35
    [InlineData(4, TrailTier.None)]
    [InlineData(5, TrailTier.Trace)]
    [InlineData(13, TrailTier.Trace)]
    [InlineData(14, TrailTier.Path)]
    [InlineData(31, TrailTier.Path)]
    [InlineData(32, TrailTier.Trail)]
    public void Tiers_ReadAsCrossings(int crossings, TrailTier tier)
    {
        var w = Ground();
        Cross(w, A, B, Species.Human, crossings);
        Assert.Equal(tier, Tracks.TierOf(w, A, B));
    }

    [Fact]
    public void HeavierMovers_PackGroundFaster()
    {
        var light = Ground();
        var heavy = Ground();
        for (int i = 0; i < 5; i++)
        {
            Tracks.RecordMove(light, A, B, Species.Wolf, individualDepth: 0.76); // a wolf
            Tracks.RecordMove(heavy, A, B, Species.Caribou, individualDepth: 3.0); // a mammoth
        }
        Assert.Equal(TrailTier.Path, Tracks.TierOf(heavy, A, B));  // 0.56
        Assert.Equal(TrailTier.None, Tracks.TierOf(light, A, B));  // 0.18
    }

    [Fact]
    public void Settling_ReclaimsAbandonedRoutes()
    {
        var w = Ground();
        Cross(w, A, B, Species.Human, 14);
        Assert.Equal(TrailTier.Path, Tracks.TierOf(w, A, B));
        w.Minute = 18 * 1440; // 0.51 settles 0.51 in under 18 days of still cold, walked by nobody
        Assert.Equal(0, Tracks.TroddenAt(w, A, B));
        Tracks.RecordMove(w, new(50, 50), new(50, 51), Species.Human);
        Assert.False(w.Trails.ContainsKey(new EdgeId(A, B)), "a reclaimed route is pruned from the save");
    }

    [Fact]
    public void Snowfall_BuriesAnEdgeWithoutLoweringItsAmount()
    {
        var calm = Ground(CalmCold);
        var storm = Ground(Blizzard);
        Cross(calm, A, B, Species.Human, 25);
        Cross(storm, A, B, Species.Human, 25);
        calm.Minute = storm.Minute = 5 * 1440;
        Assert.Equal(Tracks.TroddenAt(calm, A, B), Tracks.TroddenAt(storm, A, B));
        Assert.Equal(TrailTier.Path, Tracks.TierOf(storm, A, B));
    }

    [Fact]
    public void Trails_OutliveFootprintsByAWideMargin()
    {
        var w = Ground();
        Cross(w, A, B, Species.Human, 60);
        w.Minute = (long)(Tracks.BaseLifespanUnits * 3.0 / 0.5); // outlasts the deepest print the game can leave
        Assert.Empty(Tracks.Read(w, A));
        Assert.NotEqual(TrailTier.None, Tracks.TierOf(w, A, B));
    }

    // ---- erosion is derived, not accumulated ----

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(2048)]
    public void Erosion_DerivedEqualsThePerMinuteSum_Over30SeededDays(int seed)
    {
        var w = new World { Seed = seed };
        double sum = 0;
        for (long t = 1; t <= 30 * 1440; t++)
        {
            sum += Tracks.ErosionPerMinute(Weather.At(w, t));
            if (t % 101 == 0) Assert.Equal(sum, TestKit.ErosionAt(w, t), 1e-6);
        }
        Assert.Equal(sum, TestKit.ErosionAt(w, 30 * 1440), 1e-6);
        // Asked in any order, from a fresh cache, it answers the same.
        var fresh = new World { Seed = seed };
        Assert.Equal(TestKit.ErosionAt(w, 12345), TestKit.ErosionAt(fresh, 12345));
        Assert.Equal(0, TestKit.ErosionAt(fresh, 0));
    }

    [Fact]
    public void ErosionRate_IsTheOldFormula()
    {
        Assert.Equal(0.5, Tracks.ErosionPerMinute(CalmCold));
        Assert.Equal(0.5 + 0.9 * 6 + 0.8 * 3, Tracks.ErosionPerMinute(Blizzard), 12);
        Assert.Equal(2.5, Tracks.ErosionPerMinute(CalmCold with { TemperatureC = 2 })); // 35.6 °F thaws
        Assert.Equal(0.5, Tracks.ErosionPerMinute(CalmCold with { TemperatureC = 1 })); // 33.8 °F does not
    }

    // ---- wiring: travel, saves ----

    static World Walker(WeatherSample? sky = null)
    {
        var map = TestWorlds.Map(17);
        var w = new World { Seed = 17, GeneratedMap = map, FixedWeather = sky ?? CalmCold with { TemperatureC = 5 } };
        w.Agents[AgentId.Player] = new Agent { Id = AgentId.Player, Tile = new TileId(2, 33) }; // Forest, Rock to the south: 7 minutes
        return w;
    }

    [Fact]
    public void Walking_LeavesPrintsOnBothTiles_AndPacksTheEdge()
    {
        var w = Walker();
        var r = Sim.Step(w, new Travel(AgentId.Player, Direction.South), 60);
        Assert.Equal(Traversal.Arrived, r.Stop);
        TileId forest = new(2, 33), rock = new(2, 34);
        var sign = Assert.Single(Tracks.Read(w, rock));
        Assert.Equal(Species.Human, sign.Maker);
        Assert.Equal(Direction.South, sign.Heading);
        Assert.Single(Tracks.Read(w, forest));
        Assert.Equal(Tracks.StampPct, Tracks.TroddenAt(w, forest, rock), 12);
    }

    [Fact]
    public void ATileWithNothingLeftOnIt_LeavesTheSave()
    {
        var w = new World { Seed = 17, FixedWeather = CalmCold };
        TileId a = new(4, 4), b = new(5, 4), c = new(10, 10), d = new(11, 10);
        Tracks.RecordMove(w, a, b, Species.Human);
        Assert.True(w.Tiles.ContainsKey(a));
        w.Minute = 10_000; // calm cold: one person's prints are gone after 5760 minutes
        Tracks.RecordMove(w, c, d, Species.Human);
        Assert.False(w.Tiles.ContainsKey(a), "a clean tile is generation again: nothing to save");
        Assert.False(w.Tiles.ContainsKey(b));
        // Anything else on it keeps it, prints or not.
        Items.PileAt(w, c);
        w.Minute = 20_000;
        Tracks.RecordMove(w, a, b, Species.Human);
        Assert.True(w.Tiles.ContainsKey(c));
        Assert.Null(w.Tiles[c].Tracks);
    }

    [Fact]
    public void AnAgentOfSeveral_StampsAllItsMembers()
    {
        var w = Walker();
        var animal = w.Agent(AgentId.Player);
        animal.Members.AddRange([BodyState.BaselineHuman(), BodyState.BaselineHuman()]);
        animal.Crossing = new Crossing { From = animal.Tile, Dir = Direction.South, Covered = Crossing.Whole - 1 };
        Traversal.Advance(w, animal, []);
        Assert.Equal(3, Sign(w, new(2, 34))!.Value.Traffic);
        Assert.Equal(1 - Math.Pow(1 - Tracks.StampPct, 3), Tracks.TroddenAt(w, new(2, 33), new(2, 34)), 12);
    }

    [Fact]
    public void SaveMidRun_RoundTripsTracksAndTrodden_AndSavesNoErosion()
    {
        var w = new World { Seed = 17 };
        for (int i = 0; i < 30; i++) { w.Minute = i * 97; Tracks.RecordMove(w, A, B, Species.Human); Cross(w, B, new(4, 4), Species.Wolf, 5, 0.76); }
        w.Minute += 500;
        string json = Save.ToJson(w);
        Assert.DoesNotContain("rosion", json);
        var loaded = TestWorlds.Load(json);
        Assert.Equal(json, Save.ToJson(loaded));
        Assert.Equal(Tracks.Read(w, B), Tracks.Read(loaded, B));
        Assert.Equal(Tracks.TroddenAt(w, A, B), Tracks.TroddenAt(loaded, A, B));
        Assert.Equal(Tracks.TierOf(w, B, new(4, 4)), Tracks.TierOf(loaded, B, new(4, 4)));
    }
}

/// Exact readings of scripted passages and skies, so any change to how a track fades shows here.
public class TracksGoldenTests
{
    const int Digits = 6;
    static readonly WeatherSample CalmCold = new(0, WeatherCondition.Clear, -10, 0, 0, 0, WindDirection.North);
    static readonly WeatherSample Blizzard = new(0, WeatherCondition.Blizzard, -15, 0.8, 0.9, 1, WindDirection.North);
    static World Ground(WeatherSample? sky) => new() { Seed = 17, FixedWeather = sky };
    static WeatherSample? Sky(string name) => name switch { "calm" => CalmCold, "blizzard" => Blizzard, _ => null };

    [Theory]
    // Recorded under the sky's daily warming and cooling, which moves the thaws that wear a track.
    [InlineData(17, 158066.2287412073)]
    [InlineData(42, 156846.035647834)]
    [InlineData(2048, 167563.00304142106)]
    public void Erosion_After30SeededDays_IsAsRecorded(int seed, double recorded) =>
        Assert.Equal(recorded, TestKit.ErosionAt(new World { Seed = seed }, 30 * 1440), 1e-6);

    // One person's prints: the minute they are gone, and freshness at 1 h, 6 h, 1 day, 2 days.
    // The overview's "~4 days calm" is 96.0 h. At 5 cm a print, the blizzard's 4.9 cm an hour buries it in 75
    // minutes, and seed 17's opening snow in 792.
    [Theory]
    [InlineData("calm", 5760, 0.9895833333333334, 0.9375, 0.75, 0.5)]
    [InlineData("blizzard", 75, 0.03916013442984867, 0, 0, 0)]
    [InlineData("seed17", 792, 0.9241804115108015, 0.5450824690648091, 0, 0)]
    public void OnePersonsPrints_FadeAsOld_OrBuriedBySnow(string sky, int diesAt, double h1, double h6, double d1, double d2)
    {
        var w = Ground(Sky(sky));
        Tracks.RecordMove(w, new(4, 5), new(4, 4), Species.Human);
        double At(long m) { w.Minute = m; var s = Tracks.Read(w, new(4, 5)); return s.Count == 0 ? 0 : s[0].FreshnessPct; }
        Assert.Equal(h1, At(60), Digits);
        Assert.Equal(h6, At(360), Digits);
        Assert.Equal(d1, At(1440), Digits);
        Assert.Equal(d2, At(2880), Digits);
        Assert.True(At(diesAt - 1) > 0);
        Assert.Equal(0, At(diesAt));
    }

    static readonly Dictionary<string, ((int Minute, int Dx, int Dy, int Count)[] Moves, int ReadAt)> Scripts = new()
    {
        ["6E 4W"] = ([.. Enumerable.Range(0, 6).Select(i => (i, 1, 0, 1)), .. Enumerable.Range(6, 4).Select(i => (i, -1, 0, 1))], 10),
        ["herd 12 north"] = ([(0, 0, -1, 12)], 0),
        ["herd 12 north, 3000 later"] = ([(0, 0, -1, 12)], 3000),
        ["5N 5S"] = ([.. Enumerable.Range(0, 10).Select(i => (i, 0, i % 2 == 0 ? -1 : 1, 1))], 20),
        ["3N 3E"] = ([(0, 0, -1, 1), (1, 1, 0, 1), (2, 0, -1, 1), (3, 1, 0, 1), (4, 0, -1, 1), (5, 1, 0, 1)], 30),
        ["10E then 1 later"] = ([.. Enumerable.Range(0, 10).Select(i => (i, 1, 0, 1)), (4010, 1, 0, 1)], 4010),
        ["8N 2S over 2 days"] = ([.. Enumerable.Range(0, 8).Select(i => (i * 300, 0, -1, 1)), (2500, 0, 1, 1), (2800, 0, 1, 1)], 2900),
    };

    // Calm cold, every move out of one tile. Worked apart from the code, from the rule that wear takes depth and traffic is
    // what would tread the depth left.
    [Theory]
    [InlineData("6E 4W", 10, TrafficPattern.EastWest, Direction.East, 0.9999068557588461, 1.8637216652924897)]
    [InlineData("herd 12 north", 12, TrafficPattern.Heading, Direction.North, 1, 1.985640646055102)]
    [InlineData("herd 12 north, 3000 later", 5, TrafficPattern.Heading, Direction.North, 0.737700104816005, 1.4648073127217685)]
    [InlineData("5N 5S", 10, TrafficPattern.NorthSouth, Direction.South, 0.9989754133473062, 1.8619855541813786)]
    [InlineData("3N 3E", 6, TrafficPattern.Mixed, Direction.East, 0.9972516990655912, 1.57491828282497)]
    [InlineData("10E then 1 later", 3, TrafficPattern.Heading, Direction.East, 1, 1.295756102507534)]
    [InlineData("8N 2S over 2 days", 6, TrafficPattern.Heading, Direction.North, 0.9889186093231158, 1.5493295342540478)]
    public void ScriptedPassages_ReadAsTheWeatherLeftThem(string script, int traffic, TrafficPattern pattern, Direction heading, double freshness, double depth)
    {
        var (moves, readAt) = Scripts[script];
        var w = Ground(CalmCold);
        TileId at = new(10, 10);
        foreach (var (minute, dx, dy, count) in moves)
        {
            w.Minute = minute;
            for (int i = 0; i < count; i++) Tracks.RecordMove(w, at, new(at.X + dx, at.Y + dy), Species.Human);
        }
        w.Minute = readAt;
        var s = Assert.Single(Tracks.Read(w, at));
        Assert.Equal(traffic, s.Traffic);
        Assert.Equal(pattern, s.Pattern);
        Assert.Equal(heading, s.Heading);
        Assert.Equal(freshness, s.FreshnessPct, Digits);
        Assert.Equal(depth, s.Depth, Digits);
    }
}
