namespace Survival.Tests;

/// A crossing lives its minutes on each tile in turn: the exit segment's on the tile left, the entry's and any
/// edge's on the tile walked into, while the agent stands on the tile left until it arrives.
public class CrossingExposureTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly GeneratedMap Seed17 = TestWorlds.Map(17);
    static readonly WeatherSample Calm = new(0, WeatherCondition.Cloudy, 5, 0, 0, 1, WindDirection.North);

    static World At(TileId tile)
    {
        var world = new World { Seed = 17, GeneratedMap = Seed17, FixedWeather = Calm };
        world.Agents[P] = new Agent { Id = P, Tile = tile };
        return world;
    }

    static bool Open(TileId t) => Seed17.TerrainAt(t).IsPassable() && Seed17.CaveAt(t) == Cave.None && Seed17.StageAt(t) == null && t != Seed17.Camp && !Seed17.BesideRiver(t);

    /// The first open tile that from picks with an open neighbour that to picks, the way between them unblocked.
    static (TileId From, Direction Dir) Pair(Func<TileId, bool> from, Func<TileId, TileId, bool> to)
    {
        for (int y = 1; y < Seed17.Height - 1; y++)
            for (int x = 1; x < Seed17.Width - 1; x++)
            {
                var a = new TileId(x, y);
                if (!Open(a) || !from(a)) continue;
                foreach (var d in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
                {
                    var b = Map.Step(a, d);
                    if (Open(b) && Map.Blocked(Seed17, a, b) == null && to(a, b)) return (a, d);
                }
            }
        throw new InvalidOperationException("no such pair on seed 17");
    }

    static void Flood(World world, TileId tile, double waterM)
    {
        var sub = Ground.Substrate(Seed17, tile);
        var s = Ground.Baseline(sub, 0);
        new Ground.Column(s, sub).AddWater(waterM);
        Ground.SetClassState(world, tile, s);
    }

    static double Wet(World world) => Effects.Severity(world.Agent(P).Body, EffectKind.Wet);

    [Fact]
    public void WalkingIntoAFloodedMarsh_WetsTheBodyDuringTheEntryMinutes()
    {
        var (from, dir) = Pair(t => Seed17.TerrainAt(t) == Terrain.Forest, (a, b) => Seed17.TerrainAt(b) == Terrain.Marsh && Seed17.EdgeBetween(a, b) == null);
        var world = At(from);
        Flood(world, Map.Step(from, dir), 0.3);
        var walk = new Travel(P, dir);
        int minutes = Trip.MinutesNow(world, world.Agent(P), from, Map.Step(from, dir));

        var wet = new List<double>();
        for (int i = 0; i < minutes; i++)
        {
            Sim.Step(world, walk, 1);
            wet.Add(Wet(world));
        }

        Assert.Equal(Map.Step(from, dir), world.Agent(P).Tile);
        // The exit's minutes are on the dry forest; the entry's wade the marsh, up to as far as standing water reaches.
        int exit = wet.FindIndex(w => w > 0);
        string seen = string.Join(", ", wet.Select(w => w.ToString("F3")));
        Assert.True(exit > 0 && wet[exit + 1] > wet[exit], seen);
        // Today's crossing lived every minute in the forest and arrived dry.
        Assert.True(wet[^1] > 0.25, $"arrived at {wet[^1]:F3} Wet: {seen}");
    }

    /// Seed 17's open ground has no 3-minute exit beside an 8-minute entry; a 4-minute exit beside a 7-minute
    /// entry is the nearest, with no ground to slow either and nothing rounded away.
    [Fact]
    public void AFourMinuteExitAndASevenMinuteEntry_ReadTheOriginForFourMinutesAndTheDestinationForSeven()
    {
        var world = At(Seed17.Camp);
        var body = world.Agent(P).Body;
        double speed = SpeciesTable.WalkingSpeed(Species.Human, body);
        var (from, dir) = Pair(a => Traversal.SegmentMinutes(Seed17, a, speed, Calm) == 4,
            (a, b) => Traversal.SegmentMinutes(Seed17, b, speed, Calm) == 7 && Traversal.CrossingMinutes(world, body, a, b, Calm) == 11);
        world.Agent(P).Tile = from;
        var to = Map.Step(from, dir);
        var walk = new Travel(P, dir);

        // Each minute the body lives before the step walks it, so it reads the tile as the step finds it.
        var read = new List<TileId>();
        while (world.Agent(P).Tile == from)
        {
            read.Add(Sim.ExposedTile(world, world.Agent(P), walk));
            Sim.Step(world, walk, 1);
        }

        Assert.Equal([.. Enumerable.Repeat(from, 4), .. Enumerable.Repeat(to, 7)], read);
    }

    [Fact]
    public void AbandoningACrossingPastItsExit_LeavesTheAgentOnTheOrigin_ExposedThere()
    {
        var (from, dir) = Pair(t => Seed17.TerrainAt(t) == Terrain.Forest, (a, b) => Seed17.TerrainAt(b) == Terrain.Marsh && Seed17.EdgeBetween(a, b) == null);
        var world = At(from);
        var agent = world.Agent(P);
        var walk = new Travel(P, dir);
        int minutes = Trip.MinutesNow(world, agent, from, Map.Step(from, dir));
        Sim.Step(world, walk, minutes - 1);
        Assert.Equal(Map.Step(from, dir), Sim.ExposedTile(world, agent, walk));

        Sim.Step(world, new Wait(P), 1);
        Assert.Null(agent.Crossing);
        Assert.Equal(from, agent.Tile);
        Assert.Equal(from, Sim.ExposedTile(world, agent, new Wait(P)));
    }

}
