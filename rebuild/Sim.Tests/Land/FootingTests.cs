namespace Survival.Tests;

/// The footing word a survivor reads off a tile (Traversal.FootingOf): from the hazard its crossing is rolled by and the
/// factor its ground slows a walk by, so it changes with the ground, and treacherous is where the trip card offers care.
public class FootingTests
{
    static readonly GeneratedMap M = Map.Of(TestWorlds.Bare(17));
    const long July = 0;

    static TileId Plain(Terrain terrain) =>
        Enumerable.Range(0, M.Width).SelectMany(x => Enumerable.Range(0, M.Height).Select(y => new TileId(x, y)))
            .First(t => M.TerrainAt(t) == terrain && M.SiteAt(t) == null && M.CaveAt(t) == Cave.None && !M.BesideRiver(t) && t != M.Camp);

    static FootingGrade On(Terrain terrain, SeenSurface ground) => Traversal.FootingOf(M, Plain(terrain), July, ground);

    [Fact]
    public void TheWord_ChangesWithTheGround()
    {
        var bare = new SeenSurface(0, false, 0, 0, false);
        Assert.Equal(FootingGrade.Good, On(Terrain.Plain, bare));
        Assert.Equal(FootingGrade.Heavy, On(Terrain.Plain, bare with { SnowDepthM = 0.4 })); // loose snow to the knee
        Assert.Equal(FootingGrade.Poor, On(Terrain.Clearing, bare with { SnowDepthM = 0.08, Crusted = true }));
        Assert.Equal(FootingGrade.Treacherous, On(Terrain.Plain, bare with { WaterDepthM = 0.005, IceM = 0.005, Iced = true })); // glare ice
        Assert.Equal(FootingGrade.Treacherous, On(Terrain.Hills, bare with { SnowDepthM = 0.08, Crusted = true }));
    }

    /// Packed snow is walked on, loose snow waded: the same depth reads heavier loose.
    [Fact]
    public void LooseSnow_IsNoLighterFootingThanPacked()
    {
        var loose = new SeenSurface(0.3, false, 0, 0, false);
        Assert.True(loose.TraversalFactor > (loose with { SnowPackingLevel = 1 }).TraversalFactor);
    }

    /// Treacherous is exactly where the ground is hazardous to cross (Traversal.IsHazardous), tile by tile, in a winter world.
    [Fact]
    public void Treacherous_IsWhereTheCrossingIsHazardous()
    {
        var w = TestWorlds.Bare(17);
        w.Minute = 198 * 1440; // mid-January
        var m = Map.Of(w);
        int treacherous = 0, others = 0;
        for (int x = 0; x < m.Width; x += 2)
            for (int y = 0; y < m.Height; y += 2)
            {
                var t = new TileId(x, y);
                if (!m.TerrainAt(t).IsPassable()) continue;
                bool word = Traversal.FootingOf(m, t, w.Minute, SeenSurface.Of(Ground.Underfoot(w, t))) == FootingGrade.Treacherous;
                Assert.Equal(Traversal.IsHazardous(w, t), word);
                if (word) treacherous++; else others++;
            }
        Assert.True(treacherous > 0 && others > 0, $"{treacherous} treacherous, {others} not");
    }

    /// What lies on top, in a word, only where it is there.
    [Fact]
    public void TheSurface_IsNamedOnlyWhereItIsThere()
    {
        var bare = new SeenSurface(0, false, 0, 0, false);
        Assert.Null(bare.Top);
        Assert.Null((bare with { SnowDepthM = 0.3 }).Top); // powder: nothing on top of it
        Assert.Equal(SurfaceKind.Crust, (bare with { SnowDepthM = 0.3, Crusted = true }).Top);
        Assert.Equal(SurfaceKind.Slush, (bare with { SnowDepthM = 0.1, SlushLevel = 0.6 }).Top);
        Assert.Equal(SurfaceKind.Ice, (bare with { WaterDepthM = 0.02, IceM = 0.02, Iced = true }).Top);
        Assert.Equal(SurfaceKind.Mud, (bare with { MudLevel = 0.5 }).Top);
    }
}
