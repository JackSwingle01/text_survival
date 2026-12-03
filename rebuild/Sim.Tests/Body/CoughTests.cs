namespace Survival.Tests;

/// A long chill brings a cough that wears on sleep and costs a little breath; it fades slowly, three times as fast
/// while Soothed, and pine needles answer it (#352).
public class CoughTests
{
    static readonly AgentId P = AgentId.Player;
    static Rng TestRng() => Rng.ForSystem(1, "cough");
    static SurvivalContext Room() => new() { AirTempF = 70, ActivityFactor = 1.0 };
    static SurvivalContext Asleep() => Room() with { ActivityFactor = 0.5, IsSleeping = true };

    /// A body held at this much hypothermia for these minutes, in a warm room otherwise.
    static BodyState Chilled(double hypothermia, int minutes)
    {
        var b = BodyState.BaselineHuman();
        var rng = TestRng();
        for (int i = 0; i < minutes; i++)
        {
            Effects.Set(b, EffectKind.Hypothermia, hypothermia);
            Body.Update(b, Room(), rng);
        }
        return b;
    }

    static double Cough(BodyState b) => Effects.Severity(b, EffectKind.Cough);

    // ---- coming on ----

    [Fact]
    public void HoursHypothermic_BringACough_ABriefChillLittleOrNone()
    {
        Assert.Equal(0, Cough(BodyState.BaselineHuman()));
        double brief = Cough(Chilled(0.2, 15)), hours = Cough(Chilled(0.2, 4 * 60));
        Assert.True(brief < 0.1, $"a quarter hour's chill gave a cough of {brief:F3}");
        Assert.True(hours > 0.3, $"four hours hypothermic gave a cough of only {hours:F3}");
    }

    [Fact]
    public void ADeeperChill_BuildsACoughFaster()
    {
        double mild = Cough(Chilled(0.1, 2 * 60)), deep = Cough(Chilled(0.4, 2 * 60));
        Assert.True(mild > 0);
        Assert.True(deep > 3 * mild, $"deep {deep:F3} against mild {mild:F3}");
    }

    // ---- what it does ----

    static SurvivalDelta SleepingWith(double cough)
    {
        var b = BodyState.BaselineHuman();
        Body.SetCondition(b, b.Regions[3].Skin, 0.5);
        b.SleepDebtMinutes = 10 * 60;
        if (cough > 0) Effects.Set(b, EffectKind.Cough, cough);
        return Body.Process(b, Asleep(), 1, TestRng());
    }

    [Fact]
    public void ACoughingBody_SleepsWorse_HealingAndRestingLess()
    {
        var clear = SleepingWith(0);
        var coughing = SleepingWith(0.6);
        Assert.True(clear.HealDays > 0 && clear.SleepDebtDeltaMinutes < 0);
        Assert.True(coughing.HealDays < clear.HealDays, $"healed {coughing.HealDays:R} against {clear.HealDays:R}");
        Assert.True(coughing.SleepDebtDeltaMinutes > clear.SleepDebtDeltaMinutes, "repaid as much sleep");
        Assert.True(coughing.SleepDebtDeltaMinutes < 0, "a cough stopped sleep repaying anything");
    }

    // ---- going ----

    [Fact]
    public void ACough_FadesOnItsOwn()
    {
        var b = BodyState.BaselineHuman();
        Effects.Set(b, EffectKind.Cough, 0.5);
        var rng = TestRng();
        for (int i = 0; i < 12 * 60; i++) Body.Update(b, Room(), rng);
        Assert.InRange(Cough(b), 0.01, 0.45); // slowly: still there after half a day
        for (int i = 0; i < 36 * 60; i++) Body.Update(b, Room(), rng);
        Assert.False(Effects.Has(b, EffectKind.Cough));
    }

    [Fact]
    public void ACough_FadesThreeTimesAsFast_WhileSoothed()
    {
        double FadedInAnHour(bool soothed)
        {
            var b = BodyState.BaselineHuman();
            Effects.Set(b, EffectKind.Cough, 0.8);
            if (soothed) Effects.Give(b, EffectKind.Soothed, 1, 12 * 60);
            var rng = TestRng();
            for (int i = 0; i < 60; i++) Body.Update(b, Room(), rng);
            return 0.8 - Cough(b);
        }
        double plain = FadedInAnHour(false);
        Assert.True(plain > 0);
        Assert.Equal(3 * plain, FadedInAnHour(true), 9);
    }

    // ---- pine needles ----

    [Fact]
    public void PineNeedleTea_SoothesForTwelveHours_NourishesForSix_AndIsDrunk()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        Effects.Set(body, EffectKind.Cough, 0.5);
        body.HydrationMl = 1000;
        TestKit.Give(pack, Resource.PineNeedleTea, 0.36);
        var verb = Drink(w, Resource.PineNeedleTea);
        Assert.Equal(12, verb.Remedy!.Changes.Single(c => c.Kind == EffectKind.Soothed).HoursAfter);
        Assert.Equal(6, verb.Remedy.Changes.Single(c => c.Kind == EffectKind.Nourished).HoursAfter);
        Assert.Equal(1300, verb.Remedy.HydrationMlAfter);
        Assert.True(Effects.Has(body, EffectKind.Soothed));
    }

    [Fact]
    public void ChewedPineNeedles_SootheForSixHours_AndAreOfferedOnlyForACough()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        var body = w.Agent(P).Body;
        TestKit.Give(pack, Resource.PineNeedles, 0.1);
        Assert.DoesNotContain(Draughts(w), v => ((UseRemedy)v.Activity).Remedy == Resource.PineNeedles);
        Effects.Set(body, EffectKind.Cough, 0.5);
        var verb = Drink(w, Resource.PineNeedles);
        Assert.Equal(6, verb.Remedy!.Changes.Single(c => c.Kind == EffectKind.Soothed).HoursAfter);
        Assert.Equal(0.07, Items.Have(pack, Resource.PineNeedles), 9);
    }

    [Fact]
    public void BeingSoothed_IsToldAsGood()
    {
        Assert.True(Effects.IsBenign(EffectKind.Soothed));
        Assert.False(Effects.IsBenign(EffectKind.Cough));
    }

    /// Only the survival tick reads a fade factor, for Cough: any other would load and do nothing.
    [Theory]
    [InlineData("\"fadeFactors\": { \"Cough\": 3 }", "\"fadeFactors\": { \"Pain\": 3 }", "Soothed: fades Pain 3 times as fast")]
    [InlineData("\"fadeFactors\": { \"Cough\": 3 }", "\"fadeFactors\": { \"Cough\": 0.5 }", "Soothed: fades Cough 0.5 times as fast")]
    public void AFadeFactorOtherThanCoughsSpeedingUp_DoesNotLoad(string from, string to, string problem)
    {
        var files = Content.EmbeddedFiles();
        Assert.Contains(from, files["effects.json"]);
        files["effects.json"] = files["effects.json"].Replace(from, to);
        Assert.Contains(problem, Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message);
    }

    static IReadOnlyList<Verb> Draughts(World w) => [.. Verbs.At(w, P).Pack.Where(v => v.Activity is UseRemedy { Region: null })];

    static Verb Drink(World w, Resource remedy)
    {
        var verb = Assert.Single(Draughts(w), v => ((UseRemedy)v.Activity).Remedy == remedy);
        Assert.Null(verb.Refused);
        var step = Sim.Step(w, verb.Activity, verb.Minutes);
        Assert.Equal(verb.Remedy, Assert.Single(step.Events.OfType<UsedRemedy>()).Effect);
        return verb;
    }
}
