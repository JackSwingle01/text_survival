using System.Text.Json;

namespace Survival.Tests;

/// The generated map. Spec: old GridTests and ValleyWorldTests, plus the old generator's exact
/// output for a few seeds (captured by running old GridWorldGenerator.Generate(weather, seed)).
public class MapTests
{
    /// FNV-1a over every tile's terrain, x-major - the same hash the golden harness took of the old map.
    static string TerrainHash(GeneratedMap m)
    {
        ulong h = 14695981039346656037;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++) { h ^= (ulong)m.TerrainAt(new(x, y)); h *= 1099511628211; }
        return h.ToString("x");
    }

    static HashSet<TileId> Reachable(GeneratedMap m, TileId start, TileId? blocked = null)
    {
        var seen = new HashSet<TileId> { start };
        var queue = new Queue<TileId>([start]);
        while (queue.TryDequeue(out var p))
            foreach (var d in Enum.GetValues<Direction>())
            {
                var n = Map.Step(p, d);
                if (n != blocked && Map.Blocked(m, p, n) == null && seen.Add(n)) queue.Enqueue(n);
            }
        return seen;
    }

    // Old map, terrain hash, camp, exit row. Old terrain enum order equals ours, so the hashes compare.
    public static readonly TheoryData<int, string, int, int, int> OldMaps = new()
    {
        { 1, "f547b626a5f183d2", 3, 40, 41 },
        { 17, "c0f502f420c06373", 7, 42, 43 },
        { 2048, "6d9e0e3d5d0bb899", 6, 43, 43 },
        { 91237, "122c5e52e2733105", 7, 39, 45 },
    };

    [Theory, MemberData(nameof(OldMaps))]
    public void Generate_MatchesOldGeneratorExactly(int seed, string hash, int campX, int campY, int exitY)
    {
        var m = Map.Generate(seed);
        Assert.Equal((224, 82), (m.Width, m.Height));
        Assert.Equal(hash, TerrainHash(m));
        Assert.Equal(new TileId(campX, campY), m.Camp);
        Assert.Equal(new TileId(223, exitY), m.Exit);
    }

    // Old GridWorldGenerator.Generate, hashed in the same encoding (tmp harness p2fix/oldmaphash):
    // caves (structure, cave id + 1), the generated edge east and south of every tile (type + 1, 0 none),
    // and the river set (the old _riverAdjacentPositions less lakes, cave floors and the pass stages).
    public static readonly TheoryData<int, string, string, string> OldStructure = new()
    {
        { 1, "1f22870bc0d34cb7", "f86435bc99f5b763", "5d9aa28d57116876" },
        { 17, "706ec701d2f818f7", "732b886ecc984665", "b1f1b7bd164715d2" },
        { 2048, "9ebe6b834dcb340e", "cefc6f4c68f71bb0", "a24b4d3803325642" },
        { 91237, "4f786a6614ea03db", "6b05e07e2fdf75d8", "cbb364bdecfc50de" },
    };

    [Theory, MemberData(nameof(OldStructure))]
    public void Generate_CavesEdgesAndRiversMatchOldExactly(int seed, string caves, string edges, string river)
    {
        var m = Map.Generate(seed);
        ulong c = 14695981039346656037, e = c, r = c;
        static void Mix(ref ulong h, ulong v) { h ^= v; h *= 1099511628211; }
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
            {
                var t = new TileId(x, y);
                Mix(ref c, (ulong)m.CaveAt(t));
                Mix(ref c, (ulong)((m.CaveIdAt(t) ?? -1) + 1));
                Mix(ref r, m.BesideRiver(t) ? 1UL : 0UL);
                foreach (var n in new[] { new TileId(x + 1, y), new TileId(x, y + 1) })
                    if (m.InBounds(n)) Mix(ref e, m.EdgeBetween(t, n) is EdgeType type ? (ulong)type + 1 : 0UL);
            }
        Assert.Equal((caves, edges, river), (c.ToString("x"), e.ToString("x"), r.ToString("x")));
    }

    // Old GridWorldGenerator.Generate's named places (tmp harness p4a/oldplace): every tile that is not
    // plain terrain, the camp or a cave mouth, x-major, as "x,y,Name|" hashed FNV-1a by char - the open-land
    // sites, the cave sites and the pass stages, each the old one on the old tile.
    // addedOutcrop: the old deal gave the seed no Obsidian Outcrop, so the one it has is the one every map is
    // owed (locations.json atLeast); it is left out of the rows, and the rest are the old sites untouched.
    public static readonly TheoryData<int, int, string, bool> OldSites = new()
    {
        { 1, 99, "1700e032cfe3c77b", true },
        { 17, 108, "c7f17a7897f594e1", true },
        { 2048, 102, "77a610aa69ddb41", false }, // the Shale Outcrop renamed the Obsidian Outcrop (#145), on the same tile
        { 91237, 93, "81d4b0066110062c", true },
        { 42, 110, "b04bbb6ef5c90d08", true },
    };

    [Theory, MemberData(nameof(OldSites))]
    public void Generate_NamedPlacesMatchOldExactly(int seed, int count, string hash, bool addedOutcrop)
    {
        var m = Map.Generate(seed);
        var rows = new List<string>();
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                if (m.SiteAt(new(x, y)) is { } site) rows.Add($"{x},{y},{site.Name}");
        if (addedOutcrop) Assert.Equal(1, rows.RemoveAll(r => r.EndsWith(",Obsidian Outcrop")));
        ulong h = 14695981039346656037;
        foreach (char c in string.Concat(rows.Select(r => r + "|"))) { h ^= c; h *= 1099511628211; }
        Assert.Equal((count, hash), (rows.Count, h.ToString("x")));
    }

    [Fact]
    public void Generate_SitesKeepTheirSpacingAndTerrain_AndEliteOnesStayFar()
    {
        var m = Map.Generate(17);
        var named = m.Sites.Where(s => s.Value.Placement == Placement.Named).ToList();
        Assert.True(named.Count > 50, $"only {named.Count} named sites");
        foreach (var (t, site) in named)
        {
            Assert.Contains(m.TerrainAt(t), site.Terrain!);
            Assert.Equal(Cave.None, m.CaveAt(t));
            Assert.True(MapGen.Manhattan(t, m.Camp) >= 10);
            Assert.All(named.Where(o => o.Key != t), o => Assert.True(MapGen.Manhattan(o.Key, t) >= 10, $"{site.Name} at {t} crowds {o.Value.Name}"));
            if (site.Elite) Assert.True(MapGen.Distance(t, m.Camp) >= m.Width * 0.65, $"elite {site.Name} at {t}");
        }
        Assert.All(m.Sites.Where(s => s.Value.Placement == Placement.Cave), s => Assert.Equal(Cave.Floor, m.CaveAt(s.Key)));
    }

    [Fact]
    public void ANamedSite_SetsItsTilesGroundAndAir()
    {
        var m = TestWorlds.Map(17);
        var (t, site) = m.Sites.First(s => s.Value.Placement == Placement.Named && s.Value.Water == null && !m.BesideRiver(s.Key));
        Assert.Equal(site.Name, Map.Describe(m, t));
        Assert.Equal(site.Hazard, Map.TerrainHazardLevel(m, t));
        Assert.Equal(site.Hazard, Map.TravelHazardLevel(m, t, TestKit.JanuaryMinute));
        Assert.Equal(site.Wind, Map.WindFactor(m, t));
        Assert.Equal(site.Cover, Map.OverheadCover(m, t));
        Assert.Equal(site.Visibility, Map.Visibility(m, t));
        Assert.Equal(site.Traversal, Map.TileTraversalFactor(m, t));
        // Old Location.BaseTraversalMinutes: the tile's terrain plus the site's hazard, by its modifier.
        Assert.Equal(Math.Max(1, (int)Math.Round((m.TerrainAt(t).BaseTraversalMinutes() + (int)Math.Floor(site.Hazard * 5)) * site.Traversal)),
            Map.BaseTraversalMinutes(m, t));
    }

    [Fact]
    public void ASitesOwnWater_TakesThePlaceOfTheRiversIce()
    {
        // Old Location.GetTravelHazardLevel read the site's first WaterFeature; the river's thin ice only when it had none.
        var frozen = Content.ById["frozen_creek"].Water!;
        Assert.Equal(0.15, frozen.HazardDelta, 12); // 0.7 thick: slippery, not thin
        Assert.Equal(0.35, Content.ById["marsh"].Water!.HazardDelta, 12);
        Assert.Equal(0, Content.ById["spring_seep"].Water!.HazardDelta);
        foreach (int seed in new[] { 1, 17, 2048, 91237, 42 })
        {
            var m = TestWorlds.Map(seed);
            foreach (var (t, site) in m.Sites.Where(s => s.Value.Water != null))
            {
                Assert.Equal(Math.Min(1, site.Hazard + site.Water!.HazardDelta), Map.TravelHazardLevel(m, t, TestKit.JanuaryMinute), 12);
                Assert.Equal(site.Hazard, Map.TravelHazardLevel(m, t, 0), 12); // July: open water, no ice to slip on
            }
        }
    }

    [Fact]
    public void Generate_TerrainCountsMatchOld_Seed17()
    {
        var m = Map.Generate(17);
        var counts = new Dictionary<Terrain, int>();
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++) counts[m.TerrainAt(new(x, y))] = counts.GetValueOrDefault(m.TerrainAt(new(x, y))) + 1;
        var old = new Dictionary<Terrain, int>
        {
            [Terrain.Forest] = 2085,
            [Terrain.Clearing] = 74,
            [Terrain.Plain] = 2197,
            [Terrain.Hills] = 33,
            [Terrain.Water] = 86,
            [Terrain.Marsh] = 261,
            [Terrain.Rock] = 361,
            [Terrain.Mountain] = 12912,
            [Terrain.DeepWater] = 359,
        };
        Assert.Equal(old.OrderBy(k => k.Key), counts.OrderBy(k => k.Key));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(17)]
    [InlineData(-5)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void LegacyRng_DrawsExactlyWhatTheBclRandomDraws(int seed)
    {
        var mine = new LegacyRng(seed);
        var bcl = new Random(seed);
        for (int i = 0; i < 2000; i++)
        {
            Assert.Equal(bcl.Next(), mine.Next());
            Assert.Equal(bcl.NextDouble(), mine.NextDouble());
            Assert.Equal(bcl.Next(37), mine.Next(37));
            Assert.Equal(bcl.Next(-3, 92), mine.Next(-3, 92));
        }
    }

    [Theory]
    [InlineData(17)]
    [InlineData(2048)]
    [InlineData(91237)]
    public void Generate_ReachableExitAndNoBypassAroundThePass(int seed)
    {
        var m = Map.Generate(seed);
        Assert.True(m.Camp.X < m.Width / 5);
        Assert.Equal(Terrain.Forest, m.TerrainAt(m.Camp));
        Assert.All(Enum.GetValues<Direction>(), d => Assert.Null(Map.Blocked(m, m.Camp, Map.Step(m.Camp, d))));

        var reached = Reachable(m, m.Camp);
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                if (m.TerrainAt(new(x, y)).IsPassable()) Assert.Contains(new TileId(x, y), reached);

        var stages = m.PassStageIndex.OrderBy(s => s.Value).Select(s => s.Key).ToList();
        Assert.Equal(Map.PassStages.Length, stages.Count);
        Assert.Single(stages.Select(s => s.Y).Distinct()); // one corridor, not six scattered tiles
        Assert.Equal(stages.OrderBy(s => s.X), stages);     // walked in narrative order, eastward
        Assert.Equal(m.Exit, stages[^1]);
        Assert.Equal(m.Width - 1, m.Exit.X);
        foreach (var stage in stages.SkipLast(1))
            Assert.DoesNotContain(m.Exit, Reachable(m, m.Camp, stage));
        for (int x = stages[0].X; x < m.Width; x++)
            Assert.True(m.TerrainAt(new(x, m.Exit.Y)).IsPassable(), $"Pass blocked at ({x}, {m.Exit.Y})");
    }

    [Fact]
    public void Generate_OnlyTheFarSideIsTheExit()
    {
        var m = Map.Generate(17);
        Assert.Single(Map.PassStages, s => s.IsCrossingExit);
        Assert.Equal("Far Side", m.StageAt(m.Exit)!.Name);
    }

    [Fact]
    public void Generate_MountainsWallTheEdges()
    {
        var m = Map.Generate(17);
        int mountains = Enumerable.Range(0, m.Width).Count(x => m.TerrainAt(new(x, 0)) == Terrain.Mountain);
        Assert.True(mountains > m.Width * 0.9, $"only {mountains} mountain tiles along the top edge");
    }

    [Fact]
    public void Generate_IsPureInTheSeed()
    {
        Assert.Equal(TerrainHash(Map.Generate(5)), TerrainHash(Map.Generate(5)));
        Assert.NotEqual(TerrainHash(Map.Generate(5)), TerrainHash(Map.Generate(6)));
    }

    // ---- passability on a hand-built map (old ValleyWorldTests.CaveWallsBlockMovement, GridTests travel options) ----

    /// 4 x 3 plain, with a cave mouth at (1,1), floor at (2,1), a ravine between (0,0) and (1,0),
    /// and deep water at (3,2).
    static GeneratedMap Tiny()
    {
        var terrain = new Terrain[4, 3];
        var caves = new Cave[4, 3];
        var ids = new int?[4, 3];
        terrain[1, 1] = terrain[2, 1] = Terrain.Rock;
        caves[1, 1] = Cave.Entrance; caves[2, 1] = Cave.Floor;
        ids[1, 1] = ids[2, 1] = 7;
        terrain[3, 2] = Terrain.DeepWater;
        terrain[3, 0] = Terrain.Forest;
        var edges = new Dictionary<(TileId, TileId), EdgeType> { [MapGen.EdgeKey(new(1, 0), new(0, 0))] = EdgeType.Ravine };
        return new GeneratedMap(4, 3, terrain, caves, ids, edges, [], new(0, 1), new() { [new(3, 0)] = 5 });
    }

    [Fact]
    public void Blocked_CaveFloorConnectsOnlyToItsOwnCaveAndMouth()
    {
        var m = Tiny();
        Assert.NotNull(Map.Blocked(m, new(2, 0), new(2, 1)));
        Assert.NotNull(Map.Blocked(m, new(2, 1), new(2, 2)));
        Assert.Null(Map.Blocked(m, new(1, 1), new(2, 1)));
        Assert.Null(Map.Blocked(m, new(0, 1), new(1, 1))); // the mouth opens onto the surface
    }

    [Fact]
    public void Blocked_ByEdgeOfWorldImpassableTerrainAndBarriersBothWays()
    {
        var m = Tiny();
        Assert.Equal("the edge of the world", Map.Blocked(m, new(0, 0), new(-1, 0)));
        Assert.Equal("deep water blocks the way", Map.Blocked(m, new(2, 2), new(3, 2)));
        Assert.Equal("a deep ravine blocks the way", Map.Blocked(m, new(0, 0), new(1, 0)));
        Assert.Equal("a deep ravine blocks the way", Map.Blocked(m, new(1, 0), new(0, 0)));
        Assert.Null(Map.Blocked(m, new(0, 1), new(0, 2)));
        Assert.Throws<ArgumentException>(() => Map.Blocked(m, new(0, 0), new(1, 1))); // diagonal
    }

    // ---- per-tile ground, captured from old terrain Locations on seed 17 ----

    // tile, old BaseTraversalMinutes, old TraversalModifier, old effective hazard
    public static readonly TheoryData<int, int, int, double, double> OldTiles = new()
    {
        { 2, 33, 1, 0.9103466751567771, 0.1 },                 // Forest
        { 2, 34, 3, 0.9165632594919593, 0.3 },                 // Rock
        { 2, 46, 3, 1.0270427742167576, 0.4 },                 // Water
        { 2, 47, 3, 1.0332593585519398, 0.3 },                 // Marsh
        { 2, 51, 1, 1.0760659472439746, 0 },                   // Plain
        { 5, 49, 1, 0.8828542385636151, 0.05 },                // Clearing
        { 14, 41, 3, 1.108148923473502, 0.25 },                // Hills
        { 26, 2, 3, 0.9634111293421179, 0.6499999999999999 },  // Marsh beside a river
        { 26, 24, 4, 1.172825519914192, 0.6499999999999999 },  // Rock beside a river
        { 85, 11, 1, 1.1771365515781271, 0.35 },               // Plain beside a river
    };

    [Theory, MemberData(nameof(OldTiles))]
    public void TileGround_MatchesOldTerrainLocation(int x, int y, int baseMinutes, double modifier, double hazard)
    {
        var m = TestWorlds.Map(17);
        var t = new TileId(x, y);
        Assert.Equal(modifier, Map.TileTraversalFactor(m, t), 12);
        Assert.Equal(baseMinutes, Map.BaseTraversalMinutes(m, t));
        Assert.Equal(hazard, Map.TravelHazardLevel(m, t, TestKit.JanuaryMinute), 12); // the old game's ice never thawed
    }

    [Fact]
    public void PassStagesAndCamp_UseTheirOwnGround()
    {
        var m = TestWorlds.Map(17);
        var proper = m.PassStageIndex.Single(s => s.Value == 2).Key;
        Assert.Equal(1.0, Map.TravelHazardLevel(m, proper, 0));
        Assert.Equal(7, Map.BaseTraversalMinutes(m, proper)); // old: (Rock 2 + floor(1.0 * 5)) x 1.0
        Assert.Equal(-15, Map.TemperatureDeltaF(m, proper));
        Assert.Equal(0, Map.TravelHazardLevel(m, m.Camp, 0));
        Assert.Equal(1, Map.BaseTraversalMinutes(m, m.Camp));
        Assert.Equal(0.4, Map.WindFactor(m, m.Camp));
    }

    // ---- the save holds deltas only ----

    [Fact]
    public void Save_HoldsNoTerrain_AndLoadRegeneratesTheSameMap()
    {
        var world = TestWorlds.New(17);
        string json = Save.ToJson(world);
        Assert.True(json.Length < 1_000_000, $"Save is {json.Length} bytes");
        // The valley's herds are real state (their bodies and land); everything else must be tiny.
        var bare = TestWorlds.Load(json);
        foreach (var id in bare.Agents.Keys.Where(id => id != AgentId.Player).ToList()) bare.Agents.Remove(id);
        // The player's first look is in it (World.New): what they have explored and the places noted, about 13 kB.
        Assert.True(Save.ToJson(bare).Length < 20_000, $"Save is {Save.ToJson(bare).Length} bytes without its herds: generated terrain leaked into it?");
        Assert.DoesNotContain("Mountain", json);
        // The one tile that differs from its generation is the camp, with the starting firewood on its pile.
        var tiles = TestWorlds.Load(json).Tiles;
        Assert.Equal([Map.Of(world).Camp], tiles.Keys);
        Assert.True(tiles[Map.Of(world).Camp] is { Pile: not null, Pools: null, Tracks: null, Carcasses: null });

        var loaded = Save.FromJson(json);
        Assert.Null(loaded.GeneratedMap); // rebuilt lazily, not read from the file
        var m = Map.Of(loaded);
        Assert.Equal(TerrainHash(Map.Of(world)), TerrainHash(m));
        Assert.Equal(Map.Of(world).Camp, m.Camp);
    }

    [Fact]
    public void Save_HoldsNoCampTile_AndClothingBelongsToEachBody()
    {
        var world = TestWorlds.New(17);
        string json = Save.ToJson(world);
        Assert.DoesNotContain("CampTile", json); // derived from the seed's map, as terrain is
        Assert.Equal(TestWorlds.Map(17).Camp, Map.Of(Save.FromJson(json)).Camp);
        // Agent carries no human-only fields: a herd's members wear nothing, a person wears their own.
        Assert.Null(typeof(Agent).GetProperty("ClothingClo"));
        Assert.Null(typeof(Agent).GetProperty("ClothingWeightKg"));
        // Clothing is what each body wears, and its clo is derived from that, never stored.
        var animal = new Agent { Id = new AgentId(9), Tile = world.Agent(AgentId.Player).Tile, Members = [BodyState.BaselineHuman(), BodyState.BaselineHuman()] };
        animal.Members[1].Worn.RemoveAll(g => Items.Def(g).Slot != EquipSlot.Chest);
        Assert.Equal([1.15, 0.8], animal.Members.Select(b => Math.Round(b.ClothingClo, 2)));
        world.Agents[animal.Id] = animal;
        Assert.Equal(0.8, Save.FromJson(Save.ToJson(world)).Agent(animal.Id).Members[1].ClothingClo, 9);
        Assert.DoesNotContain("ClothingClo", Save.ToJson(world));
    }

    [Fact]
    public void TileIdKeys_RoundTrip()
    {
        var world = TestWorlds.New(1);
        world.Tiles[new TileId(3, -4)] = new TileState();
        string json = Save.ToJson(world);
        Assert.Contains("\"3,-4\":{}", json);
        Assert.Equal(json, Save.ToJson(Save.FromJson(json)));
    }

    // ---- the agent model (plan decision 2) ----

    [Fact]
    public void Agent_IsMembersAndAMind_BodyDerivedForOneBodyAgents()
    {
        var world = TestWorlds.New(1);
        var player = world.Agent(AgentId.Player);
        Assert.Same(player.Members.Single(), player.Body);
        Assert.IsType<PlayerMind>(player.Mind);
        Assert.Equal(Map.Of(world).Camp, player.Tile);

        string json = Save.ToJson(world);
        Assert.Contains("\"Mind\":{\"kind\":\"player\",\"Pack\":", json);
        Assert.DoesNotContain("\"Body\":", json); // derived, never saved twice
        Assert.IsType<PlayerMind>(TestWorlds.Load(json).Agent(AgentId.Player).Mind);

        var animal = new Agent { Id = new AgentId(5), Tile = Map.Of(world).Camp, Members = [BodyState.BaselineHuman(), BodyState.BaselineHuman()] };
        Assert.Throws<InvalidOperationException>(() => animal.Body);
    }

    static List<TileId> Outcrops(GeneratedMap m) => [.. m.Sites.Where(s => s.Value.Id == "obsidian_outcrop").Select(s => s.Key)];

    static int Seams(int seed, GeneratedMap m) =>
        Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Where(t => m.CaveAt(t) != Cave.None).Sum(t => Pools.Generate(seed, m, t).Count(p => p.Name == "Obsidian Seam"));

    [Fact]
    public void EveryMap_HasAnObsidianOutcropWithItsGlass_AndAnObsidianSeam()
    {
        for (int seed = 1; seed <= 25; seed++)
        {
            var m = Map.Generate(seed);
            var outcrops = Outcrops(m);
            Assert.True(outcrops.Count >= 1, $"seed {seed}: no obsidian outcrop");
            Assert.All(outcrops, t => Assert.Contains(Pools.Generate(seed, m, t).OfType<ForagePool>(), f => f.Items.Any(i => i.Resource == Resource.Obsidian)));
            Assert.True(Seams(seed, m) >= 1, $"seed {seed}: no obsidian seam");
        }
    }

    /// Seed 1's weighted deal leaves it no outcrop, so its one outcrop is the added one.
    [Fact]
    public void TheAddedOutcrop_IsOnRock_AndTheSameEveryTime()
    {
        var m = TestWorlds.Map(1);
        var outcrop = Assert.Single(Outcrops(m));
        Assert.Equal(Terrain.Rock, m.TerrainAt(outcrop));
        Assert.Equal(outcrop, Assert.Single(Outcrops(Map.Generate(1))));
    }

    /// Seed 170's cave draws leave it no seam, so its one seam is the dealt one.
    [Fact]
    public void TheDealtSeam_IsHiddenOnABareCaveFloor()
    {
        const int seed = 170;
        var m = TestWorlds.Map(seed);
        var floor = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Single(t => m.CaveAt(t) != Cave.None && Pools.Generate(seed, m, t).Any(p => p.Name == "Obsidian Seam"));
        Assert.Equal(Cave.Floor, m.CaveAt(floor));
        Assert.Null(m.SiteAt(floor));
        var seam = Assert.IsType<StockPool>(Pools.Generate(seed, m, floor).Single(p => p.Name == "Obsidian Seam"));
        Assert.True(seam.RevealAtHours > 0);
        Assert.InRange(seam.Items.Single().Units, 2, 3);
    }
}
