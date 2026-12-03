namespace Survival.Tests;

/// Every hit leaves an injury (GLOSSARY, Injury), and a tissue's condition is read from the injuries on it.
public class InjuryTests
{
    static BodyState Person() => BodyState.Create(BodyKind.Human, 68, 0.12, 0.38);
    static Region RegionOf(BodyState b, string name) => b.Regions.Single(r => r.Name == name);
    static Rng TestRng(int seed = 1) => Rng.ForSystem(seed, "injury");

    [Fact]
    public void ASharpHit_LeavesAnOpenCut()
    {
        var b = Person();
        Body.Damage(b, new DamageInfo(0.8, DamageType.Sharp, BodyTarget.LeftArm), TestRng());
        var cut = Assert.Single(RegionOf(b, "Left Arm").Injuries);
        Assert.Equal(InjuryKind.Cut, cut.Kind);
        Assert.True(cut.IsOpen);
        Assert.Contains(cut.Site, new InjurySite?[] { InjurySite.Hand, InjurySite.Forearm, InjurySite.UpperArm });
    }

    [Fact]
    public void ABluntHitThatDamagesBone_LeavesAFracture()
    {
        var b = Person();
        Body.Damage(b, new DamageInfo(3, DamageType.Blunt, BodyTarget.LeftLeg), TestRng());
        var leg = RegionOf(b, "Left Leg");
        Assert.True(leg.Bone.Condition < 1);
        var fracture = Assert.Single(leg.Injuries);
        Assert.Equal(InjuryKind.Fracture, fracture.Kind);
        Assert.False(fracture.IsOpen);
    }

    [Fact]
    public void ABluntHitToSkinAndMuscle_LeavesABruise_ThatIsNotOpen()
    {
        var b = Person();
        Body.Damage(b, new DamageInfo(0.5, DamageType.Blunt, BodyTarget.LeftLeg), TestRng());
        var leg = RegionOf(b, "Left Leg");
        Assert.True(leg.Muscle.Condition < 1);
        Assert.Equal(1, leg.Bone.Condition);
        var bruise = Assert.Single(leg.Injuries);
        Assert.Equal(InjuryKind.Bruise, bruise.Kind);
        Assert.False(bruise.IsOpen);
    }

    [Fact]
    public void StarvationsHarm_IsInternal_WithNoSite_AndNeverOpen_OneInjuryHoweverManyMinutes()
    {
        var b = Person();
        var rng = TestRng();
        for (int m = 0; m < 60; m++) Body.Damage(b, new DamageInfo(0.002, DamageType.Internal, BodyTarget.Heart), rng);
        var chest = RegionOf(b, "Chest");
        var harm = Assert.Single(chest.Injuries);
        Assert.Equal(InjuryKind.Internal, harm.Kind);
        Assert.Null(harm.Site);
        Assert.False(harm.IsOpen);
        Assert.Equal(1 - 0.12, chest.Organs.Single(o => o.Name == "Heart").Condition, 9);
    }

    [Fact]
    public void TwoHitsOnOneArm_LeaveTwoInjuries()
    {
        var b = Person();
        var rng = TestRng();
        Body.Damage(b, new DamageInfo(0.6, DamageType.Sharp, BodyTarget.RightArm), rng);
        Body.Damage(b, new DamageInfo(0.6, DamageType.Blunt, BodyTarget.RightArm), rng);
        var arm = RegionOf(b, "Right Arm");
        Assert.Equal(2, arm.Injuries.Count);
        // The condition is one minus the damage of both.
        Assert.Equal(1 - arm.Injuries.Sum(i => i.Damage.GetValueOrDefault("Skin")), arm.Skin.Condition, 12);
    }

    /// Healed and clotted: an injury that still bleeds stays (BleedingTests).
    [Fact]
    public void ABodyHealedToFull_HasNoInjuriesLeft()
    {
        var b = Person();
        var rng = TestRng();
        Body.Damage(b, new DamageInfo(1.2, DamageType.Sharp, BodyTarget.LeftArm), rng);
        Body.Damage(b, new DamageInfo(2.5, DamageType.Blunt, BodyTarget.RightLeg), rng);
        Body.Damage(b, new DamageInfo(0.05, DamageType.Internal, BodyTarget.Liver), rng);
        for (int m = 0; m < 100_000 && b.Regions.Any(r => r.Injuries.Count > 0); m++) { Body.Heal(b, 0.01); Bleeding.Clot(b, 1); }
        Assert.All(b.Regions, r => Assert.Empty(r.Injuries));
        Assert.All(b.Regions.SelectMany(r => r.Layers.Concat(r.Organs)), t => Assert.Equal(1, t.Condition));
    }

    [Fact]
    public void ADestroyedOrgan_StaysDestroyed_ThroughHealingAndMending()
    {
        var b = Person();
        var eye = b.Regions.SelectMany(r => r.Organs).Single(o => o.Name == "Left Eye");
        Body.Damage(b, new DamageInfo(2, DamageType.Internal, BodyTarget.LeftEye), TestRng());
        Assert.Equal(0, eye.Condition);
        for (int m = 0; m < 2000; m++) { Body.Heal(b, 0.05); Body.Heal(b, 0.05, SpeciesTable.Of(Species.Wolf).Healing); }
        Assert.Equal(0, eye.Condition);
        Assert.Single(RegionOf(b, "Head").Injuries);
    }

    [Fact]
    public void AWoundedAnimal_HealsAtItsSpeciesPace_TheFlatPaceItMendedAtBefore()
    {
        var healing = SpeciesTable.Of(Species.Wolf).Healing;
        var wolf = BodyState.Create(BodyKind.Quadruped, 40, 0.1, 0.4);
        var leg = wolf.Regions.Single(r => r.Name == "Front Left Leg");
        Body.SetCondition(wolf, leg.Muscle, 0.5);
        for (int m = 0; m < 1000; m++) Body.Heal(wolf, 1.0 / 1440, healing);
        Assert.Equal(0.5 + 1000 * 0.0002, leg.Muscle.Condition, 6);
        for (int m = 0; m < 1000; m++) Body.Heal(wolf, 1.0 / 1440, healing);
        Assert.Equal(0.5 + 2000 * 0.0002, leg.Muscle.Condition, 6);
        for (int m = 0; m < 505; m++) Body.Heal(wolf, 1.0 / 1440, healing);
        Assert.Equal(1, leg.Muscle.Condition);
        Assert.Empty(leg.Injuries);
    }

    [Fact]
    public void ASavedAndLoadedBody_HasTheSameInjuriesAndConditions_AndTheSaveHoldsNoCondition()
    {
        var w = SaveFixtureTests.SampleWorld();
        var body = w.Agent(AgentId.Player).Body;
        var rng = TestRng();
        Body.Damage(body, new DamageInfo(1.2, DamageType.Sharp, BodyTarget.LeftArm), rng);
        Body.Damage(body, new DamageInfo(2.5, DamageType.Blunt, BodyTarget.LeftArm), rng);
        Body.Damage(body, new DamageInfo(0.05, DamageType.Internal, BodyTarget.Liver), rng);

        string json = Save.ToJson(w);
        Assert.DoesNotContain("\"Condition\"", json);
        var loaded = TestWorlds.Load(json, w.GeneratedMap).Agent(AgentId.Player).Body;

        foreach (var (before, after) in body.Regions.Zip(loaded.Regions))
        {
            Assert.Equal(before.Injuries.Select(i => (i.Kind, i.Site, string.Join(",", i.Damage))),
                after.Injuries.Select(i => (i.Kind, i.Site, string.Join(",", i.Damage))));
            Assert.Equal(before.Layers.Concat(before.Organs).Select(t => t.Condition), after.Layers.Concat(after.Organs).Select(t => t.Condition));
        }
        Assert.Equal(json, Save.ToJson(TestWorlds.Load(json, w.GeneratedMap)));
    }

    [Theory]
    [InlineData(InjuryKind.Cut, InjurySite.Forearm, "Left Arm", true, "a deep cut on the left forearm")]
    [InlineData(InjuryKind.Cut, InjurySite.Hand, "Right Arm", false, "a shallow cut on the right hand")]
    [InlineData(InjuryKind.Puncture, InjurySite.Whole, "Chest", true, "a deep puncture on the chest")]
    [InlineData(InjuryKind.Bruise, InjurySite.Thigh, "Left Leg", false, "a bruise on the left thigh")]
    [InlineData(InjuryKind.Fracture, InjurySite.UpperArm, "Left Arm", true, "a fracture of the left upper arm")]
    public void TheBodyScreen_NamesAnInjuryByKindAndSite(InjuryKind kind, InjurySite site, string region, bool deep, string expected)
    {
        var damage = new Dictionary<string, double> { ["Skin"] = 0.3 };
        if (deep) damage["Muscle"] = 0.2;
        var injury = new Injury { Kind = kind, Site = site, Damage = damage };
        Assert.Equal(expected, Names.Injury(RegionOf(Person(), region), injury));
    }

    [Fact]
    public void InternalHarm_IsNamedByWhatItHurt()
    {
        var b = Person();
        Body.Damage(b, new DamageInfo(0.05, DamageType.Internal, BodyTarget.Liver), TestRng());
        var abdomen = RegionOf(b, "Abdomen");
        Assert.Equal("harm to the liver", Names.Injury(abdomen, abdomen.Injuries.Single()));
    }
}
