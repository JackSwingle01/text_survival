namespace Survival;

/// Effects disable (consciousness can fall to nothing) but never kill: life is tissue and blood, as thirst thins it.
/// Thirst's read never reaches nothing, so it lowers vitality and cannot end it.
internal static class Alive
{
    internal static bool Is(BodyState body) => Vitality(body) > 0;

    internal static double Vitality(BodyState body) => Limit(body).Pct;

    /// Which of breath, blood and consciousness is lowest, and how low: what vitality is.
    internal static (BodyFunction Function, double Pct) Limit(BodyState body)
    {
        Span<double> c = stackalloc double[TissueReads.FunctionCount];
        TissueReads.Fill(body, TissueReads.NoEffects, c);
        var feed = BloodAndBreath.Of(body, c, Deprivations.BloodReadPct(body));
        (BodyFunction Function, double Pct) low = (BodyFunction.Breath, feed.Breath);
        if (feed.Blood < low.Pct) low = (BodyFunction.Blood, feed.Blood);
        double conscious = feed.Conscious(c[(int)BodyFunction.Consciousness]);
        if (conscious < low.Pct) low = (BodyFunction.Consciousness, conscious);
        return low;
    }
}
