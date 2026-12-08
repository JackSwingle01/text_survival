using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// NPC people hunt small game (#696; spec 2026-12-04-small-game-and-snares, "The forecast and the planners"): the food
/// plan weighs a hunt beside forage, piles and carcasses through the small-game forecast, and the hunt is the player's
/// verb, drawing down the tile's one stock.
public class NpcSmallGameTests
{
    const int NoForageTiles = 15;

    /// An NPC hungry at Need on a plain marsh tile (its camp) at dawn, carrying a spear and water, with no forage for
    /// miles: what small game the marsh holds is its only food. A fire burning and wood for the night, so nothing else is wanted.
    static (World World, Agent Npc, TileId Marsh) HungryOnTheMarsh()
    {
        var w = ConservationWorlds.Bare(20);
        w.Agents.Remove(AgentId.Player);
        var m = Map.Of(w);
        var marsh = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && m.TerrainAt(t) == Terrain.Marsh);
        var npc = w.Agent(Npc.Spawn(w, marsh, marsh));
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("wooden_spear"));
        TestKit.Give(pack, Resource.Water, 2);
        var pit = new FireState { Tile = marsh, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 1);
        Fire.IgniteAll(pit);
        Fire.AddFuel(pit, Resource.PineBranch, 3);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        TestKit.Give(Items.PileAt(w, marsh), Resource.PineBranch, 40);
        w.PoolCache = [];
        for (int dx = -NoForageTiles; dx <= NoForageTiles; dx++)
            for (int dy = -NoForageTiles; dy <= NoForageTiles; dy++)
                if (m.InBounds(new TileId(marsh.X + dx, marsh.Y + dy))) w.PoolCache[new TileId(marsh.X + dx, marsh.Y + dy)] = [];
        while (!Weather.IsTwilight(w.Minute) || Work.TooDarkToWork(w, npc)) w.Minute += 10;
        npc.Body.CaloriesKcal = 0;
        return (w, npc, marsh);
    }

    /// With nothing else to eat for miles it plans a hunt, here or on richer ground nearby, rather than exploring. Leaving
    /// camp for ground nearby, it may first set down what its trip kit leaves behind.
    [Fact]
    public void HungryWithNoForage_ItPlansToHuntSmallGame()
    {
        var (w, npc, marsh) = HungryOnTheMarsh();
        var (act, _) = Minds.Decide(w, npc, []);
        var plan = MindOf(npc).Plan;
        Assert.Equal(Stat.Food, plan?.Stat);
        Assert.True(TargetOf(npc) is TileId at && Math.Max(Math.Abs(at.X - marsh.X), Math.Abs(at.Y - marsh.Y)) <= NoForageTiles, $"{plan}");
        Assert.True(TargetOf(npc) == marsh ? act == new HuntSmallGame(npc.Id) : act is Travel or PutDown, $"{act} for {plan}");
    }

    /// Food on the camp pile pays far better than a hunt: it takes that.
    [Fact]
    public void FoodOnThePileHere_ComesBeforeAHunt()
    {
        var (w, npc, marsh) = HungryOnTheMarsh();
        TestKit.Give(Items.PileAt(w, marsh), Resource.Berries, 3);
        var (act, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Resource.Berries, Assert.IsType<PickUp>(act).Resource);
    }

    /// Lived on for a morning, it takes small game with the hunt and lowers the stock every taker shares.
    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void LivedOn_ItTakesSmallGame_AndLowersTheStock()
    {
        var (w, npc, _) = HungryOnTheMarsh();
        var log = new List<WorldEvent>();
        for (long until = w.Minute + 6 * 60; w.Minute < until && !log.OfType<SmallGameTaken>().Any();) log.AddRange(Sim.Advance(w, 1));
        var taken = Assert.Single(log.OfType<SmallGameTaken>());
        Assert.Equal(npc.Id, taken.Who);
        Assert.True(SmallGame.StockPct(w, taken.Tile) < 1, $"stock {SmallGame.StockPct(w, taken.Tile)}");
    }
}
