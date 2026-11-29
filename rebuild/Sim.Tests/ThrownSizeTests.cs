namespace Survival.Tests;

/// A throw finds its target by the target's size: its cross-section, mass to the power two-thirds,
/// against a person's. Small game is small by its mass, not a flag.
public class ThrownSizeTests
{
    static readonly double PersonKg = SpeciesTable.Of(Species.Human).WeightKg;

    [Fact]
    public void AtAPersonsMass_TheThrowIsUnchanged()
    {
        Assert.Equal(1, Combat.TargetSizeFactor(PersonKg), 12);
        Assert.Equal(0.595, Combat.ThrownAccuracy(3, 20, 0.70, PersonKg), 12);
        Assert.Equal(1, Combat.TargetSizeFactor(BodyState.BaselineHuman().WeightKg), 12);
    }

    [Fact]
    public void TheChance_RisesWithMass_Continuously()
    {
        double last = 0;
        for (double kg = 0.5; kg <= 6000; kg *= 1.05)
        {
            double factor = Combat.TargetSizeFactor(kg);
            Assert.Equal(Math.Pow(kg / PersonKg, 2.0 / 3), factor, 12);
            Assert.True(factor > last, $"{kg} kg: {factor} after {last}");
            Assert.True(factor / last < 1.04 || last == 0, $"{kg} kg jumps from {last} to {factor}");
            last = factor;
        }
    }

    /// The same 8 m throw of a spear at average members: the hare is the hardest to hit, the mammoth the easiest,
    /// and the readout's size term is the one the throw rolls against.
    [Fact]
    public void AHareAWolfAndAMammoth_AtTheSameRange()
    {
        double Chance(Species s, out Odds odds)
        {
            var (w, e) = PlayerVs(s, 8);
            var me = Combat.UnitOf(e, AgentId.Player);
            var target = e.Units.First(u => u.Team == 1);
            var t = Items.Def(me.Weapon!).Weapon!.Thrown!;
            odds = Combat.ThrownOdds(8, t.RangeM, t.Accuracy, Combat.BodyOf(w, target).WeightKg);
            Assert.Equal(SpeciesTable.Of(s).WeightKg, Combat.BodyOf(w, target).WeightKg, 6);
            return Combat.ThrowChance(w, me, target, me.Weapon!);
        }
        double hare = Chance(Species.Hare, out var hareOdds), wolf = Chance(Species.Wolf, out var wolfOdds),
            mammoth = Chance(Species.Mammoth, out var mammothOdds);
        Assert.Equal(hareOdds.TotalPct, hare, 12);
        Assert.Equal(wolfOdds.TotalPct, wolf, 12);
        Assert.Equal(mammothOdds.TotalPct, mammoth, 12);
        Assert.True(hare < wolf && wolf < mammoth, $"hare {hare}, wolf {wolf}, mammoth {mammoth}");
        Assert.Equal(Combat.TargetSizeFactor(3), hareOdds.Terms.Single(x => x.Factor == "Target size").Value, 12);
        Assert.Equal(Combat.TargetSizeFactor(45), wolfOdds.Terms.Single(x => x.Factor == "Target size").Value, 12);
        Assert.True(Combat.TargetSizeFactor(3) < 0.66 * Combat.TargetSizeFactor(6), "a hare is much harder to hit than a fox");
    }

    [Theory]
    [InlineData(Species.Hare, true)]
    [InlineData(Species.Fox, true)]
    [InlineData(Species.Raven, true)]
    [InlineData(Species.Wolf, false)]
    [InlineData(Species.Mammoth, false)]
    public void SmallGame_IsEverywhere_ByItsMass(Species species, bool everywhere)
    {
        var w = TestWorlds.Bare(1);
        Assert.Equal(everywhere, SpeciesTable.Of(species).WeightKg < SpeciesStats.SmallGameKg);
        Assert.Equal(everywhere, Clues.RangesNear(w, w.Agent(AgentId.Player).Tile, species));
    }

    static (World W, Encounter E) PlayerVs(Species species, int distanceM)
    {
        var (w, t) = CombatTests.Field(TestWorlds.Bare(1));
        var herd = CombatTests.Herd(w, species, 1, t);
        CombatTests.Normalize(w, herd);
        var spear = Items.Make("wooden_spear");
        Items.Pack(w, AgentId.Player).Gear.Add(spear);
        var e = Combat.Create(w, [new Fighter(AgentId.Player) { Weapon = spear }], [new Fighter(herd)], t, distanceM,
            Awareness.Engaged, Awareness.Engaged);
        return (w, e);
    }
}
