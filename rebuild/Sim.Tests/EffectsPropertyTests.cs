using CsCheck;
using Survival;
using Survival.Tests.Verification;

/// The effect registry's laws (documentation/verification.md): bounds, time-splitting, direction,
/// fixed point and merge, checked over generated call sequences rather than picked numbers. The
/// reference model below restates each operation from the definition table alone.
/// Every law runs once for a body and once for an item (#427): the body through its own calls, the item through the
/// kernel over the same rows (Gens.ItemDefs), so the two are checked by the same tests.
public class EffectsPropertyTests
{
    static EffectDef Def(EffectKind kind) => Content.Tables.Effects[kind];

    static bool NeedsTreatment(EffectKind kind, double severity) =>
        Def(kind).TreatmentAboveSeverity is double above && severity > above;

    public static TheoryData<EffectHolder> Holders => new() { EffectHolder.Body, EffectHolder.Item };

    /// What a holder's effects are, in an order-free form two holders can be compared by.
    static List<(EffectKind Kind, double Severity, bool RequiresTreatment)> Snapshot(TestHolder h) => Snapshot(h.Effects);

    static List<(EffectKind Kind, double Severity, bool RequiresTreatment)> Snapshot(IEnumerable<HeldEffect> effects) =>
        effects.Select(e => (e.Kind, e.Severity, e.RequiresTreatment)).OrderBy(e => e.Kind).ToList();

    /// Same effects, same treatment flags, severities within the tolerance. With a tolerance, an
    /// effect within it of zero counts as gone: rounding can leave a stretch split in two holding
    /// 1e-17 of a bleed the whole stretch ended exactly, and that is the same body.
    static void AssertSameEffects(TestHolder expected, TestHolder actual, double tolerance = 0)
    {
        var (x, y) = (Snapshot(expected).Where(e => e.Severity > tolerance).ToList(), Snapshot(actual).Where(e => e.Severity > tolerance).ToList());
        Assert.Equal(x.Select(e => (e.Kind, e.RequiresTreatment)), y.Select(e => (e.Kind, e.RequiresTreatment)));
        for (int i = 0; i < x.Count; i++)
            Assert.True(Math.Abs(x[i].Severity - y[i].Severity) <= tolerance,
                $"{x[i].Kind}: {x[i].Severity:R} vs {y[i].Severity:R} (tolerance {tolerance})");
    }

    /// Decay, restated from the table: drift at the hourly rate, stop at the treatment floor
    /// (never raising an effect up to it), clamp to 1, drop at zero.
    static List<(EffectKind, double, bool)> DecayReference(IEnumerable<HeldEffect> effects, int minutes) =>
        effects
            .Select(e =>
            {
                double floor = e.RequiresTreatment ? Math.Min(Effects.TreatmentFloorPct, e.Severity) : 0;
                double next = Math.Clamp(e.Severity + Def(e.Kind).SeverityPerHour / 60 * minutes, floor, 1);
                return (e.Kind, next, e.RequiresTreatment);
            })
            .Where(e => e.next > 0)
            .OrderBy(e => e.Kind)
            .ToList();

    // ---- bounds ----

    [Theory, MemberData(nameof(Holders))]
    public void Bounds_AnyCallSequence_LeavesOneEffectPerKind_EachInItsRange(EffectHolder holder)
    {
        Gens.EffectOps.Check(ops =>
        {
            var effects = Gens.HolderAfter(holder, ops).Effects;
            Assert.Equal(effects.Count, effects.Select(e => e.Kind).Distinct().Count());
            foreach (var e in effects)
                Assert.InRange(e.Severity, double.Epsilon, 1.0); // zero removes, so a held effect is never 0
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Severity_IsZeroWhenAbsent_AndHasMeansPresent(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Kind).Check(t =>
        {
            var (ops, kind) = t;
            var h = Gens.HolderAfter(holder, ops);
            var held = h.Effects.Where(e => e.Kind == kind).ToList();
            Assert.Equal(held.Count > 0, h.Has(kind));
            Assert.Equal(held.Count > 0 ? held.Single().Severity : 0, h.Severity(kind));
        });
    }

    // ---- decay: direction, time-splitting, fixed point, reference ----

    [Theory, MemberData(nameof(Holders))]
    public void Decay_MatchesTheReferenceModel(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Minutes).Check(t =>
        {
            var (ops, minutes) = t;
            var h = Gens.HolderAfter(holder, ops);
            var expected = DecayReference(h.Effects, minutes);
            h.Decay(minutes);
            Assert.Equal(expected, Snapshot(h));
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Decay_NeverRaisesSeverity_NorStartsAnEffect(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Minutes).Check(t =>
        {
            var (ops, minutes) = t;
            var h = Gens.HolderAfter(holder, ops);
            var before = h.Effects.ToDictionary(e => e.Kind, e => e.Severity);
            h.Decay(minutes);
            foreach (var e in h.Effects)
            {
                Assert.True(before.ContainsKey(e.Kind), $"decay started {e.Kind}");
                Assert.True(e.Severity <= before[e.Kind], $"{e.Kind} rose from {before[e.Kind]:R} to {e.Severity:R}");
            }
        });
    }

    /// Decay is a clamped straight line, so splitting it is exact up to rounding: N one-minute steps
    /// against one N-minute step, and any split of a stretch in two.
    [Theory, MemberData(nameof(Holders))]
    public void Decay_TimeSplits_NOneMinuteStepsEqualOneNMinuteStep(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gen.Int[0, 600], Gen.Int[0, 600]).Check(t =>
        {
            var (ops, a, c) = t;
            var whole = Gens.HolderAfter(holder, ops);
            var split = Gens.HolderAfter(holder, ops);
            var minutes = Gens.HolderAfter(holder, ops);
            whole.Decay(a + c);
            split.Decay(a);
            split.Decay(c);
            for (int i = 0; i < a + c; i++) minutes.Decay(1);
            AssertSameEffects(whole, split, 1e-9);
            AssertSameEffects(whole, minutes, 1e-9);
        }, iter: 150);
    }

    [Theory, MemberData(nameof(Holders))]
    public void Decay_ZeroMinutes_ChangesNothing(EffectHolder holder)
    {
        Gens.EffectOps.Check(ops =>
        {
            var h = Gens.HolderAfter(holder, ops);
            var before = Snapshot(h);
            h.Decay(0);
            Assert.Equal(before, Snapshot(h));
        });
    }

    /// Left alone, everything that fades is gone, what needs treatment rests at its floor, and what
    /// holds (wetness) holds: a fixed point further decay does not move.
    [Theory, MemberData(nameof(Holders))]
    public void Decay_SettlesAtAFixedPoint(EffectHolder holder)
    {
        Gens.EffectOps.Check(ops =>
        {
            var h = Gens.HolderAfter(holder, ops);
            var before = h.Effects.ToDictionary(e => e.Kind, e => (e.Severity, e.RequiresTreatment));
            h.Decay(20_000); // longer than the slowest fade (0.02/h from full)
            foreach (var (kind, (severity, treat)) in before)
            {
                double rate = Def(kind).SeverityPerHour;
                double expected = rate == 0 ? severity : treat ? Math.Min(Effects.TreatmentFloorPct, severity) : 0;
                Assert.Equal(expected, h.Severity(kind), 12);
            }
            var settled = Snapshot(h);
            h.Decay(1);
            h.Decay(600);
            Assert.Equal(settled, Snapshot(h));
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Decay_NegativeMinutes_Throws(EffectHolder holder)
    {
        var h = new TestHolder(holder);
        h.Add(EffectKind.Pain, 0.5);
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Decay(-60));
        Assert.Equal(0.5, h.Severity(EffectKind.Pain));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TestHolder(holder).Decay(-1));
    }

    // ---- add: the merge law ----

    /// The worse of old and new wins: max is commutative and lands on one of its inputs. Whether it
    /// needs treatment is part of the result, so it commutes too. (Bleeding is the injuries', BleedingTests.)
    [Theory, MemberData(nameof(Holders))]
    public void Add_Merges_Commutatively_WithinItsBounds(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Kind, Gens.RawSeverity, Gens.RawSeverity).Check(t =>
        {
            var (ops, kind, x, y) = t;
            var ab = Gens.HolderAfter(holder, ops);
            var ba = Gens.HolderAfter(holder, ops);
            double old = ab.Severity(kind);
            ab.Add(kind, x); ab.Add(kind, y);
            ba.Add(kind, y); ba.Add(kind, x);
            AssertSameEffects(ab, ba, 1e-12);

            var (cx, cy) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
            Assert.Equal(Math.Max(old, Math.Max(cx, cy)), ab.Severity(kind));
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Add_NeverLowersSeverity_AndNeverClearsTreatment(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Kind, Gens.RawSeverity).Check(t =>
        {
            var (ops, kind, x) = t;
            var h = Gens.HolderAfter(holder, ops);
            double before = h.Severity(kind);
            bool treat = h.Effects.Any(e => e.Kind == kind && e.RequiresTreatment);
            h.Add(kind, x);
            Assert.True(h.Severity(kind) >= before);
            if (treat) Assert.True(h.Effects.Single(e => e.Kind == kind).RequiresTreatment);
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Add_OfNothing_StartsNothing(EffectHolder holder)
    {
        Gen.Select(Gens.Kind, Gen.Double[-1, 0]).Check(t =>
        {
            var h = new TestHolder(holder);
            h.Add(t.Item1, t.Item2);
            Assert.Empty(h.Effects);
        });
    }

    /// An effect needs treatment once its severity has been strictly above the table's threshold,
    /// whether it started there or was worsened there.
    [Theory, MemberData(nameof(Holders))]
    public void Add_NeedsTreatment_ExactlyWhenEverAboveTheThreshold(EffectHolder holder)
    {
        Gen.Select(Gens.Kind, Gens.RawSeverity.Array[1, 6]).Check(t =>
        {
            var (kind, adds) = t;
            var h = new TestHolder(holder);
            foreach (var x in adds) h.Add(kind, x);
            if (h.Effects.Count == 0) return;
            var e = h.Effects.Single();
            double peak = adds.Max(x => Math.Clamp(x, 0, 1));
            Assert.Equal(NeedsTreatment(kind, peak), e.RequiresTreatment);
        });
    }

    [Theory, MemberData(nameof(Holders))]
    public void Add_TreatmentThreshold_IsStrict(EffectHolder holder)
    {
        foreach (var (kind, def) in Content.Tables.Effects)
        {
            if (def.TreatmentAboveSeverity is not double above || above <= 0 || above >= 1) continue;
            var at = new TestHolder(holder);
            at.Add(kind, above);
            Assert.False(at.Effects.Single().RequiresTreatment, $"{kind} at exactly {above}");
            var past = new TestHolder(holder);
            past.Add(kind, above + 1e-9);
            Assert.True(past.Effects.Single().RequiresTreatment, $"{kind} just past {above}");
        }
    }

    /// Regression: a shock that worsened past its threshold (then 0.5) never needed treatment, while one
    /// that started there did. Shock has no threshold now (no treatment exists: body review A5), so
    /// however it worsens it needs none; worsening past a threshold is Add_RequiresTreatment's law.
    [Fact]
    public void Add_ShockWorsened_NeedsNoTreatment()
    {
        var b = BodyState.BaselineHuman();
        Effects.Add(b, EffectKind.Shock, 0.3);
        Effects.Add(b, EffectKind.Shock, 0.8);
        Assert.False(b.Effects.Single().RequiresTreatment);
    }

    /// Regression: NaN passed straight through the clamp and poisoned the severity for good.
    [Theory, MemberData(nameof(Holders))]
    public void Add_And_Set_RefuseNaN(EffectHolder holder)
    {
        var h = new TestHolder(holder);
        h.Add(EffectKind.Pain, 0.4);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => h.Add(EffectKind.Pain, double.NaN));
        Assert.Contains("NaN", ex.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Set(EffectKind.Pain, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => h.Add(EffectKind.Dazed, double.NaN));
        Assert.Equal(0.4, h.Severity(EffectKind.Pain));
        Assert.False(h.Has(EffectKind.Dazed));
    }

    // ---- set: a level ----

    [Theory, MemberData(nameof(Holders))]
    public void Set_IsTheLevel_LastWriteWins_ZeroRemoves(EffectHolder holder)
    {
        Gen.Select(Gens.EffectOps, Gens.Kind, Gens.RawSeverity, Gens.RawSeverity).Check(t =>
        {
            var (ops, kind, x, y) = t;
            var twice = Gens.HolderAfter(holder, ops);
            var once = Gens.HolderAfter(holder, ops);
            bool treatBefore = twice.Effects.Any(e => e.Kind == kind && e.RequiresTreatment);
            twice.Set(kind, x);
            twice.Set(kind, y);
            once.Set(kind, y);
            var (cx, cy) = (Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
            Assert.Equal(cy, twice.Severity(kind));
            Assert.Equal(cy > 0, twice.Has(kind));
            Assert.Equal(Snapshot(once).Where(e => e.Kind != kind), Snapshot(twice).Where(e => e.Kind != kind));
            if (cy > 0)
            {
                // Treatment is remembered while the effect lasts and starts afresh once zero removed it.
                bool survived = cx > 0;
                bool expected = NeedsTreatment(kind, cy) || (survived && (treatBefore || NeedsTreatment(kind, cx)));
                Assert.Equal(expected, twice.Effects.Single(e => e.Kind == kind).RequiresTreatment);
            }
        });
    }

    // ---- the kernel itself: any holder ----

    /// Body and item agree: the same calls leave the same effects on both, in the same order.
    [Fact]
    public void BodyAndItem_TheSameCalls_LeaveTheSameEffects()
    {
        Gens.EffectOps.Check(ops =>
            Assert.Equal(Gens.HolderAfter(EffectHolder.Body, ops).Effects, Gens.HolderAfter(EffectHolder.Item, ops).Effects));
    }

    /// One step is the fade over its minutes, then each drive in order, as the separate calls do them; the input is untouched.
    [Fact]
    public void Next_IsTheFadeThenEachDrive_AndLeavesItsInputAlone()
    {
        Gen.Select(Gens.HeldEffects, Gens.Drives, Gen.Int[0, 600]).Check(t =>
        {
            var (held, drives, minutes) = t;
            var copy = held.ToArray();
            var next = Effects.Next(Gens.ItemDefs, EffectHolder.Item, held, drives, minutes);
            Assert.Equal(copy, held);

            IReadOnlyList<HeldEffect> stepwise = Effects.Next(Gens.ItemDefs, EffectHolder.Item, held, [], minutes);
            foreach (var d in drives) stepwise = Effects.Next(Gens.ItemDefs, EffectHolder.Item, stepwise, [d], 0);
            Assert.Equal(stepwise, next);
        });
    }

    /// A drive, restated from the table: a level of zero removes; otherwise a level replaces and a worsening keeps the worse,
    /// clamped to 0-1; it needs treatment once it was ever above the threshold while held; nothing starts at zero.
    static List<HeldEffect> DriveReference(IEnumerable<HeldEffect> held, EffectDrive d)
    {
        var list = held.ToList();
        double s = Math.Clamp(d.Severity, 0, 1);
        int i = list.FindIndex(e => e.Kind == d.Kind);
        if (i < 0) { if (s > 0) list.Add(new HeldEffect(d.Kind, s, NeedsTreatment(d.Kind, s))); return list; }
        if (d.IsLevel && s == 0) { list.RemoveAt(i); return list; }
        double now = d.IsLevel ? s : Math.Max(list[i].Severity, s);
        list[i] = new HeldEffect(d.Kind, now, list[i].RequiresTreatment || NeedsTreatment(d.Kind, now));
        return list;
    }

    [Fact]
    public void Next_EachDrive_MatchesTheReferenceModel()
    {
        Gen.Select(Gens.HeldEffects, Gens.Drives).Check(t =>
        {
            var (held, drives) = t;
            IEnumerable<HeldEffect> expected = held;
            foreach (var d in drives) expected = DriveReference(expected, d);
            Assert.Equal(expected, Effects.Next(Gens.ItemDefs, EffectHolder.Item, held, drives, 0));
        });
    }

    /// The fade keeps the order of what is left; with no minutes nothing fades, not even an effect a stray write left at 0.
    [Fact]
    public void Next_KeepsTheOrder_AndOnlyAFadeDropsAZero()
    {
        Gens.HeldEffects.Check(held =>
        {
            Assert.Equal(held, Effects.Next(Gens.ItemDefs, EffectHolder.Item, held, [], 0));
            var faded = Effects.Next(Gens.ItemDefs, EffectHolder.Item, held, [], 1);
            Assert.Equal(held.Select(e => e.Kind).Where(k => faded.Any(f => f.Kind == k)), faded.Select(f => f.Kind));
            Assert.Equal(DecayReference(held, 1), Snapshot(faded));
        });
    }

    /// A row names the holders it applies to; the kernel refuses an effect on any other, held or driven, and changes nothing.
    [Fact]
    public void Next_RefusesAnEffect_OnAHolderItsRowDoesNotName()
    {
        var pain = new HeldEffect(EffectKind.Pain, 0.5, false);
        var held = Assert.Throws<ArgumentException>(() => Effects.Next(EffectHolder.Item, [pain], [], 1));
        Assert.Contains("Pain", held.Message);
        var driven = Assert.Throws<ArgumentException>(() => Effects.Next(EffectHolder.Item, [], [EffectDrive.Worsen(EffectKind.Hypothermia, 0.2)], 0));
        Assert.Contains("Hypothermia", driven.Message);
        var itemsOnly = Content.Tables.Effects.ToDictionary(e => e.Key, e => e.Value with { Holders = [EffectHolder.Item] });
        Assert.Throws<ArgumentException>(() => Effects.Next(itemsOnly, EffectHolder.Body, [pain], [], 1));
        Assert.Equal(pain, Assert.Single(Effects.Next(EffectHolder.Body, [pain], [], 0)));
    }

    // ---- what effects do to the body ----

    /// The readouts are each effect's full-severity row scaled by its severity and summed, and nothing
    /// from an effect that is not there (hunger, thirst and tiredness are not effects: DeprivationTests). Read through the faculties of a whole human, whose capacities are each
    /// one less the summed loss, held in 0..1: speed is its moving, vision its sight and perception the mean of its sight
    /// and hearing, each times its consciousness for the last two; dexterity is manipulation times half of
    /// one plus consciousness, less what wet hands take. Unconscious, the limbs give nothing.
    [Fact]
    public void Readouts_AreSeverityScaledSumsOfTheTable()
    {
        double wholeSpeed = Body.Speed(BodyState.BaselineHuman());
        Gens.EffectOps.Check(ops =>
        {
            var b = Gens.BodyAfter(ops);
            var losses = new double[Enum.GetValues<BodyFunction>().Length];
            double core = 0;
            // What another effect masks of this one (Eased on Pain and Fever), at the masker's severity.
            double Left(EffectKind kind, Func<EffectDef, IReadOnlyDictionary<EffectKind, double>?> masks) =>
                Math.Max(0, 1 - b.Effects.Sum(m => masks(Def(m.Kind))?.GetValueOrDefault(kind) * m.Severity ?? 0));
            foreach (var e in b.Effects)
            {
                foreach (var (function, delta) in Def(e.Kind).BodyFunctions)
                    losses[(int)function] += delta * e.Severity * Left(e.Kind, d => d.BodyFunctionsMaskLevels);
                core += Def(e.Kind).CoreTempFPerHour * e.Severity * Left(e.Kind, d => d.CoreTempMaskLevels);
            }
            double Remaining(BodyFunction function)
            {
                int i = (int)function;
                return Math.Clamp(1 + Math.Clamp(losses[i], -1, 1), 0, 1);
            }
            double conscious = Remaining(BodyFunction.Consciousness), limbs = conscious > 0 ? 1 : 0;
            double sight = Remaining(BodyFunction.Sight), hearing = Remaining(BodyFunction.Hearing);
            double wetHands = 1 - Math.Max(0, (Effects.Severity(b, EffectKind.Wet) - 0.3) * 0.3);
            Assert.Equal(Remaining(BodyFunction.Moving) * limbs * wholeSpeed, Body.Speed(b), 12);
            Assert.Equal(Remaining(BodyFunction.Manipulation) * limbs * (0.5 + 0.5 * conscious) * wetHands, Body.Dexterity(b), 12);
            Assert.Equal(sight * conscious, Body.Vision(b), 12);
            Assert.Equal((sight + hearing) * 0.5 * conscious, Body.Perception(b), 12);
            Assert.Equal(core, Effects.CoreTempFPerHour(b), 12);
            Assert.Equal(1 + b.Effects.Sum(e => Def(e.Kind).MetabolicHeatDelta * e.Severity), Effects.MetabolicHeatFactor(b), 12);
            Assert.Equal(1 + b.Effects.Sum(e => Def(e.Kind).HealingDelta * e.Severity), Effects.HealingFactor(b), 12);
        });
    }

    [Fact]
    public void UnknownKind_Throws_NamingIt()
    {
        var b = BodyState.BaselineHuman();
        var bogus = (EffectKind)999;
        var ex = Assert.Throws<KeyNotFoundException>(() => Effects.Add(b, bogus, 0.5));
        Assert.Contains("999", ex.Message);
    }
}
