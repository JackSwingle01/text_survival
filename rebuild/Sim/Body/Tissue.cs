using System.Text.Json.Serialization;

namespace Survival;

/// One layer or organ. Toughness: units of damage that destroy it whole at the reference weight (Body.EffectiveToughness).
public sealed class Tissue
{
    public required string Name { get; init; }
    public required TissueKind Kind { get; init; }
    /// One minus its injuries' damage (Region.Injuries), never stored; a residue under DestroyedResidueLevel reads 0.
    [JsonIgnore] public double Condition => DamageLevel >= 1 - DestroyedResidueLevel ? 0 : 1 - DamageLevel;
    public double Toughness { get; set; } = 1.0;
    public BodyFunction? Provides { get; init; }
    public double ProvidesAmount { get; init; }
    /// Eyes and ears: hit by anything that reaches the region at all.
    public bool IsExternal { get; init; }

    /// Kept by its region as each injury changes (Region.Recount).
    internal double DamageLevel;

    internal const double DestroyedResidueLevel = 1e-12;
}
