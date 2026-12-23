using Survival;
using Xunit;

namespace Survival.Tests;

/// The sink the food chain bench reads: what each animal took in, from what, in kcal.
public class IntakeSinkTests
{
    sealed class Log : IIntakeSink
    {
        public readonly List<(AgentId Who, IntakeKind Kind, double Kcal, Cause? Cause)> Took = [];
        void IIntakeSink.Took(Agent animal, IntakeKind kind, double kcal, Cause? killedBy) => Took.Add((animal.Id, kind, kcal, killedBy));
        public readonly List<(AgentId Who, double Kcal)> Spent = [];
        void IIntakeSink.Spent(Agent animal, double kcal) => Spent.Add((animal.Id, kcal));
        public double Kcal(IntakeKind kind) => Took.Where(t => t.Kind == kind).Sum(t => t.Kcal);
    }

    static (World World, Agent Wolf, Log Log) WolfAtACarcass(Cause cause)
    {
        var w = PlannerTests.Strip();
        var log = new Log();
        w.Intake = log;
        var tile = new TileId(20, 1);
        Combat.LeaveCarcass(w, tile, Species.Caribou, BodyState.Create(SpeciesTable.Of(Species.Caribou).Body, 110, 0.08, 0.47), cause);
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, tile));
        wolf.Body.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(wolf.Body);
        return (w, wolf, log);
    }

    [Fact]
    public void AWolfFeedingAtACarcass_TakesInWhatItsBodyGainsPlusWhatItBurns()
    {
        var (w, wolf, log) = WolfAtACarcass(new Cause(null, "a test"));
        double before = FoodBench.Held(wolf.Body);
        const int minutes = 30;
        Sim.Advance(w, minutes);
        double burned = minutes * Fauna.BurnKcalPerMinute(wolf.Body);
        Assert.True(log.Kcal(IntakeKind.Carcass) > 100, "the wolf never fed");
        Assert.Equal(FoodBench.Held(wolf.Body) - before + burned, log.Kcal(IntakeKind.Carcass), tolerance: 0.01 * burned + 1);
        Assert.All(log.Took, t => Assert.Equal(wolf.Id, t.Who));
    }

    [Fact]
    public void ACarcass_NamesItsKillerToTheSink()
    {
        var killer = new AgentId(4242);
        var (w, _, log) = WolfAtACarcass(new Cause(killer, "a wolf"));
        Sim.Advance(w, 5);
        Assert.Contains(log.Took, t => t.Kind == IntakeKind.Carcass && t.Cause?.Who == killer);
    }

    [Fact]
    public void AGrazingCaribou_TakesInWhatItsBodyGainsPlusWhatItBurns()
    {
        var w = PlannerTests.Strip();
        w.PoolCache = null; // the plain grows forage
        var log = new Log();
        w.Intake = log;
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, new TileId(20, 1)));
        caribou.Body.CaloriesKcal = 0.3 * Body.CaloriesCapacityKcal(caribou.Body);
        double before = FoodBench.Held(caribou.Body);
        const int minutes = 60;
        Sim.Advance(w, minutes);
        double burned = minutes * Fauna.BurnKcalPerMinute(caribou.Body);
        Assert.True(log.Kcal(IntakeKind.Grazed) > 100, "the caribou never grazed");
        Assert.Equal(FoodBench.Held(caribou.Body) - before + burned, log.Kcal(IntakeKind.Grazed), tolerance: 0.01 * burned + 1);
    }

    /// A fox at the tile, hungry, with the sink on: the minutes it feeds, what it took in against what its body gained and burned.
    static void AssertTakesInWhatItsBodyGainsPlusWhatItBurns(World w, Agent fox, Log log, IntakeKind kind, int minutes)
    {
        double before = FoodBench.Held(fox.Body);
        Sim.Advance(w, minutes);
        double burned = minutes * Fauna.BurnKcalPerMinute(fox.Body);
        Assert.True(log.Kcal(kind) > 20, $"the fox never took in {kind}");
        Assert.Equal(FoodBench.Held(fox.Body) - before + burned, log.Kcal(kind), tolerance: 0.01 * burned + 1);
        Assert.All(log.Took, t => Assert.Equal(kind, t.Kind));
    }

    [Fact]
    public void AFoxFeedingFromAPersonsRemains_TakesInWhatItsBodyGainsPlusWhatItBurns()
    {
        var w = PlannerTests.Strip();
        var log = new Log();
        w.Intake = log;
        var tile = new TileId(20, 1);
        var dead = w.Agent(Npc.Spawn(w, tile));
        TestKit.BleedTo(dead.Body, by: new Cause(null, "a test"));
        Body.MarkDead(dead.Body, w.Minute, new Cause(null, "a test"));
        var fox = w.Agent(Agents.Spawn(w, Species.Fox, tile));
        fox.Body.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(fox.Body);
        AssertTakesInWhatItsBodyGainsPlusWhatItBurns(w, fox, log, IntakeKind.Remains, 20);
    }

    [Fact]
    public void AFoxFeedingFromACache_TakesInWhatItsBodyGainsPlusWhatItBurns()
    {
        var w = PlannerTests.Strip();
        var log = new Log();
        w.Intake = log;
        var tile = new TileId(20, 1);
        var id = Caches.Place(w, tile, CacheKind.BuriedInSnow);
        w.Caches[id].TornOpen = true;
        TestKit.GivePieces(w.Caches[id].Contents, Resource.RawMeat, 30);
        var fox = w.Agent(Agents.Spawn(w, Species.Fox, tile));
        fox.Body.CaloriesKcal = 0.2 * Body.CaloriesCapacityKcal(fox.Body);
        AssertTakesInWhatItsBodyGainsPlusWhatItBurns(w, fox, log, IntakeKind.Store, 20);
    }

    [Fact]
    public void ARestingCaribou_ReportsItsPerMinuteRateAsBurn()
    {
        var w = PlannerTests.Strip();
        w.PoolCache = null;
        var log = new Log();
        w.Intake = log;
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, new TileId(20, 1)));
        double rate = Fauna.BurnKcalPerMinute(caribou.Body);
        Sim.Advance(w, Fauna.StrideMinutes);
        Assert.Equal(Fauna.StrideMinutes * rate, log.Spent.Sum(s => s.Kcal), tolerance: 0.001);
        Assert.Equal(caribou.Id, log.Spent[0].Who);
    }

    [Fact]
    public void WithNoSink_NothingChanges()
    {
        string Run(bool sink)
        {
            var (w, _, _) = WolfAtACarcass(new Cause(null, "a test"));
            if (!sink) w.Intake = null;
            Sim.Advance(w, 60);
            return Save.ToJson(w);
        }
        Assert.Equal(Run(sink: false), Run(sink: true));
    }
}
