namespace Survival.Tests;

/// #344: each injury heals at its kind's pace (injuries.json), all of a body's injuries at once, in calendar
/// days for a body living a normal day (Body.NormalDayHealingHours).
public class InjuryHealingTests
{
    static BodyState Person() => BodyState.BaselineHuman();
    static InjuryHealing Table => Content.Tables.InjuryHealing;

    static SurvivalContext Awake() => new() { AirTempF = 70, ActivityFactor = 1.0 };
    static SurvivalContext Asleep(BeddingKind bed = Body.NormalDayBedding) =>
        new() { AirTempF = 70, ActivityFactor = 0.5, IsSleeping = true, BeddingQualityPct = Shelters.Beddings[bed].QualityPct };

    /// An injury of the kind that took depth from each tissue named.
    static Injury Wound(BodyState b, string region, InjuryKind kind, params (Func<Region, Tissue> Tissue, double Depth)[] took)
    {
        var r = TestKit.RegionOf(b, region);
        var injury = new Injury { Kind = kind, Site = kind == InjuryKind.Internal ? null : InjurySite.Whole };
        foreach (var (tissue, depth) in took) r.Record(injury, tissue(r), depth);
        return injury;
    }

    /// The pace test is of healing alone: an open wound left unwashed for days would fester and stop (Infection), so each minute clears it.
    static void Cleansed(BodyState b)
    {
        foreach (var r in b.Regions)
            foreach (var i in r.Injuries.ToList()) if (i.InfectionLevel > 0) r.Dress(i, i.BleedingLevel, i.Dressed, infectionLevel: 0);
    }

    /// The real days a game day stands for: a year's 365 played in 120.
    const double SlowDays = 365 / 120.0;

    static bool IsOn(BodyState b, Injury injury) => b.Regions.Any(r => r.Injuries.Contains(injury));

    /// Fed, watered, warm: awake for the waking hours, then asleep in a bed, stores topped up each minute.
    /// It starts hoursAwake into the waking day: hurt in the middle of one, as a fight would leave it, since
    /// nearly all healing comes in the night and a short heal's days hang on when the first one falls.
    /// done is asked after each minute; the run ends once it says so.
    static void LiveDays(BodyState b, double days, Func<int, bool>? done = null, double sleepHours = 8,
        BeddingKind bed = Body.NormalDayBedding, Action<BodyState>? stores = null, int hoursAwake = 8)
    {
        var rng = Rng.ForSystem(1, "injury-healing");
        var awake = Awake();
        var asleep = Asleep(bed);
        for (int m = 0; m < days * 24 * 60; m++)
        {
            b.CaloriesKcal = Body.CaloriesCapacityKcal(b);
            b.HydrationMl = Body.MaxHydrationMlOf(b);
            stores?.Invoke(b);
            Body.Update(b, (m + hoursAwake * 60) % (24 * 60) < (24 - sleepHours) * 60 ? awake : asleep, rng);
            if (done?.Invoke(m + 1) == true) return;
        }
    }

    [Fact]
    public void TheTable_HoldsTheSpecsTimes()
    {
        Assert.InRange(Table.HealDays[InjuryKind.Bruise], 3, 4);
        Assert.Equal(6, Table.HealDays[InjuryKind.Cut]);
        Assert.Equal(6, Table.HealDays[InjuryKind.Burn]);
        Assert.InRange(Table.HealDays[InjuryKind.Fracture], 14, 21);
        foreach (var kind in new[] { InjuryKind.Cut, InjuryKind.Puncture })
            Assert.InRange(Table.DaysFor(kind, TissueKind.Skin), 2, 3); // a shallow one: through the skin alone
        Assert.Equal(Table.HealDays[InjuryKind.Burn], Table.DaysFor(InjuryKind.Burn, TissueKind.Skin));
    }

    /// Every kind at once on one body, each full depth. Internal harm on its own body, to a kidney,
    /// which slows nothing (a hurt gut slows all healing), short of destroying it: a destroyed organ never heals.
    [Fact]
    public void ANormalDay_HealsEachKindsFullDepthInjury_InItsTableDaysOnTheSlowClock()
    {
        var b = Person();
        var wounds = new (Injury Injury, double Days)[]
        {
            (Wound(b, "Left Arm", InjuryKind.Cut, (r => r.Skin, 1), (r => r.Muscle, 1)), Table.HealDays[InjuryKind.Cut]),
            (Wound(b, "Right Arm", InjuryKind.Puncture, (r => r.Skin, 1), (r => r.Muscle, 1)), Table.HealDays[InjuryKind.Puncture]),
            (Wound(b, "Right Leg", InjuryKind.Bruise, (r => r.Skin, 1), (r => r.Muscle, 1)), Table.HealDays[InjuryKind.Bruise]),
            (Wound(b, "Left Leg", InjuryKind.Fracture, (r => r.Skin, 1), (r => r.Muscle, 1), (r => r.Bone, 1)), Table.HealDays[InjuryKind.Fracture]),
            (Wound(b, "Head", InjuryKind.Burn, (r => r.Skin, 1)), Table.HealDays[InjuryKind.Burn]),
            (Wound(b, "Chest", InjuryKind.Cut, (r => r.Skin, 1)), Table.DaysFor(InjuryKind.Cut, TissueKind.Skin)),
        };
        var healedDay = new double?[wounds.Length];
        LiveDays(b, 25, m =>
        {
            for (int i = 0; i < wounds.Length; i++)
                if (healedDay[i] == null && !IsOn(b, wounds[i].Injury)) healedDay[i] = m / (24.0 * 60);
            return healedDay.All(d => d != null);
        }, stores: Cleansed);
        Assert.True(Body.IsAlive(b));
        for (int i = 0; i < wounds.Length; i++)
        {
            Assert.True(healedDay[i] != null, $"{wounds[i].Injury.Kind} never healed");
            // Healing comes mostly at night, so a heal of a few game days lands within a night of its table days.
            Assert.True(Math.Abs(healedDay[i]!.Value * SlowDays - wounds[i].Days) <= SlowDays, $"{wounds[i].Injury.Kind}: {healedDay[i]} days, table {wounds[i].Days}; all {string.Join(", ", healedDay)}");
        }

        var sick = Person();
        var harm = Wound(sick, "Abdomen", InjuryKind.Internal, (r => r.Organs.Single(o => o.Name == "Left Kidney"), 0.95));
        int healedMinute = 0;
        LiveDays(sick, 10, m => !IsOn(sick, harm) && (healedMinute = m) > 0);
        Assert.InRange(healedMinute / (24.0 * 60) * SlowDays / (0.95 * Table.HealDays[InjuryKind.Internal]), 0.85, 1.15);
    }

    [Fact]
    public void AShallowInjury_HealsFasterThanADeepOneOfTheSameKind()
    {
        foreach (var kind in new[] { InjuryKind.Cut, InjuryKind.Puncture })
        {
            var b = Person();
            var shallow = Wound(b, "Left Arm", kind, (r => r.Skin, 0.5));
            var deep = Wound(b, "Right Arm", kind, (r => r.Skin, 0.5), (r => r.Muscle, 0.5));
            while (IsOn(b, shallow)) Body.Heal(b, 0.01);
            Assert.True(IsOn(b, deep), $"a {kind} past the skin healed with one through the skin alone");
        }
        foreach (var kind in Enum.GetValues<InjuryKind>())
        {
            var half = Person();
            var halfDeep = Wound(half, "Right Arm", kind, (r => r.Muscle, 0.25));
            var fullDeep = Wound(half, "Left Arm", kind, (r => r.Muscle, 0.5));
            while (IsOn(half, halfDeep)) Body.Heal(half, 0.01);
            Assert.True(IsOn(half, fullDeep), $"a {kind} twice as deep healed as soon");
        }
    }

    [Fact]
    public void TwoInjuries_HealAtTheSameTime_ABadOneDoesNotHoldAScratchOpen()
    {
        var b = Person();
        var fracture = Wound(b, "Left Leg", InjuryKind.Fracture, (r => r.Skin, 1), (r => r.Muscle, 1), (r => r.Bone, 1));
        var scratch = Wound(b, "Left Arm", InjuryKind.Cut, (r => r.Skin, 0.05));
        var sameRegion = Wound(b, "Left Leg", InjuryKind.Cut, (r => r.Skin, 0.02));
        double bone = TestKit.RegionOf(b, "Left Leg").Bone.Condition;
        Body.Heal(b, 0.5); // half a normal day
        Assert.False(IsOn(b, scratch));
        Assert.False(IsOn(b, sameRegion));
        Assert.True(IsOn(b, fracture));
        Assert.Equal(bone + 0.5 / Table.HealDays[InjuryKind.Fracture], TestKit.RegionOf(b, "Left Leg").Bone.Condition, 9);
    }

    /// Healed in a day by each way of living it, read off one deep cut that a day does not close.
    static double HealedInADay(double sleepHours = 8, BeddingKind bed = Body.NormalDayBedding, Action<BodyState>? stores = null)
    {
        var b = Person();
        Wound(b, "Left Arm", InjuryKind.Cut, (r => r.Muscle, 1));
        LiveDays(b, 1, sleepHours: sleepHours, bed: bed, stores: stores, hoursAwake: 0);
        return TestKit.RegionOf(b, "Left Arm").Muscle.Condition;
    }

    [Fact]
    public void SleepingLonger_OrInABetterBed_HealsFaster_AndHungerSlower()
    {
        double normal = HealedInADay();
        Assert.Equal(SlowDays / Table.HealDays[InjuryKind.Cut], normal, 0.15 * SlowDays / Table.HealDays[InjuryKind.Cut]);
        Assert.True(HealedInADay(sleepHours: 10) > normal, "a longer sleep");
        Assert.True(HealedInADay(bed: BeddingKind.Camp) > normal, "a better bed");
        Assert.True(HealedInADay(bed: BeddingKind.Makeshift) < normal, "a worse bed");
        Assert.True(HealedInADay(stores: b => Deprive.Hungry(b, 0.6)) < normal, "hungry");
    }

    /// Bone's toughness no longer slows it: a fracture heals in its kind's days, like any other injury.
    [Fact]
    public void AFracturedLeg_KeepsSpeedBelowAFreshBodysUntilItHeals()
    {
        double fresh = Body.Speed(Person());
        var b = Person();
        var fracture = Wound(b, "Left Leg", InjuryKind.Fracture, (r => r.Bone, 0.5));
        int healedMinute = 0;
        LiveDays(b, 12, m =>
        {
            if (!IsOn(b, fracture)) { healedMinute = m; return true; }
            if (m % 60 == 0) Assert.True(Body.Speed(b) < fresh, $"full speed at minute {m} with the fracture still on");
            return false;
        });
        Assert.InRange(healedMinute / (24.0 * 60) * SlowDays, 0.85 * 0.5 * Table.HealDays[InjuryKind.Fracture], 1.15 * 0.5 * Table.HealDays[InjuryKind.Fracture]);
        Effects.Set(b, EffectKind.Stiff, 0); // the night's, not the fracture's
        Assert.Equal(fresh, Body.Speed(b), 9);
    }
}
