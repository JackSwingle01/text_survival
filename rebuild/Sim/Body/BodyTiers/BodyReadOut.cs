namespace Survival;

/// The screen's one read of a body's capacities, blood and breath, in the health panel's order (BodyTierTests).
public static class BodyReadOut
{
    public static IReadOnlyList<(BodyFunction Function, double Pct)> Of(BodyState body) => Faculties.ReadOut(body);

    /// What one effect takes from each body function now, as a share: its row times its severity, less what masks it.
    public static IReadOnlyList<(BodyFunction Function, double Delta)> TakenBy(BodyState body, BodyEffect effect) => Faculties.EffectDeltasOf(body, effect);

    public static IReadOnlyList<(Impairment Cause, double Pct)> ImpairedBy(BodyState body, BodyFunction function) => Faculties.ImpairedBy(body, function);
}
