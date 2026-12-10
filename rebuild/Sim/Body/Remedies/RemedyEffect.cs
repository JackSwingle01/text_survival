namespace Survival;

/// What one use of a remedy does, as the use screen shows it and the use applies; a draught's is its Changes and the water it gives.
public sealed record RemedyEffect(double BleedingLevelBefore, double BleedingLevelAfter, double DressedHours,
    double InfectionLevelBefore = 0, double InfectionLevelAfter = 0)
{
    public IReadOnlyList<EffectChange> Changes { get; init; } = [];
    public double HydrationMlBefore { get; init; }
    public double HydrationMlAfter { get; init; }

    public bool Equals(RemedyEffect? other) => other is not null && BleedingLevelBefore == other.BleedingLevelBefore
        && BleedingLevelAfter == other.BleedingLevelAfter && DressedHours == other.DressedHours && InfectionLevelBefore == other.InfectionLevelBefore
        && InfectionLevelAfter == other.InfectionLevelAfter && Changes.SequenceEqual(other.Changes)
        && HydrationMlBefore == other.HydrationMlBefore && HydrationMlAfter == other.HydrationMlAfter;

    public override int GetHashCode() => HashCode.Combine(BleedingLevelBefore, BleedingLevelAfter, DressedHours, InfectionLevelBefore, InfectionLevelAfter,
        Changes.Count, HydrationMlBefore, HydrationMlAfter);
}
