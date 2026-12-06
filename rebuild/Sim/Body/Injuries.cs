using System.Text.Json.Serialization;

namespace Survival;

[JsonConverter(typeof(JsonStringEnumConverter<InjuryKind>))]
public enum InjuryKind { Cut, Puncture, Burn, Bruise, Fracture, Internal, Frostbite }

/// Where on its region an injury is; Whole is the region itself (head, chest, abdomen, a torso).
[JsonConverter(typeof(JsonStringEnumConverter<InjurySite>))]
public enum InjurySite { Whole, Hand, Forearm, UpperArm, Foot, Shin, Thigh }

/// GLOSSARY, Injury: condition taken from each tissue reached, by name. Internal harm is one per region, with no site.
/// Changed only through its region, which keeps its tissues' conditions in step (Region.Record, Region.Mend).
public sealed class Injury
{
    [JsonInclude] public InjuryKind Kind { get; internal set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public InjurySite? Site { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WoundMaker? Maker { get; init; }
    /// What dealt it, carried from the blow (an internal injury takes its latest blow's).
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Cause? By { get; internal set; }
    /// The minute its latest blow landed, where the blow was dealt in the world (Body.Injure, a fight); null for harm that creeps in.
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Dealt { get; internal set; }
    readonly Dictionary<string, double> damage = [];
    public IReadOnlyDictionary<string, double> Damage { get => damage; init => damage = new(value); }
    /// Of a full bleed (GLOSSARY, Bleeding), set when the blow lands; it clots on its own.
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double BleedingLevel { get; internal set; }
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dressed? Dressed { get; internal set; }
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double InfectionLevel { get; internal set; }

    /// Skin broken by a cut, a puncture, a burn or frostbite, until its skin damage falls to OpenSkinLevel.
    [JsonIgnore]
    public bool IsOpen => Kind is InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn or InjuryKind.Frostbite
        && damage.TryGetValue("Skin", out double skin) && skin > OpenSkinLevel;
    [JsonIgnore] public bool IsHealed => damage.Count == 0 && BleedingLevel <= 0;
    [JsonIgnore] public bool Festers => InfectionLevel > Infection.FesterAboveLevel;

    public const double OpenSkinLevel = 0.01;

    internal void Bleed(double level) => BleedingLevel = Math.Min(1, BleedingLevel + level);

    internal void Clot(double minutes, double wearFactor)
    {
        BleedingLevel = Bleeding.LevelIn(this, minutes / 60, wearFactor);
        if (Dressed is { } d) Dressed = d.MinutesLeft > minutes * wearFactor ? d with { MinutesLeft = d.MinutesLeft - minutes * wearFactor } : null;
    }

    internal void Dress(double bleedingLevel, double infectionLevel, Dressed? dressed)
    {
        BleedingLevel = bleedingLevel;
        InfectionLevel = infectionLevel;
        Dressed = dressed;
    }

    internal void Add(string tissue, double lost) => damage[tissue] = damage.GetValueOrDefault(tissue) + lost;

    /// Lowers its damage to one tissue by up to conditionDelta and returns how much; a tissue left whole is dropped. Not while it festers.
    internal double Lower(string tissue, double conditionDelta)
    {
        if (Festers || !damage.TryGetValue(tissue, out double d)) return 0;
        if (conditionDelta >= d - Tissue.DestroyedResidueLevel)
        {
            damage.Remove(tissue);
            return d;
        }
        damage[tissue] = d - conditionDelta;
        return conditionDelta;
    }
}

public sealed record InjuryHealing(IReadOnlyDictionary<InjuryKind, double> HealDays, IReadOnlyDictionary<InjuryKind, double> SkinDays)
{
    /// One time for every kind and tissue: an animal's.
    public static InjuryHealing Flat(double days) =>
        new(new System.Collections.ObjectModel.ReadOnlyDictionary<InjuryKind, double>(Enum.GetValues<InjuryKind>().ToDictionary(k => k, _ => days)),
            new System.Collections.ObjectModel.ReadOnlyDictionary<InjuryKind, double>(new Dictionary<InjuryKind, double>()));

    public double DaysFor(InjuryKind kind, TissueKind tissue) =>
        tissue == TissueKind.Skin && SkinDays.TryGetValue(kind, out double skin) ? skin : HealDays[kind];
}

/// The rates Infection.cs steps by (injuries.json "infection" says what each is).
public sealed record InfectionRates(double FesterAboveLevel, double FeverAboveLevel, double BuildPerOpenHour, double DirtyBuildDelta,
    double BloodyBuildDelta, double FadePerHour, double FesterPerHour, double PainPerLevel, double FeverPerHour);

/// A dressing on an injury: what it is, and the minutes it has left while dry (Remedies.WearFactor).
public sealed record Dressed(Resource Remedy, double MinutesLeft);

public static partial class Body
{
    /// Losses go on the blow's injury as each tissue takes them, so the blow's own later reads see them.
    readonly record struct Blow(Region Region, Injury Injury)
    {
        public void Lose(Tissue tissue, double lost)
        {
            if (lost <= 0) return;
            Region.Record(Injury, tissue, lost);
            if (Injury.Kind == InjuryKind.Bruise && tissue.Kind == TissueKind.Bone) Injury.Kind = InjuryKind.Fracture;
        }
    }

    /// Internal harm goes on the region's one internal injury; a blow makes a new one at a site chosen by size.
    static Injury InjuryFor(BodyState body, Region region, DamageType type, WoundMaker? maker, Cause? by, Rng rng)
    {
        var kind = type switch
        {
            DamageType.Sharp => InjuryKind.Cut,
            DamageType.Pierce => InjuryKind.Puncture,
            DamageType.Burn => InjuryKind.Burn,
            DamageType.Blunt => InjuryKind.Bruise,
            DamageType.Internal => InjuryKind.Internal,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "leaves no injury on a region"),
        };
        if (kind == InjuryKind.Internal)
        {
            var inside = region.InternalInjury ?? new Injury { Kind = kind };
            inside.By = by ?? inside.By;
            return inside;
        }
        return new Injury { Kind = kind, Site = SiteOf(body, region, rng), Maker = maker, By = by };
    }

    /// Weighted by size, from a copy of the stream mixed with the region and its injury count: a fight draws as before.
    static InjurySite SiteOf(BodyState body, Region region, Rng rng)
    {
        (InjurySite Site, double Weight)[]? sites = region.IsArm ? ArmSites : region.IsLeg ? LegSites : null;
        if (sites == null) return InjurySite.Whole;
        ulong mix = (ulong)body.Regions.IndexOf(region) * 0x9E3779B97F4A7C15 ^ (ulong)region.Injuries.Count * 0xBF58476D1CE4E5B9;
        double roll = new Rng { State = rng.State ^ SiteStreamKey ^ mix }.NextDouble();
        foreach (var (site, weight) in sites)
        {
            roll -= weight;
            if (roll < 0) return site;
        }
        return sites[^1].Site;
    }

    const ulong SiteStreamKey = 0x51735173_51735173;
    static readonly (InjurySite, double)[] ArmSites = [(InjurySite.Hand, 0.25), (InjurySite.Forearm, 0.35), (InjurySite.UpperArm, 0.40)];
    static readonly (InjurySite, double)[] LegSites = [(InjurySite.Foot, 0.20), (InjurySite.Shin, 0.35), (InjurySite.Thigh, 0.45)];

    /// For tests and the tuner: the tissue's damage is replaced by one injury that leaves it at condition.
    internal static void SetCondition(BodyState body, Tissue tissue, double condition)
    {
        var region = body.Regions.FirstOrDefault(r => r.Layers.Contains(tissue) || r.Organs.Contains(tissue))
            ?? throw new ArgumentException($"{tissue.Name} is on no region of this body", nameof(tissue));
        foreach (var i in region.Injuries) if (i.Damage.ContainsKey(tissue.Name)) i.InfectionLevel = 0;
        region.Mend(tissue, double.PositiveInfinity);
        if (condition >= 1) return;
        var kind = tissue.Kind switch
        {
            TissueKind.Organ => InjuryKind.Internal,
            TissueKind.Bone => InjuryKind.Fracture,
            _ => InjuryKind.Bruise,
        };
        region.Record(new Injury { Kind = kind, Site = kind == InjuryKind.Internal ? null : InjurySite.Whole }, tissue, 1 - Math.Max(0, condition));
    }
}
