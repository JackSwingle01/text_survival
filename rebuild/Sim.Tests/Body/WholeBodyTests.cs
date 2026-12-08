using CsCheck;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// IsWhole skips a region with no injuries; whatever wounds and healing a body has been through, it reads what every tissue reads.
public class WholeBodyTests
{
    enum Op { Hit, Heal, Clot }

    static readonly DamageType[] Hits = [DamageType.Blunt, DamageType.Sharp, DamageType.Pierce, DamageType.Burn, DamageType.Internal];
    static readonly BodyTarget[] Targets = Enum.GetValues<BodyTarget>().Where(t => t != BodyTarget.Blood).ToArray();
    /// Internal harm needs an organ to take it: these every body has.
    static readonly BodyTarget[] Organs = [BodyTarget.Heart, BodyTarget.Brain, BodyTarget.Lungs, BodyTarget.Liver, BodyTarget.Stomach];

    static readonly Gen<(Op Op, int Pick, int Target, double Amount)> Step = Gen.Select(
        Gen.Enum<Op>(), Gen.Int[0, Hits.Length - 1], Gen.Int[0, Targets.Length - 1], Gen.Double[0, 2]);

    static bool EveryTissueWhole(BodyState b) =>
        b.Regions.All(r => r.Layers.Concat(r.Organs).All(t => t.Condition == 1));

    [Fact]
    public void IsWhole_ReadsWhatEveryTissueReads()
    {
        Gen.Select(Gen.Bool, Step.Array[0, 30]).Check(t =>
        {
            var (quadruped, steps) = t;
            var b = quadruped ? BodyState.Create(BodyKind.Quadruped, 60, 0.15, 0.4) : BodyState.BaselineHuman();
            var rng = Rng.ForSystem(1, "whole-body");
            foreach (var (op, pick, target, amount) in steps)
            {
                switch (op)
                {
                    case Op.Hit:
                        var type = Hits[pick];
                        var aim = type == DamageType.Internal ? Organs[target % Organs.Length] : Targets[target];
                        Body.Damage(b, new DamageInfo(amount, type, aim), rng);
                        break;
                    case Op.Heal: Body.Heal(b, amount * 5); break;
                    case Op.Clot: foreach (var r in b.Regions) r.Clot(amount * 600, 0); break;
                }
                Assert.Equal(EveryTissueWhole(b), Body.IsWhole(b));
            }
        });
    }
}
