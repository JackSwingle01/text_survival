namespace Survival;

public sealed record InjuryHealing(IReadOnlyDictionary<InjuryKind, double> HealDays, IReadOnlyDictionary<InjuryKind, double> SkinDays)
{
    /// One time for every kind and tissue: an animal's.
    public static InjuryHealing Flat(double days) =>
        new(new System.Collections.ObjectModel.ReadOnlyDictionary<InjuryKind, double>(Enum.GetValues<InjuryKind>().ToDictionary(k => k, _ => days)),
            new System.Collections.ObjectModel.ReadOnlyDictionary<InjuryKind, double>(new Dictionary<InjuryKind, double>()));

    public double DaysFor(InjuryKind kind, TissueKind tissue) =>
        tissue == TissueKind.Skin && SkinDays.TryGetValue(kind, out double skin) ? skin : HealDays[kind];
}
