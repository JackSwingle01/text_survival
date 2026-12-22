using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// A person cooks its raw meat or fish before it eats it, unless its food is at the raw food's eatenRawFrom; its food trip gathers
/// what it wants, carries it to a fire of the planner's choosing and cooks it there.
public class NpcCookingTests(ITestOutputHelper output)
{
    static (World World, Agent Npc, TileId Camp) Alone(double tempC = 5)
    {
        var w = ConservationWorlds.Bare(tempC);
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        TestKit.ClearResources(npc.Mind.Pack);
        TestKit.Give(npc.Mind.Pack, Resource.Water, 2);
        return (w, npc, Map.Of(w).Camp);
    }

    static TileId East(TileId t, int dx) => new(t.X + dx, t.Y);

    static FireState Burning(World w, TileId tile)
    {
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 1);
        Fire.IgniteAll(pit);
        Fire.AddFuel(pit, Resource.BirchFirewood, 6);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        return pit;
    }

    static void Raw(Inventory inv, Resource raw, int pieces)
    {
        for (int i = 0; i < pieces; i++) Items.AddPiece(inv, raw, 0.3);
    }

    static List<Ate> Meals(IEnumerable<WorldEvent> log, Agent npc) => [.. log.OfType<Ate>().Where(e => e.Who == npc.Id)];

    /// Hungry three tiles from camp, its camp fire seen burning and nothing to light one with: it walks to the fire and
    /// eats its meat or fish cooked there, never raw. Each is a meal once cooked, so nothing sends it gathering first.
    [Theory]
    [InlineData(Resource.RawMeat, 3, Resource.CookedMeat)]
    [InlineData(Resource.RawFish, 6, Resource.CookedFish)]
    public void AtNeed_AwayFromAFire_ItTakesItsRawFoodToTheFireItRemembers(Resource raw, int pieces, Resource cooked)
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        Observe(w, npc);
        npc.Tile = East(camp, 3);
        Raw(npc.Mind.Pack, raw, pieces);
        npc.Body.CaloriesKcal = 0;
        Assert.Equal(Priority.Need, Priorities.FoodPriority(npc, seeingTo: false));

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.False(first is Eat e0 && e0.Food == raw, $"it ate its {raw} raw");

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 180);
        var ate = Meals(log, npc);
        output.WriteLine(string.Join("\n", ate));
        Assert.DoesNotContain(ate, e => e.Food == raw);
        Assert.Contains(ate, e => e.Food == cooked && e.Tile == camp);
    }

    /// Hungry with no fire known, but tinder, kindling and wood in its pack: it lights a fire where it stands and cooks.
    [Fact]
    public void AtNeed_WithNoFireButTheMakingsInHand_ItLightsOneAndCooks()
    {
        var (w, npc, _) = Alone();
        var pack = npc.Mind.Pack;
        TestKit.Give(pack, Resource.Tinder, 0.4);
        TestKit.GivePieces(pack, Resource.Stick, 6);
        TestKit.GivePieces(pack, Resource.BirchFirewood, 2);
        Raw(pack, Resource.RawMeat, 3);
        npc.Body.CaloriesKcal = 0;

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}");
        Assert.False(first is Eat { Food: Resource.RawMeat }, "it ate its meat raw");

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 120);
        var ate = Meals(log, npc);
        output.WriteLine(string.Join("\n", ate));
        Assert.Contains(log.OfType<FireLit>(), e => e.By == npc.Id);
        Assert.DoesNotContain(ate, e => e.Food == Resource.RawMeat);
        Assert.Contains(ate, e => e.Food == Resource.CookedMeat);
    }

    /// Starving, Critical, with raw meat or fish and a fire three tiles off: it eats it raw where it stands.
    [Theory]
    [InlineData(Resource.RawMeat)]
    [InlineData(Resource.RawFish)]
    public void AtCritical_ItEatsItsRawFood(Resource raw)
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        Observe(w, npc);
        npc.Tile = East(camp, 3);
        Raw(npc.Mind.Pack, raw, 3);
        Body.Starve(npc.Body, Species.Human);
        Assert.Equal(Priority.Critical, Priorities.FoodPriority(npc, seeingTo: false));

        var (first, _) = Minds.Decide(w, npc, []);
        Assert.Equal(raw, Assert.IsType<Eat>(first).Food);
    }

    /// Hungry beside a carcass two tiles from its burning camp fire: it cuts all the meat it wants, carries it to the fire,
    /// puts it on together and eats it cooked; it does not cut, cook and eat a piece at a time.
    [Fact]
    public void AHunter_CutsWhatItWants_ThenCooksItInOneBatch()
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        var kill = East(camp, 2);
        Carcasses.Create(w, kill, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute);
        Observe(w, npc);
        npc.Tile = kill;
        Observe(w, npc);
        npc.Body.CaloriesKcal = 0;

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 240);
        var ate = Meals(log, npc);
        output.WriteLine(string.Join("\n", log.Where(e => e is Ate or Moved or TransformationFinished or Butchered)));
        Assert.DoesNotContain(ate, e => e.Food == Resource.RawMeat);
        var firstMeal = Assert.Single(ate.Where(e => e.Food == Resource.CookedMeat).Take(1));
        int cooked = log.OfType<TransformationFinished>().Count(e => e.SetBy == npc.Id && e.Minute <= firstMeal.Minute);
        Assert.True(cooked >= 2, $"{cooked} pieces cooked before its first meal");
        var trips = log.OfType<Moved>().Count(e => e.Who == npc.Id && e.Minute < firstMeal.Minute && e.To == camp);
        Assert.Equal(1, trips);
    }

    /// A wolf at Want or Need on a carcass eats its meat raw: the rule is a cook's.
    [Theory]
    [InlineData(0.5, Priority.Want)]
    [InlineData(0.0, Priority.Need)]
    public void AWolf_EatsRawMeat(double caloriesPct, Priority food)
    {
        var w = PlannerTests.Strip();
        var at = new TileId(12, 2);
        Combat.LeaveCarcass(w, at, Species.Caribou, SpeciesTable.Average(Species.Caribou), new Cause(null, "a test"));
        var wolf = PlannerTests.Animal(w, Species.Wolf, at);
        wolf.Body.CaloriesKcal = caloriesPct * Body.CaloriesCapacityKcal(wolf.Body);
        Assert.Equal(food, Priorities.FoodPriority(wolf, seeingTo: false));
        double before = wolf.Body.CaloriesKcal;
        for (int i = 0; i < 30; i++) Sim.Advance(w, 1);
        Assert.True(wolf.Body.CaloriesKcal > before, $"it ate nothing: {before:0} kcal to {wolf.Body.CaloriesKcal:0}");
    }

    /// A meat trip is worth the meat cooked: the kilos taken off a pile for a meal are the meal's kcal at cooked meat's
    /// kcal a kilo, the cook recipe's yield counted.
    [Fact]
    public void AMeatTrip_IsCreditedAtCookedKcal()
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        var pile = East(camp, 1);
        for (int i = 0; i < 40; i++) Items.AddPiece(Items.PileAt(w, pile), Resource.RawMeat, 0.05);
        Observe(w, npc);
        npc.Tile = pile;
        Observe(w, npc);
        npc.Tile = camp;
        npc.Body.CaloriesKcal = 0;
        double wantKcal = Math.Max(Verbs.MealKcal, Body.CaloriesCapacityKcal(npc.Body) - npc.Body.CaloriesKcal
            + Math.Clamp((npc.Mind.TargetFatKg - npc.Body.FatKg) * Body.KcalPerKgFat, 0, Body.MaxCaloriesKcal));
        var cook = Recipes.Get("cook_meat");
        double cookedPerRawKg = cook.Result.SharePct * Items.Resources[cook.Result.Resource!.Value].KcalPerKg;

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 30);
        double took = log.OfType<PickedUp>().Where(e => e.Who == npc.Id && e.Resource == Resource.RawMeat).Sum(e => e.Kg);
        output.WriteLine($"took {took:0.00} kg for {wantKcal:0} kcal");
        Assert.InRange(took, wantKcal / cookedPerRawKg - 0.06, wantKcal / cookedPerRawKg + 0.06);
    }

    /// Hungry at Need in the cold beside its camp fire, short of what a frozen cut needs though a thawed one would finish,
    /// carrying the cut and the sticks and bark to feed it: it feeds the fire, then cooks and eats the cut. It does not put
    /// the cut on the pile and take it back.
    [Fact]
    public void AtNeed_AFrozenCutBesideAShortFire_ItFeedsTheFireAndCooksIt()
    {
        var (w, npc, camp) = Alone(-15);
        var pit = new FireState { Tile = camp, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 0.9);
        Fire.IgniteAll(pit);
        var id = new FireId(w.NextFireId++);
        w.Fires[id] = pit;
        Observe(w, npc);
        var pack = npc.Mind.Pack;
        TestKit.GivePieces(pack, Resource.Stick, 8);
        TestKit.Give(pack, Resource.BirchBark, 0.3);
        Items.AddPiece(pack, Resource.RawMeat, 0.75, [new(EffectKind.Frozen, 0.9, false)]);
        npc.Body.CaloriesKcal = 0;
        Assert.Equal(Priority.Need, Priorities.FoodPriority(npc, seeingTo: false));
        var cook = Recipes.Get("cook_meat");
        Assert.NotNull(Stations.FinishMinute(w, id, cook, 0));
        Assert.Null(Stations.FinishMinute(w, id, cook, 0, Stations.WorkFactorIfPut(pack, cook)));

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 180);
        output.WriteLine(string.Join("\n", log.Where(e => e is Ate or PutOnPile or PickedUp or TransformationFinished)));
        Assert.Contains(Meals(log, npc), e => e.Food == Resource.CookedMeat);
        Assert.DoesNotContain(log.OfType<PutOnPile>(), e => e.Who == npc.Id && e.Resource == Resource.RawMeat);
    }

    /// The same frozen cut with its camp fire out and the makings in hand: it strikes the camp fire and feeds it until the cut
    /// would finish, rather than setting out for the rest of its meal.
    [Fact]
    public void AtNeed_AFrozenCutBesideAColdPit_ItLightsTheFireAndCooksIt()
    {
        var (w, npc, camp) = Alone(-15);
        var pit = new FireState { Tile = camp, Pit = PitType.Open };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Observe(w, npc);
        var pack = npc.Mind.Pack;
        TestKit.Give(pack, Resource.Tinder, 0.4);
        TestKit.GivePieces(pack, Resource.Stick, 8);
        TestKit.GivePieces(pack, Resource.BirchFirewood, 3);
        Items.AddPiece(pack, Resource.RawMeat, 0.75, [new(EffectKind.Frozen, 0.9, false)]);
        npc.Body.CaloriesKcal = 0;

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 180);
        output.WriteLine(string.Join("\n", log.Where(e => e is Ate or PutOnPile or PickedUp or FireLit or TransformationFinished)));
        Assert.Contains(log.OfType<FireLit>(), e => e.By == npc.Id && e.Tile == camp);
        Assert.Contains(Meals(log, npc), e => e.Food == Resource.CookedMeat && e.Tile == camp);
        Assert.DoesNotContain(log.OfType<PutOnPile>(), e => e.Who == npc.Id && e.Resource == Resource.RawMeat);
    }

    /// The frozen cut on the pile beside the short fire, with nothing to feed the fire: it may take the cut up for its meal,
    /// but it does not put it down and take it up again.
    [Fact]
    public void AFrozenCutOnThePile_BesideAShortFireWithNothingToFeedIt_IsNotPutDownAndTakenUp()
    {
        var (w, npc, camp) = Alone(-15);
        var pit = new FireState { Tile = camp, Pit = PitType.Open };
        Fire.AddFuel(pit, Resource.Stick, 0.9);
        Fire.IgniteAll(pit);
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Observe(w, npc);
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.75, [new(EffectKind.Frozen, 0.9, false)]);
        npc.Body.CaloriesKcal = 0;

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 120);
        output.WriteLine(string.Join("\n", log.Where(e => e is PutOnPile or PickedUp)));
        Assert.InRange(log.OfType<PickedUp>().Count(e => e.Who == npc.Id && e.Resource == Resource.RawMeat), 0, 1);
        Assert.DoesNotContain(log.OfType<PutOnPile>(), e => e.Who == npc.Id && e.Resource == Resource.RawMeat);
    }

    /// Setting out from camp on a food trip with raw meat short of a meal and no fire to cook it: the trip counted the meat,
    /// so its Pack step keeps it.
    [Fact]
    public void AFoodTrip_KeepsTheRawFoodItMeansToCook()
    {
        var (w, npc, camp) = Alone();
        var berries = East(camp, 2);
        TestKit.Give(Items.PileAt(w, berries), Resource.Berries, 1.5);
        Observe(w, npc);
        npc.Tile = berries;
        Observe(w, npc);
        npc.Tile = camp;
        Raw(npc.Mind.Pack, Resource.RawMeat, 2);
        npc.Body.CaloriesKcal = 0;

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; {npc.Mind.Plan?.Goal}; steps {string.Join(", ", npc.Mind.Steps)}");
        var log = NpcDriver.Live(w, npc.Id, w.Minute + 30);
        output.WriteLine(string.Join("\n", log.Where(e => e is PutOnPile or PickedUp or Moved)));
        Assert.Contains(log.OfType<Moved>(), e => e.Who == npc.Id);
        Assert.DoesNotContain(log.OfType<PutOnPile>(), e => e.Who == npc.Id && e.Resource == Resource.RawMeat);
    }

    /// Starving, Critical, at its cold camp pit with a frozen cut and the makings: it eats the cut raw, striking no fire for it.
    [Fact]
    public void AtCritical_BesideAColdPit_ItEatsItsFrozenCutRaw()
    {
        var (w, npc, camp) = Alone(-15);
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = camp, Pit = PitType.Open };
        var pack = npc.Mind.Pack;
        TestKit.Give(pack, Resource.Tinder, 0.4);
        TestKit.GivePieces(pack, Resource.Stick, 8);
        TestKit.GivePieces(pack, Resource.BirchFirewood, 2);
        Items.AddPiece(pack, Resource.RawMeat, 0.75, [new(EffectKind.Frozen, 0.9, false)]);
        Body.Starve(npc.Body, Species.Human);
        Assert.Equal(Priority.Critical, Priorities.FoodPriority(npc, seeingTo: false));

        var (first, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Resource.RawMeat, Assert.IsType<Eat>(first).Food);
    }
}
