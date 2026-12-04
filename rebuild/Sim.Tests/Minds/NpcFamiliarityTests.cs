using Survival;
using Survival.Tests.Verification;

/// A person familiar with another keeps that one's camp as its own while it is safe to (#674): the companion lives from
/// the player's camp, its fire and its pile, instead of carrying the pile off to a fire of its own.
public class NpcFamiliarityTests
{
    static readonly Resource[] StartingFirewood = [.. Content.Tables.StartingCamp.Keys];

    static NpcMind MindOf(Agent a) => (NpcMind)a.Mind;

    /// The first day of a run: the companion's camp stays the player's, every fire is lit there, and it never walks off with firewood
    /// taken from the camp's pile that it has not put back or burned there. Firewood it chops elsewhere is its own to carry.
    [Theory]
    [Trait("Category", TestCategories.LongRun)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(3)]
    [InlineData(21)]
    [InlineData(4)]
    public void ACompanion_KeepsThePlayersCamp_AndItsFirewood_ThroughDayOne(int seed)
    {
        var w = World.Start(seed);
        var camp = Map.Of(w).Camp;
        var companion = Assert.Single(w.Agents.Values, a => a.Mind is NpcMind);
        double takenFromCampKg = 0;
        for (int m = 0; m < 24 * 60 && Sim.IsAlive(companion); m++)
        {
            foreach (var e in Sim.Advance(w, 1))
            {
                if (e is FireLit lit) Assert.Equal(camp, lit.Tile);
                if (e.Tile != camp) continue;
                if (e is PickedUp up && up.Who == companion.Id && StartingFirewood.Contains(up.Resource)) takenFromCampKg += up.Kg;
                if (e is PutOnPile down && down.Who == companion.Id && StartingFirewood.Contains(down.Resource)) takenFromCampKg = Math.Max(0, takenFromCampKg - down.Kg);
                if (e is FuelAdded fed && fed.By == companion.Id && StartingFirewood.Contains(fed.Fuel)) takenFromCampKg = Math.Max(0, takenFromCampKg - fed.Kg);
            }
            Assert.True(MindOf(companion).Camp == camp, $"minute {w.Minute}: the companion's camp is {MindOf(companion).Camp}, not the player's {camp}");
            Assert.True(companion.Tile == camp || takenFromCampKg < 0.01, $"minute {w.Minute}: away at {companion.Tile} with {takenFromCampKg:F1} kg of the camp's firewood");
        }
    }

    /// The same day one with its familiarity set low: it weighs the sites as any person does, and moves its camp. Seed 21's
    /// start camp is one a stranger leaves on day one; a familiar companion keeps it (above).
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ACompanion_OfLowFamiliarity_MovesCampAsAnyoneWould()
    {
        var w = World.Start(21);
        var camp = Map.Of(w).Camp;
        var companion = Assert.Single(w.Agents.Values, a => a.Mind is NpcMind);
        MindOf(companion).Familiar[AgentId.Player] = 0.1;
        for (int m = 0; m < 1440 && MindOf(companion).Camp == camp; m++) Sim.Advance(w, 1);
        Assert.NotEqual(camp, MindOf(companion).Camp);
    }

    /// Familiar with the player, but chilled and standing on a stand of trees well off from camp, deep in the cold, with the
    /// player's camp bare and nothing else to burn near it: it could not carry fuel there and live, so it makes its
    /// camp where it stands.
    [Fact]
    public void ACompanion_PicksAnotherSite_WhenThePlayersCampHasNoFuelWithinReach()
    {
        var w = ConservationWorlds.Bare(-35);
        var camp = Map.Of(w).Camp;
        var stand = NearestTreedTile(w, camp, minTiles: 8);
        var companion = w.Agent(Npc.Spawn(w, stand, camp));
        MindOf(companion).Familiar[AgentId.Player] = 0.8;
        TestKit.ClearResources(Items.PileAt(w, camp));
        var pools = w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (new TileId(camp.X + dx, camp.Y + dy) is var t && t != stand && Map.Of(w).InBounds(t)) pools[t] = [];
        companion.Body.CoreTempF = 96.5;
        Memories.Observe(w, companion);
        Npc.Decide(w, companion, []);
        Assert.Equal(Stat.Warmth, MindOf(companion).LastDecision?.Serves);
        Assert.Equal(stand, MindOf(companion).Camp);
    }

    /// A tile at least minTiles from camp, walkable, with trees, the nearest such.
    static TileId NearestTreedTile(World w, TileId camp, int minTiles)
    {
        var map = Map.Of(w);
        return Enumerable.Range(-10, 21).SelectMany(dx => Enumerable.Range(-10, 21).Select(dy => new TileId(camp.X + dx, camp.Y + dy)))
            .Where(t => map.InBounds(t) && MapGen.Manhattan(t, camp) >= minTiles && map.TerrainAt(t).IsPassable() && Pools.HasStandingTrees(w, t))
            .OrderBy(t => MapGen.Manhattan(t, camp)).ThenBy(t => t).First();
    }
}
