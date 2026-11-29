using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Survival;

[JsonConverter(typeof(JsonStringEnumConverter<InjuryKind>))]
public enum InjuryKind { Cut, Puncture, Burn, Bruise, Fracture, Internal }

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
    readonly Dictionary<string, double> damage = [];
    public IReadOnlyDictionary<string, double> Damage { get => damage; init => damage = new(value); }

    /// Skin broken by a cut, a puncture or a burn, until its skin damage falls to OpenSkinLevel.
    [JsonIgnore] public bool IsOpen => Kind is InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn
        && damage.TryGetValue("Skin", out double skin) && skin > OpenSkinLevel;
    [JsonIgnore] public bool IsHealed => damage.Count == 0;

    public const double OpenSkinLevel = 0.01;

    internal void Add(string tissue, double lost) => damage[tissue] = damage.GetValueOrDefault(tissue) + lost;

    /// Lowers its damage to one tissue by up to pct and returns how much it lowered; a tissue left whole is dropped.
    internal double Lower(string tissue, double pct)
    {
        if (!damage.TryGetValue(tissue, out double d)) return 0;
        if (pct >= d - Tissue.DestroyedResidueLevel)
        {
            damage.Remove(tissue);
            return d;
        }
        damage[tissue] = d - pct;
        return pct;
    }
}

public static partial class Body
{
    /// Losses go on the blow's injury as each tissue takes them, so the blow's own later reads see them.
    readonly record struct Wounding(Region Region, Injury Injury)
    {
        public void Lose(Tissue tissue, double lost)
        {
            if (lost <= 0) return;
            Region.Record(Injury, tissue, lost);
            if (Injury.Kind == InjuryKind.Bruise && tissue.Kind == TissueKind.Bone) Injury.Kind = InjuryKind.Fracture;
        }
    }

    /// Internal harm goes on the region's one internal injury; a blow makes a new one at a site chosen by size.
    static Injury InjuryFor(BodyState body, Region region, DamageType type, Rng rng)
    {
        var kind = type switch
        {
            DamageType.Sharp => InjuryKind.Cut,
            DamageType.Pierce => InjuryKind.Puncture,
            DamageType.Burn => InjuryKind.Burn,
            DamageType.Blunt => InjuryKind.Bruise,
            DamageType.Internal or DamageType.Poison => InjuryKind.Internal,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "leaves no injury on a region"),
        };
        if (kind == InjuryKind.Internal) return region.InternalInjury ?? new Injury { Kind = kind };
        return new Injury { Kind = kind, Site = SiteOf(body, region, rng) };
    }

    /// Weighted by size, from a copy of the stream mixed with the region and its injury count: a fight draws as before.
    static InjurySite SiteOf(BodyState body, Region region, Rng rng)
    {
        (InjurySite Site, double Weight)[]? sites = region.Name.Contains("Arm") ? ArmSites : region.Name.Contains("Leg") ? LegSites : null;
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

    /// The injury as the body screen names it: "a deep cut on the left forearm", "a fracture of the right shin".
    public static string Describe(Region region, Injury injury)
    {
        string where = injury.Site is InjurySite site and not InjurySite.Whole
            ? Regex.Replace(region.Name, "Arm|Leg", SiteName(site)).ToLowerInvariant()
            : region.Name.ToLowerInvariant();
        bool deep = injury.Damage.Keys.Any(t => t != "Skin");
        return injury.Kind switch
        {
            InjuryKind.Cut or InjuryKind.Puncture or InjuryKind.Burn =>
                $"a {(deep ? "deep" : "shallow")} {injury.Kind.ToString().ToLowerInvariant()} on the {where}",
            InjuryKind.Bruise => $"a {(deep ? "deep " : "")}bruise on the {where}",
            InjuryKind.Fracture => $"a fracture of the {where}",
            InjuryKind.Internal => $"harm to the {string.Join(" and ", injury.Damage.Keys).ToLowerInvariant()}",
            _ => throw new ArgumentOutOfRangeException(nameof(injury), injury.Kind, null),
        };
    }

    static string SiteName(InjurySite site) => site switch
    {
        InjurySite.UpperArm => "upper arm",
        _ => site.ToString(),
    };
}
