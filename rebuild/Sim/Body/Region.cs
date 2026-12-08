using System.Text.Json.Serialization;

namespace Survival;

public sealed class Region : IJsonOnDeserialized
{
    public required string Name { get; init; }
    /// Relative chance of being hit; regions sum to roughly 100.
    public required double Coverage { get; init; }
    public required Tissue Skin { get; init; }
    public required Tissue Muscle { get; init; }
    public required Tissue Bone { get; init; }
    public List<Tissue> Organs { get; init; } = [];
    readonly List<Injury> injuries = [];
    /// Set only by a load, which counts its tissues' damage again (OnDeserialized).
    [JsonInclude] public IReadOnlyList<Injury> Injuries { get => injuries; private init => injuries = [.. value]; }

    /// Weakest layer; organs are excluded: they show up as vitality, not wounds.
    [JsonIgnore] public double Condition => Math.Min(Skin.Condition, Math.Min(Muscle.Condition, Bone.Condition));
    [JsonIgnore] public bool IsDestroyed => Condition <= 0;
    [JsonIgnore] public IEnumerable<Tissue> Layers => [Skin, Muscle, Bone];
    [JsonIgnore] public bool IsArm => Name.Contains("Arm");
    [JsonIgnore] public bool IsLeg => Name.Contains("Leg");

    /// How bad an injury is, 0 to 1, as its words on the body screen grade it: what it took from the skin counts least,
    /// then muscle, then bone, then an organ, and what it bleeds counts as much as bone. A light cut is about 0.03, a
    /// wolf's bite to the leg about 0.3, a spear through the chest 1 (Host's InjuryDto, the page's hit feedback).
    public double SeverityOf(Injury injury) => Math.Clamp(injury.Damage.Sum(d => d.Value * DepthWeight(d.Key)) + injury.BleedingLevel, 0, 1);

    const double SkinWeight = 0.3, MuscleWeight = 0.6, BoneWeight = 1.0, OrganWeight = 1.5;
    double DepthWeight(string tissue) => tissue == Skin.Name ? SkinWeight : tissue == Muscle.Name ? MuscleWeight : tissue == Bone.Name ? BoneWeight : OrganWeight;

    internal void Record(Injury injury, Tissue tissue, double lost)
    {
        if (!injuries.Contains(injury)) injuries.Add(injury);
        injury.Add(tissue.Name, lost);
        Recount(tissue);
    }

    /// Gives back conditionDelta of the tissue's condition, oldest injury first, and returns how much; a healed injury is removed.
    internal double Mend(Tissue tissue, double conditionDelta)
    {
        double mendable = Mendable(tissue), given = 0;
        bool whole = conditionDelta >= mendable - Tissue.DestroyedResidueLevel;
        for (int i = 0; i < injuries.Count && (whole || conditionDelta > given); i++)
            given += injuries[i].Lower(tissue.Name, whole ? double.PositiveInfinity : conditionDelta - given);
        injuries.RemoveAll(i => i.IsHealed);
        Recount(tissue);
        return given;
    }

    internal double Mendable(Tissue tissue)
    {
        double sum = 0;
        foreach (var i in injuries) if (!i.Festers && i.Damage.TryGetValue(tissue.Name, out double d)) sum += d;
        return sum;
    }

    internal void Heal(double days, InjuryHealing healing)
    {
        if (injuries.Count == 0) return;
        HealTissue(Skin, days, healing);
        HealTissue(Muscle, days, healing);
        HealTissue(Bone, days, healing);
        foreach (var o in Organs) if (o.Condition > 0) HealTissue(o, days, healing);
        injuries.RemoveAll(i => i.IsHealed);
    }

    void HealTissue(Tissue tissue, double days, InjuryHealing healing)
    {
        if (tissue.DamageLevel <= 0) return;
        foreach (var i in injuries) i.Lower(tissue.Name, days / healing.DaysFor(i.Kind, tissue.Kind));
        Recount(tissue);
    }

    /// Each injury clots and wears its dressing over the minutes given; an injury mended and clotted is removed.
    internal void Clot(double minutes, double wetLevel)
    {
        foreach (var i in injuries) i.Clot(minutes, Remedies.WearFactor(i.Dressed, wetLevel));
        injuries.RemoveAll(i => i.IsHealed);
    }

    /// Puts a remedy's outcome on one of its injuries (Remedies.Use); one left clotted and mended is removed.
    internal void Dress(Injury injury, double bleedingLevel, Dressed? dressed, double? infectionLevel = null)
    {
        if (!injuries.Contains(injury)) throw new ArgumentException($"the injury is not on the {Name}", nameof(injury));
        injury.Dress(bleedingLevel, infectionLevel ?? injury.InfectionLevel, dressed);
        injuries.RemoveAll(i => i.IsHealed);
    }

    /// For tests and the tuner: an injury that did no damage, such as a bleed set by hand.
    internal void Add(Injury injury) => injuries.Add(injury);

    [JsonIgnore]
    internal Injury? FrostbiteInjury => injuries.FirstOrDefault(i => i.Kind == InjuryKind.Frostbite);

    [JsonIgnore]
    internal Injury? InternalInjury
    {
        get
        {
            foreach (var i in injuries) if (i.Kind == InjuryKind.Internal) return i;
            return null;
        }
    }

    void Recount(Tissue tissue)
    {
        double sum = 0;
        foreach (var i in injuries) if (i.Damage.TryGetValue(tissue.Name, out double d)) sum += d;
        tissue.DamageLevel = sum;
    }

    void IJsonOnDeserialized.OnDeserialized()
    {
        Recount(Skin);
        Recount(Muscle);
        Recount(Bone);
        foreach (var o in Organs) Recount(o);
    }
}
