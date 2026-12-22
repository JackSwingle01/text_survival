using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// The camp's food and water stores stock camp to their lines (#720), and a trip home is topped up from the pile
/// underfoot in ladder order. Each world is hand-built, with no animals and no forage near camp.
public class NpcStockTests(ITestOutputHelper output)
{
    /// Warm, by day, at camp, every need met: watered, fed, rested, a winter's fire on the pile and tinder carried.
    internal static (World World, Agent Npc) Met(TileId? camp = null)
    {
        var w = ConservationWorlds.Bare(15);
        w.Agents.Remove(AgentId.Player);
        var home = camp ?? Map.Of(w).Camp;
        var npc = w.Agent(Npc.Spawn(w, home));
        TestKit.ClearResources(MindOf(npc).Pack);
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(home.X + dx, home.Y + dy))) w.PoolCache[new TileId(home.X + dx, home.Y + dy)] = [];
        TestKit.TopUp(npc.Body);
        MindOf(npc).TargetFatKg = npc.Body.FatKg;
        var pile = Items.PileAt(w, home);
        TestKit.Give(pile, Resource.OakBranch, 60);
        TestKit.Give(pile, Resource.Stick, 30);
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.5);
        TestKit.Observe(w, npc);
        Assert.False(Weather.IsDarkOut(w, w.Minute));
        return (w, npc);
    }

    internal static TileId East(World w, TileId from, int tiles)
    {
        var at = new TileId(from.X + tiles, from.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable());
        return at;
    }

    internal static TileId Remember(World w, Agent npc, TileId at, params (Resource R, double Kg)[] pile)
    {
        foreach (var (r, kg) in pile) TestKit.Give(Items.PileAt(w, at), r, kg);
        Memory.Of(npc).Places[at] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new(pile.ToDictionary(x => x.R, x => x.Kg)) };
        return at;
    }

    static double Kcal(Inventory? inv) => inv == null ? 0
        : Items.KgByResource(inv).Where(x => Items.Resources[x.Key].Category == ResourceCategory.Food).Sum(x => x.Value * Items.Resources[x.Key].KcalPerKg);

    /// Lives it on until done says so or the minutes run out: what happened.
    static List<WorldEvent> LiveUntil(World w, Agent npc, int minutes, Func<bool> done)
    {
        var log = new List<WorldEvent>();
        long until = w.Minute + minutes;
        while (w.Minute < until && Sim.IsAlive(npc) && !done()) log.AddRange(Sim.Advance(w, 1));
        return log;
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void EveryNeedMet_CampShortOfFood_ItBringsFoodHome_AndStopsAtTheTarget()
    {
        var (w, npc) = Met();
        var camp = MindOf(npc).Camp!.Value;
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        var berries = Remember(w, npc, East(w, camp, 2), (Resource.Berries, 40));
        var log = LiveUntil(w, npc, 480, () => Kcal(Items.PileAt(w, camp)) >= Npc.FoodStockKcal);
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or PickedUp or PutOnPile or Ate).Take(60)));
        Assert.True(Kcal(Items.PileAt(w, camp)) >= Npc.FoodStockKcal, $"camp holds {Kcal(Items.PileAt(w, camp)):0} kcal");
        Assert.Contains(log, e => e is PickedUp p && p.Who == npc.Id && p.Tile == berries);
        Assert.DoesNotContain(log, e => e is Ate a && a.Who == npc.Id && a.Tile != camp);
        Assert.True(Reversals.In(log, npc.Id) <= NpcNeedTests.MostReversals);

        var after = LiveUntil(w, npc, 120, () => false);
        Assert.DoesNotContain(after, e => e is Moved m && m.Who == npc.Id && m.To == berries);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void EveryNeedMet_CampShortOfWater_ItCarriesWaterFromTheSource_AndStopsAtTheTarget()
    {
        var probe = ConservationWorlds.Bare(15);
        var water = SiteWater(probe);
        var (w, npc) = Met(new TileId(water.X + 2, water.Y));
        var camp = MindOf(npc).Camp!.Value;
        w.PoolCache!.Remove(water);
        var pools = Pools.At(w, water);
        for (int i = 0; i < pools.Count; i++) Memory.Of(npc).Discovered.Add(new PoolId(water, i));
        Memory.Of(npc).Places[water] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Water = true };
        // Food over the stock: a skin carries 4 L, so the water takes two trips, and what is eaten meanwhile leaves food met.
        TestKit.Give(Items.PileAt(w, camp), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 5);
        var log = LiveUntil(w, npc, 480, () => Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL);
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or Gathered or PickedUp or PutOnPile or Drank).Take(60)));
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL, $"camp holds {Items.Have(Items.PileAt(w, camp), Resource.Water):0.0} L");
        Assert.Contains(log, e => e is Gathered g && g.Who == npc.Id && g.Tile == water);
        Assert.True(Reversals.In(log, npc.Id) <= NpcNeedTests.MostReversals);

        var after = LiveUntil(w, npc, 120, () => false);
        Assert.DoesNotContain(after, e => e is Moved m && m.Who == npc.Id && m.To == water);
    }

    /// The camp's food and water stores full on its pile.
    internal static void Stocked(World w, TileId camp)
    {
        TestKit.Give(Items.PileAt(w, camp), Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 1);
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
    }

    /// Met, with the camp's food and water stocks on its pile and snow underfoot to wash in.
    static (World World, Agent Npc) Sated()
    {
        var (w, npc) = Met();
        var camp = MindOf(npc).Camp!.Value;
        Stocked(w, camp);
        TestKit.SnowOn(w, camp);
        TestKit.Observe(w, npc);
        return (w, npc);
    }

    static Priority FoodRanked(World w, Agent npc) => Ranked(w, npc, Goal.Food);

    /// Fed, at its target fat, the camp stocked: food has nothing to see to, so a Dirty Want, last on the ladder, is seen to.
    [Fact]
    public void Sated_TheCampStocked_FoodIsNone_AndItWashes()
    {
        var (w, npc) = Sated();
        Effects.Set(npc.Body, EffectKind.Dirty, 0.7);
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}; plan {MindOf(npc).Plan}; ranked {string.Join(", ", MindOf(npc).LastDecision!.Ranked)}");
        Assert.Equal(Priority.None, MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == Goal.Food).Select(x => x.Priority).FirstOrDefault());
        Assert.Equal(Priority.None, MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == Goal.FoodStore).Select(x => x.Priority).FirstOrDefault());
        Assert.IsType<Wash>(a);
        Assert.Equal(Goal.Dirty, MindOf(npc).Plan?.Goal);
    }

    [Fact]
    public void Sated_TheCampShortOfFood_TheFoodStoreIsAWant_AndFoodItselfNone()
    {
        var (w, npc) = Sated();
        TestKit.Remove(Items.PileAt(w, MindOf(npc).Camp!.Value), Resource.Berries);
        Assert.Equal(Priority.Want, Ranked(w, npc, Goal.FoodStore));
        Assert.Equal(Priority.None, MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == Goal.Food).Select(x => x.Priority).FirstOrDefault());
    }

    /// The stock carried is a haul still to bring home: the store reads the camp's pile alone, so the Want holds until it is there.
    [Fact]
    public void Sated_TheStockInThePackAwayFromCamp_TheFoodStoreIsAWant_AndItGoesHome()
    {
        var (w, npc) = Sated();
        var camp = MindOf(npc).Camp!.Value;
        TestKit.Remove(Items.PileAt(w, camp), Resource.Berries);
        TestKit.Give(MindOf(npc).Pack, Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 1);
        TestKit.Observe(w, npc);
        npc.Tile = East(w, camp, 2);
        TestKit.Observe(w, npc);
        Assert.Equal(Priority.Want, Ranked(w, npc, Goal.FoodStore));
        Assert.Equal(Goal.FoodStore, MindOf(npc).Plan?.Goal);
        Assert.Contains(MindOf(npc).Steps, s => s.At == camp);
    }

    static void CampHolds(World w, Agent npc, Resource r, double kg)
    {
        var pile = Items.PileAt(w, MindOf(npc).Camp!.Value);
        TestKit.Remove(pile, r);
        TestKit.Give(pile, r, kg);
    }

    static Priority Ranked(World w, Agent npc, Goal goal)
    {
        Minds.Decide(w, npc, []);
        return MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == goal).Select(x => x.Priority).FirstOrDefault();
    }

    /// On a trip to stock the camp's food, at Want.
    static bool Stocking(Agent npc) => MindOf(npc).Plan is { Priority: Priority.Want } p && p.Goal == Goal.FoodStore;

    static double BerriesKg(double kcal) => kcal / Items.Resources[Resource.Berries].KcalPerKg;

    /// Sated, a store above its lower line raises no Want; below it, a Want.
    [Theory]
    [InlineData(0.6, Priority.None)]
    [InlineData(0.4, Priority.Want)]
    public void Sated_AStoreRaisesAWant_OnlyBelowItsLowerLine(double heldShare, Priority wanted)
    {
        var (w, npc) = Sated();
        CampHolds(w, npc, Resource.Water, heldShare * Npc.WaterStockL);
        Assert.Equal(wanted, Ranked(w, npc, Goal.WaterStore));
        (w, npc) = Sated();
        CampHolds(w, npc, Resource.Berries, BerriesKg(heldShare * Npc.FoodStockKcal));
        Assert.Equal(wanted, Ranked(w, npc, Goal.FoodStore));
    }

    /// Water in the pack is not the camp's: the store reads the pile alone, so a full skin at camp leaves its Want standing.
    [Fact]
    public void Sated_WaterInThePackAtCamp_TheWaterStoreReadsThePileAlone()
    {
        var (w, npc) = Sated();
        CampHolds(w, npc, Resource.Water, 0.4 * Npc.WaterStockL);
        TestKit.Give(MindOf(npc).Pack, Resource.Water, Npc.WaterStockL);
        Assert.Equal(Priority.Want, Ranked(w, npc, Goal.WaterStore));
    }

    /// Fuel carried is a haul still to bring home: the fuel store reads the pile alone, so oak and kindling that fill it on the
    /// pile leave its Want standing in the pack.
    [Fact]
    public void Sated_FuelInThePackAtCamp_TheFuelStoreReadsThePileAlone()
    {
        var (w, npc) = Sated();
        var pile = Items.PileAt(w, MindOf(npc).Camp!.Value);
        foreach (var fuel in Items.KgByResource(pile).Keys.Where(Fire.IsFuel).ToList()) TestKit.Remove(pile, fuel);
        Assert.Equal(Priority.Want, Ranked(w, npc, Goal.FuelStore));
        foreach (var carried in new[] { MindOf(npc).Pack, pile })
        {
            TestKit.Give(carried, Resource.OakBranch, 40);
            TestKit.Give(carried, Resource.Stick, 3);
            MindOf(npc).Plan = null;
            if (carried == MindOf(npc).Pack) Assert.Equal(Priority.Want, Ranked(w, npc, Goal.FuelStore));
        }
        Assert.Equal(Priority.None, Ranked(w, npc, Goal.FuelStore));
    }

    /// A stocking plan taken below the lower line holds while the store fills past it, and ends once the store is full.
    [Fact]
    public void Sated_AStoreSeenTo_HoldsItsWantUntilFull()
    {
        var (w, npc) = Sated();
        CampHolds(w, npc, Resource.Water, 0.4 * Npc.WaterStockL);
        Minds.Decide(w, npc, []);
        var plan = MindOf(npc).Plan;
        Assert.Equal(Goal.WaterStore, plan?.Goal);
        Assert.Equal(Priority.Want, plan!.Priority);
        CampHolds(w, npc, Resource.Water, 0.8 * Npc.WaterStockL);
        Minds.Decide(w, npc, []);
        Assert.Same(plan, MindOf(npc).Plan);
        CampHolds(w, npc, Resource.Water, Npc.WaterStockL);
        Minds.Decide(w, npc, []);
        Assert.NotSame(plan, MindOf(npc).Plan);
    }

    [Fact]
    public void Sated_ButFatShortOfItsTarget_FoodIsAWant()
    {
        var (w, npc) = Sated();
        MindOf(npc).TargetFatKg = npc.Body.FatKg + 0.05;
        Assert.Equal(Priority.Want, FoodRanked(w, npc));
    }

    [Fact]
    public void Sated_ButTheStomachShortOfFed_FoodIsAWant()
    {
        var (w, npc) = Sated();
        npc.Body.CaloriesKcal = (Priorities.FedPct - 0.05) * Body.CaloriesCapacityKcal(npc.Body);
        Assert.Equal(Priority.Want, FoodRanked(w, npc));
    }

    [Fact]
    public void WalkingHome_ItFillsThePackFromThePileUnderfoot_InLadderOrder()
    {
        var (w, npc) = Met();
        var camp = MindOf(npc).Camp!.Value;
        var here = East(w, camp, 2);
        npc.Tile = here;
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Stone, Items.PackRoomKg(pack));
        Remember(w, npc, here, (Resource.Berries, 10), (Resource.Water, 3), (Resource.Stone, 5));
        TestKit.Observe(w, npc);

        var log = LiveUntil(w, npc, 30, () => npc.Tile != here);
        output.WriteLine(string.Join("\n", log.Where(e => e is PickedUp or PutOnPile or Moved)));
        var taken = log.OfType<PickedUp>().Where(p => p.Who == npc.Id && p.Tile == here).Select(p => p.Resource).ToList();
        Assert.Equal([Resource.Water, Resource.Berries], taken.Distinct());
        Assert.Contains(log, e => e is PutOnPile p && p.Who == npc.Id && p.Resource == Resource.Stone);
        Assert.DoesNotContain(log, e => e is PutOnPile p && p.Who == npc.Id && p.Resource != Resource.Stone);
        Assert.True(Items.PackRoomKg(pack) < 0.5, $"{Items.PackRoomKg(pack):0.00} kg of room left");
        Assert.NotEqual(here, npc.Tile);
    }

    /// The swap for room puts down only what the trip kit spares: with nothing else to put down, the dressings it keeps
    /// stay in the pack and it walks on.
    [Fact]
    public void WalkingHome_APackFullForThePile_KeepsItsDressings()
    {
        var (w, npc) = Met();
        var here = East(w, MindOf(npc).Camp!.Value, 2);
        npc.Tile = here;
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.MossBandage, 0.5);
        int bandages = Items.Count(pack, Resource.MossBandage);
        TestKit.Give(pack, Resource.Tinder, Items.PackRoomKg(pack)); // strike makings: never put down for room
        Remember(w, npc, here, (Resource.Berries, 10), (Resource.Water, 3));
        TestKit.Observe(w, npc);

        var log = LiveUntil(w, npc, 30, () => npc.Tile != here);
        output.WriteLine(string.Join("\n", log.Where(e => e is PickedUp or PutOnPile or Moved)));
        Assert.DoesNotContain(log, e => e is PutOnPile p && p.Who == npc.Id && p.Resource == Resource.MossBandage);
        Assert.Equal(bandages, Items.Count(pack, Resource.MossBandage));
        Assert.NotEqual(here, npc.Tile);
    }

    [Fact]
    public void WalkingHome_CampShortOfFuel_FuelOutranksFood()
    {
        var (w, npc) = Met();
        var camp = MindOf(npc).Camp!.Value;
        TestKit.Remove(Items.PileAt(w, camp), Resource.OakBranch);
        TestKit.Remove(Items.PileAt(w, camp), Resource.Stick);
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        // Oak on the camp pile until it lasts the night but not half the spare hours: the fuel store a Want, warmth none.
        Priority RankedNow(Goal goal)
        {
            TestKit.Observe(w, npc);
            Minds.Decide(w, npc, []);
            MindOf(npc).Plan = null;
            return MindOf(npc).LastDecision!.Ranked.Where(x => x.Goal == goal).Select(x => x.Priority).FirstOrDefault();
        }
        for (int i = 0; i < 40 && RankedNow(Goal.Warmth) > Priority.None; i++) TestKit.Give(Items.PileAt(w, camp), Resource.OakBranch, 1);
        Assert.Equal(Priority.Want, RankedNow(Goal.FuelStore));
        var here = East(w, camp, 2);
        npc.Tile = here;
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Berries, Items.PackRoomKg(pack));
        Remember(w, npc, here, (Resource.Stick, 20));
        TestKit.Observe(w, npc);

        var log = LiveUntil(w, npc, 30, () => npc.Tile != here);
        output.WriteLine(string.Join("\n", log.Where(e => e is PickedUp or PutOnPile or Moved)));
        Assert.Contains(log, e => e is PutOnPile p && p.Who == npc.Id && p.Resource == Resource.Berries);
        Assert.Contains(log, e => e is PickedUp p && p.Who == npc.Id && p.Resource == Resource.Stick);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ANeedArisingOnAStockTrip_WaitsForTheStep_ThenEndsIt()
    {
        var (w, npc) = Met();
        var camp = MindOf(npc).Camp!.Value;
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, Npc.WaterStockL);
        var berries = Remember(w, npc, East(w, camp, 4), (Resource.Berries, 40));
        LiveUntil(w, npc, 60, () => npc.Tile != camp && Stocking(npc));
        Assert.Equal(Goal.FoodStore, MindOf(npc).Plan?.Goal);
        Assert.NotEqual(camp, npc.Tile);

        npc.Body.HydrationMl = 0.3 * Body.MaxHydrationMl;
        long thirsty = w.Minute;
        LiveUntil(w, npc, 120, () => npc.Tile == berries);
        Assert.Equal(berries, npc.Tile);
        Assert.False(MindOf(npc).LastDecision is { Serves.Kind: GoalKind.Water } early && early.Minute > thirsty, "a Need cut into the walk");
        LiveUntil(w, npc, 30, () => MindOf(npc).LastDecision is { Serves.Kind: GoalKind.Water });
        Assert.True(MindOf(npc).LastDecision is { Serves.Kind: GoalKind.Water }, $"{MindOf(npc).LastDecision}");
        Assert.NotEqual(Goal.FoodStore, MindOf(npc).Plan?.Goal);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ANeedWithNowhereToLook_LeavesTheStockTripHeld_AndTheFoodComesHome()
    {
        var (w, npc) = Met(DryCamp(ConservationWorlds.Bare(15)));
        var camp = MindOf(npc).Camp!.Value;
        var berries = Remember(w, npc, East(w, camp, 3), (Resource.Berries, 40));
        LiveUntil(w, npc, 60, () => npc.Tile != camp && Stocking(npc));
        var held = MindOf(npc).Plan;
        Assert.Equal(Goal.FoodStore, held?.Goal);

        // Thirsty, with every tile seen and none of it remembered holding water, standing or as snow: the Need has no step to take.
        var m = Map.Of(w);
        var explored = Memory.Of(npc).Explored!;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                explored.Remember(new TileId(x, y), SeenSurface.Of(Ground.Within(w, new TileId(x, y))) with { WaterDepthM = 0, SnowDepthM = 0 }, w.Minute);
        Assert.DoesNotContain(Memory.Of(npc).Places.Values, p => p.Water);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        var log = LiveUntil(w, npc, 60, () => npc.Tile == berries);
        log.AddRange(LiveUntil(w, npc, 5, () => false));
        Assert.Contains(log, e => e is NeedDropped { Goal.Kind: GoalKind.Water } d && d.Who == npc.Id);
        Assert.Equal(held!.StartedMinute, MindOf(npc).Plan?.StartedMinute);

        log.AddRange(LiveUntil(w, npc, 120, () => Kcal(Items.PileAt(w, camp)) > 0));
        Assert.Contains(log, e => e is PickedUp p && p.Who == npc.Id && p.Tile == berries);
        Assert.True(Kcal(Items.PileAt(w, camp)) > 0);
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void ACampMovedOneTile_FetchesItsStockFromTheOldPile_WithoutTurningBack()
    {
        var (w, npc) = Met();
        var old = MindOf(npc).Camp!.Value;
        var oldPile = Items.PileAt(w, old);
        MindOf(npc).Pack.Gear.Add(Items.Make("waterskin")); // two skins hold the camp's water in one trip
        TestKit.Give(oldPile, Resource.Water, Npc.WaterStockL);
        TestKit.Give(oldPile, Resource.Berries, Npc.FoodStockKcal / Items.Resources[Resource.Berries].KcalPerKg + 1);
        var camp = East(w, old, 1);
        foreach (var r in new[] { Resource.OakBranch, Resource.Stick })
        {
            TestKit.Give(Items.PileAt(w, camp), r, Items.Have(oldPile, r));
            TestKit.Remove(oldPile, r);
        }
        TestKit.Observe(w, npc);
        MindOf(npc).Camp = camp;
        npc.Tile = camp;
        TestKit.Observe(w, npc);

        var log = LiveUntil(w, npc, 480, () => Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL - 0.5
            && Kcal(Items.PileAt(w, camp)) >= Npc.FoodStockKcal - 500);
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or PickedUp or PutOnPile).Take(60)));
        Assert.True(Kcal(Items.PileAt(w, camp)) >= Npc.FoodStockKcal - 500, $"camp holds {Kcal(Items.PileAt(w, camp)):0} kcal");
        Assert.True(Items.Have(Items.PileAt(w, camp), Resource.Water) >= Npc.WaterStockL - 0.5, $"camp holds {Items.Have(Items.PileAt(w, camp), Resource.Water):0.0} L");
        Assert.True(Reversals.In(log, npc.Id) <= NpcNeedTests.MostReversals, $"{Reversals.In(log, npc.Id)} reversals");
    }

    /// A camp with no water a person could drink or carry within its search (15 tiles around), and passable ground three tiles east.
    static TileId DryCamp(World w)
    {
        var m = Map.Of(w);
        bool Wet(TileId t) => Work.HasOpenWater(w, t) || Pools.At(w, t).Any(p => p is StockPool s && s.Items.Any(i => i.Resource == Resource.Water));
        foreach (var t in Enumerable.Range(0, m.Height).SelectMany(y => Enumerable.Range(0, m.Width).Select(x => new TileId(x, y))))
            if (Enumerable.Range(0, 4).Select(i => new TileId(t.X + i, t.Y)).All(x => m.InBounds(x) && m.TerrainAt(x).IsPassable())
                && !Enumerable.Range(-15, 31).SelectMany(dx => Enumerable.Range(-15, 31).Select(dy => new TileId(t.X + dx, t.Y + dy))).Any(n => m.InBounds(n) && Wet(n)))
                return t;
        throw new InvalidOperationException("no dry camp");
    }

    /// A site's water, a stock pool with more than the camp wants (a person carries water only from one), with passable ground two tiles east.
    internal static TileId SiteWater(World w)
    {
        var m = Map.Of(w);
        foreach (var t in Enumerable.Range(0, 40).SelectMany(r => Enumerable.Range(-r, 2 * r + 1)
            .SelectMany(dx => new[] { r - Math.Abs(dx), Math.Abs(dx) - r }.Distinct().Select(dy => new TileId(m.Camp.X + dx, m.Camp.Y + dy)))))
            if (m.InBounds(t) && m.TerrainAt(t).IsPassable() && Pools.At(w, t).Any(p => p is StockPool s && s.Items.Any(i => i.Resource == Resource.Water && i.Units >= 2 * Npc.WaterStockL))
                && Enumerable.Range(1, 2).Select(i => new TileId(t.X + i, t.Y)).All(x => m.InBounds(x) && m.TerrainAt(x).IsPassable()))
                return t;
        throw new InvalidOperationException("no site water near camp");
    }
}
