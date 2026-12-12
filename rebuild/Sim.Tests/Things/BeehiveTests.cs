namespace Survival.Tests;

/// The beehive: a stock in an old tree whose honey and wax refill only outside the ice season, and whose bees
/// sting each cycle worked without smoke while they are awake.
public class BeehiveTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
    static readonly long Summer = Weather.MinuteOn(200), LateSummer = Weather.MinuteOn(280), Winter = Weather.MinuteOn(15);
    /// The calendar day in the year after LateSummer's.
    static long NextYear(int dayOfYear) => Weather.MinuteOn(dayOfYear) + (dayOfYear >= 182 ? SlowClock.DaysPerYear * 1440L : 0);

    static World WithHive(long minute)
    {
        var w = TestWorlds.FreshPlayer(TestWorlds.Bare(17));
        w.FixedWeather = Mild;
        w.Minute = minute;
        var hive = Pools.Make(Content.Tables.Discoveries.Finds["Beehive"], Rng.ForSystem(1, "test"), 0);
        w.PoolCache = new() { [Map.Of(w).Camp] = [hive] };
        Memory.Of(w.Agent(P)).Discovered.Add(Hive(w));
        return w;
    }

    static PoolId Hive(World w) => new(Map.Of(w).Camp, 0);

    static List<Injured> Rob(World w, int minutes = 60) =>
        Sim.Step(w, new Gather(P, 0), minutes).Events.OfType<Injured>().Where(i => i.Who == P).ToList();

    static void HoldATorch(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = Map.Of(w).Camp, CarriedBy = P, TorchMinutesLeft = 600 };

    static void LightAPit(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = Map.Of(w).Camp, BurningKg = { [Resource.BirchBranch] = 5 } };

    [Fact]
    public void TheBeehive_IsDrawnWhereItsEventWaited()
    {
        var d = Content.Tables.Discoveries;
        var all = d.Terrains.Values.SelectMany(x => x).Concat(d.Cave).ToList();
        Assert.DoesNotContain(all, x => x.WaitsFor is { } w && w.Contains("beehive"));
        Assert.Contains(d.Terrains[Terrain.Forest], x => x is { Find: "Beehive", SpawnChance: 0.02, ExpectedHours: 3.0 });
    }

    [Fact]
    public void RobbingIt_WithoutSmoke_InTheWarmSeason_StingsEachCycle_AndGivesHoneyAndWax()
    {
        var w = WithHive(Summer);
        var stings = Rob(w);
        Assert.Equal(4, stings.Count);
        Assert.All(stings, s => Assert.Equal(("bee stings", DamageType.Pierce), (s.By?.What, s.Type)));
        Assert.All(stings, s => Assert.InRange(s.Amount, 0.08, 0.2));
        var pack = Items.Pack(w, P);
        Assert.Equal(1.6, Items.Have(pack, Resource.Honey), 9);
        Assert.Equal(0.2, Items.Have(pack, Resource.Beeswax), 9);
    }

    [Fact]
    public void ALitTorchInHand_KeepsTheBeesFromStinging()
    {
        var w = WithHive(Summer);
        HoldATorch(w);
        Assert.Empty(Rob(w));
        Assert.Equal(1.6, Items.Have(Items.Pack(w, P), Resource.Honey), 9);
    }

    [Fact]
    public void AFireBurningOnTheTile_KeepsTheBeesFromStinging()
    {
        var w = WithHive(Summer);
        LightAPit(w);
        Assert.Empty(Rob(w));
    }

    [Fact]
    public void InTheColdSeason_TheBeesAreClustered_AndNeverSting()
    {
        var w = WithHive(Winter);
        Assert.Empty(Rob(w));
        Assert.Equal(1.6, Items.Have(Items.Pack(w, P), Resource.Honey), 9);
    }

    [Fact]
    public void TheSmokeTerm_ShowsOnTheVerb_WhileTheBeesAreAwake()
    {
        Odds? StingOdds(World w) => Verbs.At(w, P).All.Single(v => v.Activity is Gather { Pool: 0 }).Odds;
        var bare = WithHive(Summer);
        Assert.Equal(1, StingOdds(bare)!.TotalPct);
        var smoked = WithHive(Summer);
        HoldATorch(smoked);
        Assert.Equal(0, StingOdds(smoked)!.TotalPct);
        Assert.Null(StingOdds(WithHive(Winter)));
    }

    [Fact]
    public void TheHive_RefillsOverTheWarmSeason_AndNotThroughTheCold()
    {
        var w = WithHive(LateSummer);
        HoldATorch(w);
        Rob(w);
        Assert.Equal([0, 0], Pools.UnitsNow(w, Hive(w)));
        w.Minute = NextYear(130); // the spring after: the whole cold season has passed, and none of the warm
        Assert.Equal([0, 0], Pools.UnitsNow(w, Hive(w)));
        w.Minute = NextYear(285); // the whole warm season after it
        Assert.Equal([4, 2], Pools.UnitsNow(w, Hive(w)));
    }

    /// Regrowth caught up into the stock part way through the warm season keeps what was left over, and the cold still
    /// adds nothing after it.
    [Fact]
    public void RegrowthCaughtUpMidSeason_KeepsItsRemainder()
    {
        World Robbed()
        {
            var w = WithHive(LateSummer);
            HoldATorch(w);
            Rob(w);
            return w;
        }
        var caughtUp = Robbed();
        caughtUp.Minute = NextYear(200);
        int[] mid = Pools.UnitsNow(caughtUp, Hive(caughtUp));
        Assert.Equal(1, mid[0]);
        Pools.WorkStock(caughtUp, Hive(caughtUp), 0, Items.Pack(caughtUp, P)); // folds the regrowth in, taking nothing
        Assert.Equal(mid, Pools.UnitsNow(caughtUp, Hive(caughtUp)));
        var untouched = Robbed();
        caughtUp.Minute = untouched.Minute = NextYear(230);
        Assert.Equal(Pools.UnitsNow(untouched, Hive(untouched)), Pools.UnitsNow(caughtUp, Hive(caughtUp)));
        Assert.Equal(2, Pools.UnitsNow(caughtUp, Hive(caughtUp))[0]);
    }
}
