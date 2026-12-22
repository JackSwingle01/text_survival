using Survival;
using Survival.Tests.Verification;

/// A person who thinks well of another keeps that one's camp as its own (#674, #748): the companion lives from the player's
/// camp, its fire and its pile, instead of carrying the pile off to a fire of its own.
public class NpcOpinionTests
{
    static readonly Resource[] Firewood = [Resource.PineFirewood, Resource.BirchFirewood, Resource.OakFirewood];

    static Mind MindOf(Agent a) => a.Mind;

    /// The first day of a run: the companion's camp stays the player's, every fire is lit there but one to cook on, and it never walks off with firewood
    /// taken from the camp's pile that it has not put back or burned there. Firewood it chops elsewhere is its own to carry.
    [Theory]
    [Trait("Category", TestCategories.LongRun)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(4)]
    public void ACompanion_KeepsThePlayersCamp_AndItsFirewood_ThroughDayOne(int seed)
    {
        var w = World.Start(seed);
        var camp = Map.Of(w).Camp;
        var companion = Assert.Single(w.Agents.Values, a => TestKit.IsNpc(a));
        double takenFromCampKg = 0;
        var litWhileHeld = new HashSet<TileId>(); // kept going there after the threat has gone
        for (int m = 0; m < 24 * 60 && Sim.IsAlive(companion); m++)
        {
            foreach (var e in Sim.Advance(w, 1))
            {
                if (e is FireLit lit)
                {
                    if (CampHeld(companion, camp)) litWhileHeld.Add(lit.Tile);
                    Assert.True(lit.Tile == camp || MindOf(companion).Plan?.Goal == Goal.Food || litWhileHeld.Contains(lit.Tile),
                        $"minute {w.Minute}: a fire lit at {lit.Tile}, off camp, on no food plan, the camp free of threats");
                }
                if (e.Tile != camp) continue;
                if (e is PickedUp up && up.Who == companion.Id && Firewood.Contains(up.Resource)) takenFromCampKg += up.Kg;
                if (e is PutOnPile down && down.Who == companion.Id && Firewood.Contains(down.Resource)) takenFromCampKg = Math.Max(0, takenFromCampKg - down.Kg);
                if (e is FuelAdded fed && fed.By == companion.Id && Firewood.Contains(fed.Fuel)) takenFromCampKg = Math.Max(0, takenFromCampKg - fed.Kg);
            }
            Assert.True(MindOf(companion).Camp == camp, $"minute {w.Minute}: the companion's camp is {MindOf(companion).Camp}, not the player's {camp}");
            Assert.True(companion.Tile == camp || takenFromCampKg < 0.01, $"minute {w.Minute}: away at {companion.Tile} with {takenFromCampKg:F1} kg of the camp's firewood");
        }
    }

    /// A threat it knows of on its camp keeps it from home for the night: a fire where it is then makes no camp of it.
    static bool CampHeld(Agent companion, TileId camp) => Memory.Of(companion).Threats().Any(t => t.Tile == camp);
}
