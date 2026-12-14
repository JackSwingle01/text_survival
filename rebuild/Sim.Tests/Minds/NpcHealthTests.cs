using Survival;
using Survival.Tests.Verification;
using static TestKit;

/// Health on the NPC's ladder (#347): first in rank, and answered through the remedy-use activity the player has.
/// Each world is hand-built, with no animals.
public class NpcHealthTests
{
    static (World World, Agent Npc) Alone(double tempC, TileId? at = null)
    {
        var w = ConservationWorlds.Bare(tempC);
        w.Agents.Remove(AgentId.Player);
        var npc = w.Agent(Npc.Spawn(w, at ?? Map.Of(w).Camp, Map.Of(w).Camp));
        TestKit.ClearResources(MindOf(npc).Pack);
        return (w, npc);
    }


    /// A cut on the left arm, bleeding from open skin; extra bleeding on top makes it a bleed-out.
    static Injury Cut(Agent npc, double extraBleeding = 0)
    {
        Body.Damage(npc.Body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "npc-cut"));
        var cut = npc.Body.Regions.SelectMany(r => r.Injuries).Single();
        cut.Bleed(extraBleeding);
        Assert.True(cut.IsOpen && cut.BleedingLevel > 0, "a cut bleeds from open skin");
        return cut;
    }

    static FireState Burning(World w, TileId tile, Resource fuel, double kg)
    {
        var pit = new FireState { Tile = tile, Pit = PitType.Open };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        Fire.AddFuel(pit, fuel, kg);
        Fire.IgniteAll(pit);
        return pit;
    }

    static TileId AwayFromCamp(World w)
    {
        var camp = Map.Of(w).Camp;
        var away = new TileId(camp.X + 2, camp.Y);
        Assert.True(Map.Of(w).TerrainAt(away).IsPassable());
        return away;
    }

    [Fact]
    public void BleedingOut_WithADressing_UsesItAwayFromCamp_BeforeAnyOtherNeed()
    {
        var (w, npc) = Alone(5, at: null);
        var away = AwayFromCamp(w);
        npc.Tile = away;
        Cut(npc, extraBleeding: 0.6);
        Assert.Equal(Priority.Critical, Priorities.HealthPriority(npc.Body));
        npc.Body.HydrationMl = 0.1 * Body.MaxHydrationMl; // thirst Critical too: the wound still goes first
        var pack = MindOf(npc).Pack;
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        TestKit.Give(pack, Resource.Water, 1);

        var (act, minutes) = Minds.Decide(w, npc, []);

        var use = Assert.IsType<UseRemedy>(act);
        Assert.Equal((Resource.MossBandage, "Left Arm", 0), (use.Remedy, use.Region, use.Injury));
        Assert.Equal(Work.DressMinutes, minutes);
        Assert.Equal(Goal.Health, MindOf(npc).LastDecision?.Serves);
    }

    /// The stanch detour: walking back for the water on the camp pile, it starts bleeding out with a dressing carried. It
    /// dresses the bleed where it stands on a stanch step over its plan, then walks on by the same plan and steps.
    [Fact]
    public void BleedingOut_OnTheWay_StanchesAndWalksOnWithTheSamePlan()
    {
        var (w, npc) = Alone(5);
        var camp = Map.Of(w).Camp;
        TestKit.Give(Items.PileAt(w, camp), Resource.Water, 2);
        Memory.Of(npc).Places[camp] = new TileMemory { SeenMinute = w.Minute, VisitedMinute = w.Minute, Pile = new() { [Resource.Water] = 2 } };
        npc.Tile = AwayFromCamp(w);
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        var mind = MindOf(npc);
        Minds.Decide(w, npc, []);
        var (plan, steps) = (mind.Plan, mind.Steps.ToList());
        Assert.Equal(Goal.Water, plan?.Goal);

        Cut(npc, extraBleeding: 0.6);
        TestKit.GivePieces(mind.Pack, Resource.MossBandage, 1);
        var (act, _) = Minds.Decide(w, npc, []);
        Assert.IsType<UseRemedy>(act);
        Assert.Equal(Minds.Stage.Detour, mind.DecidedBy);
        Assert.Equal(StepVerb.Stanch, mind.Steps[0].Verb);
        Assert.Equal(steps, mind.Steps.Skip(1));
        Assert.Same(plan, mind.Plan);

        for (int i = 0; i < 30 && mind.Steps is [{ Verb: StepVerb.Stanch }, ..]; i++) Sim.Advance(w, 1);
        Assert.NotEqual(Priority.Critical, Priorities.HealthPriority(npc.Body));
        Assert.Equal(Direction.West, Assert.IsType<Travel>(mind.Choice).Dir);
        Assert.Equal(steps, mind.Steps);
        Assert.Same(plan, mind.Plan);
    }

    [Fact]
    public void BleedingOut_WithNoDressing_AtCampByAFire_SleepsToMend()
    {
        var (w, npc) = Alone(5);
        Burning(w, Map.Of(w).Camp, Resource.Stick, 10);
        Cut(npc, extraBleeding: 0.6);
        Assert.Equal(Priority.Critical, Priorities.HealthPriority(npc.Body));

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.True(act is Sleep, $"{act}: {string.Join(", ", MindOf(npc).LastDecision!.Ranked)} serving {MindOf(npc).LastDecision!.Serves}");
        Assert.Equal(Goal.Health, MindOf(npc).LastDecision?.Serves);
    }

    [Fact]
    public void BleedingOut_WithNoDressing_AwayFromCamp_HeadsForCamp()
    {
        var (w, npc) = Alone(5);
        npc.Tile = AwayFromCamp(w);
        TestKit.Observe(w, npc);
        Cut(npc, extraBleeding: 0.6);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.Equal(Direction.West, Assert.IsType<Travel>(act).Dir);
        Assert.Equal(Goal.Health, MindOf(npc).LastDecision?.Serves);
    }

    /// Health ranks first and takes the plan; the water in hand is drunk at its step, a detour, before the wound is dressed.
    [Fact]
    public void HealthAndWater_AtTheSamePriority_HealthIsAnswered()
    {
        var (w, npc) = Alone(5);
        Cut(npc);
        Assert.Equal(Priority.Need, Priorities.HealthPriority(npc.Body));
        npc.Body.HydrationMl = 0.4 * Body.MaxHydrationMl;
        var pack = MindOf(npc).Pack;
        TestKit.GivePieces(pack, Resource.FibreWrap, 1);
        TestKit.Give(pack, Resource.Water, 1);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.IsType<Drink>(act);
        Assert.Equal(Goal.Health, MindOf(npc).Plan?.Goal);
        Assert.Equal([StepVerb.InHand, StepVerb.Work], MindOf(npc).Steps.Select(s => s.Verb));
        var ranked = MindOf(npc).LastDecision!.Ranked;
        npc.Body.HydrationMl = Body.MaxHydrationMl;
        (act, _) = Minds.Decide(w, npc, []);
        Assert.Equal(Resource.FibreWrap, Assert.IsType<UseRemedy>(act).Remedy);
        Assert.Equal((Goal.Health, Priority.Need), ranked[0]);
        Assert.Contains((Goal.Water, Priority.Need), ranked);
    }

    [Fact]
    public void WarmthCritical_HealthAtNeed_WarmthIsAnsweredFirst()
    {
        var (w, npc) = Alone(-10);
        Burning(w, Map.Of(w).Camp, Resource.Stick, 0.5);
        Cut(npc);
        Assert.Equal(Priority.Need, Priorities.HealthPriority(npc.Body));
        npc.Body.CoreTempF = 94.8;
        var pack = MindOf(npc).Pack;
        TestKit.GivePieces(pack, Resource.FibreWrap, 1);
        TestKit.Give(pack, Resource.Stick, 3);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.IsNotType<UseRemedy>(act);
        Assert.Equal(Goal.Warmth, MindOf(npc).LastDecision?.Serves);
    }

    [Fact]
    public void WarmthCritical_WithNothingInHandForIt_ADressingStillWaits()
    {
        var (w, npc) = Alone(-10);
        npc.Tile = AwayFromCamp(w);
        Cut(npc);
        Assert.Equal(Priority.Need, Priorities.HealthPriority(npc.Body));
        npc.Body.CoreTempF = 93.5; // a walk home warms a body: this one is still hypothermic when it gets there
        TestKit.GivePieces(MindOf(npc).Pack, Resource.FibreWrap, 1);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.IsNotType<UseRemedy>(act);
        Assert.NotEqual(Goal.Health, MindOf(npc).LastDecision?.Serves);
    }

    [Fact]
    public void BleedingOut_UnderAWeakDressing_PutsTheStrongerOneOn()
    {
        var (w, npc) = Alone(5);
        var cut = Cut(npc, extraBleeding: 0.6);
        var pack = MindOf(npc).Pack;
        TestKit.GivePieces(pack, Resource.FibreWrap, 1);
        Sim.Step(w, new UseRemedy(npc.Id, Resource.FibreWrap, "Left Arm", 0), Work.DressMinutes);
        Assert.Equal(Resource.FibreWrap, cut.Dressed?.Remedy);
        cut.Bleed(1); // still bleeding hard under the wrap
        Assert.Equal(Priority.Critical, Priorities.HealthPriority(npc.Body));
        TestKit.GivePieces(pack, Resource.SealedBandage, 1);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.Equal(Resource.SealedBandage, Assert.IsType<UseRemedy>(act).Remedy);
    }

    /// The criterion's run: dressed through the remedy-use activity alone, and two more made for the next wound, kept at camp.
    [Fact]
    public void AtCamp_AnUndressedCut_WithTheMakings_IsDressed_AndTwoDressingsKept()
    {
        var (w, npc) = Alone(5);
        Burning(w, Map.Of(w).Camp, Resource.Stick, 10);
        var cut = Cut(npc);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 2);
        TestKit.Give(pack, Resource.PlantFiber, 0.05); // one fibre wrap's worth carried
        TestKit.Give(Items.PileAt(w, Map.Of(w).Camp), Resource.PlantFiber, 0.15); // and three on the camp pile
        TestKit.Give(Items.PileAt(w, Map.Of(w).Camp), Resource.OakFirewood, 60); // wood for days: warmth is no Need
        NpcStockTests.Stocked(w, Map.Of(w).Camp); // and the camp's stores full: the dressings are the one Want

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 120);

        var used = Assert.Single(log.OfType<UsedRemedy>(), u => u.Who == npc.Id);
        Assert.Equal(Resource.FibreWrap, used.Remedy);
        Assert.Equal(Resource.FibreWrap, cut.Dressed?.Remedy);
        // Kept at camp: a warmth trip's room may put them down on the camp pile (PutDownFor).
        Assert.Equal(2, Items.Count(pack, Resource.FibreWrap) + Items.Count(Items.PileAt(w, Map.Of(w).Camp), Resource.FibreWrap));
    }

    [Fact]
    public void Unhurt_MakesNoDressings()
    {
        var (w, npc) = Alone(5);
        Burning(w, Map.Of(w).Camp, Resource.Stick, 10);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 2);
        TestKit.Give(pack, Resource.PlantFiber, 0.2);

        NpcDriver.Live(w, npc.Id, w.Minute + 60);

        Assert.Equal(0, Items.Count(pack, Resource.FibreWrap));
    }
    // ---- a festering wound (#348): a carried cleanser, else one made from what it carries, else medicine foraged ----

    /// The cut, stopped bleeding and festering.
    static Injury Festering(Agent npc, double infection = 0.55)
    {
        var cut = Cut(npc);
        TestKit.RegionOf(npc.Body, "Left Arm").Dress(cut, 0, null, infectionLevel: infection);
        Assert.True(cut.Festers);
        return cut;
    }

    /// Water and wood to hand, so nothing but the wound is at Need.
    static Inventory Provided(World w, Agent npc)
    {
        Burning(w, Map.Of(w).Camp, Resource.Stick, 10);
        TestKit.Give(Items.PileAt(w, Map.Of(w).Camp), Resource.OakFirewood, 60);
        var pack = MindOf(npc).Pack;
        TestKit.Give(pack, Resource.Water, 2);
        return pack;
    }

    [Fact]
    public void AFesteringWound_OrAFever_IsNeed()
    {
        var (_, npc) = Alone(5);
        var cut = Festering(npc);
        Assert.Equal(Priority.Need, Priorities.HealthPriority(npc.Body));
        TestKit.RegionOf(npc.Body, "Left Arm").Dress(cut, 0, new Dressed(Resource.MossBandage, 600), infectionLevel: 0.1);
        Assert.Equal(Priority.Want, Priorities.HealthPriority(npc.Body));
        Effects.Set(npc.Body, EffectKind.Fever, 0.3);
        Assert.Equal(Priority.Need, Priorities.HealthPriority(npc.Body));
    }

    [Fact]
    public void AFesteringWound_WithAnUsneaPoulticeCarried_IsCleansedWithIt()
    {
        var (w, npc) = Alone(5);
        var pack = Provided(w, npc);
        Festering(npc);
        TestKit.GivePieces(pack, Resource.UsneaPoultice, 1);

        var (act, minutes) = Minds.Decide(w, npc, []);

        var use = Assert.IsType<UseRemedy>(act);
        Assert.Equal((Resource.UsneaPoultice, "Left Arm", Work.DressMinutes), (use.Remedy, use.Region, minutes));
        Assert.Equal(Goal.Health, MindOf(npc).LastDecision?.Serves);
    }

    [Fact]
    public void AFesteringUndressedWound_WithADressingAndACleanser_IsCleansedFirst()
    {
        var (w, npc) = Alone(5);
        var pack = Provided(w, npc);
        Festering(npc);
        TestKit.GivePieces(pack, Resource.MossBandage, 1);
        TestKit.GivePieces(pack, Resource.UsneaPoultice, 1);

        var (act, _) = Minds.Decide(w, npc, []);

        Assert.Equal(Resource.UsneaPoultice, Assert.IsType<UseRemedy>(act).Remedy);
    }

    [Fact]
    public void AFesteringWound_WithTheMakingsAndNoCleanser_MakesOne_ThenUsesIt()
    {
        var (w, npc) = Alone(5);
        var pack = Provided(w, npc);
        var cut = Festering(npc);
        TestKit.Give(pack, Resource.Usnea, 0.05);
        TestKit.GivePieces(pack, Resource.RawFat, 1);

        var (act, _) = Minds.Decide(w, npc, []);
        Assert.Equal("usnea_poultice", Assert.IsType<Make>(act).Recipe);

        var log = NpcDriver.Live(w, npc.Id, w.Minute + 60);
        Assert.Equal(Resource.UsneaPoultice, Assert.Single(log.OfType<UsedRemedy>(), u => u.Who == npc.Id).Remedy);
        Assert.False(cut.Festers);
    }

    [Fact]
    public void AFesteringWound_WithNeitherRemedyNorMakings_ForagesWithMedicineFocus()
    {
        var (w, npc) = Alone(5);
        Provided(w, npc);
        Festering(npc);

        var (act, _) = DecideAfterPacking(w, npc);

        Assert.Equal(Goal.Health, MindOf(npc).LastDecision?.Serves);
        if (act is Gather g) Assert.Equal(ForageFocus.Medicine, g.Focus);
        else
        {
            Assert.IsType<Travel>(act);
            Assert.Equal(Goal.Health, MindOf(npc).Plan?.Goal);
        }
    }
}
