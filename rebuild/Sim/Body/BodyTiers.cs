namespace Survival;

// Each tier reads only those below (BodyTierTests); Body's faculties, fitness and life are the interface over them.

public readonly record struct AbilityContext(double EncumbrancePct = 0, double DarknessLevel = 0);

internal static class TissueReads
{
    internal const int FunctionCount = 8;

    /// On the stack: every animal's life and legs are read every minute (Sim.IsAlive, Fauna's minds).
    internal static void Fill(BodyState body, ReadOnlySpan<double> effectDeltas, Span<double> c)
    {
        if (IsWhole(body)) WholeTissue[(int)body.Kind].CopyTo(c);
        else TissueFunctions(body, c);

        for (int i = 0; i < FunctionCount; i++)
            c[i] = Clamp01(Clamp01(c[i]) + Math.Clamp(effectDeltas[i], -1, 1));
    }

    /// A region with no injuries has every tissue whole (Region.Recount sums its injuries), so only injured ones are walked.
    internal static bool IsWhole(BodyState body)
    {
        foreach (var r in body.Regions)
        {
            if (r.Injuries.Count == 0) continue;
            if (r.Skin.Condition != 1 || r.Muscle.Condition != 1 || r.Bone.Condition != 1) return false;
            foreach (var o in r.Organs) if (o.Condition != 1) return false;
        }
        return true;
    }

    static readonly double[][] WholeTissue = [.. Enum.GetValues<BodyKind>().Select(WholeTissueOf)];

    static double[] WholeTissueOf(BodyKind kind)
    {
        var c = new double[FunctionCount];
        TissueFunctions(BodyState.Create(kind, Body.BaselineWeightKg, Body.BaselineFatPct, Body.BaselineMusclePct), c);
        return c;
    }

    /// Fills c (zeroed, one per BodyFunction). Nothing here allocates: a wounded animal is read as often as a whole one.
    static void TissueFunctions(BodyState body, Span<double> c)
    {
        var regions = body.Regions;
        Span<double> caps = stackalloc double[regions.Count * FunctionCount];
        for (int r = 0; r < regions.Count; r++) RegionFunctions(regions[r], caps.Slice(r * FunctionCount, FunctionCount));

        // Moving from the legs (found by name, so four-legged bodies count too), manipulation from a human's arms.
        const int moving = (int)BodyFunction.Moving, manipulation = (int)BodyFunction.Manipulation;
        c[moving] = LimbsScaledByTheRest(regions, caps, moving, IsLeg, _ => true);
        c[manipulation] = body.Kind != BodyKind.Human ? 0
            : LimbsScaledByTheRest(regions, caps, manipulation, IsArm, r => r.Name is "Head" or "Chest" or "Abdomen" || IsLeg(r));

        for (int f = 0; f < FunctionCount; f++)
        {
            if (f is moving or manipulation) continue;
            for (int r = 0; r < regions.Count; r++)
                c[f] = Clamp01(c[f] + caps[r * FunctionCount + f]);
        }
    }

    /// The limbs' mean times (0.9 + 0.1 × the rest's mean): the rest scales them and adds nothing, so no working limb is zero.
    static double LimbsScaledByTheRest(List<Region> regions, ReadOnlySpan<double> caps, int function, Func<Region, bool> isLimb, Func<Region, bool> isRest)
    {
        double limbSum = 0, restSum = 0;
        int limbs = 0, rest = 0;
        for (int r = 0; r < regions.Count; r++)
        {
            double v = caps[r * FunctionCount + function];
            if (isLimb(regions[r])) { limbSum += v; limbs++; }
            else if (isRest(regions[r])) { restSum += v; rest++; }
        }
        if (limbs == 0) return 0;
        return limbSum / limbs * (0.9 + 0.1 * (rest == 0 ? 1 : restSum / rest));
    }

    static bool IsLeg(Region region) => region.IsLeg;
    static bool IsArm(Region region) => region.IsArm;

    /// The gut's tissue alone, for eating and healing: no effect slows absorbing food. A body function, not a capacity.
    internal static double Digestion(BodyState body)
    {
        Span<double> c = stackalloc double[FunctionCount];
        Fill(body, NoEffects, c);
        return c[(int)BodyFunction.Digestion];
    }

    static readonly double[] NoEffectDeltas = new double[FunctionCount];
    internal static ReadOnlySpan<double> NoEffects => NoEffectDeltas;

    /// Organs supply in proportion to their condition, plus the muscle's work, limited by the region's
    /// weakest layer. Not an average over tissues: that leaves two-thirds of breathing with both lungs destroyed.
    static void RegionFunctions(Region region, Span<double> result)
    {
        if (region.IsDestroyed) return;

        foreach (var organ in region.Organs)
            if (organ.Provides is BodyFunction p)
                result[(int)p] += organ.ProvidesAmount * organ.Condition;
        result[(int)BodyFunction.Moving] += 1;       // muscle
        result[(int)BodyFunction.Manipulation] += 1;

        for (int i = 0; i < FunctionCount; i++)
        {
            var function = (BodyFunction)i;
            result[i] = Clamp01(result[i])
                * WeakestOf(LayerPct(region.Skin, function), LayerPct(region.Muscle, function), LayerPct(region.Bone, function));
        }
    }

    /// The least of the three, as Enumerable.Min reads them in order: the first of equals, and a NaN wins.
    static double WeakestOf(double skin, double muscle, double bone)
    {
        if (double.IsNaN(skin)) return skin;
        double least = skin;
        if (muscle < least) least = muscle; else if (double.IsNaN(muscle)) return muscle;
        if (bone < least) least = bone; else if (double.IsNaN(bone)) return bone;
        return least;
    }

    /// 1 where the layer plays no part: skin carries a limb's work, not the organs' (a scalp wound does not dim the eyes).
    static double LayerPct(Tissue t, BodyFunction function)
    {
        double c = t.Condition;
        return t.Kind switch
        {
            TissueKind.Skin => function is BodyFunction.Moving or BodyFunction.Manipulation ? c : 1.0,
            TissueKind.Muscle => function switch
            {
                BodyFunction.Moving or BodyFunction.Manipulation => c,
                BodyFunction.Breath => 0.8 + 0.2 * c,
                BodyFunction.Blood => 0.9 + 0.1 * c,
                BodyFunction.Consciousness or BodyFunction.Sight or BodyFunction.Hearing or BodyFunction.Digestion => 1.0,
            },
            // Squared: a cracked leg bone barely slows you, a shattered one stops you.
            TissueKind.Bone => function switch
            {
                BodyFunction.Moving => c * c,
                BodyFunction.Manipulation => c,
                BodyFunction.Blood => 0.8 + 0.2 * c,
                BodyFunction.Breath or BodyFunction.Consciousness or BodyFunction.Sight or BodyFunction.Hearing or BodyFunction.Digestion => 1.0,
            },
            TissueKind.Organ => throw new ArgumentOutOfRangeException(nameof(t), t.Kind, "Not a layer"),
        };
    }

    internal static double Clamp01(double x) => Math.Clamp(x, 0, 1);
}

/// Blood and breath, and their scales (1 when whole): lost blood on consciousness and the limbs, short breath on consciousness.
internal readonly record struct BloodAndBreath(double Blood, double Breath, double LostBloodPct, double ShortBreathPct)
{
    internal const double CirculationFailsBloodPct = 0.5;
    const double BreathShortBelow = 0.3;

    /// Only real blood loss collapses circulation, not cold-slowed pumping; thirst's read scales as if it were the only loss.
    internal static BloodAndBreath Of(BodyState body, ReadOnlySpan<double> tissue, double thirstBloodReadPct)
    {
        double pumping = tissue[(int)BodyFunction.Blood], breath = tissue[(int)BodyFunction.Breath];
        return new(
            pumping * body.BloodPct * thirstBloodReadPct,
            breath,
            CirculationPct(body.BloodPct) * CirculationPct(thirstBloodReadPct),
            breath < BreathShortBelow ? breath / BreathShortBelow : 1);
    }

    internal double Conscious(double unscaledConsciousness) => unscaledConsciousness * LostBloodPct * ShortBreathPct;

    internal static double CirculationPct(double bloodPct) =>
        bloodPct < 1.0 ? Math.Max(0, (bloodPct - CirculationFailsBloodPct) / (1 - CirculationFailsBloodPct)) : 1;
}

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
        double weightEffect = -(Math.Pow(structuralRatio, 0.7) - 1.0);
        double sizeFactor = 1 - 0.03 * Math.Log2(body.WeightKg / SpeedReferenceWeightKg);

        // Each term held at zero: two below it would make a body faster under its pack.
        return (Math.Max(0, 1 + muscleDelta - fatPenalty + weightEffect), Math.Max(0, sizeFactor));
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

    internal static IReadOnlyList<(BodyFunction Function, double Pct)> ReadOut(BodyState body)
    {
        var c = Capacities.Of(body, out var feed);
        return [(BodyFunction.Moving, c.Moving), (BodyFunction.Manipulation, c.Manipulation), (BodyFunction.Breath, feed.Breath),
            (BodyFunction.Blood, feed.Blood), (BodyFunction.Consciousness, c.Consciousness), (BodyFunction.Sight, c.Sight),
            (BodyFunction.Hearing, c.Hearing)];
    }
}

/// The mean of the faculties but vision, each as its share of a fresh body of the species and sex, read with no
/// surroundings (no dark, wet or load). One a fresh body lacks (a wolf's dexterity) is left out.
internal static class Fitness
{
    static readonly int SexCount = Enum.GetValues<Sex>().Length;

    /// Built once on first use, by the type initializer: thread-safe.
    static readonly Faculties.FacultyRead[] Fresh = [.. Enum.GetValues<Species>().SelectMany(s => Enum.GetValues<Sex>().Select(sex =>
        Faculties.Unhindered(SpeciesTable.Average(s, sex))))];

    static Faculties.FacultyRead FreshOf(Species species, Sex sex) =>
        Fresh[(int)species * SexCount + (int)(species == Species.Human ? sex : Sex.Male)];

    /// A faculty as its share of a fresh body of the species and sex, read with no surroundings and held at
    /// one for a body better than fresh. Zero for a faculty a fresh body lacks (a wolf's dexterity).
    internal static double Share(BodyState body, Species species, Faculty faculty)
    {
        double whole = FreshOf(species, body.Sex).Of(faculty);
        return whole > 0 ? TissueReads.Clamp01(Faculties.Unhindered(body).Of(faculty) / whole) : 0;
    }

    internal static double Of(BodyState body, Species species)
    {
        var now = Faculties.Unhindered(body);
        var fresh = FreshOf(species, body.Sex);
        double sum = 0;
        int counted = 0;
        void Add(double faculty, double whole)
        {
            if (whole <= 0) return;
            sum += TissueReads.Clamp01(faculty / whole);
            counted++;
        }
        Add(now.Strength, fresh.Strength);
        Add(now.Speed, fresh.Speed);
        Add(now.Dexterity, fresh.Dexterity);
        Add(now.Perception, fresh.Perception);
        return sum / counted;
    }
}

/// Effects disable (consciousness can fall to nothing) but never kill: life is tissue and blood alone.
internal static class Alive
{
    internal static bool Is(BodyState body) => Vitality(body) > 0;

    internal static double Vitality(BodyState body) => Limit(body).Pct;

    /// Which of breath, blood and consciousness is lowest, and how low: what vitality is.
    internal static (BodyFunction Function, double Pct) Limit(BodyState body)
    {
        Span<double> c = stackalloc double[TissueReads.FunctionCount];
        TissueReads.Fill(body, TissueReads.NoEffects, c);
        var feed = BloodAndBreath.Of(body, c, thirstBloodReadPct: 1);
        (BodyFunction Function, double Pct) low = (BodyFunction.Breath, feed.Breath);
        if (feed.Blood < low.Pct) low = (BodyFunction.Blood, feed.Blood);
        double conscious = feed.Conscious(c[(int)BodyFunction.Consciousness]);
        if (conscious < low.Pct) low = (BodyFunction.Consciousness, conscious);
        return low;
    }
}

/// The screen's one read of a body's capacities, blood and breath, in the health panel's order (BodyTierTests).
public static class BodyReadOut
{
    public static IReadOnlyList<(BodyFunction Function, double Pct)> Of(BodyState body) => Faculties.ReadOut(body);

    public static IReadOnlyList<(Impairment Cause, double Pct)> ImpairedBy(BodyState body, BodyFunction function) => Faculties.ImpairedBy(body, function);
}
