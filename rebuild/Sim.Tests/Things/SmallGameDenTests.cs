using Survival;

namespace Survival.Tests;

/// The Deadfall Maze's den, #997: a discovery whose occupant is the tile's own small game, smoked out with a lit torch
/// or reached for by hand at the risk of a bite.
public class SmallGameDenTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly SmallGameDen Den = new("Den", [Species.Hare, Species.GroundSquirrel], 0.01);
    static readonly long Refill = (long)(SmallGameDens.RefillHours * 60) + 1;

    /// The bare world with a found den on the player's tile, the only pool there, and nothing in hand.
    static World WithDen(out PoolId den)
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
        var tile = w.Agent(P).Tile;
        w.PoolCache = new() { [tile] = [Den] };
        den = new PoolId(tile, 0);
        Memory.Of(w.Agent(P)).Discovered.Add(den);
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        return w;
    }

    static void CarryATorch(World w, int minutes = 600) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = w.Agent(P).Tile, CarriedBy = P, TorchMinutesLeft = minutes };

    /// Raids the den once each time it has filled again, and returns every raid's step.
    static List<StepResult> RaidEachRefill(World w, PoolId den, DenWay way, int raids)
    {
        var steps = new List<StepResult>();
        for (int i = 0; i < raids; i++)
        {
            if (way == DenWay.Smoke && !Fire.HoldsLitTorch(w, P)) CarryATorch(w);
            steps.Add(Sim.Step(w, new RaidDen(P, den.Index, way), 60));
            w.Minute += Refill;
        }
        return steps;
    }

    [Fact]
    public void TheDeadfallMaze_HoldsADen_AndNoLongerItsSiteEvent()
    {
        var maze = Content.Tables.Locations.Single(l => l.Id == "deadfall_maze");
        Assert.DoesNotContain(maze.All.OfType<SiteEvent>(), e => e.Event == "deadfall_den");
        var den = Assert.Single(maze.All.OfType<SiteFind>(), f => Content.Tables.Discoveries.Finds[f.Find].Den != null);
        var mix = Assert.Single(maze.All.OfType<SiteSmallGame>());
        Assert.Contains(mix.Animals, a => Content.Tables.Discoveries.Finds[den.Find].Den!.Contains(a.Animal));
    }

    [Fact]
    public void AFoundDen_OffersSmokingAndReaching_AndAHiddenOneNothing()
    {
        var w = WithDen(out var den);
        var feature = new LocationFeature(LocationFeatureKind.Pool, den.Tile, den.Index);
        var listed = Assert.Single(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature == feature);
        Assert.Contains(listed.Verbs, v => v.Activity is RaidDen { Way: DenWay.Smoke });
        Assert.Contains(listed.Verbs, v => v.Activity is RaidDen { Way: DenWay.Reach });

        Memory.Of(w.Agent(P)).Discovered.Clear();
        Assert.DoesNotContain(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature == feature);
        Assert.NotNull(Sim.Refusal(w, new RaidDen(P, den.Index, DenWay.Reach)));
    }

    [Fact]
    public void Smoking_NeedsALitTorchInHand_NotAFireOnTheTile()
    {
        var w = WithDen(out var den);
        var smoke = new RaidDen(P, den.Index, DenWay.Smoke);
        var refused = Sim.Refusal(w, smoke);
        Assert.Equal(new MissingState(Lack.Light), refused?.Missing);

        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = den.Tile, BurningKg = { [Resource.PineBranch] = 2 } };
        Assert.True(Fire.HasLight(w, P));
        Assert.NotNull(Sim.Refusal(w, smoke));

        CarryATorch(w);
        Assert.Null(Sim.Refusal(w, smoke));
        Assert.Null(Sim.Refusal(w, new RaidDen(P, den.Index, DenWay.Reach)));
    }

    [Fact]
    public void ASmokedOutCatch_IsAWholeCarcassOfADenKindInTheMix_AndLowersTheTilesSmallGame()
    {
        var w = WithDen(out var den);
        var mix = SmallGame.GroundAt(w, den.Tile)!;
        var steps = RaidEachRefill(w, den, DenWay.Smoke, 30);
        var caught = steps.SelectMany(s => s.Events.OfType<SmallGameTaken>()).ToList();
        Assert.InRange(caught.Count, 6, 24); // about 0.6 of the stock a raid
        Assert.All(steps, s => Assert.Empty(s.Events.OfType<Injured>()));
        foreach (var taken in caught)
        {
            Assert.Contains(taken.Species, mix.Animals.Select(a => a.Animal));
            Assert.Contains(taken.Species, Den.Animals);
            var carcass = Carcasses.Find(w, den.Tile, taken.Carcass)!;
            Assert.Equal(taken.Species.ToString(), carcass.Animal);
            Assert.False(Carcasses.IsButchered(carcass));
            Assert.Equal(P, carcass.Cause?.Who);
        }
        Assert.True(SmallGame.StockPct(w, den.Tile) < 1);
    }

    [Fact]
    public void ACatch_LowersTheStock_ByOneAnimal()
    {
        var w = WithDen(out var den);
        w.Minute += 200 * 1440L; // out of the breeding season, so nothing regrows between raids
        for (int i = 0; i < 40; i++)
        {
            double before = SmallGame.StockPct(w, den.Tile);
            CarryATorch(w);
            var step = Sim.Step(w, new RaidDen(P, den.Index, DenWay.Smoke), 60);
            if (step.Events.OfType<SmallGameTaken>().Any())
            {
                Assert.True(SmallGame.StockPct(w, den.Tile) < before);
                return;
            }
            Assert.Equal(before, SmallGame.StockPct(w, den.Tile));
            w.Minute += Refill;
        }
        Assert.Fail("forty smokings caught nothing");
    }

    [Fact]
    public void ReachingIn_SometimesCatches_SometimesBites_AnArm()
    {
        var w = WithDen(out var den);
        var steps = RaidEachRefill(w, den, DenWay.Reach, 40);
        var bites = steps.SelectMany(s => s.Events.OfType<Injured>()).ToList();
        Assert.NotEmpty(bites);
        Assert.NotEmpty(steps.SelectMany(s => s.Events.OfType<SmallGameTaken>()));
        Assert.All(bites, b => Assert.Equal(DamageType.Pierce, b.Type));
        Assert.All(bites, b => Assert.Contains("Arm", b.Region));
        Assert.All(bites, b => Assert.True(b.Amount <= 0.1));
        Assert.DoesNotContain(steps, s => s.Events.OfType<Injured>().Any() && s.Events.OfType<SmallGameTaken>().Any());
    }

    [Fact]
    public void ARaidedDen_StandsEmpty_UntilItFillsAgain()
    {
        var w = WithDen(out var den);
        for (int i = 0; i < 3; i++)
        {
            Sim.Step(w, new RaidDen(P, den.Index, DenWay.Reach), 60);
        }
        for (int i = 0; i < 5; i++)
        {
            var again = Sim.Step(w, new RaidDen(P, den.Index, DenWay.Reach), 60);
            Assert.Empty(again.Events.OfType<SmallGameTaken>());
            Assert.Empty(again.Events.OfType<Injured>());
            Assert.Equal(SmallGameDens.Empty.Words, again.Reason);
        }
    }

    [Fact]
    public void RaidingADenThatIsFilling_DoesNotPutOffItsFilling()
    {
        var w = WithDen(out var den);
        Sim.Step(w, new RaidDen(P, den.Index, DenWay.Reach), 60);
        Assert.Equal(0, SmallGameDens.Forecast(w, den, DenWay.Smoke)!.Value.CatchPct);
        w.Minute += Refill / 2;
        Sim.Step(w, new RaidDen(P, den.Index, DenWay.Reach), 60);
        w.Minute += Refill / 2 + 10;
        Assert.True(SmallGameDens.Forecast(w, den, DenWay.Smoke)!.Value.CatchPct > 0);
    }

    [Fact]
    public void ATorchThatGoesOut_StopsTheSmoking_WithNothingCaught()
    {
        var w = WithDen(out var den);
        CarryATorch(w, 3);
        var step = Sim.Step(w, new RaidDen(P, den.Index, DenWay.Smoke), 60);
        Assert.Equal(StepOutcome.Interrupted, step.Outcome);
        Assert.Empty(step.Events.OfType<SmallGameTaken>());
        Assert.True(step.MinutesElapsed < SmallGameDens.SmokeMinutes);
    }
}
