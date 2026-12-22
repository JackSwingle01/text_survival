using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// The trip kit (#719): setting out from camp, an NPC carries the kit and leaves the rest on the camp pile.
public class NpcKitTests(ITestOutputHelper output)
{
    /// A bare world with only the NPC, at camp by day, its pack emptied, the camp's water and food stores full, and one place it
    /// knows of to fetch from.
    internal static (World World, Agent Npc, TileId Camp) Alone(PoolDef source)
    {
        var w = ConservationWorlds.Bare(0);
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        var pack = MindOf(npc).Pack;
        TestKit.ClearResources(pack);
        pack.Gear.Clear();
        var camp = Map.Of(w).Camp;
        w.PoolCache = [];
        for (int dx = -13; dx <= 13; dx++)
            for (int dy = -13; dy <= 13; dy++)
                if (Map.Of(w).InBounds(new TileId(camp.X + dx, camp.Y + dy))) w.PoolCache[new TileId(camp.X + dx, camp.Y + dy)] = [];
        var at = new TileId(camp.X - 3, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(at).IsPassable());
        w.PoolCache[at] = [source];
        NpcStockTests.Stocked(w, camp);
        TestKit.Observe(w, npc);
        return (w, npc, camp);
    }

    internal static ForagePool Sticks => new("forage", 1.0, [new(Resource.Stick, 1, 0.1, 0.5)]);

    static void Give(Agent npc, params string[] gear) => MindOf(npc).Pack.Gear.AddRange(gear.Select(k => Items.Make(k)));

    /// Steps the world until the NPC first stands off camp: what it set out with.
    List<WorldEvent> SetOut(World w, Agent npc, TileId camp)
    {
        var log = new List<WorldEvent>();
        for (int i = 0; i < 120 && npc.Tile == camp; i++) log.AddRange(Sim.Advance(w, 1));
        output.WriteLine(string.Join("\n", log.Where(e => e is PutOnPile or PickedUp or Moved or NeedDropped)));
        Assert.NotEqual(camp, npc.Tile);
        return log;
    }

    static int Lights(Inventory inv) => Items.PiecesOf(inv, Resource.Tinder).Count(p => !Conditions.Blocked(Wetness.WaterOf(p), ItemUse.Spark));

    /// Alone at camp in a hard frost with a striker and only soaked, frozen tinder, a well-fed fire beside it or none.
    static (World World, Agent Npc, TileId Camp) WithSoakedTinder(bool byAFire)
    {
        var (w, npc, camp) = Alone(Sticks);
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, -12, 0, 0, 0.1, WindDirection.Calm);
        Give(npc, "fire_striker", "flint_knife");
        for (int i = 0; i < 5; i++) Items.AddKg(MindOf(npc).Pack, Resource.Tinder, Verbs.TinderKg, [new(EffectKind.Wet, 0.8, false), new(EffectKind.Frozen, 1, false)]);
        if (byAFire) IdleTierTests.Burning(w, camp);
        return (w, npc, camp);
    }

    [Fact]
    public void SettingOutFromAFire_ItDriesItsSoakedTinderFirst()
    {
        var (w, npc, camp) = WithSoakedTinder(byAFire: true);
        Assert.Equal(0, Lights(MindOf(npc).Pack));
        SetOut(w, npc, camp);
        Assert.Equal(5, Lights(MindOf(npc).Pack));
    }

    [Fact]
    public void WithNothingToDryItBy_ItSetsOutWithTheTinderItHas()
    {
        var (w, npc, camp) = WithSoakedTinder(byAFire: false);
        SetOut(w, npc, camp);
        Assert.Equal(0, Lights(MindOf(npc).Pack));
    }

    [Fact]
    public void WithDryTinderOnThePile_ItTakesThat_AndLeavesTheSoaked()
    {
        var (w, npc, camp) = WithSoakedTinder(byAFire: false);
        TestKit.Give(Items.PileAt(w, camp), Resource.Tinder, 1);
        SetOut(w, npc, camp);
        Assert.Equal(5, Lights(MindOf(npc).Pack));
        Assert.Equal(5, Items.PiecesOf(MindOf(npc).Pack, Resource.Tinder).Count());
    }

    static double HandfulKcal(Resource r) => Items.Resources[r].MaxPieceKg * Items.Resources[r].KcalPerKg;

    static double Kcal(Inventory inv) => Items.KgByResource(inv).Sum(x => x.Value * Items.Resources[x.Key].KcalPerKg);

    [Fact]
    public void SettingOutOnAForageTrip_ItLeavesWithTheKitOnly()
    {
        var (w, npc, camp) = Alone(Sticks);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Stick, 5);
        TestKit.Give(pack, Resource.Tinder, 1);
        TestKit.Give(pack, Resource.Water, 3);
        TestKit.Give(pack, Resource.Nuts, 0.25);
        TestKit.Give(pack, Resource.Berries, 3);
        Give(npc, "staff", "flint_tipped_spear", "flint_knife", "hand_drill", "fire_striker");
        Assert.Equal(3000, Kcal(pack), 1);
        double pileWater = Items.Have(Items.PileAt(w, camp), Resource.Water);
        SetOut(w, npc, camp);
        var pile = w.Tiles[camp].Pile!;
        Assert.Equal(["fire_striker", "flint_knife", "flint_tipped_spear"], pack.Gear.Select(g => g.Kind).Order());
        Assert.Equal(["hand_drill", "staff"], pile.Gear.Select(g => g.Kind).Order());
        Assert.InRange(Items.Have(pack, Resource.Water), 0, 1.5 + 1e-9);
        Assert.InRange(Kcal(pack), 0, 500 + HandfulKcal(Resource.Berries)); // whole handfuls: the last may run over
        Assert.True(Items.Have(pack, Resource.Nuts) > 0, "the densest food is the kit's");
        Assert.Equal(5 * Verbs.TinderKg, Items.Have(pack, Resource.Tinder), 6);
        Assert.Equal(0, Items.Have(pack, Resource.Stick));
        Assert.Equal(5, Items.Have(pile, Resource.Stick), 6);
        Assert.Equal(3 - Items.Have(pack, Resource.Water), Items.Have(pile, Resource.Water) - pileWater, 6);
    }

    /// An NPC with a knife and striker, and a known find of deadwood so many tiles west of its camp, under more snow than the find is high.
    static (World World, Agent Npc, TileId Camp, LocationFeature Find) WithABuriedFind(int tilesAway)
    {
        var stock = new StockPool("Deadfall", "Gather deadwood", StockKind.Harvest, 5, [new StockItem(Resource.Stick, 8, 0.4, 168)], RevealAtHours: 1);
        var (w, npc, camp) = Alone(stock);
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, -12, 0, 0, 0.1, WindDirection.Calm);
        w.PoolCache![new TileId(camp.X - 3, camp.Y)] = [];
        var at = new TileId(camp.X - tilesAway, camp.Y);
        w.PoolCache[at] = [stock];
        Memory.Of(npc).Discovered.Add(new PoolId(at, 0));
        TestKit.EditGround(w, at, (g, sub) => new Ground.Column(g, sub).AddSnow((stock.PlacementHeightM + 0.2) / Ground.FreshSnowDepthM(1)));
        Give(npc, "flint_knife", "fire_striker");
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.25);
        return (w, npc, camp, new LocationFeature(LocationFeatureKind.Pool, at, 0));
    }

    /// Snow over a source is only more work with a shovel: the plan counts the digging, digs, then gathers, whether it walks there or stands on it.
    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void ABuriedFind_IsDugOut_ThenGatheredFrom(int tilesAway)
    {
        var (w, npc, _, find) = WithABuriedFind(tilesAway);
        Assert.Null(Conditions.ClearMinutes(w, npc.Id, find));
        Give(npc, "bone_shovel");
        Assert.Equal(Work.DigMinutes(w, find.Tile), Conditions.ClearMinutes(w, npc.Id, find));
        var did = new List<Activity>();
        for (int i = 0; i < 600 && !did.Any(a => a is Gather); i++)
        {
            Sim.Advance(w, 1);
            if (npc.Mind.Choice is { } now && did.LastOrDefault() != now) did.Add(now);
        }
        int dug = did.FindIndex(a => a is DigOut), gathered = did.FindIndex(a => a is Gather);
        Assert.True(dug >= 0 && gathered > dug, string.Join("\n", did));
    }

    [Fact]
    public void ATripToABuriedFind_KeepsTheShovel_AndItsDiggingIsNotGatheredForToo()
    {
        var (w, npc, camp, find) = WithABuriedFind(3);
        Give(npc, "bone_shovel");
        SetOut(w, npc, camp);
        Assert.Contains(MindOf(npc).Pack.Gear, g => g.Kind == "bone_shovel");
        int Planned() => MindOf(npc).Steps.Single(s => s.Verb == StepVerb.Gather).WorkMinutes;
        int planned = Planned(), digging = Work.DigMinutes(w, find.Tile);
        for (int i = 0; i < 300 && npc.Mind.Choice is not DigOut; i++) Sim.Advance(w, 1);
        Assert.IsType<DigOut>(npc.Mind.Choice);
        Assert.InRange(Planned(), 1, planned - digging);
    }

    /// Someone else finishes the carcass while it packs: it goes on packing, and learns on arrival.
    [Fact]
    public void ACarcassGoneWhileItPacks_IsNoSourceToPackFor()
    {
        var (w, npc, camp) = Alone(Sticks);
        Give(npc, "flint_knife", "fire_striker");
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.25);
        for (int i = 0; i < 120 && !MindOf(npc).Steps.Any(s => s.Verb == StepVerb.Pack); i++) Sim.Advance(w, 1);
        MindOf(npc).Steps.Insert(1, new PlanStep(StepVerb.Butcher, new TileId(camp.X - 3, camp.Y), Index: 999, WorkMinutes: 30));
        Assert.Null(Record.Exception(() => Minds.Decide(w, npc, [])));
    }

    /// The same trip for logs off a stand of trees keeps an axe that a trip for sticks leaves on the pile.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATripThatFellsATree_KeepsAnAxe(bool fells)
    {
        var (w, npc, camp) = Alone(fells ? new TreePool("trees", Resource.BirchFirewood, 60) : Sticks);
        var at = new TileId(camp.X - 3, camp.Y);
        Memory.Of(npc).Places[at] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Trees = fells };
        Give(npc, "flint_tipped_spear", "ground_stone_axe", "flint_knife", "fire_striker");
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.25);
        SetOut(w, npc, camp);
        Assert.Equal(fells, MindOf(npc).Pack.Gear.Any(g => g.Kind == "ground_stone_axe"));
        Assert.Equal(!fells, w.Tiles.GetValueOrDefault(camp)?.Pile?.Gear.Any(g => g.Kind == "ground_stone_axe") ?? false);
    }

    /// A kit piece the pack lacks is taken off the camp pile; a better one there is left while the pack holds one.
    [Fact]
    public void AKitPieceThePackLacks_IsTakenOffTheCampPile()
    {
        var (w, npc, camp) = Alone(Sticks);
        Give(npc, "ground_stone_axe", "hand_drill");
        TestKit.Give(MindOf(npc).Pack, Resource.Tinder, 0.25);
        var pile = Items.PileAt(w, camp);
        pile.Gear.AddRange([Items.Make("flint_knife"), Items.Make("flint_tipped_spear")]);
        SetOut(w, npc, camp);
        Assert.Equal(["flint_knife", "ground_stone_axe", "hand_drill"], MindOf(npc).Pack.Gear.Select(g => g.Kind).Order());
        Assert.Equal(["flint_tipped_spear"], pile.Gear.Select(g => g.Kind));
    }

    /// In the field with a full pack, food beyond the kit goes down to make room for sticks it is fetching.
    [Fact]
    public void InTheField_MakingRoom_PutsDownFoodBeyondTheKit()
    {
        var (w, npc, camp) = Alone(Sticks);
        var pack = MindOf(npc).Pack;
        Give(npc, "fire_striker");
        TestKit.Give(pack, Resource.Tinder, 0.25);
        TestKit.Give(pack, Resource.Berries, Items.PackRoomKg(pack));
        var pileAt = new TileId(camp.X + 1, camp.Y);
        npc.Tile = pileAt;
        TestKit.Give(Items.PileAt(w, pileAt), Resource.Stick, 20);
        Memory.Of(npc).Places[pileAt] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Stick] = 20 } };
        var log = new List<WorldEvent>();
        for (int i = 0; i < 30 && !log.Any(e => e is PickedUp { Resource: Resource.Stick }); i++) log.AddRange(Sim.Advance(w, 1));
        output.WriteLine(string.Join("\n", log.Where(e => e is PutOnPile or PickedUp or Moved or NeedDropped)));
        Assert.Contains(log, e => e is PutOnPile { Resource: Resource.Berries } p && p.Tile == pileAt);
        Assert.Contains(log, e => e is PickedUp { Resource: Resource.Stick });
        Assert.InRange(Items.Have(pack, Resource.Berries) * Items.Resources[Resource.Berries].KcalPerKg, 500 - 1e-6, 500 + HandfulKcal(Resource.Berries));
    }

    /// The make-room detour: setting out for sticks on a pile, its pack is full by the time it gets there. A make-room step goes
    /// on the head over the pick-up and its plan; with room made it is ticked off and the same plan picks up the sticks.
    [Fact]
    public void MakingRoom_IsADetour_AndThePlanPicksUpAfterIt()
    {
        var (w, npc, camp) = Alone(Sticks);
        var pack = MindOf(npc).Pack;
        var mind = MindOf(npc);
        Give(npc, "fire_striker");
        TestKit.Give(pack, Resource.Tinder, 0.25);
        var pileAt = new TileId(camp.X + 2, camp.Y);
        npc.Tile = new TileId(camp.X + 4, camp.Y);
        TestKit.Give(Items.PileAt(w, pileAt), Resource.Stick, 20);
        Memory.Of(npc).Places[pileAt] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Stick] = 20 } };
        Sim.Advance(w, 1);
        output.WriteLine($"{mind.Plan}; {string.Join(", ", mind.Steps)}");
        var plan = Assert.IsType<Plan>(mind.Plan);
        var source = Assert.Single(mind.Steps, s => s.Verb == StepVerb.PickUp && s.At == pileAt);

        TestKit.Give(pack, Resource.Berries, Items.PackRoomKg(pack));
        var log = new List<WorldEvent>();
        for (int i = 0; i < 120 && mind.Steps is not [{ Verb: StepVerb.MakeRoom }, ..]; i++) log.AddRange(Sim.Advance(w, 1));
        Assert.Equal(pileAt, npc.Tile);
        Assert.Equal(StepVerb.MakeRoom, mind.Steps[0].Verb);
        Assert.Equal(source, mind.Steps[1]);
        Assert.Same(plan, mind.Plan);

        for (int i = 0; i < 30 && !log.Any(e => e is PickedUp { Resource: Resource.Stick }); i++) log.AddRange(Sim.Advance(w, 1));
        output.WriteLine(string.Join("\n", log.Where(e => e is PutOnPile or PickedUp)));
        Assert.Contains(log, e => e is PutOnPile { Resource: Resource.Berries });
        Assert.Contains(log, e => e is PickedUp { Resource: Resource.Stick });
        Assert.Same(plan, mind.Plan);
        Assert.DoesNotContain(mind.Steps, s => s.Verb == StepVerb.MakeRoom);
    }

    /// Water the kit left on the camp pile is a source: thirsty in the field, with no water it knows of, it walks back and drinks it.
    [Fact]
    public void Thirsty_AwayFromCamp_ItWalksBackForTheWaterOnTheCampPile()
    {
        var (w, npc, camp) = Alone(Sticks);
        Give(npc, "waterskin"); // the pile's water is drunk from the skin
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, 2);
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Water] = 2 } };
        npc.Tile = new TileId(camp.X + 4, camp.Y);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        var log = new List<WorldEvent>();
        for (int i = 0; i < 90 && !log.Any(e => e is Drank); i++) log.AddRange(Sim.Advance(w, 1));
        output.WriteLine(string.Join("\n", log.Where(e => e is PickedUp or Moved or NeedDropped or Drank)));
        Assert.Contains(log, e => e is Drank d && d.Tile == camp);
    }

    /// Setting out with Stagnant water in its skin and fresh water on the camp pile: it pours the Stagnant water out and
    /// tops up from the pile, so it leaves carrying fresh water, and none of the pile's water went into the Stagnant skin.
    [Theory]
    [InlineData(0.5)]
    [InlineData(1.5)]
    public void SettingOut_WithStagnantWaterInTheSkin_ItLeavesWithFreshWater(double stagnantL)
    {
        var (w, npc, camp) = Alone(Sticks);
        var pack = MindOf(npc).Pack;
        Give(npc, "waterskin", "fire_striker");
        TestKit.Give(pack, Resource.Tinder, 0.25);
        Items.Add(pack, Resource.Water, stagnantL, [new HeldEffect(EffectKind.Stagnant, 1, false)]);
        var pile = Items.PileAt(w, camp);
        TestKit.Remove(pile, Resource.Water);
        TestKit.Give(pile, Resource.Water, 3);
        double pileWater = Items.Have(pile, Resource.Water);
        SetOut(w, npc, camp);
        double carried = Items.Have(pack, Resource.Water);
        Assert.True(carried > 0.1, $"it left with {carried} L");
        Assert.Equal(0, Effects.Severity(Items.AmountEffectsOf(pack, Resource.Water), EffectKind.Stagnant));
        Assert.Equal(0, Effects.Severity(Items.AmountEffectsOf(pile, Resource.Water), EffectKind.Stagnant));
        Assert.Equal(pileWater - carried, Items.Have(pile, Resource.Water), 6);
    }

    /// Less fresh water on the pile than the Stagnant water carried: it keeps its reserve and leaves the pile's water alone.
    [Fact]
    public void SettingOut_WithLessFreshWaterThanStagnant_ItTakesNone()
    {
        var (w, npc, camp) = Alone(Sticks);
        var pack = MindOf(npc).Pack;
        Give(npc, "waterskin", "fire_striker");
        TestKit.Give(pack, Resource.Tinder, 0.25);
        Items.Add(pack, Resource.Water, 1, [new HeldEffect(EffectKind.Stagnant, 1, false)]);
        var pile = Items.PileAt(w, camp);
        TestKit.Remove(pile, Resource.Water);
        TestKit.Give(pile, Resource.Water, 0.3);
        double pileWater = Items.Have(pile, Resource.Water);
        SetOut(w, npc, camp);
        Assert.Equal(1, Items.Have(pack, Resource.Water), 6);
        Assert.Equal(pileWater, Items.Have(pile, Resource.Water), 6);
        Assert.Equal(0, Effects.Severity(Items.AmountEffectsOf(pile, Resource.Water), EffectKind.Stagnant));
    }
}
