namespace Survival.Tests;

/// #349: frostbite comes from the cold each hand and foot feels, is an open injury at that hand or foot,
/// and heals at its kind's pace (injuries.json). The core no longer brings it, and there is no Frostbite effect.
public class FrostbiteTests
{
    static Rng TestRng() => Rng.ForSystem(1, "frostbite");

    /// A felt -30F in a stiff wind, the body itself dressed for it; the hands and feet wear what each test gives them.
    static SurvivalContext DeepCold(double handsClo = 0, double feetClo = 4) =>
        new() { AirTempF = -30, WindLevel = 0.5, ClothingClo = 4, ActivityFactor = 1.0, HandsClo = handsClo, FeetClo = feetClo };

    /// Out in it for the minutes given with the core held warm and the stores full: only the hands and feet feel the cold.
    /// wetLevel, when given, is kept on the body each minute.
    static void Expose(BodyState b, SurvivalContext ctx, int minutes, double wetLevel = 0)
    {
        var rng = TestRng();
        for (int m = 0; m < minutes; m++)
        {
            b.CoreTempF = Body.BaseCoreTempF;
            b.CaloriesKcal = Body.CaloriesCapacityKcal(b);
            b.HydrationMl = Body.MaxHydrationMlOf(b);
            Effects.Set(b, EffectKind.Wet, wetLevel);
            Body.Update(b, ctx, rng);
        }
    }

    static Injury? FrostbiteOn(BodyState b, string region) => TestKit.RegionOf(b, region).Injuries.SingleOrDefault(i => i.Kind == InjuryKind.Frostbite);

    static double Depth(BodyState b, string region, Func<Region, Tissue> tissue) =>
        FrostbiteOn(b, region)?.Damage.GetValueOrDefault(tissue(TestKit.RegionOf(b, region)).Name) ?? 0;

    static int MinutesToFrostbite(BodyState b, SurvivalContext ctx, double wetLevel = 0, int limit = 12 * 60)
    {
        for (int m = 1; m <= limit; m++)
        {
            Expose(b, ctx, 1, wetLevel);
            if (FrostbiteOn(b, "Left Arm") is { IsOpen: true }) return m;
        }
        return int.MaxValue;
    }

    [Fact]
    public void BareHands_InDeepColdAndWind_FrostbiteWithinHours_AtTheHands()
    {
        var b = BodyState.BaselineHuman();
        Expose(b, DeepCold(), 3 * 60);
        foreach (var arm in new[] { "Left Arm", "Right Arm" })
        {
            var bite = FrostbiteOn(b, arm);
            Assert.NotNull(bite);
            Assert.Equal(InjurySite.Hand, bite.Site);
            Assert.True(bite.IsOpen, "frostbite is an open wound");
        }
        // Feet in warm boots are spared.
        Assert.Null(FrostbiteOn(b, "Left Leg"));
    }

    [Fact]
    public void HandsInHideGloves_InTheSameCold_FrostbiteLaterOrNotAtAll()
    {
        double gloves = Items.CloValue(Items.Make("hide_gloves"));
        int bare = MinutesToFrostbite(BodyState.BaselineHuman(), DeepCold());
        int gloved = MinutesToFrostbite(BodyState.BaselineHuman(), DeepCold(handsClo: gloves));
        Assert.True(bare < 3 * 60, $"bare hands took {bare} min");
        Assert.True(gloved > bare, $"gloved {gloved} min, bare {bare} min");
    }

    [Fact]
    public void BareFeet_FrostbiteAtTheFeet()
    {
        var b = BodyState.BaselineHuman();
        Expose(b, DeepCold(handsClo: 4, feetClo: 0), 3 * 60);
        Assert.Equal(InjurySite.Foot, FrostbiteOn(b, "Right Leg")?.Site);
        Assert.Null(FrostbiteOn(b, "Right Arm"));
    }

    /// The felt air carries the wind's chill on bare skin (Exposure.FeltAirF); the wind also goes through what the hands wear.
    [Fact]
    public void WrappedHands_FrostbiteSoonerInWind_ThanInStillAir()
    {
        double wraps = Items.CloValue(Items.Make("hide_handwraps"));
        var cold = DeepCold(handsClo: wraps) with { AirTempF = -40 };
        int still = MinutesToFrostbite(BodyState.BaselineHuman(), cold with { WindLevel = 0 });
        int windy = MinutesToFrostbite(BodyState.BaselineHuman(), cold with { WindLevel = 1 });
        Assert.True(windy < still, $"windy {windy} min, still {still} min");
    }

    [Fact]
    public void WetHands_FrostbiteSoonerThanDry()
    {
        var milder = DeepCold() with { AirTempF = -5 };
        int dry = MinutesToFrostbite(BodyState.BaselineHuman(), milder);
        int wet = MinutesToFrostbite(BodyState.BaselineHuman(), milder, wetLevel: 0.8);
        Assert.True(wet < dry, $"wet {wet} min, dry {dry} min");
    }

    [Fact]
    public void ShortExposure_StaysInTheSkin_LongerReachesTheMuscle()
    {
        var brief = BodyState.BaselineHuman();
        Expose(brief, DeepCold(), 60);
        Assert.True(Depth(brief, "Left Arm", r => r.Skin) > 0);
        Assert.Equal(0, Depth(brief, "Left Arm", r => r.Muscle));

        var long_ = BodyState.BaselineHuman();
        Expose(long_, DeepCold(), 8 * 60);
        Assert.True(Depth(long_, "Left Arm", r => r.Muscle) > 0, "a long exposure goes on into the muscle");
        Assert.Equal(0, Depth(long_, "Left Arm", r => r.Bone));
    }

    [Fact]
    public void AboveFreezing_NoFrostbite_HoweverBare()
    {
        var b = BodyState.BaselineHuman();
        Expose(b, DeepCold() with { AirTempF = 40, WindLevel = 1 }, 6 * 60);
        Assert.All(b.Regions, r => Assert.DoesNotContain(r.Injuries, i => i.Kind == InjuryKind.Frostbite));
    }

    [Fact]
    public void AFrostbittenHand_LowersDexterity_ThroughItsInjury()
    {
        var b = BodyState.BaselineHuman();
        double before = Body.Dexterity(b);
        Expose(b, DeepCold(), 3 * 60);
        Assert.True(Body.Dexterity(b) < before, $"dexterity {Body.Dexterity(b):F3}, was {before:F3}");
        Assert.DoesNotContain(b.Effects, e => e.Kind is not (EffectKind.Wet or EffectKind.WellFed or EffectKind.Dirty or EffectKind.Stiff or EffectKind.NumbHands));
    }

    /// The table's 10 days, and the core no longer brings it: a body freezing to death has frostbite only where a bare hand or foot froze.
    [Fact]
    public void TheEffectIsGone_AndTheTableHoldsTheSpecsTime()
    {
        Assert.DoesNotContain("Frostbite", Enum.GetNames<EffectKind>());
        Assert.Equal(10, Content.Tables.InjuryHealing.HealDays[InjuryKind.Frostbite]);
        Assert.DoesNotContain(Content.Tables.Effects.Keys, k => k.ToString() == "Frostbite");
        // The saved fixture: SaveFixtureTests.TheFixture_HoldsOnlyEffectKindsThatExist.
    }

    [Fact]
    public void ACoreDeepInHypothermia_WithWarmHandsAndFeet_HasNoFrostbite()
    {
        var b = BodyState.BaselineHuman();
        var ctx = new SurvivalContext { AirTempF = 30, ActivityFactor = 1.0, HandsClo = 4, FeetClo = 4 };
        b.CoreTempF = TestKit.SevereHypothermiaThresholdF - 2;
        Body.Update(b, ctx, TestRng());
        Assert.All(b.Regions, r => Assert.Null(r.FrostbiteInjury));
    }

    [Fact]
    public void TheBodyScreen_SaysFrostbittenFingersAndToes()
    {
        var b = BodyState.BaselineHuman();
        Expose(b, DeepCold(feetClo: 0), 60);
        var lines = Names.Injuries(b).ToList();
        Assert.Contains(lines, l => l.StartsWith("frostbitten fingers on the left hand"));
        Assert.Contains(lines, l => l.StartsWith("frostbitten toes on the right foot"));
        Expose(b, DeepCold(feetClo: 0), 8 * 60);
        Assert.Contains(Names.Injuries(b), l => l.StartsWith("deeply frostbitten fingers on the left hand"));
    }

    /// Told once, when a hand's frostbite first breaks the skin, not each minute it deepens.
    [Fact]
    public void FrostbiteBreakingTheSkin_IsToldOnce_PerHandOrFoot()
    {
        var w = TestWorlds.Bare(17);
        var player = w.Agents[AgentId.Player];
        var events = new List<WorldEvent>();
        for (int m = 0; m < 3 * 60; m++)
        {
            player.Body.CoreTempF = Body.BaseCoreTempF;
            Body.Tick(w, player, DeepCold(), events);
        }
        var told = events.OfType<Frostbitten>().ToList();
        Assert.Equal(["Left Arm", "Right Arm"], told.Select(e => e.Region).Order());
        Assert.Equal(("The fingers of your left hand are frostbitten.", Tone.Bad),
            Narration.ForPlayer(w, told.Single(e => e.Region == "Left Arm")) is { } s ? (s.Text, s.Tone) : default);
    }

    /// The minute it breaks the skin is its Dealt minute, as a blow's is (#878); deepening after does not move it.
    [Fact]
    public void FrostbiteBreakingTheSkin_SetsItsDealtMinute()
    {
        var w = TestWorlds.Bare(17);
        var player = w.Agents[AgentId.Player];
        var events = new List<WorldEvent>();
        for (int m = 0; m < 3 * 60; m++, w.Minute++)
        {
            player.Body.CoreTempF = Body.BaseCoreTempF;
            Body.Tick(w, player, DeepCold(), events);
        }
        var told = events.OfType<Frostbitten>().Single(e => e.Region == "Left Arm");
        Assert.Equal(told.Minute, TestKit.RegionOf(player.Body, "Left Arm").FrostbiteInjury!.Dealt);
    }

    /// Up to the muscle, then back in the warm: a normal day's life heals it whole, leaving no injury and no effect,
    /// in its depth's share of the table's days (InjuryHealingTests: a normal day heals in the table's time, ±15%).
    [Fact]
    public void Frostbite_HealsFully_InItsTime()
    {
        var b = BodyState.BaselineHuman();
        Expose(b, DeepCold(), 8 * 60);
        Assert.True(Depth(b, "Left Arm", r => r.Muscle) > 0);
        double expectDays = Depth(b, "Left Arm", r => r.Skin) * Content.Tables.InjuryHealing.HealDays[InjuryKind.Frostbite];
        int healedMinute = 0;
        var rng = TestRng();
        var awake = new SurvivalContext { AirTempF = 70, ActivityFactor = 1.0 };
        var asleep = new SurvivalContext { AirTempF = 70, ActivityFactor = 0.5, IsSleeping = true, BeddingQualityPct = Shelters.Beddings[Body.NormalDayBedding].QualityPct };
        b.SleepDebtMinutes = 0;
        int days = (int)Math.Ceiling(Content.Tables.InjuryHealing.HealDays[InjuryKind.Frostbite] * 1.15);
        for (int m = 0; m < days * 24 * 60 && b.Regions.Any(r => r.Injuries.Count > 0); m++)
        {
            b.CaloriesKcal = Body.CaloriesCapacityKcal(b);
            b.HydrationMl = Body.MaxHydrationMlOf(b);
            Body.Update(b, (m + 8 * 60) % (24 * 60) < 16 * 60 ? awake : asleep, rng);
            // Open frostbite can fester like any open wound (Infection); this checks the healing alone, so it is kept clean.
            foreach (var r in b.Regions) foreach (var i in r.Injuries) i.InfectionLevel = 0;
            healedMinute = m + 1;
        }
        Assert.All(b.Regions, r => Assert.Empty(r.Injuries));
        Assert.InRange(healedMinute / 1440.0 * SlowClock.Factor, expectDays * 0.85 - SlowClock.Factor, expectDays * 1.15 + SlowClock.Factor); // a night's slack, on the slow clock
        Assert.True(Body.IsMended(b));
        Assert.DoesNotContain(b.Effects, e => e.Kind is not (EffectKind.Wet or EffectKind.WellFed or EffectKind.Dirty or EffectKind.Stiff));
    }
}
