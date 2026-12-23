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
    public required double StructuralKg { get; set; }
    public required double FatKg { get; set; }
    public required double MuscleKg { get; set; }
    public double CoreTempF { get; set; } = Body.BaseCoreTempF;
    public double HandsSkinC { get; set; } = Body.WarmSkinC;
    public double FeetSkinC { get; set; } = Body.WarmSkinC;
    public bool WetTold { get; set; }
    public double CaloriesKcal { get; set; } = 1500;
    public double SleepDebtMinutes { get; set; } = 60;
    public double HydrationMl { get; set; } = 3000;
    public double CompanyPct { get; set; } = 1;
    /// Body.Update sees no world clock, so Well fed counts its hungerless minutes here.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int MinutesWithoutHunger { get; set; }
    public double ClothingHeatBufferPct { get; set; } = 0.3;
    /// The one stored value of the fight energy model; everything else is derived.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double SprintSpentLevel { get; set; }
    public List<BodyEffect> Effects { get; init; } = [];
    /// A headless fight's rounds move this ahead of the clock, and a calm animal's stride the next, which holds no wounds; no minute is lived twice.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long WoundsLivedThroughMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long StrideLivedThroughMinute { get; set; }
    /// The cause if it bleeds out later; cleared once the wounds it dealt have healed.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? WoundedBy { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DiedMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? DeathCause { get; set; }
    /// Weighted by the air's rot factor as a carcass's are (Remains.Minute).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double EffectiveHoursDead { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double PickedKg { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Species>? EatenBy { get; set; }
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
