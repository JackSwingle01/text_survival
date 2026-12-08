using CsCheck;
using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// The NPC washes (#266): a Want above half Dirty, last on the ladder, and a wash before it idles when dirty at all.
/// Each world is hand-built, with no animals.
public class NpcWashTests(ITestOutputHelper output)
{
    /// 9 October (a run starts on 1 July), past the small game's breeding season.
    const int NinthOfOctoberDay = 100;

    /// Warm, by day, at camp: watered, a winter's fire on the pile, rested, fed, and no food it knows of and the small
    /// game hunted out everywhere in autumn, when it does not grow back, so food's Want (its least, FoodPriority) has nothing to pursue. No snow or water on the camp
    /// tile, nor carried water.
    static (World World, Agent Npc) Calm()
    {
        var w = ConservationWorlds.Bare(15);
        w.Minute = NinthOfOctoberDay * 1440L;
        w.Agents.Remove(AgentId.Player);
        var camp = Map.Of(w).Camp;
        var npc = w.Agent(Npc.Spawn(w, camp));
        TestKit.ClearResources(MindOf(npc).Pack);
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(camp.X + dx, camp.Y + dy))) w.PoolCache[new TileId(camp.X + dx, camp.Y + dy)] = [];
        for (int x = 0; x < Map.Of(w).Width; x++)
            for (int y = 0; y < Map.Of(w).Height; y++)
            {
                if (!w.Tiles.TryGetValue(new TileId(x, y), out var state)) w.Tiles[new TileId(x, y)] = state = new TileState();
                state.SmallGame = new SmallGameStock(1, w.Minute);
            }
        var pile = Items.PileAt(w, camp);
        npc.Body.HydrationMl = Body.MaxHydrationMl;
        TestKit.Give(pile, Resource.OakBranch, 60);
        TestKit.Give(pile, Resource.Stick, 30);
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.5);
        Assert.True(Sim.Refusal(w, new Wash(npc.Id)) != null, "the camp tile has washing water");
        Assert.False(Weather.IsDarkOut(w, w.Minute));
        return (w, npc);
    }

    /// Snow on the camp tile, and the camp's water stock (Npc.WaterStockL) on its pile, so no melt for the stock comes first.
    static void SnowAtCamp(World w, Agent npc)
    {
        TestKit.SnowOn(w, npc.Tile);
        TestKit.Give(Items.PileAt(w, npc.Tile), Resource.Water, Npc.WaterStockL);
    }

    static void Dirty(Agent npc, double severity) => Effects.Set(npc.Body, EffectKind.Dirty, severity);

    static TileId EastOfCamp(World w, int tiles)
    {
        var camp = Map.Of(w).Camp;
        var at = new TileId(camp.X + tiles, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable());
        return at;
    }

    [Fact]
    public void AboveHalfDirty_NothingElseToDo_ItWashesWhereItStands()
    {
        var (w, npc) = Calm();
        SnowAtCamp(w, npc);
        Dirty(npc, 0.7);
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.IsType<Wash>(a);
        Assert.Equal(Stat.Dirty, MindOf(npc).Plan?.Stat);
    }

    [Fact]
    public void AboveHalfDirty_NothingElseToDo_ItWalksToSnowAndWashes()
    {
        var (w, npc) = Calm();
        var snow = EastOfCamp(w, 2);
        TestKit.SnowOn(w, snow);
        Memories.Glance(w, npc);
        Dirty(npc, 0.7);
        var (first, _) = DecideAfterPacking(w, npc);
        output.WriteLine($"{first}; plan {MindOf(npc).Plan}");
        Assert.IsType<Travel>(first);
        Assert.Equal(Stat.Dirty, MindOf(npc).Plan?.Stat);
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 120);
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or Washed)));
        var washed = log.OfType<Washed>().First(e => e.Who == npc.Id);
        Assert.NotEqual(Map.Of(w).Camp, washed.Tile);
        Assert.Equal(WashedIn.Snow, washed.In);
    }

    [Fact]
    public void AboveHalfDirty_AnotherStatAtWant_ThatStatComesFirst()
    {
        var (w, npc) = Calm();
        SnowAtCamp(w, npc);
        Dirty(npc, 0.7);
        npc.Body.HydrationMl = 0.55 * Body.MaxHydrationMl; // the day's loss would take it to Need: water at Want
        var water = EastOfCamp(w, 2);
        Memory.Of(npc).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}; plan {MindOf(npc).Plan}");
        Assert.NotEqual(Stat.Dirty, MindOf(npc).Plan?.Stat);
        Assert.IsNotType<Wash>(a);
    }

    [Fact]
    public void ALittleDirty_NothingToDo_WashesBeforeIdling_WhereItCan()
    {
        var (w, npc) = Calm();
        SnowAtCamp(w, npc);
        Dirty(npc, 0.3);
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.IsType<Wash>(a);
        Assert.Null(MindOf(npc).Plan);
    }

    [Fact]
    public void ALittleDirty_NothingToDo_WhereItCannotWash_ItIdlesAndMakesNoTrip()
    {
        var (w, npc) = Calm();
        var snow = EastOfCamp(w, 2);
        TestKit.SnowOn(w, snow);
        Memories.Glance(w, npc);
        Dirty(npc, 0.3);
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}; plan {MindOf(npc).Plan}");
        Assert.True(a is Rest or Wait, $"idles: {a}"); // up in its hours (Wait), lying up out of them
        Assert.Null(MindOf(npc).Plan);
    }

    [Fact]
    public void Clean_ItNeverWashes()
    {
        var (w, npc) = Calm();
        SnowAtCamp(w, npc);
        Dirty(npc, 0);
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.IsNotType<Wash>(a);
        Assert.NotEqual(Stat.Dirty, MindOf(npc).Plan?.Stat);
    }

    [Fact]
    public void ANeed_DoesNotCutIntoAWashTrip()
    {
        var (w, npc) = Calm();
        var snow = EastOfCamp(w, 3);
        TestKit.SnowOn(w, snow);
        Memories.Glance(w, npc);
        Dirty(npc, 0.7);
        Assert.IsType<Travel>(DecideAfterPacking(w, npc).Activity);
        TestKit.Give(Items.PileAt(w, npc.Tile), Resource.Water, 4);
        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl; // water at Need
        var (a, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Stat.Dirty, MindOf(npc).Plan?.Stat);
        Assert.IsType<Travel>(a);
    }

    [Fact]
    public void ACriticalNeed_CutsIntoAWashTrip()
    {
        var (w, npc) = Calm();
        var snow = EastOfCamp(w, 3);
        TestKit.SnowOn(w, snow);
        Memories.Glance(w, npc);
        Dirty(npc, 0.7);
        Assert.IsType<Travel>(DecideAfterPacking(w, npc).Activity);
        Assert.Equal(Stat.Dirty, MindOf(npc).Plan?.Stat);
        TestKit.Give(Items.PileAt(w, npc.Tile), Resource.Water, 4);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl; // water at Critical
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}; plan {MindOf(npc).Plan}");
        Assert.NotEqual(Stat.Dirty, MindOf(npc).Plan?.Stat);
        Assert.Equal(Resource.Water, Assert.IsType<PickUp>(a).Resource); // the water on the camp pile, in hand
    }

    public sealed record Case(double Dirty, bool SnowHere, bool SnowAway, double CarriedWaterL, int Hour);

    static readonly Gen<Case> Cases = Gen.Select(Gen.Double[0, 1], Gen.Bool, Gen.Bool, Gen.Double[0, 1], Gen.Int[0, 23],
        (d, here, away, water, hour) => new Case(d, here, away, water, hour));

    /// Random dirt, snow, carried water and hours: a Wash it chooses is never refused.
    [Fact]
    public void ListedEqualsStepped()
    {
        Cases.Check(c =>
        {
            var (w, npc) = Calm();
            w.Minute += c.Hour * 60;
            if (c.SnowHere) SnowAtCamp(w, npc);
            if (c.SnowAway) TestKit.SnowOn(w, EastOfCamp(w, 2));
            if (c.CarriedWaterL > 0) TestKit.Give(MindOf(npc).Pack, Resource.Water, c.CarriedWaterL);
            Memories.Glance(w, npc);
            Dirty(npc, c.Dirty);
            var (a, _) = Minds.Decide(w, npc, []);
            if (a is Wash) Assert.True(Sim.Refusal(w, a) == null, $"{c}: chose a refused wash: {Sim.Refusal(w, a)}");
            if (c.Dirty == 0) Assert.IsNotType<Wash>(a);
        }, iter: 100);
    }
}
