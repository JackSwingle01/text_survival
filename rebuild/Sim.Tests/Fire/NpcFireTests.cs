using CsCheck;
using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// The NPC's fire (#270): it plans, strikes and tends by Fire.Forecast alone. Each world is hand-built, with no animals.
public class NpcFireTests(ITestOutputHelper output)
{
    static (World World, Agent Npc) Alone(double tempC)
    {
        var w = ConservationWorlds.Bare(tempC);
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        TestKit.ClearResources(MindOf(npc).Pack);
        return (w, npc);
    }


    static FireState Pit(World w, TileId tile)
    {
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        return pit;
    }

    static FireState Burning(World w, TileId tile, Resource fuel, double kg)
    {
        var pit = Pit(w, tile);
        Fire.AddFuel(pit, fuel, kg);
        Fire.IgniteAll(pit);
        return pit;
    }

    static FireForecast ForecastAtCamp(World w, Agent npc, double hours)
    {
        var camp = Map.Of(w).Camp;
        var fuel = Items.CopyResources(MindOf(npc).Pack);
        if (w.Tiles.GetValueOrDefault(camp)?.Pile is { } pile) Items.AddAll(fuel, Items.CopyResources(pile));
        var starter = Fire.Starters.Where(t => Items.Tool(MindOf(npc).Pack, t) != null).Cast<ToolType?>().FirstOrDefault();
        return Fire.Forecast(new FireAsk(Fire.CurrentPitAt(w, camp), PitType.Open, fuel, starter, hours, WindLevel: 0));
    }

    /// Each has looked about by day first: the dark shows a person none of the ground they do not already know.
    static void Nightfall(World w)
    {
        foreach (var a in w.Agents.Values) Memories.Glance(w, a);
        while (!Weather.IsDarkOut(w, w.Minute)) w.Minute += 30;
    }

    static bool Struck(WorldEvent e, AgentId who) => e is FireLit l && l.By == who || e is FireStartFailed f && f.Who == who;

    /// Struck, or picked up one of the fuels the forecast named.
    static void StruckOrFetching(List<WorldEvent> log, AgentId who, FireForecast before)
    {
        var named = before.Missing.SelectMany(m => m.AnyOf).ToHashSet();
        bool struck = log.Any(e => Struck(e, who));
        bool fetching = log.Any(e => e is PickedUp p && p.Who == who && named.Contains(p.Resource));
        Assert.True(struck || fetching, $"neither struck nor fetched ({string.Join(", ", before.Missing)}): {string.Join("; ", log.Where(e => e is Moved or Gathered or FireLit or FireStartFailed or PlanRefused).Take(20))}");
    }

    // ---- the two states the NPCs died in (#258) ----

    [Fact]
    public void SticksOnly_WaterWanted_ItStrikesOrFetches_ThenDrinks()
    {
        var (w, npc) = Alone(-5);
        TestKit.SnowOn(w, npc.Tile);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Tinder, 0.2);
        TestKit.Give(pack, Resource.Stick, 4.4);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        Assert.False(Work.CanDrinkHere(w, npc.Tile));
        var before = ForecastAtCamp(w, npc, 1);
        var first = NpcDriver.Live(w, npc.Id, w.Minute + 10);
        StruckOrFetching(first, npc.Id, before);
        var rest = NpcDriver.Live(w, npc.Id, w.Minute + 230);
        output.WriteLine(string.Join("\n", first.Concat(rest).Where(e => e is FireLit or FireStartFailed or FuelAdded or Drank or TransformationFinished)));
        Assert.Contains(first.Concat(rest), e => e is Drank d && d.Who == npc.Id);
    }

    [Fact]
    public void OakOnThePile_WarmthWanted_ItStrikesOrFetches_ThenBurnsTheOak()
    {
        var (w, npc) = Alone(-10);
        var camp = Map.Of(w).Camp;
        Pit(w, camp);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Tinder, 0.2);
        TestKit.Give(pack, Resource.Stick, 4.7);
        TestKit.Give(pack, Resource.Water, 2);
        TestKit.Give(Items.PileAt(w, camp), Resource.OakBranch, 16);
        npc.Body.CoreTempF = 96.0;
        var before = ForecastAtCamp(w, npc, 8);
        var first = NpcDriver.Live(w, npc.Id, w.Minute + 10);
        StruckOrFetching(first, npc.Id, before);
        var rest = NpcDriver.Live(w, npc.Id, w.Minute + 230);
        var log = first.Concat(rest).ToList();
        output.WriteLine(string.Join("\n", log.Where(e => e is FireLit or FireStartFailed or FuelAdded or Gathered)));
        Assert.Contains(log, e => e is FuelAdded f && f.By == npc.Id && f.Fuel == Resource.OakBranch);
        Assert.True(Fire.CurrentPitAt(w, camp) is { } pit && Fire.IsActive(pit), "no fire burns at camp at the end");
    }

    /// The forecast mixes pack and pile, so the pile's dry tinder makes the pack's damp tinder light: it takes it and strikes.
    [Fact]
    public void DampTinderInThePack_DryTinderOnThePile_ItStrikes()
    {
        var (w, npc) = Alone(-10);
        var camp = Map.Of(w).Camp;
        Pit(w, camp);
        var pack = MindOf(npc).Pack;
        Items.AddKg(pack, Resource.Tinder, 0.06, [new HeldEffect(EffectKind.Wet, 0.5, false)]);
        TestKit.Give(pack, Resource.Stick, 4.7);
        TestKit.Give(pack, Resource.Water, 2);
        var pile = Items.PileAt(w, camp);
        TestKit.Give(pile, Resource.Tinder, 0.1);
        TestKit.Give(pile, Resource.OakBranch, 16);
        npc.Body.CoreTempF = 96.0;
        Assert.Equal(Resource.Tinder, ForecastAtCamp(w, npc, 8).Strike?.Tinder);
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 10);
        Assert.Contains(log, e => Struck(e, npc.Id));
    }

    // ---- each use of the fire: the forecast names a missing fuel, and it goes for it ----

    /// No forage anywhere near, and a pile it remembers two tiles east holding the fuel: the only source of it.
    static TileId RememberedPileEast(World w, Agent npc, Resource fuel, double kg)
    {
        var camp = Map.Of(w).Camp;
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(camp.X + dx, camp.Y + dy))) w.PoolCache[new TileId(camp.X + dx, camp.Y + dy)] = [];
        var at = new TileId(camp.X + 2, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable());
        TestKit.Give(Items.PileAt(w, at), fuel, kg);
        Memory.Of(npc).Places[at] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [fuel] = kg } };
        return at;
    }

    void StepsToward(World w, Agent npc, TileId at, Resource fuel, FireForecast forecast, Goal? plan = null)
    {
        Assert.Contains(forecast.Missing, m => m.AnyOf.Contains(fuel));
        var (a, _) = DecideAfterPacking(w, npc);
        output.WriteLine($"{a}; missing {string.Join(", ", forecast.Missing)}");
        var travel = Assert.IsType<Travel>(a);
        Assert.True(MapGen.Manhattan(Map.Step(npc.Tile, travel.Dir), at) < MapGen.Manhattan(npc.Tile, at), $"walked {travel.Dir}, away from {at}");
        if (plan != null) Assert.Equal(plan, MindOf(npc).Plan?.Goal);
    }

    /// Cold at camp with no tinder: the forecast names tinder, and it goes for the tinder.
    [Fact]
    public void Warmth_ForTheTinderTheForecastNames()
    {
        var (w, npc) = Alone(-10);
        TakeItsBlades(npc);
        TestKit.Give(MindOf(npc).Pack, Resource.Stick, 3);
        TestKit.Give(MindOf(npc).Pack, Resource.Water, 2);
        var at = RememberedPileEast(w, npc, Resource.Tinder, 1);
        npc.Body.CoreTempF = 96.0;
        StepsToward(w, npc, at, Resource.Tinder, ForecastAtCamp(w, npc, 1), Goal.Warmth);
    }

    static void TakeItsBlades(Agent npc) =>
        MindOf(npc).Pack.Gear.RemoveAll(g => Items.GearKinds[g.Kind].Capabilities.Contains(Capability.Cutting));

    /// Cold at camp with a blade and sticks and no tinder: it shaves some and lights its fire, and goes nowhere for it.
    [Fact]
    public void WithABladeAndADampStick_ItShavesItsTinder_AndLightsTheFire()
    {
        var (w, npc) = Alone(-10);
        NoForageNear(w, npc.Tile);
        var pack = MindOf(npc).Pack;
        pack.Gear.Add(Items.Make("flint_knife"));
        Items.AddKg(pack, Resource.Stick, 3, [new HeldEffect(EffectKind.Wet, 0.35, false)]);
        TestKit.Give(pack, Resource.Water, 2);
        npc.Body.CoreTempF = 96.0;
        var (a, _) = DecideAfterPacking(w, npc);
        Assert.Equal("shaved_tinder", Assert.IsType<Make>(a).Recipe);
        var events = Sim.Advance(w, 90);
        Assert.Contains(events, e => e is FireLit lit && lit.By == npc.Id);
    }

    /// Thirsty and not cold, with snow about: the fire that melts it wants tinder as much as one for warmth does.
    [Fact]
    public void ThirstyByDay_ItShavesTinderForAFireToMeltSnowOn()
    {
        var (w, npc) = Alone(-10);
        NoForageNear(w, npc.Tile);
        TestKit.EditGround(w, npc.Tile, (g, sub) => new Ground.Column(g, sub).AddSnow(0.3 / Ground.FreshSnowDepthM(1)));
        var pack = MindOf(npc).Pack;
        pack.Gear.Add(Items.Make("flint_knife"));
        Items.AddKg(pack, Resource.Stick, 3, [new HeldEffect(EffectKind.Wet, 0.35, false)]);
        npc.Body.HydrationMl = 0.15 * Body.MaxHydrationMl;
        var (a, _) = DecideAfterPacking(w, npc);
        Assert.Equal("shaved_tinder", Assert.IsType<Make>(a).Recipe);
        Assert.Equal(Goal.Water, MindOf(npc).Plan?.Goal);
    }

    /// Away from camp by night, the blade it carries and the sticks it remembers there make a fire at camp worth going back for.
    [Fact]
    public void TheSticksOnTheCampPile_CountAsTinderFromAfar()
    {
        var (w, npc) = Alone(-10);
        Nightfall(w);
        var camp = Map.Of(w).Camp;
        NoForageNear(w, camp);
        MindOf(npc).Pack.Gear.Add(Items.Make("flint_knife"));
        TestKit.Give(Items.PileAt(w, camp), Resource.Stick, 5);
        TestKit.Give(Items.PileAt(w, camp), Resource.BirchBranch, 40);
        Memories.Receipt(w, npc, camp);
        npc.Tile = new TileId(camp.X + 1, camp.Y);
        var events = Sim.Advance(w, 120);
        Assert.Contains(events, e => e is FireLit lit && lit.By == npc.Id && lit.Tile == camp);
    }

    /// Warm, by night, with too few sticks for the night: the forecast names more, and it goes for them.
    [Fact]
    public void TonightsFire_ForTheFuelTheForecastNames()
    {
        var (w, npc) = Alone(-10);
        Nightfall(w);
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.3);
        TestKit.Give(MindOf(npc).Pack, Resource.Stick, 0.5);
        TestKit.Give(MindOf(npc).Pack, Resource.Water, 2);
        var at = RememberedPileEast(w, npc, Resource.Stick, 20);
        Assert.True(Weather.IsDarkOut(w, w.Minute));
        StepsToward(w, npc, at, Resource.Stick, ForecastAtCamp(w, npc, 8), Goal.Warmth);
    }

    /// Two tiles from camp by night, warm, with nothing to strike with: the camp fire it remembers outlasting the night
    /// is fire enough, as it is when it stands beside it.
    [Fact]
    public void FromAway_TheCampFireItRemembers_CountsTowardTonight()
    {
        var (w, npc) = Alone(15);
        Nightfall(w);
        TestKit.Give(MindOf(npc).Pack, Resource.Water, 2);
        var camp = Map.Of(w).Camp;
        var away = new TileId(camp.X + 2, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(away).IsPassable());
        Burning(w, camp, Resource.Stick, 10); // seen burning from where it stands, so the hours it remembers are kept
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, FireHours = 48 };
        npc.Tile = away;
        Minds.Decide(w, npc, []);
        Assert.NotEqual(Goal.Warmth, MindOf(npc).Plan?.Goal);
    }

    /// Two tiles from camp by night with no starter, and the camp fire it remembers will outlast the walk back but not
    /// the night: it gathers fuel for it before going home, here or on the richer tile on the way.
    [Fact]
    public void FromAway_WithNoStarter_ALitCampFireShortOfTonight_StillWantsFuel()
    {
        var (w, npc) = Alone(15);
        Nightfall(w);
        TestKit.Give(MindOf(npc).Pack, Resource.Water, 2);
        MindOf(npc).Pack.Gear.RemoveAll(g => Fire.Starters.Any(t => Items.Def(g).Tool == t));
        Assert.DoesNotContain(Fire.Starters, t => Items.Tool(MindOf(npc).Pack, t) != null);
        var camp = Map.Of(w).Camp;
        var away = new TileId(camp.X + 2, camp.Y);
        Burning(w, camp, Resource.Stick, 10);
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, FireHours = 3 };
        npc.Tile = away;
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{a}; plan {MindOf(npc).Plan}");
        var plan = MindOf(npc).Plan;
        Assert.Equal(Goal.Warmth, plan?.Goal);
        Assert.NotEqual(camp, TargetOf(npc));
        if (a is Gather g) Assert.True(g.Focus == ForageFocus.Fuel || Pools.Def(w, new PoolId(npc.Tile, g.Pool)) is TreePool, $"{a} is no fuel"); // the fire lights a tree here
        else Assert.Equal(Direction.West, Assert.IsType<Travel>(a).Dir); // toward the plan's tile, between here and camp
    }

    /// Parched by day with no water near and too few sticks for a melt: it goes for the sticks the forecast names.
    [Fact]
    public void Melting_ForTheFuelTheForecastNames()
    {
        var (w, npc) = Alone(-5);
        TestKit.SnowOn(w, npc.Tile);
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.3);
        TestKit.Give(MindOf(npc).Pack, Resource.Stick, 0.2);
        var at = RememberedPileEast(w, npc, Resource.Stick, 20);
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl;
        Assert.False(Weather.IsDarkOut(w, w.Minute));
        StepsToward(w, npc, at, Resource.Stick, ForecastAtCamp(w, npc, 1), Goal.Water);
    }

    /// Hungry, with meat on a fire that will die before it cooks and nothing to feed it: it goes for fuel.
    [Fact]
    public void Cooking_ForTheFuelTheForecastNames()
    {
        var (w, npc) = Alone(-5);
        var camp = Map.Of(w).Camp;
        Burning(w, camp, Resource.Stick, 0.3);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 2);
        Items.AddPiece(pack, Resource.RawMeat, 0.4);
        Assert.NotEqual(StepOutcome.Refused, Sim.Step(w, new PutOn(npc.Id, "cook_meat"), 1).Outcome);
        var at = RememberedPileEast(w, npc, Resource.Stick, 20);
        npc.Body.CaloriesKcal = 0;
        StepsToward(w, npc, at, Resource.Stick, ForecastAtCamp(w, npc, 1));
    }

    /// A fire with fuel for a thawed cut but not a frozen one (it cooks slower): the plan forecasts the piece it would put on.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Cooking_ForecastsWithTheFrozenPieceItWouldPutOn(bool frozen, bool putsOn)
    {
        var (w, npc) = Alone(-5);
        Burning(w, Map.Of(w).Camp, Resource.Stick, 1);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 2);
        Items.AddPiece(pack, Resource.RawMeat, 0.4, frozen ? [new(EffectKind.Frozen, 1, false)] : []);
        npc.Body.CaloriesKcal = 0;
        MindOf(npc).Plan = new Plan(Goal.Food, Priority.Need, w.Minute, 600);
        var (a, _) = Minds.Decide(w, npc, []);
        output.WriteLine(a.ToString());
        Assert.Equal(putsOn, a is PutOn);
    }

    // ---- room in the pack: it counts only what it carries home (#718) ----

    static void NoForageNear(World w, TileId around)
    {
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(around.X + dx, around.Y + dy))) w.PoolCache[new TileId(around.X + dx, around.Y + dy)] = [];
    }

    /// A pile it remembers, dx tiles east of camp (west when negative).
    static TileId RememberedPile(World w, Agent npc, int dx, Resource r, double kg)
    {
        var camp = Map.Of(w).Camp;
        var at = new TileId(camp.X + dx, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable());
        TestKit.Give(Items.PileAt(w, at), r, kg);
        Memory.Of(npc).Places[at] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [r] = kg } };
        return at;
    }

    /// Logs, which the fire plan wants, fill the pack but for kg. At camp they go on the pile with the rest of what lies above the kit.
    static void RoomLeft(Agent npc, double kg) => TestKit.Give(MindOf(npc).Pack, Resource.BirchBranch, Items.PackRoomKg(MindOf(npc).Pack) - kg);

    /// By night with too few sticks, two stick piles two tiles out, one richer than the night wants and one poorer: it
    /// fetches from the rich one, more than the poor one holds. (Its pack is emptied at camp but for the kit, #719.)
    [Fact]
    public void OfTwoPiles_ItFetchesFromTheOneThatHoldsItsWant()
    {
        var (w, npc) = Alone(-10);
        Nightfall(w);
        var camp = Map.Of(w).Camp;
        NoForageNear(w, camp);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Tinder, 0.3);
        TestKit.Give(pack, Resource.Stick, 0.6);
        var rich = RememberedPile(w, npc, 2, Resource.Stick, 30);
        var poor = RememberedPile(w, npc, -2, Resource.Stick, 2);
        var log = new List<WorldEvent>();
        for (int i = 0; i < 60 && !log.Any(e => e is PickedUp); i++) log.AddRange(Sim.Advance(w, 1));
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or PickedUp)));
        var took = Assert.IsType<PickedUp>(log.Single(e => e is PickedUp));
        Assert.Equal(rich, took.Tile);
        Assert.True(took.Kg > 2, $"took {took.Kg:F2} kg");
    }

    /// By night, the camp pile's tinder soaked and no dry tinder anywhere: a tile from camp, having seen the pile, it lacks
    /// tinder as it does standing at camp; it does not walk back to strike with what it remembers as dry.
    [Fact]
    public void SoakedTinderOnTheCampPile_IsLackedFromAfar_AsAtCamp()
    {
        var (w, npc) = Alone(-10);
        TakeItsBlades(npc);
        Nightfall(w);
        var camp = Map.Of(w).Camp;
        NoForageNear(w, camp);
        var pile = Items.PileAt(w, camp);
        Items.AddKg(pile, Resource.Tinder, 2, [new HeldEffect(EffectKind.Wet, 1, false)]);
        TestKit.Give(pile, Resource.Stick, 5);
        Memories.Receipt(w, npc, camp);
        var atCamp = new List<WorldEvent>();
        Minds.Decide(w, npc, atCamp);
        npc.Tile = new TileId(camp.X + 1, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(npc.Tile).IsPassable());
        var away = new List<WorldEvent>();
        var (a, _) = Minds.Decide(w, npc, away);
        output.WriteLine($"at camp: {string.Join(", ", atCamp)}\naway: {a}; {string.Join(", ", away)}");
        Assert.Contains(atCamp, e => e is NeedDropped { Goal.Kind: GoalKind.Warmth } d && d.Reason.Contains("tinder"));
        // Passed over for the same reason as at camp, it is told once: the decision holds why.
        Assert.Contains("tinder", MindOf(npc).PassedOver!.Single(d => d.Goal == Goal.Warmth).Reason);
    }

    /// Cold a tile from camp with no tinder, its pack full of logs but for 1 kg: a forage stint whose whole find, mostly
    /// stone, is more than the pack's room is planned for its tinder, not lacked for room; with moss, a continuous dressing, in the pack too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AForageStintHeavierThanTheRoom_IsPlannedForItsTinder(bool moss)
    {
        var (w, npc) = Alone(-10);
        TakeItsBlades(npc);
        var camp = Map.Of(w).Camp;
        NoForageNear(w, camp);
        var forageAt = new TileId(camp.X - 3, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(forageAt).IsPassable());
        // Mostly stone: the stint's whole find is far heavier than its tinder.
        w.PoolCache![forageAt] = [new ForagePool("forage", 1.0, [new(Resource.Tinder, 1, 0.03, 0.1), new(Resource.Stone, 4, 0.5, 1.0)])];
        TestKit.Give(MindOf(npc).Pack, Resource.Stick, 1);
        if (moss) TestKit.Give(MindOf(npc).Pack, Resource.SphagnumMoss, 0.2);
        RoomLeft(npc, 1.0);
        npc.Tile = new TileId(camp.X + 1, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(npc.Tile).IsPassable());
        npc.Body.CoreTempF = 96.0;
        var events = new List<WorldEvent>();
        var (a, _) = Minds.Decide(w, npc, events);
        output.WriteLine($"{a}; {MindOf(npc).Plan}; {string.Join(", ", events)}");
        Assert.DoesNotContain(events, e => e is NeedDropped d && d.Reason.Contains("room in the pack"));
        Assert.Equal(Direction.West, Assert.IsType<Travel>(a).Dir);
        Assert.Equal(forageAt, TargetOf(npc));
    }

    /// By night a tile from the camp it shares with a friend, with 5 kg of logs and 0.7 kg of room: of a pile of 1 kg
    /// sticks a tile off and one of light sticks farther, it goes for the one whose sticks it can carry.
    [Fact]
    public void WithLogs_ItPassesThePileWhosePiecesWontFit_ForOneWhoseDo()
    {
        var (w, npc) = Alone(-10);
        Nightfall(w);
        var camp = Map.Of(w).Camp;
        NoForageNear(w, camp);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Tinder, 0.3);
        TestKit.Give(pack, Resource.BirchBranch, 5);
        RoomLeft(npc, 0.7);
        var friend = w.Agent(Npc.Spawn(w, camp));
        Opinion.Set(npc, friend, 0.9);
        npc.Tile = new TileId(camp.X - 1, camp.Y);
        var heavy = new TileId(camp.X - 2, camp.Y);
        Items.AddPieces(Items.PileAt(w, heavy), Resource.Stick, Enumerable.Repeat(1.0, 10));
        Memory.Of(npc).Places[heavy] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Stick] = 10 }, PileLightestKg = new() { [Resource.Stick] = 1.0 } };
        var light = new TileId(camp.X, camp.Y + 3);
        Assert.True(Map.Of(w).TerrainAt(light).IsPassable());
        Items.AddPieces(Items.PileAt(w, light), Resource.Stick, Enumerable.Repeat(0.1, 50));
        Memory.Of(npc).Places[light] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Stick] = 5 }, PileLightestKg = new() { [Resource.Stick] = 0.1 } };
        var log = new List<WorldEvent>();
        for (int i = 0; i < 60 && !log.Any(e => e is PickedUp); i++)
        {
            log.AddRange(Sim.Advance(w, 1));
            Assert.NotEqual(heavy, npc.Tile);
        }
        output.WriteLine(string.Join("\n", log.Where(e => e is Moved or PickedUp or NeedDropped)));
        Assert.DoesNotContain(log, e => e is NeedDropped d && d.Who == npc.Id && d.Reason.Contains("room in the pack"));
        Assert.Equal(light, Assert.IsType<PickedUp>(log.First(e => e is PickedUp)).Tile);
    }

    // ---- listed equals stepped ----

    public enum PitKind { None, Cold, Glowing, Burning }

    public sealed record Case(PitKind Pit, (Resource Fuel, double Kg)[] Pack, (Resource Fuel, double Kg)[] Pile, bool Starter, bool Night, bool Cold)
    {
        public override string ToString() =>
            $"pit {Pit}, pack [{string.Join(", ", Pack.Select(p => $"{p.Fuel} {p.Kg:0.00}"))}], pile [{string.Join(", ", Pile.Select(p => $"{p.Fuel} {p.Kg:0.00}"))}], starter {Starter}, night {Night}, cold {Cold}";
    }

    static readonly Resource[] Fuels = [.. Fire.Props.Keys.Order()];

    static readonly Gen<(Resource, double)> FuelGen = Gen.Select(Gen.Int[0, Fuels.Length - 1], Gen.Double[0.05, 6], (i, kg) => (Fuels[i], kg));

    static readonly Gen<Case> Cases = Gen.Select(Gen.Enum<PitKind>(), FuelGen.Array[0, 4], FuelGen.Array[0, 3], Gen.Bool, Gen.Bool, Gen.Bool,
        (pit, pack, pile, starter, night, cold) => new Case(pit, pack, pile, starter, night, cold));

    /// Random packs, piles and pits at camp: a StartFire or AddFuel it chooses is never refused, and holding a fire plan
    /// with no fire burning, it strikes or goes to fetch.
    [Fact]
    public void ListedEqualsStepped()
    {
        Cases.Check(c =>
        {
            var (w, npc) = Alone(-10);
            var camp = Map.Of(w).Camp;
            if (c.Night) Nightfall(w);
            var pack = MindOf(npc).Pack;
            if (!c.Starter) pack.Gear.RemoveAll(g => Fire.Starters.Any(t => Items.Def(g).Tool == t));
            foreach (var (r, kg) in c.Pack) Items.AddKg(pack, r, kg);
            foreach (var (r, kg) in c.Pile) Items.AddKg(Items.PileAt(w, camp), r, kg);
            TestKit.Give(pack, Resource.Water, 2);
            if (c.Pit == PitKind.Cold) Fire.AddFuel(Pit(w, camp), Resource.BirchBranch, 2);
            if (c.Pit == PitKind.Glowing)
            {
                var embers = Pit(w, camp);
                (embers.HasEmbers, embers.EmberDurationHours, embers.EmberHoursRemaining, embers.EmberStartTempF) = (true, 1, 1, 600);
            }
            if (c.Pit == PitKind.Burning) Burning(w, camp, Resource.Stick, 0.5);
            npc.Body.CoreTempF = c.Cold ? 96.0 : 98.6;
            var (a, _) = Minds.Decide(w, npc, []);
            var why = $"{c}: chose {a}";
            if (a is StartFire or AddFuel) Assert.True(Sim.Refusal(w, a) == null, $"{why}, refused: {Sim.Refusal(w, a)}");
            if (MindOf(npc).Plan?.Goal == Goal.Warmth && !(Fire.CurrentPitAt(w, camp) is { } p && (Fire.IsActive(p) || p.HasEmbers)))
                Assert.True(a is StartFire or Travel or Gather or PickUp or PutDown, $"{why}, holding a warmth plan with no fire");
        }, iter: 150);
    }
}
