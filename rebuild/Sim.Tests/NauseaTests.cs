namespace Survival.Tests;

/// Meat starts at the decay of the carcass it was cut from and spoils on (#429); a bad or raw meal can bring nausea; juniper eases it (#350).
public class NauseaTests
{
    static readonly AgentId P = AgentId.Player;

    static Carcass Hare(World w, double effectiveHours)
    {
        var c = Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), 0);
        c.EffectiveHours = effectiveHours;
        return c;
    }

    static List<Piece> CutAll(Carcass c)
    {
        Carcasses.Cut(c, 1e6, hasCuttingTool: true, handsImpaired: false, ButcherMode.Careful);
        return [.. Items.PiecesOf(Carcasses.TakeReady(c), Resource.RawMeat)];
    }

    // ---- meat carries its decay ----

    [Fact]
    public void MeatCutFromAFreshCarcass_CarriesNoDecay_AndFromADecayingOne_ThatCarcasssDecay()
    {
        var w = MakeTests.Noon(out _);
        var fresh = CutAll(Hare(w, 0));
        Assert.NotEmpty(fresh);
        Assert.All(fresh, p => Assert.Equal(0, p.Severity(EffectKind.Spoiling)));

        var old = Hare(w, 12);
        double decay = Carcasses.DecayLevel(old);
        Assert.Equal(0.5, decay, 9);
        var cut = CutAll(old);
        Assert.NotEmpty(cut);
        Assert.All(cut, p => Assert.Equal(decay, p.Severity(EffectKind.Spoiling), 9));
    }

    [Fact]
    public void ButcheredMeat_StartsAtItsCarcasssDecay_AndSpoilsOnInThePack()
    {
        var w = MakeTests.Noon(out var pack);
        pack.Gear.Add(Items.Make("flint_knife"));
        var c = Hare(w, 12);
        Assert.Equal("butchered", Sim.Step(w, new Butcher(P, c.Id), 120).InterruptedReason);
        var meat = Items.PiecesOf(pack, Resource.RawMeat).ToList();
        Assert.NotEmpty(meat);
        Assert.All(meat, p => Assert.InRange(p.Severity(EffectKind.Spoiling), 0.5, 0.6)); // the carcass aged a little more under the knife
        Assert.Matches(@"\d+(–\d+)?% spoiled$", Names.Held(pack, Resource.RawMeat));

        Sim.Step(w, new Wait(P), 6 * 60);
        var later = Items.PiecesOf(pack, Resource.RawMeat).ToList();
        Assert.Equal(meat.Select(p => p.Kg), later.Select(p => p.Kg));
        Assert.All(meat.Zip(later), m => Assert.True(m.Second.Severity(EffectKind.Spoiling) > m.First.Severity(EffectKind.Spoiling), "it spoils on in the pack (#429)"));
    }

    [Fact]
    public void MeatWaitingOnTheCarcass_ForWantOfRoom_KeepsTheDecayItWasCutAt()
    {
        var w = MakeTests.Noon(out _);
        var c = Hare(w, 12);
        Carcasses.Cut(c, 1e6, true, false, ButcherMode.Careful);
        var ready = Carcasses.TakeReady(c);
        Carcasses.PutBack(c, ready); // no room: all of it back
        c.EffectiveHours = 40; // the carcass rots on
        Assert.All(Items.PiecesOf(Carcasses.TakeReady(c), Resource.RawMeat), p => Assert.Equal(0.5, p.Severity(EffectKind.Spoiling), 9));
    }

    [Fact]
    public void PiecesKeepTheirDecay_ThroughEveryMove()
    {
        var a = new Inventory();
        Items.AddPiece(a, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.6));
        Items.AddPiece(a, Resource.RawMeat, 0.4);
        Items.AddPiece(a, Resource.RawMeat, 0.2, ItemEffects.SpoilingAt(0.3));
        Items.AddPiece(a, Resource.RawMeat, 0.9);
        var all = Items.PiecesOf(a, Resource.RawMeat).ToList();
        Assert.Equal([0.2, 0.4, 0.4, 0.9], all.Select(p => p.Kg));
        all = [.. all.OrderBy(p => p.Kg).ThenBy(p => p.Severity(EffectKind.Spoiling))];

        var copy = Items.CopyResources(a);
        Assert.Equal(all, Items.PiecesOf(copy, Resource.RawMeat));

        var b = new Inventory();
        Items.Move(a, b, Resource.RawMeat, 0.6); // the two lightest
        var moved = Items.PiecesOf(b, Resource.RawMeat).ToList();
        Assert.Equal(2, moved.Count);
        Assert.Equal(Items.PiecesOf(Items.Without(copy, b), Resource.RawMeat), Items.PiecesOf(a, Resource.RawMeat));
        Assert.Equal(all, Items.PiecesOf(a, Resource.RawMeat).Concat(moved).OrderBy(p => p.Kg).ThenBy(p => p.Severity(EffectKind.Spoiling)).ToList());

        // A bite off a piece leaves the rest of it as decayed as it was.
        var c = new Inventory();
        Items.AddPiece(c, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.7));
        Items.Bite(c, new Inventory(), Resource.RawMeat, 0.2);
        Assert.Equal(new Piece(0.3, ItemEffects.SpoilingAt(0.7)), Items.PiecesOf(c, Resource.RawMeat).Single() is var bitten ? bitten with { Kg = Math.Round(bitten.Kg, 9) } : default);

        // Taken all, the decay goes with the pieces.
        Items.AddAll(new Inventory(), a);
        Items.MoveAll(a, new Inventory(), Resource.RawMeat);
        Assert.Null(a.PieceEffects);
    }

    [Fact]
    public void ASavedAndLoadedMeatStack_KeepsItsDecay()
    {
        var w = MakeTests.Noon(out var pack);
        Items.AddPiece(pack, Resource.RawMeat, 0.3);
        Items.AddPiece(pack, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.65));
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Items.PiecesOf(pack, Resource.RawMeat), Items.PiecesOf(Items.Pack(loaded, P), Resource.RawMeat));
        Assert.Equal("2 cuts of raw meat, 0–65% spoiled", Names.Held(Items.Pack(loaded, P), Resource.RawMeat));
    }

    // ---- the chance ----

    [Fact]
    public void FreshCookedMeat_NeverBringsNausea_FreshRawRarely_AndDecayMoreOftenTheFurtherGone()
    {
        Assert.Equal(0, Nausea.Chance(Resource.CookedMeat, 0));
        Assert.Equal(0, Nausea.Chance(Resource.CookedMeat, 0.29)); // not yet spoiled enough
        Assert.Equal(0.03, Nausea.Chance(Resource.RawMeat, 0), 12);
        double last = 0;
        foreach (var decay in new[] { 0.4, 0.6, 0.8, 1.0 })
        {
            double chance = Nausea.Chance(Resource.CookedMeat, decay);
            Assert.True(chance > last, $"decay {decay}: {chance} after {last}");
            Assert.True(Nausea.Chance(Resource.RawMeat, decay) > chance, "raw adds its own");
            last = chance;
        }
    }

    /// Of many meals of a piece at this decay, how many brought nausea on.
    static int Onsets(Resource food, double decay, int meals = 2000)
    {
        var rng = Rng.ForSystem(5, "meals");
        int sick = 0;
        for (int i = 0; i < meals; i++)
        {
            var body = TestKit.OldBaselineHuman();
            var eaten = new Inventory();
            Items.AddPiece(eaten, food, 0.3, ItemEffects.SpoilingAt(decay));
            if (Nausea.AfterMeal(body, food, eaten, rng)) sick++;
        }
        return sick;
    }

    [Fact]
    public void OverManyMeals_MoreDecayedMeatBringsNauseaMoreOften()
    {
        Assert.Equal(0, Onsets(Resource.CookedMeat, 0));
        int raw = Onsets(Resource.RawMeat, 0);
        Assert.InRange(raw, 30, 100); // 3% of 2000
        int offCooked = Onsets(Resource.CookedMeat, 0.5), rotten = Onsets(Resource.CookedMeat, 0.9);
        Assert.True(raw < offCooked && offCooked < rotten, $"{raw} < {offCooked} < {rotten}");
    }

    [Fact]
    public void CookingDecayedMeat_LeavesItsDecay_AndItsRisk()
    {
        var w = MakeTests.Noon(out var pack);
        MakeTests.Burning(w);
        Items.AddPiece(pack, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.7));
        Sim.Step(w, new PutOn(P, "cook_meat"), 1);
        for (int i = 0; i < 600 && !Items.HasResources(Stations.At(w, Fire.PitAt(w, Map.Of(w).Camp)!.Value).Ready); i++) Sim.Advance(w, 1);
        Sim.Step(w, new TakeFinished(P), Stations.HandlingMinutes);
        var cooked = Assert.Single(Items.PiecesOf(pack, Resource.CookedMeat));
        Assert.InRange(cooked.Severity(EffectKind.Spoiling), 0.7, 0.72); // and a little more over the fire and in the pack (#429)
        Assert.Equal(Nausea.Chance(Resource.RawMeat, 0.7), 1 - (1 - Nausea.Chance(Resource.CookedMeat, 0.7)) * 0.97, 12);
        Assert.True(Nausea.Chance(Resource.CookedMeat, 0.7) > 0);
    }

    // ---- the sickness ----

    /// A player who has just eaten a fully spoiled piece, rolled until it made them sick.
    static (World, BodyState) SickAfterAMeal(out Inventory pack, out double kcalBefore, out double waterBefore, out StepResult meal)
    {
        for (int seed = 0; ; seed++)
        {
            var w = MakeTests.Noon(out pack);
            w.Rngs[StreamName.Of("eat", P)] = Rng.ForSystem(seed, "eat");
            var body = w.Agent(P).Body;
            body.CaloriesKcal = 1500;
            Items.AddPiece(pack, Resource.CookedMeat, 0.2, ItemEffects.SpoilingAt(1.0));
            kcalBefore = body.CaloriesKcal + 0.2 * Items.Resources[Resource.CookedMeat].KcalPerKg;
            waterBefore = body.HydrationMl;
            meal = Sim.Step(w, new Eat(P, Resource.CookedMeat, 0.2), Work.EatMinutes);
            if (Effects.Has(body, EffectKind.Nauseous)) return (w, body);
        }
    }

    [Fact]
    public void NauseaComingOn_LowersTheStomachAndWater_AndEatingIsRefusedWithAReason()
    {
        var (w, body) = SickAfterAMeal(out var pack, out double kcal, out double water, out var meal);
        Assert.Single(meal.Events.OfType<EffectStarted>(), e => e.Kind == EffectKind.Nauseous);
        Assert.True(body.CaloriesKcal < kcal * 0.6, $"{body.CaloriesKcal} of {kcal}");
        Assert.True(body.HydrationMl < water - 250, $"{body.HydrationMl} of {water}");
        Assert.True(Body.Perception(body) < Body.Perception(TestKit.OldBaselineHuman()), "a clouded mind");

        Items.AddPiece(pack, Resource.CookedMeat, 0.3);
        var eat = Verbs.At(w, P).Pack.Single(v => v.Activity is Eat);
        Assert.Equal(Nausea.TooSick, eat.Refused?.Reason);
        Assert.Equal(StepOutcome.Refused, Sim.Step(w, eat.Activity, eat.Minutes).Outcome);
    }

    [Fact]
    public void NauseaPasses_WithinHours()
    {
        var (w, body) = SickAfterAMeal(out var pack, out _, out _, out _);
        Sim.Step(w, new Wait(P), 60 + 5);
        Assert.False(Nausea.TooSickToEat(body), "eating again within the hour and a bit");
        Sim.Step(w, new Wait(P), 3 * 60);
        Assert.False(Effects.Has(body, EffectKind.Nauseous));
    }

    [Fact]
    public void Juniper_IsOfferedToTheNauseous_AndLowersItByTheAmountShown_InAMinute()
    {
        var (w, body) = SickAfterAMeal(out var pack, out _, out _, out _);
        TestKit.Give(pack, Resource.JuniperBerry, 0.05);
        var verb = Assert.Single(Verbs.At(w, P).Pack, v => v.Activity is UseRemedy);
        Assert.Equal((1, Work.DraughtMinutes), (verb.Minutes, 1));
        Assert.Null(verb.Refused);
        var shown = Assert.Single(verb.Remedy!.Changes);
        double before = Effects.Severity(body, EffectKind.Nauseous);
        Assert.Equal((EffectKind.Nauseous, before, before - 0.3), (shown.Kind, shown.SeverityBefore, shown.SeverityAfter));

        var step = Sim.Step(w, verb.Activity, verb.Minutes);
        Assert.Equal((Work.Chewed, 1), (step.InterruptedReason, step.MinutesElapsed));
        Assert.Equal(verb.Remedy, Assert.Single(step.Events.OfType<UsedRemedy>()).Effect);
        // The minute's own fading after the dose.
        Assert.Equal(shown.SeverityAfter + Effects.SeverityPerHour(EffectKind.Nauseous) / 60, Effects.Severity(body, EffectKind.Nauseous), 9);
        Assert.Equal(0.03, Items.Have(pack, Resource.JuniperBerry), 9);
        Assert.Contains("nauseous", Names.Remedy(verb.Remedy!));
    }

    [Fact]
    public void Juniper_IsNotOffered_ToSomeoneWhoIsNotNauseous()
    {
        var w = MakeTests.Noon(out var pack);
        TestKit.Give(pack, Resource.JuniperBerry, 0.05);
        Assert.DoesNotContain(Verbs.At(w, P).Pack, v => v.Activity is UseRemedy);
        Assert.Equal("nothing for juniper berry to help", Sim.Refusal(w, new UseRemedy(P, Resource.JuniperBerry))?.Reason);
    }

    [Fact]
    public void AnNpcTooSickToEat_WaitsItOut_InsteadOfTryingToEat()
    {
        var w = MakeTests.Noon(out _);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        var pack = Items.PackOf(npc)!;
        TestKit.ClearResources(pack);
        Items.AddPiece(pack, Resource.CookedMeat, 0.5);
        npc.Body.CaloriesKcal = 0;
        Effects.Set(npc.Body, EffectKind.Nauseous, 0.7);
        var events = Sim.Advance(w, 30);
        Assert.DoesNotContain(events, e => e is PlanRefused r && r.Who == npc.Id);
        Assert.DoesNotContain(events, e => e is Ate a && a.Who == npc.Id);
        Assert.Equal(0.5, Items.Have(pack, Resource.CookedMeat));
    }

    // ---- NPCs eat the oldest safe piece first (#432) ----

    static (World W, Agent Npc, Inventory Pack) HungryNpc(params (double Kg, double Spoiling)[] pieces)
    {
        var w = MakeTests.Noon(out _);
        var npc = w.Agent(Npc.Spawn(w, Map.Of(w).Camp));
        var pack = Items.PackOf(npc)!;
        TestKit.ClearResources(pack);
        foreach (var (kg, spoiling) in pieces) Items.AddPiece(pack, Resource.CookedMeat, kg, ItemEffects.SpoilingAt(spoiling));
        npc.Body.CaloriesKcal = 0;
        return (w, npc, pack);
    }

    static Piece Left(World w, Agent npc, Inventory pack)
    {
        for (int i = 0; i < 60 && !Sim.Advance(w, 1).Any(e => e is Ate a && a.Who == npc.Id); i++) { }
        return Assert.Single(Items.PiecesOf(pack, Resource.CookedMeat));
    }

    [Fact]
    public void AnNpc_WithAFreshCutAndOneOnTheTurn_EatsTheOneOnTheTurnFirst()
    {
        // The fresh cut is the lighter, so lightest first would take it.
        var (w, npc, pack) = HungryNpc((0.9, 0), (1.0, 0.2));
        Assert.Equal(0, Left(w, npc, pack).Severity(EffectKind.Spoiling), 2);
    }

    [Fact]
    public void AnNpc_WithOnlyPiecesPastNauseasThreshold_EatsTheLeastSpoiled()
    {
        var (w, npc, pack) = HungryNpc((0.9, 0.8), (1.0, 0.5));
        Assert.Equal(0.8, Left(w, npc, pack).Severity(EffectKind.Spoiling), 2);
    }

    [Fact]
    public void TheEatingOrder_IsTheMostSpoiledSafePieceFirst_ThenTheLeastSpoiledOfTheRest()
    {
        double t = Effects.Nausea.FromSpoilingLevel;
        Piece P(double kg, double s) => new(kg, ItemEffects.SpoilingAt(s));
        var order = Nausea.EatingOrder([P(0.1, 0), P(0.2, 0.9), P(0.3, t - 0.01), P(0.4, t + 0.1), P(0.5, 0.1), P(0.6, 0)]);
        Assert.Equal([0.3, 0.5, 0.1, 0.6, 0.4, 0.2], order.Select(p => p.Kg));
    }
}
