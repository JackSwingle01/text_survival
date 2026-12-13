using Survival;
using static TestKit;

/// The frontier is the edge of what a person has seen, by their own memory; the next one is the nearest by the walk whose
/// walk there and back to camp still fits in the time left.
public class FrontierTests
{
    /// A person standing east of camp who has seen every tile within 8 of it but two: one 5 east and 3 south, one a tile east.
    static (World World, Agent Person, TileId Camp) KnowingAroundCamp(int standingEast)
    {
        var (w, person) = NpcStockTests.Met();
        var camp = Map.Of(w).Camp;
        var memory = Memory.Of(person);
        memory.Explored = new GroundMemory(Map.Of(w).Width, Map.Of(w).Height);
        for (int dx = -8; dx <= 8; dx++)
            for (int dy = -8; dy <= 8; dy++)
                if (new TileId(camp.X + dx, camp.Y + dy) is var t && Map.Of(w).InBounds(t) && t != Off(camp, 5, 3) && t != Off(camp, 1, 0))
                    memory.Explored.Remember(t, default, w.Minute);
        (memory.Places.GetValueOrDefault(camp) ?? (memory.Places[camp] = new TileMemory())).VisitedMinute = w.Minute;
        person.Tile = Off(camp, standingEast, 0);
        return (w, person, camp);
    }

    static TileId Off(TileId t, int dx, int dy) => new(t.X + dx, t.Y + dy);

    static TileId? Next(World w, Agent person, TileId camp, double minutesLeft) =>
        Frontier.Next(w, MindOf(person).Memory, person.Tile, Trip.Routes(w, person.Id), Trip.Routes(w, person.Id, into: camp), minutesLeft);

    static double RoundTrip(World w, Agent person, TileId camp, TileId t) =>
        Trip.Routes(w, person.Id).MinutesTo(t) + Trip.Routes(w, person.Id, into: camp).MinutesTo(t);

    [Fact]
    public void TheNextFrontier_IsTheNearestTileBesideGroundNeverSeen()
    {
        var (w, person, camp) = KnowingAroundCamp(standingEast: 5);
        var near = Off(camp, 5, 2);
        Assert.True(Frontier.Is(w, MindOf(person).Memory, near));
        Assert.False(Frontier.Is(w, MindOf(person).Memory, Off(camp, 5, 1)));

        Assert.Equal(near, Next(w, person, camp, double.PositiveInfinity));
    }

    /// Standing 5 east: the tile beside the hole 3 south is nearer, but the one beside the hole a tile east of camp is the
    /// nearer walk there and back.
    [Fact]
    public void AFrontierTile_CountsOnlyIfThereIsTimeToWalkThereAndBackToCamp()
    {
        var (w, person, camp) = KnowingAroundCamp(standingEast: 5);
        var (near, homeward) = (Off(camp, 5, 2), Off(camp, 2, 0));
        double nearTrip = RoundTrip(w, person, camp, near), homewardTrip = RoundTrip(w, person, camp, homeward);
        Assert.True(homewardTrip < nearTrip, $"there and back: {homeward} {homewardTrip}, {near} {nearTrip}");

        Assert.Equal(homeward, Next(w, person, camp, (homewardTrip + nearTrip) / 2));
        Assert.Null(Next(w, person, camp, homewardTrip - 1));
    }

    /// Judged by memory alone: a tile stood on is no frontier, nor one whose neighbours it has all seen, whatever the world holds.
    [Fact]
    public void ATileStoodOn_IsNoFrontier()
    {
        var (w, person, camp) = KnowingAroundCamp(standingEast: 5);
        var near = Off(camp, 5, 2);
        Memory.Of(person).Places[near] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute };

        Assert.False(Frontier.Is(w, MindOf(person).Memory, near));
        Assert.NotEqual(near, Next(w, person, camp, double.PositiveInfinity));
    }

    /// A leg's end with no way from it into camp is passed over for the next nearest, however much time is left.
    [Fact]
    public void AFrontierTile_WithNoWayHomeFromIt_IsPassedOver()
    {
        var (w, person, camp) = KnowingAroundCamp(standingEast: 5);
        var near = Off(camp, 5, 2);
        var routes = Trip.Routes(w, person.Id);
        var next = Frontier.Next(w, MindOf(person).Memory, person.Tile, routes, Trip.Routes(w, person.Id, into: camp, refused: t => t == near),
            double.PositiveInfinity);

        Assert.NotNull(next);
        Assert.NotEqual(near, next);
        Assert.True(routes.MinutesTo(near) <= routes.MinutesTo(next!.Value));
    }
}
