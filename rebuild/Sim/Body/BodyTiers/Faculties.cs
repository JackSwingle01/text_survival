namespace Survival;

public readonly record struct AbilityContext(double EncumbrancePct = 0, double DarknessLevel = 0);

public enum Faculty { Strength, Speed, Dexterity, Perception, Vision }

/// Why a faculty is at zero (GLOSSARY: Crippled). NoWorkingLimb: its limbs give nothing, wounded or cold.
/// BlindAndDeaf: no hearing, and sight gives nothing, for want of eyes or of light. NoWorkingEye: the eyes give nothing.
public enum CrippledBy { NoWorkingLimb, LostBlood, Unconscious, Load, Build, BlindAndDeaf, NoWorkingEye }

/// What holds a capacity below whole (BodyReadOut.ImpairedBy): wounded tissue, effects, lost blood, thirst's read of the blood.
public enum Impairment { Injuries, Effects, LostBlood, Thirst }

/// Each reads the capacities and the body's build: none reads fitness, the tier above. The capacities are private to it.
internal static class Faculties
{
    readonly record struct Capacities(double Moving, double Manipulation, double Consciousness, double Sight, double Hearing)
    {
        internal static Capacities Of(BodyState body) => Of(body, out _);

        internal static Capacities Of(BodyState body, out BloodAndBreath feed) => Scaled(Unscaled(body, out feed), feed);

        internal static Capacities Unscaled(BodyState body, out BloodAndBreath feed)
        {
            Span<double> effectDeltas = stackalloc double[TissueReads.FunctionCount];
            EffectDeltas(body, effectDeltas);
            return Unscaled(body, effectDeltas, Deprivations.ConsciousnessPct(body), Deprivations.BloodReadPct(body), out feed);
        }

        /// Fills deltas (zeroed, one per BodyFunction) with each effect's losses times its severity: every body, every minute, on the stack.
        internal static void EffectDeltas(BodyState body, Span<double> deltas)
        {
            foreach (var e in body.Effects)
            {
                var losses = Content.Tables.Effects[e.Kind].BodyFunctions;
                if (losses.Count == 0) continue;
                double severity = e.Severity * Effects.BodyFunctionsPct(body, e.Kind);
                for (int i = 0; i < losses.Count; i++)
                {
                    var (function, delta) = losses[i];
                    deltas[(int)function] += delta * severity;
                }
            }
        }

        /// One effect's share of EffectDeltas, by function.
        internal static IReadOnlyList<(BodyFunction Function, double Delta)> EffectDeltasOf(BodyState body, BodyEffect effect)
        {
            double severity = effect.Severity * Effects.BodyFunctionsPct(body, effect.Kind);
            return [.. Content.Tables.Effects[effect.Kind].BodyFunctions.Select(x => (x.Function, x.Delta * severity))];
        }

        static Capacities Unscaled(BodyState body, ReadOnlySpan<double> effectDeltas, double consciousnessPct, double thirstBloodReadPct,
            out BloodAndBreath feed)
        {
            Span<double> c = stackalloc double[TissueReads.FunctionCount];
            TissueReads.Fill(body, effectDeltas, c);
            feed = BloodAndBreath.Of(body, c, thirstBloodReadPct);
            return new Capacities(c[(int)BodyFunction.Moving], c[(int)BodyFunction.Manipulation], c[(int)BodyFunction.Consciousness] * consciousnessPct,
                c[(int)BodyFunction.Sight], c[(int)BodyFunction.Hearing]);
        }

        internal static Capacities Scaled(in Capacities unscaled, in BloodAndBreath feed)
        {
            double consciousness = feed.Conscious(unscaled.Consciousness);
            double limbs = consciousness > 0 ? feed.LostBloodPct : 0;
            return new Capacities(unscaled.Moving * limbs, unscaled.Manipulation * limbs, consciousness, unscaled.Sight, unscaled.Hearing);
        }
    }

    internal static double Strength(BodyState body) => Strength(body, Capacities.Of(body));

    /// Power output from composition, through working legs and hands.
    static double Strength(BodyState body, in Capacities c)
    {
        double musclePct = body.MusclePct, fatPct = body.FatPct;

        double muscle = musclePct < 0.2 ? musclePct * 2.5
            : musclePct < 0.4 ? 0.5 + (musclePct - 0.2) * 1.0
            : 0.7 + (musclePct - 0.4) * 0.5;
        muscle += body.MuscleKg / 3 / 100;

        double fat = body.FatKg / 50 / 100 - (fatPct < 0.05 ? (0.05 - fatPct) * 3.0 : 0);

        return (0.30 + muscle + fat) * (0.50 + 0.50 * c.Moving) * (0.80 + 0.20 * c.Manipulation);
    }

    /// The build Speed's numbers were tuned around; not the baseline man, so moving that does not re-tune it.
    const double SpeedReferenceWeightKg = 75, SpeedReferenceFatPct = 0.15, SpeedReferenceMusclePct = 0.30;

    internal static double Speed(BodyState body, AbilityContext context = default) => Speed(body, Capacities.Of(body), context);

    static double Speed(BodyState body, in Capacities c, AbilityContext context)
    {
        var (shape, size) = Build(body);
        return c.Moving * shape * size * LoadPct(body, c, context);
    }

    static (double Shape, double Size) Build(BodyState body)
    {
        double fatPct = body.FatPct;

        double muscleDelta = (body.MusclePct - SpeedReferenceMusclePct) / 1.5 + body.MuscleKg / 20 / 100;

        double fatPenalty = fatPct < 0.10 ? -0.01
            : fatPct <= SpeedReferenceFatPct ? (fatPct - 0.10) * 0.20 - 0.01
            : (fatPct - SpeedReferenceFatPct) * 1.5;
        fatPenalty += body.FatKg / 10 / 100;

        double structuralRatio = body.StructuralKg / body.WeightKg / 0.45;
        double weightDelta = -(Math.Pow(structuralRatio, 0.7) - 1.0);
        double sizeFactor = 1 - 0.03 * Math.Log2(body.WeightKg / SpeedReferenceWeightKg);

        // Each term held at zero: two below it would make a body faster under its pack.
        return (Math.Max(0, 1 + muscleDelta - fatPenalty + weightDelta), Math.Max(0, sizeFactor));
    }

    /// Strength modulates load: a strong person feels 30kg less than a weak one.
    static double LoadPct(BodyState body, in Capacities c, AbilityContext context)
    {
        double effectiveLoad = context.EncumbrancePct / (0.5 + Strength(body, c) * 0.5);
        double loadPenalty = Math.Max(0, (effectiveLoad - 0.5) * 0.8);
        return Math.Max(0, 1 - loadPenalty);
    }

    /// Empty exactly when Speed, these terms multiplied, is above zero.
    internal static IReadOnlyList<CrippledBy> SpeedCrippledBy(BodyState body, AbilityContext context = default)
    {
        var unscaled = Capacities.Unscaled(body, out var feed);
        var c = Capacities.Scaled(unscaled, feed);
        var why = new List<CrippledBy>();
        if (unscaled.Moving <= 0) why.Add(CrippledBy.NoWorkingLimb);
        AddOut(why, unscaled, feed);
        if (Build(body) is var (shape, size) && (shape <= 0 || size <= 0)) why.Add(CrippledBy.Build);
        if (LoadPct(body, c, context) <= 0) why.Add(CrippledBy.Load);
        return why;
    }

    /// Lost blood or no consciousness: what takes every faculty but strength, and the limbs with it (Capacities.Scaled).
    static void AddOut(List<CrippledBy> why, in Capacities unscaled, in BloodAndBreath feed)
    {
        if (feed.LostBloodPct <= 0) why.Add(CrippledBy.LostBlood);
        else if (unscaled.Consciousness * feed.ShortBreathPct <= 0) why.Add(CrippledBy.Unconscious);
    }

    /// Empty exactly when Dexterity is above zero: darkness and wet hands only ever take part of it.
    internal static IReadOnlyList<CrippledBy> DexterityCrippledBy(BodyState body)
    {
        var unscaled = Capacities.Unscaled(body, out var feed);
        var why = new List<CrippledBy>();
        if (unscaled.Manipulation <= 0) why.Add(CrippledBy.NoWorkingLimb);
        AddOut(why, unscaled, feed);
        return why;
    }

    /// Empty exactly when Perception is above zero.
    internal static IReadOnlyList<CrippledBy> PerceptionCrippledBy(BodyState body, AbilityContext context = default)
    {
        var unscaled = Capacities.Unscaled(body, out var feed);
        var c = Capacities.Scaled(unscaled, feed);
        var why = new List<CrippledBy>();
        double darkness = context.DarknessLevel;
        if (c.Hearing <= 0 && c.Sight * (1 - darkness) <= 0) why.Add(CrippledBy.BlindAndDeaf);
        AddOut(why, unscaled, feed);
        return why;
    }

    internal static double Perception(BodyState body, AbilityContext context = default) => Perception(Capacities.Of(body), context);

    /// Sight and hearing are half each, so the healthy perceive half as much in pitch dark; a foggy head takes from both.
    static double Perception(in Capacities c, AbilityContext context)
    {
        double darkness = context.DarknessLevel;
        double perceived = c.Sight * 0.5 * (1 - darkness) + c.Hearing * 0.5;
        return perceived * c.Consciousness;
    }

    /// How far a body sees, read only by the view's budget (Sight.BudgetTiles), which adds the sky; no verb needs it.
    internal static double Vision(BodyState body) => Vision(Capacities.Of(body));

    static double Vision(in Capacities c) => c.Sight * c.Consciousness;

    internal static IReadOnlyList<CrippledBy> VisionCrippledBy(BodyState body)
    {
        var unscaled = Capacities.Unscaled(body, out var feed);
        var why = new List<CrippledBy>();
        if (unscaled.Sight <= 0) why.Add(CrippledBy.NoWorkingEye);
        AddOut(why, unscaled, feed);
        return why;
    }

    internal static double Dexterity(BodyState body, AbilityContext context = default) =>
        Dexterity(Capacities.Of(body), context, Effects.Severity(body, EffectKind.Wet));

    /// Fine motor control: a foggy head fumbles, you can't see your hands in the dark, wet hands slip.
    static double Dexterity(in Capacities c, AbilityContext context, double wetSeverity)
    {
        double darknessPenalty = context.DarknessLevel * 0.5;
        double wetnessPenalty = Math.Max(0, (wetSeverity - 0.3) * 0.3);
        return c.Manipulation * (0.5 + 0.5 * c.Consciousness) * (1 - darknessPenalty) * (1 - wetnessPenalty);
    }

    internal static IReadOnlyList<string> DexterityCosts(BodyState body, AbilityContext context = default)
    {
        var c = Capacities.Of(body);
        var costs = new List<string>();
        if (c.Manipulation < 1)
        {
            Span<double> tissue = stackalloc double[TissueReads.FunctionCount];
            TissueReads.Fill(body, TissueReads.NoEffects, tissue);
            if (tissue[(int)BodyFunction.Manipulation] < 1) costs.Add("hurt hands");
            costs.AddRange(EffectsTaking(body, BodyFunction.Manipulation));
        }
        if (c.Consciousness < 1) costs.Add("foggy head");
        AddLightCost(costs, context);
        if (Effects.Severity(body, EffectKind.Wet) > 0.3) costs.Add("wet");
        return costs;
    }

    /// What is costing perception, for the forage sheet: the dark, hurt eyes or ears, each effect that dulls them, a foggy head.
    internal static IReadOnlyList<string> PerceptionCosts(BodyState body, AbilityContext context = default)
    {
        var c = Capacities.Of(body);
        var costs = new List<string>();
        AddLightCost(costs, context);
        Span<double> tissue = stackalloc double[TissueReads.FunctionCount];
        TissueReads.Fill(body, TissueReads.NoEffects, tissue);
        if (tissue[(int)BodyFunction.Sight] < 1) costs.Add("hurt eyes");
        if (tissue[(int)BodyFunction.Hearing] < 1) costs.Add("hurt ears");
        costs.AddRange(EffectsTaking(body, BodyFunction.Sight, BodyFunction.Hearing));
        if (c.Consciousness < 1) costs.Add("foggy head");
        return costs;
    }

    /// Dim light reads as the screen's light chip words it ("Dim light"); no light at all is dark.
    static void AddLightCost(List<string> costs, AbilityContext context)
    {
        if (context.DarknessLevel > 0) costs.Add(context.DarknessLevel >= 1 ? "dark" : "dim light");
    }

    /// The effects on this body now that take from any of these functions, by name.
    static IEnumerable<string> EffectsTaking(BodyState body, params BodyFunction[] functions) =>
        body.Effects.Where(e => e.Severity * Effects.BodyFunctionsPct(body, e.Kind) > 0
                && Content.Tables.Effects[e.Kind].BodyFunctions.Any(x => functions.Contains(x.Function) && x.Delta < 0))
            .Select(e => Names.Of(e.Kind));

    internal readonly record struct FacultyRead(double Strength, double Speed, double Dexterity, double Perception, double Vision)
    {
        public double Of(Faculty f) => f switch
        {
            Faculty.Strength => Strength,
            Faculty.Speed => Speed,
            Faculty.Dexterity => Dexterity,
            Faculty.Perception => Perception,
            Faculty.Vision => Vision,
        };
    }

    /// Every faculty from one read of the capacities, with no surroundings (no dark, wet or load): Fitness's read.
    internal static FacultyRead Unhindered(BodyState body)
    {
        var c = Capacities.Of(body);
        return new(Strength(body, c), Speed(body, c, default), Dexterity(c, default, wetSeverity: 0), Perception(c, default), Vision(c));
    }

    /// What holds a capacity of a conscious body below whole, each as the share it leaves, in the order Capacities.Scaled
    /// applies them, so they multiply to the read: the tissue, its effects, then lost blood and thirst, which take only the limbs' work.
    internal static IReadOnlyList<(Impairment Cause, double Pct)> ImpairedBy(BodyState body, BodyFunction function)
    {
        if (function is not (BodyFunction.Moving or BodyFunction.Manipulation or BodyFunction.Sight or BodyFunction.Hearing))
            throw new ArgumentOutOfRangeException(nameof(function), function, "Not a capacity read from the tissue");
        Span<double> deltas = stackalloc double[TissueReads.FunctionCount];
        Span<double> affected = stackalloc double[TissueReads.FunctionCount];
        Span<double> tissue = stackalloc double[TissueReads.FunctionCount];
        Capacities.EffectDeltas(body, deltas);
        TissueReads.Fill(body, deltas, affected);
        TissueReads.Fill(body, TissueReads.NoEffects, tissue);
        int f = (int)function;
        bool limbs = function is BodyFunction.Moving or BodyFunction.Manipulation;
        (Impairment Cause, double Pct)[] shares =
        [
            (Impairment.Injuries, tissue[f]),
            (Impairment.Effects, tissue[f] > 0 ? affected[f] / tissue[f] : 1),
            (Impairment.LostBlood, limbs ? BloodAndBreath.CirculationPct(body.BloodPct) : 1),
            (Impairment.Thirst, limbs ? BloodAndBreath.CirculationPct(Deprivations.BloodReadPct(body)) : 1),
        ];
        return [.. shares.Where(s => s.Pct < 1)];
    }

    /// One effect's share of the capacities' effect losses, by function: the screen's, through BodyReadOut.
    internal static IReadOnlyList<(BodyFunction Function, double Delta)> EffectDeltasOf(BodyState body, BodyEffect effect) =>
        Capacities.EffectDeltasOf(body, effect);

    internal static IReadOnlyList<(BodyFunction Function, double Pct)> ReadOut(BodyState body)
    {
        var c = Capacities.Of(body, out var feed);
        return [(BodyFunction.Moving, c.Moving), (BodyFunction.Manipulation, c.Manipulation), (BodyFunction.Breath, feed.Breath),
            (BodyFunction.Blood, feed.Blood), (BodyFunction.Consciousness, c.Consciousness), (BodyFunction.Sight, c.Sight),
            (BodyFunction.Hearing, c.Hearing)];
    }
}
