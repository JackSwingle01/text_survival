namespace Survival;

public sealed class DamageResult
{
    public string HitRegion { get; set; } = "";
    public string? OrganHit { get; set; }
    public double DamageAbsorbed { get; set; }
    public double RegionConditionBefore { get; set; }
    public double RegionConditionAfter { get; set; }
    public double TotalDamageDealt => RegionConditionBefore - RegionConditionAfter;
    public List<(string Tissue, double ConditionLost)> TissuesDamaged { get; } = [];
    /// Already set on the blow's injury.
    public double BleedingLevel { get; set; }
    /// Already applied to the body; listed so the caller can narrate them.
    public List<(EffectKind Kind, double Severity)> TriggeredEffects { get; } = [];
    /// The injury the blow left on the body; null when clothing took it all, or it was blood alone.
    public Injury? Injury { get; set; }

    internal Injured StampLanded(long minute, AgentId who, TileId tile, DamageInfo hit)
    {
        if (Injury != null) Injury.Dealt = minute;
        return new Injured(minute, who, tile, HitRegion, hit.Type, hit.Amount, Injury?.Kind, Injury?.Site, hit.By);
    }
}
