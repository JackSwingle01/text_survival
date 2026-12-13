using Survival;
using Survival.Tests.Verification;
using Xunit.Abstractions;
using static TestKit;

/// A person cooks its raw meat before it eats it, unless its food is at raw meat's eatenRawFrom; its food trip gathers
/// what it wants, carries it to a fire of the planner's choosing and cooks it there.
public class NpcCookingTests(ITestOutputHelper output)
{
    static (World World, Agent Npc, TileId Camp) Alone()
    {
        var w = ConservationWorlds.Bare(5);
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

    static void RawMeat(Inventory inv, int pieces)
    {
        for (int i = 0; i < pieces; i++) Items.AddPiece(inv, Resource.RawMeat, 0.3);
    }

    static List<Ate> Meals(IEnumerable<WorldEvent> log, Agent npc) => [.. log.OfType<Ate>().Where(e => e.Who == npc.Id)];

    /// Hungry three tiles from camp, its camp fire seen burning and nothing to light one with: it walks to the fire and
    /// eats its meat cooked there, never raw.
    [Fact]
    public void AtNeed_AwayFromAFire_ItTakesItsRawMeatToTheFireItRemembers()
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        Observe(w, npc);
        npc.Tile = East(camp, 3);
        RawMeat(npc.Mind.Pack, 3);
        npc.Body.CaloriesKcal = 0;
        Assert.Equal(Priority.Need, Priorities.FoodPriority(npc, seeingTo: false));

        var (first, _) = Minds.Decide(w, npc, []);
        output.WriteLine($"{first}; steps {string.Join(", ", npc.Mind.Steps)}");
        Assert.False(first is Eat { Food: Resource.RawMeat }, "it ate its meat raw");

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 180);
        var ate = Meals(log, npc);
        output.WriteLine(string.Join("\n", ate));
        Assert.DoesNotContain(ate, e => e.Food == Resource.RawMeat);
        Assert.Contains(ate, e => e.Food == Resource.CookedMeat && e.Tile == camp);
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
        RawMeat(pack, 3);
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

    /// Starving, Critical, with raw meat and a fire three tiles off: it eats the meat raw where it stands.
    [Fact]
    public void AtCritical_ItEatsRawMeat()
    {
        var (w, npc, camp) = Alone();
        Burning(w, camp);
        Observe(w, npc);
        npc.Tile = East(camp, 3);
        RawMeat(npc.Mind.Pack, 3);
        Body.Starve(npc.Body, Species.Human);
        Assert.Equal(Priority.Critical, Priorities.FoodPriority(npc, seeingTo: false));

        var (first, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Resource.RawMeat, Assert.IsType<Eat>(first).Food);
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
}
