using CsCheck;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// IsWhole skips a region with no injuries and IsAlive reads the named death; whatever wounds and healing a living body
/// has been through, each reads what its full walk over the tissue reads.
public class BodyRecordTests
{
    enum Op { Hit, Heal, Clot, Bleed, SetCondition }

    static readonly DamageType[] Hits = [DamageType.Blunt, DamageType.Sharp, DamageType.Pierce, DamageType.Burn, DamageType.Internal];
    static readonly BodyTarget[] Targets = Enum.GetValues<BodyTarget>().Where(t => t != BodyTarget.Blood).ToArray();
    /// Internal harm needs an organ to take it: these every body has.
    static readonly BodyTarget[] Organs = [BodyTarget.Heart, BodyTarget.Brain, BodyTarget.Lungs, BodyTarget.Liver, BodyTarget.Stomach];

    static readonly Gen<(Op Op, int Pick, int Target, double Amount)> Step = Gen.Select(
        Gen.Enum<Op>(), Gen.Int[0, Hits.Length - 1], Gen.Int[0, Targets.Length - 1], Gen.Double[0, 2]);

    static readonly Gen<(bool Quadruped, (Op Op, int Pick, int Target, double Amount)[] Steps)> Histories =
        Gen.Select(Gen.Bool, Step.Array[0, 30]);

    static bool EveryTissueWhole(BodyState b) =>
        b.Regions.All(r => r.Layers.Concat(r.Organs).All(t => t.Condition == 1));

    /// Each step lived on a living body; a dead one is a carcass or a corpse, and nothing heals it.
    static void Live(bool quadruped, (Op Op, int Pick, int Target, double Amount)[] steps, Action<BodyState> check)
    {
        var b = quadruped ? BodyState.Create(BodyKind.Quadruped, 60, 0.15, 0.4) : BodyState.BaselineHuman();
        var rng = Rng.ForSystem(1, "body-record");
        foreach (var (op, pick, target, amount) in steps)
        {
            if (!Body.IsAlive(b)) return;
            switch (op)
            {
                case Op.Hit:
                    var type = Hits[pick];
                    var aim = type == DamageType.Internal ? Organs[target % Organs.Length] : Targets[target];
                    Body.Damage(b, new DamageInfo(amount, type, aim), rng);
                    break;
                case Op.Heal: Body.Heal(b, amount * 5); break;
                case Op.Clot: foreach (var r in b.Regions) r.Clot(amount * 600, 0); break;
                case Op.Bleed: Body.Damage(b, new DamageInfo(amount * 1500, DamageType.Bleed, BodyTarget.Blood), rng); break;
                case Op.SetCondition:
                    var region = b.Regions[target % b.Regions.Count];
                    var tissues = region.Layers.Concat(region.Organs).ToList();
                    Body.SetCondition(b, tissues[pick % tissues.Count], 1 - amount / 2);
                    break;
            }
            check(b);
        }
    }

    [Fact]
    public void IsWhole_ReadsWhatEveryTissueReads() =>
        Histories.Check(t => Live(t.Quadruped, t.Steps, b => Assert.Equal(EveryTissueWhole(b), Body.IsWhole(b))));

    [Fact]
    public void IsAlive_ReadsWhatVitalityReads() =>
        Histories.Check(t => Live(t.Quadruped, t.Steps, b => Assert.Equal(Body.Vitality(b) > 0, Body.IsAlive(b))));
}
