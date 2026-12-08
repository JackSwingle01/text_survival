namespace Survival;

/// What a step's exposure does to one effect: a level sets it (zero removes), anything else worsens it to at least the severity.
public readonly record struct EffectDrive(EffectKind Kind, double Severity, bool IsLevel = false)
{
    public static EffectDrive Worsen(EffectKind kind, double severity) => new(kind, severity);
    public static EffectDrive Level(EffectKind kind, double severity) => new(kind, severity, IsLevel: true);
}
