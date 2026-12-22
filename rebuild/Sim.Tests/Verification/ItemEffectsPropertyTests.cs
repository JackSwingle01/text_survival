using CsCheck;
using Survival;
using Survival.Tests.Verification;

/// A thing's growing effect (Spoiling, #429) through the one kernel: bounds, time-splitting, direction and the fixed point
/// at 0, against the carcass's decay curve it was built from; and a piece's effects staying with it through every move.
public class ItemEffectsPropertyTests
{
    static GrowthDef Spoiling => TestKit.GrowthOf(EffectKind.Spoiling);

    static readonly Gen<double> Air = Gen.Double[-60, 110];
    static readonly Gen<double> Factor = Gen.Frequency((1, Gen.Const(0.0)), (4, Gen.Double[0, 3]));
    static readonly Gen<double> From = Gen.Frequency((1, Gen.Const(0.0)), (1, Gen.Const(1.0)), (4, Gen.Double[0, 1]));

    static void Near(double expected, double actual) => Assert.True(Math.Abs(expected - actual) < 1e-9, $"{expected:R} against {actual:R}");

    [Fact]
    public void Growth_StaysWithinItsStartAndWhole()
    {
        Gen.Select(From, Air, Factor, Gen.Int[0, 5000]).Check(t =>
        {
            double grown = Effects.Grown(Spoiling, t.Item1, t.Item2, t.Item3, t.Item4);
            Assert.InRange(grown, t.Item1, 1);
        });
    }

    [Fact]
    public void Growth_TimeSplits_TwoStepsEqualOne()
    {
        Gen.Select(From, Air, Factor, Gen.Int[0, 3000], Gen.Int[0, 3000]).Check(t =>
        {
            var (s, air, factor, a, b) = t;
            double split = Effects.Grown(Spoiling, Effects.Grown(Spoiling, s, air, factor, a), air, factor, b);
            Near(Effects.Grown(Spoiling, s, air, factor, a + b), split);
        });
    }

    [Fact]
    public void Growth_RisesWithTime_RateAndWarmth_AndAtFactor0HoldsStill()
    {
        Gen.Select(From, Air, Factor, Gen.Int[0, 3000], Gen.Int[0, 30]).Check(t =>
        {
            var (s, air, factor, minutes, more) = t;
            double grown = Effects.Grown(Spoiling, s, air, factor, minutes);
            Assert.True(Effects.Grown(Spoiling, s, air, factor, minutes + more) >= grown);
            Assert.True(Effects.Grown(Spoiling, s, air, factor + 0.5, minutes) >= grown);
            Assert.True(Effects.Grown(Spoiling, s, air + 20, factor, minutes) >= grown);
            Assert.Equal(s, Effects.Grown(Spoiling, s, air, 0, minutes));
        });
    }

    /// The reference model: from fresh, Spoiling is the carcass's decay of the effective hours, at its air's factor.
    [Fact]
    public void Growth_FromFresh_IsTheCarcasssDecayCurve()
    {
        Gen.Select(Air, Gen.Int[0, 6000]).Check(t =>
        {
            var (air, minutes) = t;
            Near(Survival.Tests.CarcassRot.Level(minutes / 60.0 * Survival.Tests.CarcassRot.Factor(air)), Effects.Grown(Spoiling, 0, air, 1, minutes));
        });
    }

    /// Stepped a minute at a time through the kernel, as the world steps a thing, is the same growth.
    [Fact]
    public void Next_SteppedEachMinute_IsTheGrowthOverAllOfThem()
    {
        Gen.Select(Air, Gen.Double[0, 2], Gen.Int[0, 600]).Check(t =>
        {
            var (air, factor, minutes) = t;
            IReadOnlyList<HeldEffect> held = [];
            for (int i = 0; i < minutes; i++) held = Effects.Next(EffectHolder.Item, held, [], 1, airF: air, growths: [new(EffectKind.Spoiling, factor)]);
            Near(Effects.Grown(Spoiling, 0, air, factor, minutes), Effects.Severity(held, EffectKind.Spoiling));
        }, iter: 40);
    }

    [Fact]
    public void Next_RefusesAGrowth_OnABody_OrForAnEffectThatDoesNotGrow_OrWithNoAir()
    {
        Assert.Throws<ArgumentException>(() => Effects.Next(EffectHolder.Body, [], [], 1, airF: 50, growths: [new(EffectKind.Spoiling, 1)]));
        var widened = Gens.ItemDefs;
        Assert.Throws<ArgumentException>(() => Effects.Next(widened, EffectHolder.Item, [], [], 1, airF: 50, growths: [new(EffectKind.Wet, 1)]));
        Assert.Throws<ArgumentException>(() => Effects.Next(EffectHolder.Item, [], [], 1, growths: [new(EffectKind.Spoiling, 1)]));
    }

    // ---- Frozen, and the Spoiling it holds (#434) ----

    static IReadOnlyList<HeldEffect> Held(double spoiling, double frozen) =>
        [.. new HeldEffect[] { new(EffectKind.Spoiling, spoiling, false), new(EffectKind.Frozen, frozen, false) }.Where(e => e.Severity > 0)];

    static IReadOnlyList<HeldEffect> Step(IReadOnlyList<HeldEffect> held, double air, double rate, int minutes) =>
        Effects.Next(EffectHolder.Item, held, [], minutes, airF: air, growths: [new(EffectKind.Spoiling, 1), new(EffectKind.Frozen, rate)]);

    /// Frozen moving in its line and Spoiling held by it: two steps are one, both stay in 0-1, Frozen rises in cold air and
    /// falls in warm, and Spoiling grows no faster than it would unfrozen.
    [Fact]
    public void FrozenAndTheSpoilingItHolds_TimeSplit_StayInBounds_AndMoveTheWayTheAirSays()
    {
        Gen.Select(From, From, Air, Gen.Double[0.05, 3], Gen.Int[0, 1500], Gen.Int[0, 1500]).Check(t =>
        {
            var (spoiling, frozen, air, rate, a, b) = t;
            var held = Held(spoiling, frozen);
            var whole = Step(held, air, rate, a + b);
            var split = Step(Step(held, air, rate, a), air, rate, b);
            Near(Effects.Severity(whole, EffectKind.Spoiling), Effects.Severity(split, EffectKind.Spoiling));
            Near(Effects.Severity(whole, EffectKind.Frozen), Effects.Severity(split, EffectKind.Frozen));
            double nowFrozen = Effects.Severity(whole, EffectKind.Frozen), nowSpoiling = Effects.Severity(whole, EffectKind.Spoiling);
            Assert.InRange(nowFrozen, 0, 1);
            Assert.InRange(nowSpoiling, spoiling, Effects.Grown(Spoiling, spoiling, air, 1, a + b) + 1e-12);
            if (air < 32) Assert.True(nowFrozen >= frozen);
            if (air > 32) Assert.True(nowFrozen <= frozen);
        });
    }

    [Fact]
    public void FrozenThrough_InColdAir_HoldsSpoilingStill()
    {
        Gen.Select(From, Gen.Double[-60, 31.9], Gen.Double[0.05, 3], Gen.Int[0, 3000]).Check(t =>
        {
            var (spoiling, air, rate, minutes) = t;
            Near(spoiling, Effects.Severity(Step(Held(spoiling, 1), air, rate, minutes), EffectKind.Spoiling));
        });
    }

    // ---- a piece's effects go where it goes ----

    enum MoveKind { Move, MovePieces, Bite, MoveAll, AddAllCopy, Take, Without }

    sealed record MoveOp(MoveKind Kind, int From, int To, Resource Resource, double Kg);

    static readonly Resource[] Foods = [Resource.RawMeat, Resource.CookedMeat, Resource.Berries];

    static readonly Gen<MoveOp> Op = Gen.Select(Gen.Enum<MoveKind>(), Gen.Int[0, 2], Gen.Int[0, 2], Gen.Int[0, Foods.Length - 1], Gen.Double[0, 1.5],
        (k, f, t, r, kg) => new MoveOp(k, f, t, Foods[r], kg));

    static readonly Gen<(double Kg, double Spoiling)[]> Start =
        Gen.Select(Gen.Double[0.05, 1], Gen.Frequency((1, Gen.Const(0.0)), (3, Gen.Double[0.001, 1])), (kg, s) => (kg, s)).Array[1, 6];

    /// Over any sequence of moves, each piece's Spoiling stays its own (no piece takes another's), and the kilos and the
    /// kilo-weighted Spoiling of each resource across every holder, and what was eaten, are neither made nor lost.
    [Fact]
    public void EveryMove_KeepsEachPiecesEffectsWithIt_AndLosesNothing()
    {
        Gen.Select(Start, Start, Op.Array[0, 30]).Check(t =>
        {
            var (meat, berries, ops) = t;
            var holders = new[] { new Inventory(), new Inventory(), new Inventory() };
            foreach (var (kg, s) in meat) Items.AddPiece(holders[0], Resource.RawMeat, kg, ItemEffects.SpoilingAt(s));
            foreach (var (kg, s) in meat) Items.AddPiece(holders[1], Resource.CookedMeat, kg, ItemEffects.SpoilingAt(s));
            foreach (var (kg, s) in berries) Items.AddKg(holders[2], Resource.Berries, kg / 4, ItemEffects.SpoilingAt(s));
            var levels = meat.Select(p => p.Spoiling).ToHashSet();
            var eaten = new Inventory();
            var torn = new Dictionary<Resource, (double Kg, double SpoilingKg)>();
            var before = Ledger(holders, eaten);
            foreach (var op in ops)
            {
                var (from, to) = (holders[op.From], holders[op.To]);
                if (op.From == op.To) continue;
                switch (op.Kind)
                {
                    case MoveKind.Move: Items.Move(from, to, op.Resource, op.Kg); break;
                    case MoveKind.MovePieces when Items.IsDiscrete(op.Resource): Items.MovePieces(from, to, op.Resource, (int)(op.Kg * 3)); break;
                    case MoveKind.Bite when Items.IsDiscrete(op.Resource):
                        {
                            // The piece a bite tears from: the lightest left once the whole pieces it takes are gone.
                            var whole = Items.CopyResources(from);
                            Items.Move(whole, new Inventory(), op.Resource, op.Kg, op.Kg);
                            double tornLevel = Items.PiecesOf(whole, op.Resource).FirstOrDefault().Severity(EffectKind.Spoiling);
                            var mouth = new Inventory();
                            double off = Items.Bite(from, mouth, op.Resource, op.Kg) - Items.Have(mouth, op.Resource);
                            var (k, sk) = torn.GetValueOrDefault(op.Resource);
                            torn[op.Resource] = (k + off, sk + off * tornLevel);
                            Items.AddAll(eaten, mouth);
                            break;
                        }
                    case MoveKind.MoveAll: Items.MoveAll(from, to, op.Resource); break;
                    case MoveKind.AddAllCopy:
                        Items.AddAll(to, from);
                        foreach (var (r, _) in Items.Totals(from).ToList()) Items.MoveAll(from, new Inventory(), r);
                        break;
                    case MoveKind.Take when !Items.IsDiscrete(op.Resource):
                        {
                            double took = Items.Take(from, op.Resource, op.Kg / 4, out var effects);
                            Items.Add(to, op.Resource, took, effects);
                            break;
                        }
                    case MoveKind.Without:
                        {
                            var all = Items.CopyResources(from);
                            var part = new Inventory();
                            Items.Move(from, part, op.Resource, op.Kg);
                            var left = Items.Without(all, part);
                            Assert.Equal(Items.PiecesOf(from, op.Resource), Items.PiecesOf(left, op.Resource));
                            AssertSame(Ledger([from], new Inventory()), Ledger([left], new Inventory()));
                            Items.AddAll(to, part);
                            break;
                        }
                }
                foreach (var h in holders.Append(eaten))
                    foreach (var r in new[] { Resource.RawMeat, Resource.CookedMeat })
                        Assert.All(Items.PiecesOf(h, r), p => Assert.Contains(p.Severity(EffectKind.Spoiling), levels));
            }
            var after = Ledger(holders, eaten);
            foreach (var (r, (kg, spoilingKg)) in before)
            {
                var (tornKg, tornSpoilingKg) = torn.GetValueOrDefault(r);
                var (afterKg, afterSpoilingKg) = after.GetValueOrDefault(r);
                Assert.True(Math.Abs(kg - afterKg - tornKg) < 1e-9, $"{r}: {kg} kg against {afterKg} + {tornKg}");
                Assert.True(Math.Abs(spoilingKg - afterSpoilingKg - tornSpoilingKg) < 1e-9, $"{r}: {spoilingKg} spoiled kg against {afterSpoilingKg} + {tornSpoilingKg}");
            }
        });
    }

    static void AssertSame(SortedDictionary<Resource, (double Kg, double SpoilingKg)> a, SortedDictionary<Resource, (double Kg, double SpoilingKg)> b)
    {
        Assert.Equal(a.Keys, b.Keys);
        foreach (var r in a.Keys)
            Assert.True(Math.Abs(a[r].Kg - b[r].Kg) < 1e-9 && Math.Abs(a[r].SpoilingKg - b[r].SpoilingKg) < 1e-9, $"{r}: {a[r]} against {b[r]}");
    }

    /// By resource: the kilos held and the kilo-weighted Spoiling.
    static SortedDictionary<Resource, (double Kg, double SpoilingKg)> Ledger(IEnumerable<Inventory> holders, Inventory eaten)
    {
        var l = new SortedDictionary<Resource, (double, double)>();
        foreach (var h in holders.Append(eaten))
            foreach (var (r, kg) in Items.Totals(h))
            {
                double spoilingKg = Items.IsDiscrete(r)
                    ? Items.PiecesOf(h, r).Sum(p => p.Kg * p.Severity(EffectKind.Spoiling))
                    : kg * Effects.Severity(Items.AmountEffectsOf(h, r), EffectKind.Spoiling);
                var (k0, s0) = l.GetValueOrDefault(r);
                l[r] = (k0 + kg, s0 + spoilingKg);
            }
        return l;
    }
}
