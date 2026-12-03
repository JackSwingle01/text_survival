namespace Survival.Tests;

/// Each injury bleeds and clots on its own, and the body bleeds their sum (GLOSSARY, Bleeding; #345).
public class BleedingTests
{
    static BodyState Person() => BodyState.Create(BodyKind.Human, 68, 0.12, 0.38);
    static Region RegionOf(BodyState b, string name) => b.Regions.Single(r => r.Name == name);
    static Rng TestRng(int seed = 1) => Rng.ForSystem(seed, "bleeding");
    static World Camp(out TileId camp)
    {
        var w = TestWorlds.Bare(17);
        camp = Map.Of(w).Camp;
        return w;
    }

    /// The code before #345, transcribed: one Bleeding row, wounds added into it and capped at 1, fading 0.1 an hour,
    /// 3000 ml an hour at full severity scaled by weight to the 0.75; each minute it fades, then bleeds.
    sealed class TodaysBleeding(BodyState body)
    {
        public double Severity, BloodPct = body.BloodPct;
        public void Wound(double severity) => Severity = Math.Min(Severity + severity, 1);
        public double MlPerHour(double severity) => 3000 * severity * Math.Pow(body.WeightKg / Body.BaselineWeightKg, 0.75);
        public void Minute()
        {
            Severity = Math.Max(0, Severity - 0.1 / 60);
            BloodPct = Math.Max(0, BloodPct - MlPerHour(Severity) / 60 / Body.BloodVolumeMl(body));
        }
    }

    public static TheoryData<double, DamageType, BodyTarget> Blows => new()
    {
        { 0.05, DamageType.Sharp, BodyTarget.LeftArm },   // a scratch bleeds however small
        { 0.4, DamageType.Sharp, BodyTarget.LeftArm },
        { 1.5, DamageType.Pierce, BodyTarget.Chest },     // into the organs
        { 0.6, DamageType.Pierce, BodyTarget.Abdomen },
        { 3, DamageType.Blunt, BodyTarget.LeftLeg },      // a club that breaks bone
        { 2.5, DamageType.Blunt, BodyTarget.Head },
        { 9, DamageType.Sharp, BodyTarget.LeftArm },      // a severed arm: a full bleed
    };

    [Theory]
    [MemberData(nameof(Blows))]
    public void TheBloodLostAfterABlow_IsTodays(double amount, DamageType type, BodyTarget target)
    {
        var body = Person();
        var hit = Body.Damage(body, new DamageInfo(amount, type, target), TestRng());
        Assert.True(hit.BleedingLevel > 0, "every blow in the table bleeds");
        var today = new TodaysBleeding(body);
        today.Wound(hit.BleedingLevel);
        Assert.Equal(today.Severity / 0.1, Bleeding.HoursUntilStops(body), 12);

        var rng = TestRng(2);
        for (int m = 1; m <= 12 * 60 && Body.IsAlive(body); m++)
        {
            Body.TickWounds(body, rng);
            today.Minute();
            Assert.Equal(today.Severity, Bleeding.Level(body), 12);
            Assert.Equal(today.BloodPct, body.BloodPct, 12);
        }
    }

    /// Blows whose bleeds do not overlap: each starts after the last has clotted, as today's one row did.
    [Fact]
    public void BlowsThatBleedInTurn_LoseTodaysBlood()
    {
        var body = Person();
        var today = new TodaysBleeding(body);
        var rng = TestRng(3);
        foreach (var (amount, type, target) in new[] { (0.4, DamageType.Sharp, BodyTarget.LeftArm), (3.0, DamageType.Blunt, BodyTarget.RightLeg), (0.6, DamageType.Pierce, BodyTarget.Abdomen) })
        {
            today.Wound(Body.Damage(body, new DamageInfo(amount, type, target), rng).BleedingLevel);
            while (Bleeding.IsBleeding(body))
            {
                Body.TickWounds(body, rng);
                today.Minute();
            }
            Assert.Equal(0, today.Severity, 12);
            Assert.Equal(today.BloodPct, body.BloodPct, 12);
        }
    }

    [Fact]
    public void TwoBleedingInjuries_BleedMoreThanEitherAlone_AndEachClotsOnItsOwn()
    {
        var both = Person();
        var rng = TestRng();
        var small = Body.Damage(both, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.LeftArm), rng).BleedingLevel;
        var big = Body.Damage(both, new DamageInfo(1.5, DamageType.Pierce, BodyTarget.Chest), rng).BleedingLevel;
        Assert.True(small < big && small + big < 1);
        var cut = Assert.Single(RegionOf(both, "Left Arm").Injuries);
        var stab = Assert.Single(RegionOf(both, "Chest").Injuries);

        var one = Person();
        Bleeding.Add(one, big);
        Assert.True(Bleeding.MlPerHour(both) > Bleeding.MlPerHour(one));
        Assert.Equal(small + big, Bleeding.Level(both), 12);

        int minutes = (int)Math.Ceiling(small / 0.1 * 60);
        for (int m = 0; m < minutes; m++) Body.TickWounds(both, rng);
        Assert.Equal(0, cut.BleedingLevel);
        Assert.Equal(big - minutes * 0.1 / 60, stab.BleedingLevel, 12);
        Assert.True(Bleeding.IsBleeding(both));
        Assert.Equal(big / 0.1 - minutes / 60.0, Bleeding.HoursUntilStops(both), 9);
    }

    /// Today's cap holds on the sum: two full bleeds are one, and it lasts as long as the longest of them.
    [Fact]
    public void TheBodysBleeding_IsCappedAtAFullBleed()
    {
        var body = Person();
        Bleeding.Add(body, 0.7);
        Bleeding.Add(body, 0.6);
        Assert.Equal(1, Bleeding.Level(body));
        Assert.Equal(7, Bleeding.HoursUntilStops(body), 12);
        Assert.Equal(Bleeding.MlPerHour(body), Bleeding.MlPerHourIn(body, 0.5), 9); // 0.65 + 0.55 is still over the cap
        Assert.Equal(0.4 + 0.3, Bleeding.MlPerHourIn(body, 3) / Bleeding.MlPerHour(body), 9);
    }

    [Fact]
    public void AClubThatBreaksBone_LeavesAClosedInjuryThatBleedsInside()
    {
        var body = Person();
        Body.Damage(body, new DamageInfo(3, DamageType.Blunt, BodyTarget.LeftLeg), TestRng());
        var leg = RegionOf(body, "Left Leg");
        var fracture = Assert.Single(leg.Injuries);
        Assert.Equal(InjuryKind.Fracture, fracture.Kind);
        Assert.False(fracture.IsOpen);
        Assert.True(fracture.BleedingLevel > 0);
        Assert.EndsWith(", bleeding inside", Names.Injury(leg, fracture));
    }

    [Fact]
    public void ABruiseToSkinAndMuscle_DoesNotBleed_ACutBleedsOutside()
    {
        var body = Person();
        var rng = TestRng();
        Body.Damage(body, new DamageInfo(0.5, DamageType.Blunt, BodyTarget.LeftLeg), rng);
        Body.Damage(body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.RightArm), rng);
        Assert.Equal(0, Assert.Single(RegionOf(body, "Left Leg").Injuries).BleedingLevel);
        var arm = RegionOf(body, "Right Arm");
        Assert.EndsWith(", bleeding", Names.Injury(arm, Assert.Single(arm.Injuries)));
        Assert.DoesNotContain(Names.Injuries(body), line => line.Contains("bruise") && line.Contains("bleeding"));
    }

    /// Healing never stopped a bleed: an injury mended while it still bleeds stays until it clots.
    [Fact]
    public void AnInjuryHealedWhileItBleeds_StaysUntilItClots()
    {
        var body = Person();
        Body.Damage(body, new DamageInfo(0.05, DamageType.Sharp, BodyTarget.LeftArm), TestRng());
        var arm = RegionOf(body, "Left Arm");
        Body.Heal(body, 1);
        var cut = Assert.Single(arm.Injuries);
        Assert.Empty(cut.Damage);
        Assert.True(Bleeding.IsBleeding(body));
        var rng = TestRng(2);
        while (Bleeding.IsBleeding(body)) Body.TickWounds(body, rng);
        Assert.Empty(arm.Injuries);
    }

    [Fact]
    public void ThereIsNoBleedingEffect_AndASaveHoldsBleedingOnItsInjuries()
    {
        Assert.DoesNotContain("Bleeding", Enum.GetNames<EffectKind>());
        var w = SaveFixtureTests.SampleWorld();
        var body = w.Agent(AgentId.Player).Body;
        Body.Damage(body, new DamageInfo(0.4, DamageType.Sharp, BodyTarget.RightArm), TestRng());
        string json = Save.ToJson(w);
        var loaded = TestWorlds.Load(json, w.GeneratedMap).Agent(AgentId.Player).Body;
        Assert.Equal(body.Regions.SelectMany(r => r.Injuries.Select(i => i.BleedingLevel)),
            loaded.Regions.SelectMany(r => r.Injuries.Select(i => i.BleedingLevel)));
        Assert.Equal(Bleeding.Level(body), Bleeding.Level(loaded));
        Assert.True(Bleeding.IsBleeding(loaded));
    }

    [Fact]
    public void BleedingStartsAndStops_AreTold()
    {
        var w = Camp(out var camp);
        Assert.Equal(("You are bleeding.", Tone.Bad), Narration.ForPlayer(w, new BleedingStarted(0, AgentId.Player, camp)) is { } s ? (s.Text, s.Tone) : default);
        Assert.Equal(("You are no longer bleeding.", Tone.Good), Narration.ForPlayer(w, new BleedingStopped(0, AgentId.Player, camp)) is { } e ? (e.Text, e.Tone) : default);
    }

    [Fact]
    public void ASteppedBleed_EmitsOneStartAndOneStop()
    {
        var w = Camp(out _);
        Bleeding.Add(w.Agent(AgentId.Player).Body, 0.05);
        var events = Sim.Advance(w, 60).ToList();
        Assert.Single(events.OfType<BleedingStopped>(), e => e.Who == AgentId.Player);
        Assert.DoesNotContain(events, e => e is BleedingStarted);
    }
}
