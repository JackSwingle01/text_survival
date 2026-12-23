namespace Survival.Tests;

/// Sight rays (port of the old Perception.Sight): a budget spent crossing each tile, absorbed at
/// max(1, 1/visibility²) per tile-length; 11 tiles over open ground, up to 19 from a vantage; cut
/// by the weather and by the eyes; mountains block what lies behind them but are seen themselves.
public class SightTests
{
    static readonly WeatherSample Clear = new(0, WeatherCondition.Clear, -5, 0.1, 0, 0.1, WindDirection.North);

    /// A plain of this size, the camp and the pass's exit tucked in the top corners out of every ray.
    static World Plain(int width = 40, int height = 31, Action<Terrain[,], Cave[,], int?[,]>? shape = null, WeatherSample? sky = null)
    {
        var terrain = new Terrain[width, height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++) terrain[x, y] = Terrain.Plain;
        var caves = new Cave[width, height];
        var ids = new int?[width, height];
        shape?.Invoke(terrain, caves, ids);
        var map = new GeneratedMap(width, height, terrain, caves, ids, [], [], new(0, 0), new() { [new(width - 1, 0)] = 5 });
        return new World { Seed = 1, GeneratedMap = map, FixedWeather = sky ?? Clear };
    }

    static readonly TileId Centre = new(15, 15);

    static bool Sees(World w, TileId from, int dx, int dy, double sight = 1) => Sight.Visible(w, from, sight).Contains(new TileId(from.X + dx, from.Y + dy));

    /// What the person has in view now, from the view their looks already cast (no rays cast again):
    /// the same tiles Sight.Visible gives from there with their eyes.
    [Fact]
    public void InView_IsTheVisibleTiles_FromWhereThePersonStands()
    {
        var w = TestWorlds.Bare(17);
        var me = w.Agent(AgentId.Player);
        Assert.Equal(Sight.Visible(w, me.Tile, Body.Vision(me.Body)), Sight.InView(w, me));
        Assert.Same(Sight.InView(w, me), Sight.InView(w, me));
    }

    /// Vision is the eyes times consciousness: knocked out, a body has nothing in view, not even its own tile,
    /// and a wolf knocked out sees no distance at all.
    [Fact]
    public void AnUnconsciousBody_HasNothingInView()
    {
        var (w, tile) = CombatTests.Field(17);
        w.FixedWeather = Clear;
        var wolves = CombatTests.Group(w, Species.Wolf, 1, tile);
        CombatTests.Normalize(w, wolves);
        foreach (var id in new[] { AgentId.Player, wolves.Ids[0] })
            Body.SetCondition(w.Agent(id).Body, w.Agent(id).Body.Regions.SelectMany(r => r.Organs).Single(o => o.Name == "Brain"), 0);
        Assert.Empty(Sight.InView(w, w.Agent(AgentId.Player)));
        var wolf = w.Agent(wolves.Ids[0]);
        Assert.False(Noticing.Of(w, wolf).Sees(wolf.Tile));
    }

    /// A body barely awake sees only its own tile (a budget that rounds to none); out cold on that same tile it
    /// sees nothing, though the budget is none either way, and waking again it sees its tile once more.
    [Fact]
    public void FallingOutCold_OnTheSameTile_LeavesNothingInView_AndWakingSeesTheTileAgain()
    {
        var (w, _) = CombatTests.Field(17);
        w.FixedWeather = Clear;
        var me = w.Agent(AgentId.Player);
        var brain = me.Body.Regions.SelectMany(r => r.Organs).Single(o => o.Name == "Brain");
        Body.SetCondition(me.Body, brain, 0.03);
        Assert.Equal([me.Tile], Sight.InView(w, me));
        Body.SetCondition(me.Body, brain, 0);
        Assert.Empty(Sight.InView(w, me));
        Assert.False(Sight.InSight(w, me, me.Tile));
        Body.SetCondition(me.Body, brain, 0.03);
        Assert.Equal([me.Tile], Sight.InView(w, me));
    }

    /// Half awake, half the budget: the open ground's eleven tiles fall to six (5.5, rounded).
    [Fact]
    public void HalfConscious_SeesHalfAsFar()
    {
        var (w, _) = CombatTests.Field(17);
        w.FixedWeather = Clear;
        var me = w.Agent(AgentId.Player);
        Body.SetCondition(me.Body, me.Body.Regions.SelectMany(r => r.Organs).Single(o => o.Name == "Brain"), 0.5);
        Assert.Equal(Sight.Visible(w, me.Tile, 0.5), Sight.InView(w, me));
        Assert.True(Sight.InView(w, me).Count < Sight.Visible(w, me.Tile, 1).Count);
    }

    /// A fresh body has vision one, so on a fixed tile under a fixed sky its view is what whole eyes see,
    /// pinned as the person's tile count and a checksum of their coordinates, and a wolf on the same tile, in its hours, sees the same tiles.
    [Fact]
    public void AFreshPersonAndAFreshWolf_SeeAsFarAsWholeEyes()
    {
        var (w, tile) = CombatTests.Field(17);
        w.FixedWeather = Clear;
        var wolves = CombatTests.Group(w, Species.Wolf, 1, tile);
        CombatTests.Normalize(w, wolves);
        var view = Sight.InView(w, w.Agent(AgentId.Player));
        Assert.Equal((61, 274009L), (view.Count, view.Sum(t => t.X * 1000L + t.Y)));
        var wolf = w.Agent(wolves.Ids[0]);
        TestKit.ToActiveHours(w, Species.Wolf);
        var around = Enumerable.Range(-12, 25).SelectMany(dx => Enumerable.Range(-12, 25).Select(dy => new TileId(tile.X + dx, tile.Y + dy))).Where(Map.Of(w).InBounds);
        Assert.Equal(view.Order(), around.Where(Noticing.Of(w, wolf).Sees).Order());
    }

    [Fact]
    public void OverOpenGround_SightReachesElevenTiles()
    {
        var w = Plain();
        Assert.True(Sees(w, Centre, 11, 0));
        Assert.False(Sees(w, Centre, 12, 0));
        Assert.True(Sees(w, Centre, 7, 8));   // 10.6 tiles off
        Assert.False(Sees(w, Centre, 8, 8));  // 11.3
        Assert.True(Sees(w, Centre, 0, 0));
    }

    /// Forest (visibility 0.5) costs four tiles of budget for every tile of it crossed.
    [Fact]
    public void Forest_AbsorbsFourTimesTheBudget_AndIsSeenItself()
    {
        var w = Plain(shape: (t, _, _) => { for (int x = 16; x < 40; x++) t[x, 15] = Terrain.Forest; });
        Assert.True(Sees(w, Centre, 1, 0));
        Assert.True(Sees(w, Centre, 3, 0));  // half a plain tile and two of forest: 8.5 of 11
        Assert.False(Sees(w, Centre, 4, 0)); // a third forest tile: 12.5
    }

    [Fact]
    public void AMountain_IsSeen_ButHidesWhatIsBehindIt()
    {
        var w = Plain(shape: (t, _, _) => t[17, 15] = Terrain.Mountain);
        Assert.True(Sees(w, Centre, 2, 0));
        Assert.False(Sees(w, Centre, 3, 0));
        Assert.True(Sees(w, Centre, 3, 1)); // off the line behind it
    }

    /// A diagonal does not slip through the seam between two opaque tiles.
    [Fact]
    public void ADiagonal_CannotPeekBetweenTwoMountains()
    {
        var w = Plain(shape: (t, _, _) => { t[16, 15] = Terrain.Mountain; t[15, 16] = Terrain.Mountain; });
        Assert.False(Sees(w, Centre, 2, 2));
        Assert.True(Sees(w, Centre, -2, -2));
    }

    /// Hills (visibility 1.5) give a vantage: (1.5 - 1.3) x 20 = 4 more tiles; an overlook up to 8 more.
    [Fact]
    public void FromTheHills_SightReachesFarther()
    {
        var w = Plain(shape: (t, _, _) => t[15, 15] = Terrain.Hills);
        Assert.Equal(15, Sight.RangeTiles(Map.Of(w), Centre));
        Assert.True(Sees(w, Centre, 15, 0));
        Assert.False(Sees(w, Centre, 16, 0));
        Assert.Equal(19, Sight.VantageRangeTiles(1.8)); // capped at 8 more
        Assert.Equal(11, Sight.VantageRangeTiles(1.2));
    }

    [Fact]
    public void Weather_AndBadEyes_CutTheBudget()
    {
        var blizzard = Plain(sky: Clear with { Rolled = WeatherCondition.Blizzard, TemperatureC = -15 });
        Assert.Equal(0.3, Weather.At(blizzard, 0).VisibilityFactor);
        Assert.True(Sees(blizzard, Centre, 3, 0));  // 11 x 0.3 = 3.3
        Assert.False(Sees(blizzard, Centre, 4, 0));

        var w = Plain();
        Assert.True(Sees(w, Centre, 6, 0, sight: 0.5));   // round(5.5) = 6
        Assert.False(Sees(w, Centre, 7, 0, sight: 0.5));
        Assert.Empty(Sight.Visible(w, Centre, vision: 0)); // blind or out cold: not even the tile underfoot
    }

    /// From outside, a cave's floor is hidden; inside, sight has six tiles of budget along its own floor, and the floor is
    /// dark at noon, so past the next tile it takes a flame to show it.
    [Fact]
    public void ACaveFloor_IsHiddenFromOutside_AndSightInsideIsShort()
    {
        var w = Plain(shape: (t, c, ids) =>
        {
            for (int x = 16; x <= 25; x++) { t[x, 15] = Terrain.Rock; c[x, 15] = x == 16 ? Cave.Entrance : Cave.Floor; ids[x, 15] = 3; }
        });
        Assert.True(Sees(w, Centre, 1, 0));  // the mouth
        Assert.False(Sees(w, Centre, 2, 0)); // the floor beyond it
        var inside = new TileId(18, 15);
        Assert.Equal(6, Sight.RangeTiles(Map.Of(w), inside));
        Assert.True(Sees(w, inside, 1, 0));
        Assert.False(Sees(w, inside, 2, 0));
        foreach (int x in new[] { 21, 22 })
            w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = new(x, 15), BurningKg = { [Resource.BirchBranch] = 5 } };
        // A cave floor's visibility is 0.7: about two tiles of budget a tile, so six reach three tiles on.
        Assert.True(Sees(w, inside, 3, 0));
        Assert.False(Sees(w, inside, 4, 0));
        Assert.False(Sees(w, inside, 0, 1)); // out through the rock
        Assert.True(Sees(w, new TileId(16, 15), 1, 0)); // from its mouth, in
    }

    [Fact]
    public void Visible_IsInAFixedOrder_WithNoRepeats()
    {
        var w = Plain();
        var seen = Sight.Visible(w, Centre);
        Assert.Equal(seen, Sight.Visible(w, Centre));
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.Equal(seen.OrderBy(t => t.X).ThenBy(t => t.Y), seen);
    }
}
