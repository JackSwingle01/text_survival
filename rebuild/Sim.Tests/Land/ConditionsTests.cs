namespace Survival.Tests;

/// Buried, Shut and Frozen in on in play (#467, #469), through Verbs.At and Sim.Step: each refused, then cleared by a change to the world
/// (digging, the snow melting, a cache torn open, breaking a carcass free, a thaw), never by a special action on the condition.
public class ConditionsTests
{
    static readonly AgentId P = AgentId.Player;

    static readonly WeatherSample Frost = new(0, WeatherCondition.Clear, -10, 0, 0, 0.2, WindDirection.Calm);

    /// A found hidden stock near camp with the player on it at noon, in a pinned sky.
    static (World W, LocationFeature Pool) OnAFoundStock(WeatherSample sky)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = sky;
        var camp = Map.Of(w).Camp;
        var (tile, pool) = Enumerable.Range(1, 40).SelectMany(r => Enumerable.Range(-r, 2 * r + 1).SelectMany(dx => new[] { new TileId(camp.X + dx, camp.Y + r - Math.Abs(dx)), new TileId(camp.X + dx, camp.Y - r + Math.Abs(dx)) }))
            .Where(t => Map.Of(w).InBounds(t))
            .Select(t => (t, Pools.At(w, t).ToList().FindIndex(p => p is StockPool { RevealAtHours: > 0 }))).First(x => x.Item2 >= 0);
        Memory.Of(w.Agent(P)).Discovered.Add(new PoolId(tile, pool));
        w.Agent(P).Tile = tile;
        while (Weather.MinuteOfDay(w.Minute) != 12 * 60) TestKit.PassMinute(w);
        return (w, new LocationFeature(LocationFeatureKind.Pool, tile, pool));
    }

    static double HeightOf(World w, LocationFeature pool) => ((StockPool)Pools.Def(w, new PoolId(pool.Tile, pool.Index))).PlacementHeightM;

    /// Fresh snow this deep on the tile's ground class, counted as fallen (Column.AddSnow).
    static void Snow(World w, TileId tile, double depthM) =>
        TestKit.EditGround(w, tile, (g, sub) => new Ground.Column(g, sub).AddSnow(depthM / Ground.FreshSnowDepthM(1)));

    static LocationFeatureVerbs MenuOf(World w, LocationFeature t) => Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature == t);

    static bool Buried(World w, LocationFeature t) => Conditions.Of(w, P, t).Any(c => c.Kind == ConditionKind.Buried);

    [Fact]
    public void ABuriedPool_IsRefused_AndDiggingClearsIt()
    {
        var (w, pool) = OnAFoundStock(Frost);
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.2);
        var menu = MenuOf(w, pool);
        Assert.Contains(menu.Conditions, c => c.Kind == ConditionKind.Buried && c.Blocking);
        var gather = menu.Menu.Single();
        Assert.Equal(Conditions.BuriedReason, Sim.Step(w, gather.Activity, 30).Reason);

        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));
        var dig = MenuOf(w, pool).Action!;
        Assert.IsType<DigOut>(dig.Activity);
        Assert.Null(dig.Refused);
        var result = Sim.Step(w, dig.Activity, Verbs.UntilDoneMinutes);
        Assert.Equal(Work.DugOut.Words, result.Reason);
        Assert.Equal(dig.Minutes, result.MinutesElapsed);

        Assert.False(Buried(w, pool));
        Assert.Empty(MenuOf(w, pool).Conditions);
        Assert.NotEqual(Conditions.BuriedReason, Sim.Refusal(w, gather.Activity)?.Reason);
        Assert.NotEqual(Conditions.BuriedReason, Sim.Step(w, gather.Activity, 1).Reason);

        // New snow fills the hole as it falls: deep enough, and it is buried again.
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.05);
        Assert.True(Buried(w, pool));
    }

    /// An NPC short of fuel on the tile of a buried stock it knows is refused it as the player is, with no digging tool:
    /// it does something it may do instead, never the gather the snow refuses, and no need is left stuck.
    [Fact]
    public void AnNpc_AtABuriedStock_ChoosesSomethingElse()
    {
        var (w, pool) = OnAFoundStock(Frost);
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.2);
        w.Agents.Remove(P);
        var npc = w.Agent(Npc.Spawn(w, pool.Tile));
        Memory.Of(npc).Discovered.Add(new PoolId(pool.Tile, pool.Index));
        TestKit.Remove((npc.Mind).Pack, Resource.Stick);
        Assert.Contains(Verbs.At(w, npc.Id).LocationFeatures.Single(f => f.LocationFeature == pool).Conditions, c => c.Kind == ConditionKind.Buried);
        var events = new List<WorldEvent>();
        var (chosen, _) = Minds.Decide(w, npc, events);
        Assert.False(chosen is Gather g && g.Pool == pool.Index, $"chose the buried {chosen}");
        Assert.Null(Sim.Refusal(w, chosen));
        Assert.DoesNotContain(events, e => e is NeedStuck);
    }

    [Fact]
    public void AThingsWater_BarsAUseOfIt_ByTheUse()
    {
        var damp = new ItemWater(0.15);
        Assert.Null(Conditions.Of(Resource.Tinder, damp, ItemUse.Spark));
        Assert.Equal(ConditionKind.Frozen, Conditions.Of(Resource.Tinder, damp with { FrozenLevel = 1 }, ItemUse.Spark)?.Kind);
        Assert.Equal(ConditionKind.Wet, Conditions.Of(Resource.Tinder, new(1), ItemUse.Spark)?.Kind);
        Assert.Null(Conditions.Of(Resource.Stick, damp with { FrozenLevel = 1 }, ItemUse.Heart));
        Assert.Null(Conditions.Of(Resource.Hide, damp with { FrozenLevel = 1 }, ItemUse.StationWork));
        Assert.NotNull(Conditions.Of(Resource.Hide, damp with { FrozenLevel = 1 }, ItemUse.Handwork));
    }

    /// The forecast is the drying rule run ahead, so the thing is clear on the minute it names and not before.
    [Fact]
    public void ClearMinutes_IsWhenTheDryingRuleClearsIt_AndNullWhereNothingDries()
    {
        var byAFire = new StandingExposure(0, 50, 0.1, Precipitation.None, 1, 8);
        var soaked = new ItemWater(0.8, 1);
        int minutes = Assert.NotNull(Conditions.ClearMinutes(Resource.Tinder, 0.05, soaked, ItemUse.Spark, byAFire, 240));
        Assert.InRange(minutes, 1, 240);
        ItemWater After(int m) => Enumerable.Range(0, m).Aggregate(soaked, (x, _) => Wetness.ItemNext(x, byAFire, 1, Resource.Tinder, 0.05));
        Assert.False(Conditions.Blocked(After(minutes), ItemUse.Spark));
        Assert.True(Conditions.Blocked(After(minutes - 1), ItemUse.Spark));
        Assert.Null(Conditions.ClearMinutes(Resource.Tinder, 0.05, soaked, ItemUse.Spark, byAFire with { FireHeatF = 0 }, 240));
    }

    [Fact]
    public void DiggingsRefusal_NamesTheMissingDiggingTool()
    {
        var (w, pool) = OnAFoundStock(Frost);
        Assert.Equal(new Refusal(Work.NothingBuried), Sim.Refusal(w, new DigOut(P)));
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.2);
        var refused = Sim.Refusal(w, new DigOut(P));
        Assert.Equal(new Refusal(Work.NothingToDigWith, new MissingCapability(Capability.Digging)), refused);
        Assert.Equal(new MissingCapability(Capability.Digging), Conditions.Of(w, P, pool).Single(c => c.Kind == ConditionKind.Buried).Missing);
        Assert.Null(Conditions.ClearMinutes(w, P, pool));
        Assert.Equal(0, Sim.Step(w, new DigOut(P), 60).MinutesElapsed);
    }

    /// No action: the thaw takes the snow down below the stock, and the condition is gone.
    [Fact]
    public void ABuriedPool_ClearsAsTheSnowMelts_WithNoAction()
    {
        var (w, pool) = OnAFoundStock(new WeatherSample(0, WeatherCondition.Clear, 12, 0, 0, 0.1, WindDirection.Calm));
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.1);
        Assert.Contains(MenuOf(w, pool).Conditions, c => c.Kind == ConditionKind.Buried);
        int waited = 0;
        while (Buried(w, pool) && waited < 4 * 1440)
            waited += Sim.Step(w, new Wait(P), 60).MinutesElapsed;
        Assert.False(Buried(w, pool), $"still buried after {waited} minutes of thaw");
        Assert.DoesNotContain(MenuOf(w, pool).Conditions, c => c.Kind == ConditionKind.Buried);
        Assert.Null(w.Tiles.GetValueOrDefault(pool.Tile)?.SnowFallenWhenDugM); // nobody dug
    }

    /// A found natural shelter stands at its own height: under deeper snow it is buried, and improving it is refused.
    [Fact]
    public void AFoundShelter_UnderDeeperSnow_IsBuried()
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Frost;
        var m = Map.Of(w);
        var tile = (from x in Enumerable.Range(0, m.Width)
                    from y in Enumerable.Range(0, m.Height)
                    let t = new TileId(x, y)
                    where m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !w.Shelters.ContainsKey(t) && Pools.At(w, t).Any(p => p is ShelterFind)
                    select t).First();
        int index = Pools.At(w, tile).ToList().FindIndex(p => p is ShelterFind);
        var find = (ShelterFind)Pools.At(w, tile)[index];
        Shelters.Found(w, new PoolId(tile, index), find);
        w.Agent(P).Tile = tile;
        TestKit.Give(Items.Pack(w, P), Resource.PineBranch, 2);
        var shelter = LocationFeatures.ShelterAt(w, tile)!.Value;
        Assert.False(Buried(w, shelter));
        Snow(w, tile, find.PlacementHeightM + 0.2);
        Assert.Contains(MenuOf(w, shelter).Conditions, c => c.Kind == ConditionKind.Buried && c.Blocking);
        Assert.Equal(Conditions.BuriedReason, Sim.Refusal(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.PineBranch))?.Reason);
    }

    /// A stone pit lets in the strong and hands: a wolf is shut out; a bear breaks in and leaves it torn open, and the
    /// wolf gets in. Opening it changed the cache, not the condition.
    [Fact]
    public void AShutCache_IsRefused_AndOpeningClearsIt()
    {
        var w = PlannerTests.Strip(Frost);
        var tile = new TileId(20, 2);
        var id = Caches.Place(w, tile, CacheKind.StonePit);
        TestKit.GivePieces(w.Caches[id].Contents, Resource.RawMeat, 6);
        var cache = new LocationFeature(LocationFeatureKind.Cache, tile, id.Value);
        var wolf = PlannerTests.Animal(w, Species.Wolf, tile);
        TestKit.SetHunger(wolf, 0.9);
        Assert.Equal(Conditions.ShutReason, Conditions.Refusal(w, wolf.Id, cache)?.Reason);
        Assert.Contains(Conditions.Of(w, wolf.Id, cache), c => c.Kind == ConditionKind.Shut && c.Blocking);
        Assert.NotNull(Sim.Refusal(w, TestKit.Feed(w, wolf.Id)));
        Agents.Remove(w, wolf.Id);

        var bear = PlannerTests.Animal(w, Species.Bear, tile);
        TestKit.SetHunger(bear, 0.9);
        Assert.Null(Conditions.Refusal(w, bear.Id, cache));
        for (int i = 0; i < 3 * 60 && !w.Caches[id].TornOpen; i++) Sim.Advance(w, 1);
        Assert.True(w.Caches[id].TornOpen, "the bear never broke in");
        Agents.Remove(w, bear.Id);

        var back = PlannerTests.Animal(w, Species.Wolf, tile);
        Assert.Empty(Conditions.Of(w, back.Id, cache));
        Assert.Null(Conditions.Refusal(w, back.Id, cache));
    }

    /// A person is never shut out (every cache lets hands in), so a cache's menu lists no condition.
    [Fact]
    public void EachFeaturesMenu_ListsItsConditionsFromTheConditionsModule()
    {
        var (w, pool) = OnAFoundStock(Frost);
        var id = Caches.Place(w, pool.Tile, CacheKind.StonePit);
        TestKit.GivePieces(w.Caches[id].Contents, Resource.RawMeat, 2);
        Snow(w, pool.Tile, HeightOf(w, pool) + 0.2);
        foreach (var f in Verbs.At(w, P).LocationFeatures)
            Assert.Equal(Conditions.Of(w, P, f.LocationFeature).Select(c => (c.Kind, c.Name, c.Blocking, c.Reason)),
                f.Conditions.Select(c => (c.Kind, c.Name, c.Blocking, c.Reason)));
        Assert.Contains(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature.Kind == LocationFeatureKind.Cache && f.Conditions.Count == 0);
    }

    /// Only what is on the agent's own tile is offered, and nothing on another tile is reachable.
    [Fact]
    public void NoFeatureOnAnotherTile_IsOfferedOrReachable()
    {
        var w = TestWorlds.Bare(17);
        var camp = Map.Of(w).Camp;
        foreach (var dir in Enum.GetValues<Direction>())
        {
            var next = Map.Step(camp, dir);
            if (!Map.Of(w).InBounds(next)) continue;
            TestKit.Give(Items.PileAt(w, next, new Cause(P, "put down by the player")), Resource.PineBranch, 1);
        }
        var here = Verbs.At(w, P);
        Assert.All(here.LocationFeatures, f => Assert.Equal(camp, f.LocationFeature.Tile));
        foreach (var dir in Enum.GetValues<Direction>())
            if (LocationFeatures.PileAt(w, Map.Step(camp, dir)) is { } pile)
                Assert.Equal(Conditions.OutOfReach, Conditions.Refusal(w, P, pile)?.Reason);
    }

    // ---- Frozen in (#469) ----

    /// A caribou dead a day on the player's tile at camp, frozen through, in a pinned sky; the player has no gear.
    static (World W, LocationFeature Carcass) AFrozenCarcass(double tempC = -10)
    {
        var w = MakeTests.Noon(out _, tempC);
        var c = Carcasses.Create(w, Map.Of(w).Camp, "Caribou", BodyState.Create(BodyKind.Quadruped, 124, 0.15, 0.6), w.Minute - 24 * 60);
        Carcasses.FreezeThrough(c);
        return (w, new LocationFeature(LocationFeatureKind.Carcass, Map.Of(w).Camp, c.Id));
    }

    static bool FrozenIn(World w, LocationFeature t) => Conditions.Of(w, P, t).Any(c => c.Kind == ConditionKind.FrozenIn);

    [Fact]
    public void AFrozenCarcass_IsRefused_AndBreakingItFreeClearsIt()
    {
        var (w, carcass) = AFrozenCarcass();
        Items.Pack(w, P).Gear.Add(Items.Make("flint_knife"));
        var menu = MenuOf(w, carcass);
        Assert.Contains(menu.Conditions, c => c.Kind == ConditionKind.FrozenIn && c.Blocking);
        var butcher = menu.Menu.First(v => v.Activity is Butcher);
        Assert.Equal(Conditions.FrozenInReason, butcher.Refused?.Reason);
        Assert.Equal(Conditions.FrozenInReason, Sim.Step(w, butcher.Activity, 30).Reason);

        var free = MenuOf(w, carcass).Action!;
        Assert.IsType<BreakFree>(free.Activity);
        Assert.Null(free.Refused);
        var result = Sim.Step(w, free.Activity, Verbs.UntilDoneMinutes);
        Assert.Equal(Work.BrokeFree.Words, result.Reason);
        Assert.Equal(free.Minutes, result.MinutesElapsed);

        Assert.False(FrozenIn(w, carcass));
        Assert.Contains(MenuOf(w, carcass).Conditions, c => c.Kind == ConditionKind.Effect); // still "100% frozen": slower, not refused
        Assert.Null(Sim.Refusal(w, butcher.Activity));
        // Worked on, it stays loose: a long butchering is never stopped by the ground.
        var cut = Sim.Step(w, butcher.Activity, 3 * 60);
        Assert.Equal(3 * 60, cut.MinutesElapsed);
        Assert.False(FrozenIn(w, carcass));
        // Left lying still in the frost, it freezes to the ground again.
        Sim.Step(w, new Wait(P), (int)(ItemEffects.Freezing.FreezeOnHours * 60) + 1);
        Assert.True(FrozenIn(w, carcass));
    }

    [Fact]
    public void FrozenInsRefusal_NamesTheStrikingOrCuttingGearThatFreesIt()
    {
        var (w, carcass) = AFrozenCarcass();
        var c = Conditions.Of(w, P, carcass).Single(c => c.Kind == ConditionKind.FrozenIn);
        Assert.Contains("stone", c.Reason);
        Assert.Contains("blade", c.Reason);
        var missing = new MissingCapability(Capability.Striking | Capability.Cutting);
        Assert.Equal(missing, c.Missing);
        var free = new BreakFree(P, carcass.Index);
        Assert.Equal(new Refusal(Work.NothingToBreakItFreeWith, missing), Sim.Refusal(w, free));
        Assert.Contains("stone or blade", Work.NothingToBreakItFreeWith);
        Assert.Equal(0, Sim.Step(w, free, 60).MinutesElapsed);

        Items.Pack(w, P).Gear.Add(Items.Make("stone"));
        Assert.Null(Conditions.Of(w, P, carcass).Single(c => c.Kind == ConditionKind.FrozenIn).Missing);
        Assert.Null(Sim.Refusal(w, free));
    }

    /// No action: the thaw takes its Frozen down past the line, and the condition is gone.
    [Fact]
    public void AFrozenCarcass_ClearsAsItThaws_WithNoAction()
    {
        var (w, carcass) = AFrozenCarcass(tempC: 15);
        Assert.True(FrozenIn(w, carcass));
        int waited = 0;
        while (FrozenIn(w, carcass) && waited < 4 * 1440)
            waited += Sim.Step(w, new Wait(P), 60).MinutesElapsed;
        Assert.False(FrozenIn(w, carcass), $"still frozen in after {waited} minutes of thaw");
        Assert.Null(Sim.Refusal(w, new Butcher(P, carcass.Index, ButcherMode.QuickStrip)));
    }

    /// Lifting and turning it is what hands do: a wolf gnaws a frozen carcass where it lies.
    [Fact]
    public void AnAnimal_FeedsOnAFrozenCarcass_WhereItLies()
    {
        var (w, carcass) = AFrozenCarcass();
        var wolf = PlannerTests.Animal(w, Species.Wolf, carcass.Tile);
        Assert.Null(Conditions.Refusal(w, wolf.Id, carcass));
    }

    /// An NPC after meat breaks a frozen-in carcass free with its knife, then butchers it; with no stone or blade it passes it over.
    [Fact]
    public void AnNpc_BreaksAFrozenCarcassFree_ThenButchersIt()
    {
        var (w, carcass) = AFrozenCarcass();
        w.Agents.Remove(P);
        var npc = w.Agent(Npc.Spawn(w, carcass.Tile));
        var pack = (npc.Mind).Pack;
        TestKit.ClearResources(pack);
        pack.Gear.Clear();
        npc.Body.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(npc.Body);
        var map = Map.Of(w); // no ground to forage: the carcass is the food
        w.PoolCache = [];
        for (int x = 0; x < map.Width; x++)
            for (int y = 0; y < map.Height; y++) w.PoolCache[new TileId(x, y)] = [];
        TestKit.Observe(w, npc);
        Assert.IsNotType<BreakFree>(Minds.Decide(w, npc, []).Item1);
        Assert.IsNotType<Butcher>(Minds.Decide(w, npc, []).Item1);

        pack.Gear.Add(Items.Make("flint_knife"));
        (npc.Mind).Plan = null;
        var (free, _) = Minds.Decide(w, npc, []);
        Assert.Equal(new BreakFree(npc.Id, carcass.Index), free);
        Assert.Equal(Work.BrokeFree.Words, Sim.Step(w, free, Verbs.UntilDoneMinutes).Reason);
        Assert.IsType<Butcher>(Minds.Decide(w, npc, []).Item1);
    }
}
