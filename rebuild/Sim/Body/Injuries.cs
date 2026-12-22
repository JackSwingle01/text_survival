namespace Survival;

/// The rates Infection.cs steps by (injuries.json "infection" says what each is).
public sealed record InfectionRates(double FesterAboveLevel, double FeverAboveLevel, double BuildPerOpenHour, double DirtyBuildDelta,
    double BloodyBuildDelta, double FadePerHour, double FesterPerHour, double PainPerLevel, double FeverPerHour);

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
            DamageType.Poison or DamageType.Bleed => throw new ArgumentOutOfRangeException(nameof(type), type, "leaves no injury on a region"),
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
            TissueKind.Skin or TissueKind.Muscle => InjuryKind.Bruise,
        };
        region.Record(new Injury { Kind = kind, Site = kind == InjuryKind.Internal ? null : InjurySite.Whole }, tissue, 1 - Math.Max(0, condition));
        NameDeathIfDead(body, UnnamedInjuries);
    }
}
