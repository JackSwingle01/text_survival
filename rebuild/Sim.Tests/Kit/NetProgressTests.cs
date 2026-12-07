using Survival;
using Xunit;

/// NetProgress, the long runs' "nothing gets stuck" measure, read off a real world: a wolf is put on
/// the tiles a path names, one minute at a time, wanting to move as the test sets it.
public class NetProgressTests
{
    static (World W, Agent Wolf, TileId Start) OneWolf()
    {
        var w = TestWorlds.Bare(1);
        var m = Map.Of(w);
        var start = new TileId(m.Width / 2, m.Height / 2);
        return (w, w.Agent(Agents.Spawn(w, Species.Wolf, start)), start);
    }

    /// Walks the wolf where tileAt says each minute, wanting to move (running from where it stands) unless told
    /// it is still, and reads the measure every minute.
    static NetProgress Walk(Agent wolf, World w, int minutes, Func<int, TileId> tileAt, bool wanting = true, int radiusTiles = 1)
    {
        var progress = new NetProgress(radiusTiles);
        for (int minute = 0; minute < minutes; minute++)
        {
            wolf.Tile = tileAt(minute);
            if (wanting && Fauna.MindOf(wolf).Plan == null) Fauna.MindOf(wolf).FleeFrom = wolf.Tile;
            progress.Sample(w);
        }
        return progress;
    }

    /// The pack that failed #94's long run: it turned back every ten minutes between two tiles, a cycle
    /// that fits the hour, so a look once an hour always saw it on the same tile, and a look for a new
    /// tile reset nothing either way. Net progress over the minutes sees it go nowhere for days.
    [Fact]
    public void ABounceBetweenTwoTiles_OnACycleThatFitsTheHour_IsStuck()
    {
        var (w, wolf, a) = OneWolf();
        var b = Map.Step(a, Direction.North);
        TileId Bounce(int minute) => minute / 10 % 2 == 0 ? a : b;
        Assert.All(Enumerable.Range(0, 3 * 24).Select(hour => Bounce(hour * 60)), t => Assert.Equal(a, t)); // what the hourly look saw
        var progress = Walk(wolf, w, 3 * 1440, Bounce);
        Assert.Equal(3 * 1440, progress.Worst.Minutes);
        Assert.Contains(wolf.Id.ToString(), progress.Worst.Who);
    }

    [Fact]
    public void AnAnimalWalkingOn_IsNotStuck()
    {
        var (w, wolf, start) = OneWolf();
        // A tile east every half hour, then back the same way: always getting somewhere new.
        TileId Line(int minute) { int leg = minute / 30 % 40; return new TileId(start.X + (leg < 20 ? leg : 40 - leg), start.Y); }
        Assert.True(Walk(wolf, w, 3 * 1440, Line).Worst.Minutes <= 60);
    }

    /// A wider radius catches a wider bounce: tiles two apart get nowhere within two tiles.
    [Fact]
    public void ABounceTwoTilesWide_IsStuckWithinTwoTiles_ButNotOne()
    {
        var (w, wolf, a) = OneWolf();
        var c = Map.Step(Map.Step(a, Direction.North), Direction.North);
        TileId Bounce(int minute) => minute / 10 % 2 == 0 ? a : c;
        Assert.Equal(1440, Walk(wolf, w, 1440, Bounce, radiusTiles: 2).Worst.Minutes);
        Assert.True(Walk(wolf, w, 1440, Bounce, radiusTiles: 1).Worst.Minutes <= 10);
    }

    /// Grazing where it stands is not wanting to move: a herd on good pasture with water beside it keeps to
    /// one patch for days (the caribou of seeds 5 and 17's long runs, fed and watered, #178 and #181).
    [Fact]
    public void AnAnimalGrazingWhereItStands_IsNotCounted()
    {
        var (w, wolf, a) = OneWolf();
        (Fauna.MindOf(wolf).Plan, Fauna.MindOf(wolf).Steps) = (new Plan(Stat.Food, Priority.Need, w.Minute), [new PlanStep(StepVerb.Eat, a)]);
        Assert.Equal(0, Walk(wolf, w, 1440, _ => a, wanting: false).Worst.Minutes);
    }

    /// Grazing with a way planned and getting nowhere along it is stuck, as running is.
    [Fact]
    public void AnAnimalGrazingWithAWayAhead_ThatGetsNowhere_IsStuck()
    {
        var (w, wolf, a) = OneWolf();
        var there = Map.Step(Map.Step(a, Direction.North), Direction.North);
        (Fauna.MindOf(wolf).Plan, Fauna.MindOf(wolf).Steps, Fauna.MindOf(wolf).Route) = (new Plan(Stat.Food, Priority.Need, w.Minute), [new PlanStep(StepVerb.Eat, there)], [Map.Step(a, Direction.North), there]);
        Assert.Equal(1440, Walk(wolf, w, 1440, _ => a, wanting: false).Worst.Minutes);
    }

    /// Lying up is not wanting to move: a pack resting at a kill for a fortnight is not stuck.
    [Fact]
    public void AnAnimalResting_IsNotCounted()
    {
        var (w, wolf, a) = OneWolf();
        Assert.Equal(0, Walk(wolf, w, 1440, _ => a, wanting: false).Worst.Minutes);
    }
}
