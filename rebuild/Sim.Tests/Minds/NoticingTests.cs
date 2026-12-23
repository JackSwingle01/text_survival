namespace Survival.Tests;

/// Noticing (decision 2026-12-04 "Noticing starts at map scale"): whether a watcher, animal or person, notices an
/// agent or a food source from where it stands now. Sight and smell each reach; what the watcher is doing scales
/// both, and a target's stealth shortens sight's reach to it.
public class NoticingTests
{
    /// Clear and calm: open ground's eleven tiles of sight, scent as far in every direction.
    internal static readonly WeatherSample Clear = new(0, WeatherCondition.Clear, -5, 0, 0, 0.1, WindDirection.North);

    internal static readonly TileId Centre = new(20, 20);

    internal static TileId East(int tiles) => new(Centre.X + tiles, Centre.Y);

    /// Open plain, nothing growing, at 09:00 (world minute 0): the day's hours, when caribou are about. Under a clear sky
    /// unless another is given; shape changes its ground.
    internal static World Plain(WeatherSample? sky = null, Action<Terrain[,]>? shape = null)
    {
        const int size = 41;
        var terrain = new Terrain[size, size];
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++) terrain[x, y] = Terrain.Plain;
        shape?.Invoke(terrain);
        var map = new GeneratedMap(size, size, terrain, new Cave[size, size], new int?[size, size], [], [], new(0, 0),
            new() { [new(size - 1, 0)] = 5 });
        var w = new World { Seed = 1, GeneratedMap = map, FixedWeather = sky ?? Clear, PoolCache = [] };
        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++) w.PoolCache[new TileId(x, y)] = [];
        return w;
    }

    internal static Agent Person(World w, TileId at) => w.Agent(Npc.Spawn(w, at));

    /// An alert caribou sees a wolf (stealth 1.2) out to 11 / 1.2 = 9.2 tiles; lying up, 0.6 of that (5.5 tiles), and
    /// a wolf six tiles off is just past it. The wolf's own scent reaches it no more than three tiles.
    [Theory]
    [InlineData(false, 6, true)]
    [InlineData(true, 6, false)]
    [InlineData(true, 5, true)]
    public void ALyingUpAnimal_MissesAPredator_JustPastItsCutReach_ThatAnAlertOneNotices(bool lyingUp, int tiles, bool notices)
    {
        var w = Plain();
        var caribou = PlannerTests.Animal(w, Species.Caribou, Centre);
        Assert.True(Fauna.ActiveNow(w, Species.Caribou));
        if (lyingUp) caribou.Mind.Choice = new Rest(caribou.Id);
        var wolf = PlannerTests.Animal(w, Species.Wolf, East(tiles));
        Assert.Equal(notices, Noticing.Of(w, caribou).Notices(wolf));
    }

    /// Fleeing, it watches harder (x1.3): a wolf eleven tiles off, past the alert 9.2, is within its 11.9.
    [Fact]
    public void AFleeingAnimal_NoticesFartherThanAnAlertOne()
    {
        var w = Plain();
        var caribou = PlannerTests.Animal(w, Species.Caribou, Centre);
        var wolf = PlannerTests.Animal(w, Species.Wolf, East(11));
        Assert.False(Noticing.Of(w, caribou).Notices(wolf));
        TestKit.SetFleeing(w, caribou, wolf);
        Assert.True(Noticing.Of(w, caribou).Notices(wolf));
    }

    /// A sabre-tooth (stealth 1.3) is seen only to 11 / 1.3 = 8.5 tiles by a person who would see a caribou (stealth 1)
    /// out to eleven: at nine tiles the caribou is noticed and the cat is not, at eight both are.
    [Theory]
    [InlineData(9, false)]
    [InlineData(8, true)]
    public void APerson_DoesNotSeeAStealthyAnimal_JustPastTheirReachCutByItsStealth(int tiles, bool seen)
    {
        var w = Plain();
        var me = Person(w, Centre);
        var cat = PlannerTests.Animal(w, Species.SaberTooth, East(tiles));
        var caribou = PlannerTests.Animal(w, Species.Caribou, new TileId(Centre.X - tiles, Centre.Y));
        Assert.Equal(1.3, SpeciesTable.Of(Species.SaberTooth).StealthFactor);
        var noticing = Noticing.Of(w, me);
        Assert.True(noticing.Notices(caribou));
        Assert.Equal(seen, noticing.Notices(cat));
    }

    /// Blind, a person sees nothing, not even their own tile, but their nose (0.3) still finds a wolf standing on it;
    /// one tile off, the wolf's scent (about 0.5) does not reach a nose that weak.
    [Fact]
    public void APerson_NoticesAnAgentOnTheirOwnTile_ByScent()
    {
        var w = Plain();
        var me = Person(w, Centre);
        foreach (var eye in me.Body.Regions.SelectMany(r => r.Organs).Where(o => o.Name.EndsWith("Eye")).ToList())
            Body.SetCondition(me.Body, eye, 0);
        Assert.Equal(0, Body.Vision(me.Body));
        var here = PlannerTests.Animal(w, Species.Wolf, Centre);
        var near = PlannerTests.Animal(w, Species.Caribou, East(1));
        var noticing = Noticing.Of(w, me);
        Assert.False(noticing.Sees(Centre));
        Assert.True(noticing.Notices(here));
        Assert.False(noticing.Notices(near));
    }

    /// Asleep, a person notices nothing, not what is on their own tile.
    [Fact]
    public void ASleepingPerson_NoticesNothing()
    {
        var w = Plain();
        var me = Person(w, Centre);
        var wolf = PlannerTests.Animal(w, Species.Wolf, Centre);
        Assert.True(Noticing.Of(w, me).Notices(wolf));
        me.Doing = new Doing { Plain = new Sleep(me.Id), MinutesLeft = 60 };
        Assert.False(Noticing.Of(w, me).Notices(wolf));
        Assert.Empty(Noticing.Of(w, me).Groups());
    }

    /// Blind, an animal sees nothing, the tile it stands on included, as a blind person sees nothing; its nose still
    /// finds a person standing on it.
    [Fact]
    public void ABlindAnimal_SeesNotEvenItsOwnTile_ButSmellsWhoIsOnIt()
    {
        var w = Plain();
        var wolf = PlannerTests.Animal(w, Species.Wolf, Centre);
        foreach (var eye in wolf.Body.Regions.SelectMany(r => r.Organs).Where(o => o.Name.EndsWith("Eye")).ToList())
            Body.SetCondition(wolf.Body, eye, 0);
        var person = Person(w, Centre);
        var noticing = Noticing.Of(w, wolf);
        Assert.False(noticing.Sees(Centre));
        Assert.True(noticing.Notices(person));
    }

    /// An animal with a person's perception, in its active hours, sees what a person on its tile sees, out to the
    /// diagonals: a tile three across and two down is 3.6 tiles off in a straight line though five steps.
    [Fact]
    public void AnAnimal_SeesWhatAPersonOnItsTileSees()
    {
        var w = Plain();
        var caribou = PlannerTests.Animal(w, Species.Caribou, Centre);
        var me = Person(w, Centre);
        Assert.Equal(1, SpeciesTable.Of(Species.Caribou).PerceptionFactor);
        var noticing = Noticing.Of(w, caribou);
        for (int dx = -12; dx <= 12; dx++)
            for (int dy = -12; dy <= 12; dy++)
            {
                var t = new TileId(Centre.X + dx, Centre.Y + dy);
                Assert.Equal(Sight.InSight(w, me, t), noticing.Sees(t));
            }
    }

    /// Where a herd is noticed every member is, and the scan finds each: ten caribou on one tile past sight are
    /// smelled as one herd, downwind, by a wolf.
    [Fact]
    public void TheScan_FindsEveryMemberOfANoticedHerd()
    {
        var w = Plain();
        w.FixedWeather = Clear with { WindLevel = 0.3, Heading = WindDirection.East };
        var wolf = PlannerTests.Animal(w, Species.Wolf, new TileId(4, Centre.Y));
        var herd = Enumerable.Range(0, 10).Select(_ => PlannerTests.Animal(w, Species.Caribou, East(0))).ToList();
        var found = Noticing.Of(w, wolf).Groups().SelectMany(g => g).Where(a => a.Species == Species.Caribou).ToList();
        Assert.Equal(herd.Select(a => a.Id), found.Select(a => a.Id));
    }
}
