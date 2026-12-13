namespace Survival.Tests;

/// Burying a human body, through Verbs.At and Sim.Step: offered on a body at every stage, half the time with a
/// shovel, and afterwards the body and what was still on it are gone while a pile beside it stays.
public class BuryBodyTests
{
    static readonly AgentId P = AgentId.Player;

    /// A frost: the pinned sky's ground starts frozen through and stays so.
    static readonly WeatherSample Frost = new(0, WeatherCondition.Clear, -10, 0, 0, 0.2, WindDirection.Calm);

    /// Noon at camp, a person lying dead there with their kit on them, and the player beside them.
    static (World W, AgentId Dead) ADeadPersonAtCamp()
    {
        var w = TestWorlds.Bare(17);
        w.FixedWeather = Frost;
        while (Weather.MinuteOfDay(w.Minute) != 12 * 60) TestKit.PassMinute(w);
        var camp = Map.Of(w).Camp;
        w.Agent(P).Tile = camp;
        var dead = Npc.Spawn(w, camp);
        var body = w.Agent(dead).Body;
        var cause = new Cause(null, "the cold");
        TestKit.BleedTo(body, by: cause);
        Body.MarkDead(body, w.Minute, cause);
        return (w, dead);
    }

    static Verb BuryOffered(World w, LocationFeature t) =>
        Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature == t).Menu.Single(v => v.Label == "Bury");

    static void GiveAShovel(World w) => Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel"));

    [Fact]
    public void ABody_OffersBury_TakingAnHourWithoutAShovel()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var bury = BuryOffered(w, LocationFeatures.OfAgent(w, dead));
        Assert.Null(bury.Refused);
        Assert.Equal(Work.BuryBodyMinutes, bury.Minutes);
        Assert.Equal(60, bury.Minutes);
    }

    [Fact]
    public void AShovelCarried_HalvesIt()
    {
        var (w, dead) = ADeadPersonAtCamp();
        GiveAShovel(w);
        Assert.Equal(30, BuryOffered(w, LocationFeatures.OfAgent(w, dead)).Minutes);
    }

    [Fact]
    public void Burying_OnFrozenGround_TakesTheBodyAndWhatItWoreAndCarried()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var camp = w.Agent(dead).Tile;
        Assert.Contains(Ground.At(w, camp).Layers, l => l.Material == SurfaceMaterial.Ground && l.FrozenFractionPct >= 1);
        Assert.NotNull(Items.PackOf(w.Agent(dead)));
        var bury = BuryOffered(w, LocationFeatures.OfAgent(w, dead));

        var result = Sim.Step(w, bury.Activity, Verbs.UntilDoneMinutes);

        Assert.Equal(Work.BuriedBody.Words, result.Reason);
        Assert.Equal(bury.Minutes, result.MinutesElapsed);
        Assert.False(w.Agents.ContainsKey(dead));
        Assert.Null(w.Tiles.GetValueOrDefault(camp)?.Pile); // nothing they had is left lying about
        Assert.DoesNotContain(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature.Kind == LocationFeatureKind.Body);
    }

    [Fact]
    public void Bones_AreBuriedToo_AndThePileBesideThemStays()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var camp = w.Agent(dead).Tile;
        w.Agent(dead).Body.EffectiveHoursDead = Remains.SkeletalHours(w.Agent(dead).Body.WeightKg) + Remains.ScatterHours;
        Sim.Advance(w, 60);
        Assert.False(w.Agents.ContainsKey(dead), "scattered to bones");
        var bones = w.Tiles[camp].Carcasses!.Single(c => c.Animal == Remains.Human);
        var pile = w.Tiles[camp].Pile!;
        int gearOnThePile = pile.Gear.Count;
        Assert.True(gearOnThePile > 0);
        GiveAShovel(w);
        var bury = BuryOffered(w, new LocationFeature(LocationFeatureKind.Carcass, camp, bones.Id));
        Assert.Equal(30, bury.Minutes);

        Assert.Equal(Work.BuriedBody.Words, Sim.Step(w, bury.Activity, Verbs.UntilDoneMinutes).Reason);

        Assert.DoesNotContain(w.Tiles[camp].Carcasses ?? [], c => c.Animal == Remains.Human);
        Assert.Equal(gearOnThePile, w.Tiles[camp].Pile!.Gear.Count);
    }

    /// The grave holds whom the bones were, as it holds a body's.
    [Fact]
    public void BonesBuried_LeaveTheGraveOfWhoseTheyWere()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var camp = w.Agent(dead).Tile;
        w.Agent(dead).Body.EffectiveHoursDead = Remains.SkeletalHours(w.Agent(dead).Body.WeightKg) + Remains.ScatterHours;
        Sim.Advance(w, 60);
        var bones = w.Tiles[camp].Carcasses!.Single(c => c.Animal == Remains.Human);

        Sim.Step(w, BuryOffered(w, new LocationFeature(LocationFeatureKind.Carcass, camp, bones.Id)).Activity, Verbs.UntilDoneMinutes);

        Assert.Equal(camp, w.Graves[dead].Tile);
        Assert.Contains(LocationFeatures.At(w, camp), f => f == new LocationFeature(LocationFeatureKind.Grave, camp, dead.Value));
    }

    /// Who buries a body they knew has found it already: told once, of the body, and not again of the grave they stand on.
    [Fact]
    public void TheOneWhoBuriesABodyTheyKnew_LearnsOfTheDeathOnce()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var camp = w.Agent(dead).Tile;
        Opinion.Set(w.Agent(P), w.Agent(dead), 0.5);
        var events = new List<WorldEvent>();

        events.AddRange(Sim.Step(w, BuryOffered(w, LocationFeatures.OfAgent(w, dead)).Activity, Verbs.UntilDoneMinutes).Events);
        events.AddRange(Sim.Step(w, new Wait(P), 30).Events);

        var found = Assert.Single(events.OfType<FoundRemains>());
        Assert.Equal((P, dead, SignKind.Body), (found.Who, found.Dead, found.Remains));
        Assert.Equal(camp, w.Graves[dead].Tile);
        Assert.False(Opinion.Holds(w.Agent(P), dead));
    }

    [Fact]
    public void TheDevReport_ListsAGrave()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var camp = w.Agent(dead).Tile;
        Sim.Step(w, BuryOffered(w, LocationFeatures.OfAgent(w, dead)).Activity, Verbs.UntilDoneMinutes);
        Assert.Contains(Report.Finds(w), f => f.Kind == "grave" && f.Tile == camp && f.Category == FindCategory.DeadMatter);
    }

    [Fact]
    public void AnAnimalsCarcass_OffersNoBury()
    {
        var (w, _) = ADeadPersonAtCamp();
        var camp = Map.Of(w).Camp;
        var c = KillChainTests.Caribou(w, camp);
        var menu = Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature == new LocationFeature(LocationFeatureKind.Carcass, camp, c.Id)).Menu;
        Assert.DoesNotContain(menu, v => v.Activity is BuryBody);
    }

    [Fact]
    public void ABodyGoneBeforeTheGraveIsDug_StopsTheWork()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var bury = BuryOffered(w, LocationFeatures.OfAgent(w, dead));
        Sim.Step(w, bury.Activity, 10);
        Agents.Remove(w, dead);
        Assert.Equal(Work.NothingToBury, Sim.Step(w, bury.Activity, Verbs.UntilDoneMinutes).Reason);
    }

    [Fact]
    public void AnotherPerson_IsOfferedIt_AndThePlayersBodyIsNeverBuried()
    {
        var (w, dead) = ADeadPersonAtCamp();
        var other = Npc.Spawn(w, w.Agent(dead).Tile);
        Assert.Contains(Verbs.At(w, other).All, v => v.Activity is BuryBody b && b.Who == other && v.Allowed);
        // The run's outcome reads the player's body, so it stays where it fell.
        Body.MarkDead(w.Agent(P).Body, w.Minute, new Cause(null, "the cold"));
        Assert.Equal(Work.NotThePlayersBody, Sim.Refusal(w, new BuryBody(other, LocationFeatures.OfAgent(w, P)))?.Reason);
    }
}
