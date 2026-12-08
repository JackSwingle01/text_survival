namespace Survival;

/// The screen's one read of a body's capacities, blood and breath, in the health panel's order (BodyTierTests).
public static class BodyReadOut
{
    public static IReadOnlyList<(BodyFunction Function, double Pct)> Of(BodyState body) => Faculties.ReadOut(body);

    public static IReadOnlyList<(Impairment Cause, double Pct)> ImpairedBy(BodyState body, BodyFunction function) => Faculties.ImpairedBy(body, function);
}
