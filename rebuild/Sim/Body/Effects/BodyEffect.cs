namespace Survival;

/// An ongoing process on a body. Distinct from tissue damage: stopping a bleed does not mend the leg.
public sealed class BodyEffect
{
    public required EffectKind Kind { get; init; }
    public double Severity { get; set; }
    /// Latches once severity passes the definition's threshold, even by worsening; such effects fade to a floor, never away, until treated.
    public bool RequiresTreatment { get; set; }
    /// A draught's effect holds its severity this long, then ends (Effects.Give); null for every other effect.
    public double? MinutesLeft { get; set; }
}
