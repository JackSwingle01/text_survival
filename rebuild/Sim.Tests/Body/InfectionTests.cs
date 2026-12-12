namespace Survival.Tests;

/// Infection and fever (treatment spec, "Infection and fever"; #348), at the body: a blow lands, minutes pass, and the
/// test reads the injury, the effects, the core and the water.
public class InfectionTests
{
    static SurvivalContext Mild => new() { AirTempF = 60, ClothingClo = 1.5, ActivityFactor = 1.0 };

    /// A deep cut on the left arm: through the skin into the muscle.
    static (BodyState Body, Region Arm, Injury Cut) ADeepCut()
    {
        var body = BodyState.BaselineHuman();
        Body.Damage(body, new DamageInfo(1.0, DamageType.Sharp, BodyTarget.LeftArm), Rng.ForSystem(1, "infection"));
        var arm = TestKit.RegionOf(body, "Left Arm");
        var cut = arm.Injuries.Single();
        Assert.True(cut.IsOpen && cut.Damage.ContainsKey("Muscle"), "a deep cut is open and reaches the muscle");
        return (body, arm, cut);
    }

    static void Dress(Region arm, Injury cut, Resource remedy) =>
        arm.Dress(cut, cut.BleedingLevel, new Dressed(remedy, Remedies.DressingOf(remedy)!.DressedHours * 60));

    /// Hours until the cut festers, its wound held as it is (no healing, no dressing wearing off): the infection rule alone.
    /// On main a deep cut closes in hours awake; its open days come with each kind's own healing pace (#344).
    static double HoursToFester(double dirty, Resource? dressing = null)
    {
        var (body, arm, cut) = ADeepCut();
        Effects.Set(body, EffectKind.Dirty, dirty);
        if (dressing is Resource r) Dress(arm, cut, r);
        for (int m = 0; m < 14 * 24 * 60; m++)
        {
            if (cut.Festers) return m / 60.0;
            Infection.Step(body, 1);
        }
        return double.PositiveInfinity;
    }

    /// The real days a game day stands for: a year's 365 played in 120.
    const double SlowDays = 365 / 120.0;

    /// Two or three days unwashed (DirtyTests: about 0.1 a day of living).
    const double DirtyLevel = 0.25;

    [Fact]
    public void ADirtyUndressedDeepCut_FestersInAboutTwoDaysOnTheSlowClock_ADressedOneNever_AFibreWrappedOneLater()
    {
        double undressed = HoursToFester(DirtyLevel);
        Assert.InRange(undressed * SlowDays, 36, 60);
        Assert.Equal(double.PositiveInfinity, HoursToFester(DirtyLevel, Resource.MossBandage));
        Assert.Equal(double.PositiveInfinity, HoursToFester(DirtyLevel, Resource.UsneaPoultice));
        double wrapped = HoursToFester(DirtyLevel, Resource.FibreWrap);
        Assert.True(wrapped > undressed * 1.5, $"fibre-wrapped {wrapped} h, undressed {undressed} h");
    }

    /// Spec story 76 through the whole body: the cut heals at its kind's pace as Body.Update steps it, awake and fed, and the
    /// two-or-three-days-unwashed body still festers it in about two days.
    [Fact]
    public void ADirtyUndressedDeepCut_FestersInAboutTwoDaysOnTheSlowClock_ThroughBodyUpdate_WithRealHealing()
    {
        var (body, _, cut) = ADeepCut();
        Effects.Set(body, EffectKind.Dirty, DirtyLevel);
        double skin = cut.Damage["Skin"];
        var rng = Rng.ForSystem(2, "infection");
        int m = 0;
        for (; m < 6 * 24 * 60 && !cut.Festers; m++)
        {
            if (m % 60 == 0) { body.HydrationMl = Body.MaxHydrationMl; body.CaloriesKcal = Body.CaloriesCapacityKcal(body); }
            Body.Update(body, Mild, rng);
        }
        Assert.InRange(m / 60.0 * SlowDays, 36, 60);
        Assert.True(cut.Damage["Skin"] < skin, "the wound was healing all the while, and festering stopped it");
    }

    [Fact]
    public void ADirtyBodysWound_FestersFasterThanACleanOnes()
    {
        double dirty = HoursToFester(DirtyLevel), clean = HoursToFester(0), filthy = HoursToFester(1);
        Assert.True(filthy < dirty && dirty < clean, $"filthy {filthy} h, dirty {dirty} h, clean {clean} h");
    }

    [Fact]
    public void ABloodyBodysWound_FestersFasterThanACleanOnes()
    {
        var (body, _, cut) = ADeepCut();
        var (bloody, _, bloodyCut) = ADeepCut();
        Effects.Set(bloody, EffectKind.Bloody, 0.5);
        for (int m = 0; m < 60; m++) { Infection.Step(body, 1); Infection.Step(bloody, 1); }
        Assert.True(bloodyCut.InfectionLevel > cut.InfectionLevel * 1.5, $"bloody {bloodyCut.InfectionLevel}, clean {cut.InfectionLevel}");
    }

    static void Live(BodyState body, int minutes, SurvivalContext? ctx = null, bool fedAndWatered = true)
    {
        var rng = Rng.ForSystem(2, "infection");
        for (int m = 0; m < minutes && Body.IsAlive(body); m++)
        {
            if (fedAndWatered && m % 60 == 0)
            {
                body.HydrationMl = Body.MaxHydrationMl;
                body.CaloriesKcal = Body.CaloriesCapacityKcal(body);
            }
            Body.Update(body, ctx ?? Mild, rng);
        }
    }

    [Fact]
    public void AMildInfection_FadesAsItsWoundHeals()
    {
        var (body, arm, cut) = ADeepCut();
        arm.Dress(cut, 0, new Dressed(Resource.MossBandage, 4 * 24 * 60), infectionLevel: 0.3);
        double skin = cut.Damage["Skin"];
        Live(body, 6 * 60);
        Assert.True(!arm.Injuries.Contains(cut) || cut.Damage.GetValueOrDefault("Skin") < skin, "the wound heals");
        Live(body, 48 * 60);
        Assert.True(!arm.Injuries.Contains(cut) || cut.InfectionLevel == 0, $"infection {cut.InfectionLevel} after two days");
        Assert.False(Infection.Festers(body));
    }

    [Fact]
    public void AFesteringWound_DoesNotHeal_StaysOpen_AndGrows_UntilCleansed_ThenHeals()
    {
        var (body, arm, cut) = ADeepCut();
        arm.Dress(cut, 0, new Dressed(Resource.MossBandage, 24 * 60), infectionLevel: 0.45);
        var damage = cut.Damage.ToDictionary();
        Live(body, 3 * 24 * 60);
        Assert.Contains(cut, arm.Injuries);
        Assert.True(cut.IsOpen);
        Assert.Equal(damage, cut.Damage.ToDictionary());
        Assert.True(cut.InfectionLevel > 0.45 + 0.5, $"it grows, dressed or not: {cut.InfectionLevel}");

        arm.Dress(cut, 0, null, infectionLevel: Infection.FesterAboveLevel - 0.05); // as a cleanser leaves it
        Live(body, 60);
        Assert.True(!arm.Injuries.Contains(cut) || cut.Damage["Skin"] < damage["Skin"], "it heals again");
    }

    [Fact]
    public void AFesteringWound_Hurts()
    {
        var (body, arm, cut) = ADeepCut();
        var (twin, _, _) = ADeepCut();
        arm.Dress(cut, 0, null, infectionLevel: 0.6);
        Live(body, 6 * 60);
        Live(twin, 6 * 60);
        Assert.True(Effects.Severity(body, EffectKind.Pain) > Effects.Severity(twin, EffectKind.Pain) + 0.2,
            $"pain {Effects.Severity(body, EffectKind.Pain)}, uninfected {Effects.Severity(twin, EffectKind.Pain)}");
    }

    [Fact]
    public void ABadInfection_BringsAFever_ThatHeatsAndDries_AndFadesOnceCleansed()
    {
        var (body, arm, cut) = ADeepCut();
        var (twin, twinArm, twinCut) = ADeepCut();
        arm.Dress(cut, 0, new Dressed(Resource.MossBandage, 24 * 60), infectionLevel: 0.55);
        twinArm.Dress(twinCut, 0, new Dressed(Resource.MossBandage, 24 * 60), infectionLevel: 0);
        Live(body, 60);
        Live(twin, 60);
        Assert.True(Effects.Has(body, EffectKind.Fever));
        Assert.False(Effects.Has(twin, EffectKind.Fever));

        // Twelve hours with no drink: the fever shows in the core and in the water.
        body.HydrationMl = twin.HydrationMl = Body.MaxHydrationMl;
        Live(body, 12 * 60, fedAndWatered: false);
        Live(twin, 12 * 60, fedAndWatered: false);
        Assert.True(body.CoreTempF > twin.CoreTempF + 0.3, $"core {body.CoreTempF}, unfevered {twin.CoreTempF}");
        Assert.True(body.HydrationMl < twin.HydrationMl - 200, $"water {body.HydrationMl} ml, unfevered {twin.HydrationMl} ml");

        arm.Dress(cut, 0, cut.Dressed, infectionLevel: 0.1);
        Live(body, 24 * 60);
        Assert.False(Effects.Has(body, EffectKind.Fever));
    }

    [Fact]
    public void AFeverAlone_NeverKills_ABodyLeftWithOne_DiesOfThirst()
    {
        var (body, arm, cut) = ADeepCut();
        arm.Dress(cut, 0, null, infectionLevel: 1);
        Live(body, 6 * 24 * 60);
        Assert.True(Body.IsAlive(body));
        Assert.Equal(1, Effects.Severity(body, EffectKind.Fever), 6);

        var (left, leftArm, leftCut) = ADeepCut();
        leftArm.Dress(leftCut, 0, null, infectionLevel: 1);
        Live(left, 10 * 24 * 60, fedAndWatered: false);
        Assert.False(Body.IsAlive(left));
        Assert.Equal("thirst", Body.CauseOfDeath(left).What);
    }
}
