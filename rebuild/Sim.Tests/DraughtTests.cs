namespace Survival.Tests;

/// Draughts: teas and chewed herbs that act on the whole body through an effect that lasts hours; shock fades faster at rest (#351).
public class DraughtTests
{
    static readonly AgentId P = AgentId.Player;


    static IReadOnlyList<Verb> Draughts(World w) => [.. Verbs.At(w, P).Pack.Where(v => v.Activity is UseRemedy { Region: null })];

    /// Drinks the one draught offered and checks the screen said what it did, a minute's fading aside.
    static Verb Drink(World w, Resource remedy)
    {
        var verb = Assert.Single(Draughts(w), v => ((UseRemedy)v.Activity).Remedy == remedy);
        Assert.Null(verb.Refused);
        Assert.Equal(Work.DraughtMinutes, verb.Minutes);
        var step = Sim.Step(w, verb.Activity, verb.Minutes);
        Assert.Equal(1, step.MinutesElapsed);
        Assert.Equal(verb.Remedy, Assert.Single(step.Events.OfType<UsedRemedy>()).Effect);
        return verb;
    }

    // ---- Eased ----

    [Fact]
    public void WillowBarkTea_ShrinksPainPenalties_ForSixHours_WhilePainFadesAtItsOwnRate()
    {
        var eased = MakeTests.Noon(out var pack, tempC: 20);
        var plain = MakeTests.Noon(out _, tempC: 20);
        foreach (var w in new[] { eased, plain }) Effects.Set(w.Agent(P).Body, EffectKind.Pain, 0.9);
        TestKit.Give(pack, Resource.WillowBarkTea, 0.36);
        Drink(eased, Resource.WillowBarkTea);
        Sim.Step(plain, new Wait(P), 1);
        Assert.Equal(1, Effects.Severity(eased.Agent(P).Body, EffectKind.Eased), 2);

        var (e, p) = (eased.Agent(P).Body, plain.Agent(P).Body);
        foreach (int hours in new[] { 1, 3, 5 })
        {
            Sim.Step(eased, new Wait(P), hours == 1 ? 60 : 120);
            Sim.Step(plain, new Wait(P), hours == 1 ? 60 : 120);
            Assert.Equal(Effects.Severity(p, EffectKind.Pain), Effects.Severity(e, EffectKind.Pain), 9);
            Assert.True(Effects.Severity(p, EffectKind.Pain) > 0, $"pain still runs at hour {hours}");
            double lost = 1 - Body.Dexterity(p), lostEased = 1 - Body.Dexterity(e);
            Assert.True(lostEased < lost * 0.5, $"hour {hours}: pain takes {lostEased:P1} of dexterity eased against {lost:P1}");
        }

        Sim.Step(eased, new Wait(P), 60);
        Assert.False(Effects.Has(e, EffectKind.Eased), "Eased ends after six hours");
    }

    [Fact]
    public void ChewedWillowBark_EasesAtHalfStrength_ForThreeHours()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        Effects.Set(body, EffectKind.Pain, 0.9);
        TestKit.Give(pack, Resource.WillowBark, 0.1);
        var verb = Drink(w, Resource.WillowBark);
        Assert.StartsWith("Chew", verb.Label);
        Assert.Equal(0.07, Items.Have(pack, Resource.WillowBark), 9);
        Assert.Equal("eased for 3 h at 50%", Names.Remedy(verb.Remedy!));
        Sim.Step(w, new Wait(P), 3 * 60 - 10);
        Assert.Equal(0.5, Effects.Severity(body, EffectKind.Eased));
        Sim.Step(w, new Wait(P), 10);
        Assert.False(Effects.Has(body, EffectKind.Eased), "gone after three hours");
    }

    [Fact]
    public void AFeverishBody_UnderEased_RunsACoolerCore()
    {
        var eased = MakeTests.Noon(out _, tempC: 20);
        var plain = MakeTests.Noon(out _, tempC: 20);
        foreach (var w in new[] { eased, plain }) Effects.Set(w.Agent(P).Body, EffectKind.Fever, 0.8);
        Effects.Set(eased.Agent(P).Body, EffectKind.Eased, 1);
        Assert.Equal(Effects.CoreTempFPerHour(plain.Agent(P).Body) / 2, Effects.CoreTempFPerHour(eased.Agent(P).Body), 9);
        Sim.Step(eased, new Wait(P), 60);
        Sim.Step(plain, new Wait(P), 60);
        Assert.True(eased.Agent(P).Body.CoreTempF < plain.Agent(P).Body.CoreTempF - 0.1,
            $"eased {eased.Agent(P).Body.CoreTempF:F2} °F against {plain.Agent(P).Body.CoreTempF:F2} °F");
    }

    [Fact]
    public void WillowBark_IsNotOffered_ToSomeoneWithNoPainOrFever_NorOnceFullyEased()
    {
        var w = MakeTests.Noon(out var pack);
        TestKit.Give(pack, Resource.WillowBarkTea, 0.36);
        Assert.Empty(Draughts(w));
        Assert.Equal("nothing for willow bark tea to help", Sim.Refusal(w, new UseRemedy(P, Resource.WillowBarkTea))?.Reason);
        var body = w.Agent(P).Body;
        Effects.Set(body, EffectKind.Pain, 0.5);
        Assert.Single(Draughts(w));
        Effects.Give(body, EffectKind.Eased, 1, 6 * 60);
        Assert.Empty(Draughts(w));
        Effects.Decay(body, 3 * 60 + 1);
        Effects.Set(body, EffectKind.Pain, 0.5);
        Assert.Single(Draughts(w)); // less than half its hours left: another cup tops it up
    }

    // ---- Chaga and Nourished ----

    [Fact]
    public void ChagaTea_LowersFeverByTheAmountShown_AndLeavesNourished()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        Effects.Set(body, EffectKind.Fever, 0.7);
        TestKit.Give(pack, Resource.ChagaTea, 0.4);
        var verb = Drink(w, Resource.ChagaTea);
        var fever = verb.Remedy!.Changes.Single(c => c.Kind == EffectKind.Fever);
        Assert.Equal(0.7 - 0.3, fever.SeverityAfter, 9);
        // No infection holds it up, so it falls on through the minute (Infection.Step).
        Assert.True(Effects.Severity(body, EffectKind.Fever) <= fever.SeverityAfter);
        Assert.True(Effects.Has(body, EffectKind.Nourished));
        Assert.Contains("feverish 70% to 40%", Names.Remedy(verb.Remedy));
        Assert.Contains("nourished", Names.Remedy(verb.Remedy));
    }

    [Fact]
    public void ANourishedBody_HealsFaster()
    {
        var fed = MakeTests.Noon(out _, tempC: 20);
        var plain = MakeTests.Noon(out _, tempC: 20);
        foreach (var w in new[] { fed, plain })
            Body.Damage(w.Agent(P).Body, new DamageInfo(0.3, DamageType.Blunt, BodyTarget.LeftArm), Rng.ForSystem(1, "draught"));
        Effects.Give(fed.Agent(P).Body, EffectKind.Nourished, 1, 6 * 60);
        double before = plain.Agent(P).Body.Regions.Sum(r => r.Condition);
        Assert.Equal(before, fed.Agent(P).Body.Regions.Sum(r => r.Condition), 12);
        Sim.Step(fed, new Wait(P), 3 * 60);
        Sim.Step(plain, new Wait(P), 3 * 60);
        double healed = plain.Agent(P).Body.Regions.Sum(r => r.Condition) - before;
        double healedFed = fed.Agent(P).Body.Regions.Sum(r => r.Condition) - before;
        Assert.True(healed > 0);
        Assert.True(healedFed > healed * 1.07, $"nourished healed {healedFed:F5} against {healed:F5}");
    }

    // ---- drink, makings, preview ----

    [Fact]
    public void ATea_Adds300MlToHydration()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        Effects.Set(body, EffectKind.Pain, 0.5);
        body.HydrationMl = 1000;
        TestKit.Give(pack, Resource.WillowBarkTea, 0.36);
        var verb = Drink(w, Resource.WillowBarkTea);
        Assert.Equal((1000, 1300), (verb.Remedy!.HydrationMlBefore, verb.Remedy.HydrationMlAfter));
        Assert.InRange(body.HydrationMl, 1300 - 5, 1300); // less the minute's own loss
    }

    [Theory]
    [InlineData("willow_bark_tea", Resource.WillowBarkTea)]
    [InlineData("chaga_tea", Resource.ChagaTea)]
    [InlineData("pine_needle_tea", Resource.PineNeedleTea)]
    public void ATea_NeedsAFireAndAWaterContainer_AndSaysWhichIsMissing(string recipe, Resource tea)
    {
        var r = Recipes.Get(recipe);
        Assert.Equal(MakeCategory.Medicine, r.Category);
        var w = MakeTests.Noon(out var pack);
        foreach (var m in r.Materials) TestKit.GiveFor(pack, m.AnyOf[0], m);
        MakeTests.Burning(w);
        Assert.Equal("you need something for holding water", Sim.Refusal(w, new Make(P, recipe))?.Reason);
        pack.Gear.Add(Items.Make("waterskin"));
        Assert.Null(Sim.Refusal(w, new Make(P, recipe)));
        var cold = MakeTests.Noon(out var coldPack);
        foreach (var m in r.Materials) TestKit.GiveFor(coldPack, m.AnyOf[0], m);
        coldPack.Gear.Add(Items.Make("waterskin"));
        Assert.Equal("you need a fire burning here", Sim.Refusal(cold, new Make(P, recipe))?.Reason);

        var made = Making.Complete(MakeTests.BegunIn(w, recipe), w.Agent(P), r, null, []);
        Assert.Equal(Making.MadeIt, made);
        Assert.Equal(1, Items.Count(pack, tea));
        Assert.Equal(0, Items.Have(pack, Resource.Water), 9);
    }

    public static TheoryData<Resource> EveryDraught =>
        [.. Enum.GetValues<Resource>().Where(r => Remedies.DraughtOf(r) != null)];

    [Theory]
    [MemberData(nameof(EveryDraught))]
    public void PreviewEqualsOutcome_ForEveryDraught(Resource remedy)
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        foreach (var kind in new[] { EffectKind.Pain, EffectKind.Fever, EffectKind.Nauseous, EffectKind.Cough }) Effects.Set(body, kind, 0.6);
        Body.Damage(body, new DamageInfo(0.2, DamageType.Blunt, BodyTarget.LeftArm), Rng.ForSystem(1, "draught"));
        body.HydrationMl = 1500;
        TestKit.Give(pack, remedy, 0.4);
        var use = new UseRemedy(P, remedy);
        Assert.Null(Sim.Refusal(w, use));
        var shown = Remedies.Would(body, use)!;
        var (done, wound) = Remedies.Use(body, pack, use);
        Assert.Null(wound);
        Assert.Equal(shown, done);
        foreach (var c in shown.Changes)
            Assert.Equal((c.SeverityAfter, c.HoursAfter), (Effects.Severity(body, c.Kind), Effects.HoursLeft(body, c.Kind)));
        Assert.Equal(shown.HydrationMlAfter, body.HydrationMl, 9);
        Assert.NotEmpty(shown.Changes);
    }

    // ---- shock ----

    [Theory]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 2)]
    [InlineData(false, false, 1)]
    public void Shock_FadesTwiceAsFast_AsleepOrRestingByAFire(bool asleep, bool byFire, double factor)
    {
        var body = BodyState.Create(BodyKind.Human, 75, 0.2, 0.4);
        Effects.Set(body, EffectKind.Shock, 0.8);
        Body.Update(body, new SurvivalContext { IsSleeping = asleep, IsRestingByFire = byFire }, Rng.ForSystem(1, "shock"));
        Assert.Equal(0.8 + factor * Effects.SeverityPerHour(EffectKind.Shock) / 60, Effects.Severity(body, EffectKind.Shock), 9);
    }

    [Fact]
    public void RestingByABurningFire_IsRestingByFire_AndWorkOrNoFireIsNot()
    {
        var w = MakeTests.Noon(out _);
        var me = w.Agent(P);
        Assert.False(Sim.Surroundings(w, me, new Rest(P), []).IsRestingByFire);
        MakeTests.Burning(w);
        Assert.True(Sim.Surroundings(w, me, new Rest(P), []).IsRestingByFire);
        Assert.True(Sim.Surroundings(w, me, new Wait(P), []).IsRestingByFire);
        Assert.False(Sim.Surroundings(w, me, new Make(P, "fibre_wrap"), []).IsRestingByFire);
    }
}
