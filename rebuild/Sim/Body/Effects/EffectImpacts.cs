namespace Survival;

/// What one effect does to a body now beside its body functions: the core's °F and the water's ml an hour, and the
/// shares added to body heat and healing.
public sealed record EffectImpacts(double CoreTempFPerHour, double WaterMlPerHour, double MetabolicHeatDelta, double HealingDelta);
