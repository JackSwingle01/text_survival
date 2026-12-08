namespace Survival;

// Each tier reads only those below (BodyTierTests); Body's faculties, fitness and life are the interface over them.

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
