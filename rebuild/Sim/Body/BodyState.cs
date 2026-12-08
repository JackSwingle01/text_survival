using System.Text.Json.Serialization;

namespace Survival;

/// Capacities and abilities are derived from this, never stored.
public sealed class BodyState
{
    public required BodyKind Kind { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public Sex Sex { get; init; }
    public required List<Region> Regions { get; init; }
    /// Of Body.BloodVolumeMl; circulation collapses at 0.5.
    public double BloodPct { get; set; } = 1.0;
    /// Bone, organs, water: everything that is neither fat nor muscle.
    public required double StructuralKg { get; set; }
    public required double FatKg { get; set; }
    public required double MuscleKg { get; set; }
    public double CoreTempF { get; set; } = Body.BaseCoreTempF;
    public bool WetTold { get; set; }
    public double CaloriesKcal { get; set; } = 1500;
    public double SleepDebtMinutes { get; set; } = 60;
    public double HydrationMl { get; set; } = 3000;
    /// Minutes lived in a row without the Hungry effect, what Well fed waits on (Body.Update sees no world clock).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MinutesWithoutHunger { get; set; }
    /// Warmth stored in clothing's thermal mass, 0-1 of what it can hold.
    public double ClothingHeatBufferPct { get; set; } = 0.3;
    /// Sprint reserve spent, 0 full to 1 empty (Body.SprintReservePct); refills every minute lived.
    /// The one stored value of the fight energy model; everything else is derived.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double SprintSpentLevel { get; set; }
    public List<BodyEffect> Effects { get; init; } = [];
    /// The last world minute this body's wounds have lived (0: none yet); a headless fight's rounds move
    /// it ahead of the clock. A minute up to this one is not lived again: every minute exactly once.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long WoundsLivedThroughMinute { get; set; }
    /// Who last hurt it in a fight, and with what: the cause if it bleeds out later. Cleared once mended.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? WoundedBy { get; set; }
    /// When it died (Body.MarkDead), and of what: kept the moment the fatal damage lands (Body.Damage).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DiedMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? DeathCause { get; set; }
    /// Hours dead, each weighted by the air's rot factor as a carcass's are (Remains.Minute): what its staging reads.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double EffectiveHoursDead { get; set; }
    /// Kg of flesh scavengers have picked off since it died (Remains.Pick); a picked body goes to bones sooner.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double PickedKg { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Species>? EatenBy { get; set; }
    /// Clothing belongs to the body it is on.
    public List<Gear> Worn { get; init; } = [];
    [JsonIgnore] public double ClothingClo => Items.ClothingClo(Worn);
    [JsonIgnore] public double ClothingWeightKg => Items.ClothingWeightKg(Worn);

    [JsonIgnore] public double WeightKg => StructuralKg + FatKg + MuscleKg;
    [JsonIgnore] public double FatPct => FatKg / WeightKg;
    [JsonIgnore] public double MusclePct => MuscleKg / WeightKg;
    [JsonIgnore] public double CaloriesPct => CaloriesKcal / Body.CaloriesCapacityKcal(this);
    [JsonIgnore] public double HydrationPct => HydrationMl / Body.MaxHydrationMlOf(this);

    public static BodyState Create(BodyKind kind, double weightKg, double fatPct, double musclePct, Sex sex = Sex.Male) => new()
    {
        Kind = kind,
        Sex = sex,
        Regions = kind == BodyKind.Human ? Body.HumanRegions() : Body.QuadrupedRegions(),
        FatKg = weightKg * fatPct,
        MuscleKg = weightKg * musclePct,
        StructuralKg = weightKg * (1 - fatPct - musclePct),
    };

    public static BodyState BaselineHuman(Sex sex = Sex.Male)
    {
        var row = SpeciesTable.Of(Species.Human);
        var b = sex == Sex.Female && row.Female is PersonBuild female
            ? Create(BodyKind.Human, female.WeightKg, female.FatPct, female.MusclePct, sex)
            : Create(BodyKind.Human, row.WeightKg, row.FatPct, row.MusclePct);
        b.Worn.AddRange(Items.StartingClothes());
        return b;
    }
}
