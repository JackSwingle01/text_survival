namespace Survival;

/// A thing's water: how wet it is, and how much of that is ice. One too dry to freeze holds no ice.
public readonly record struct ItemWater(double WetLevel, double FrozenLevel = 0)
{
    public static ItemWater Of(double wet, double frozen) => new(wet, wet >= ItemEffects.Freezing.FromWetLevel ? Math.Clamp(frozen, 0, 1) : 0);

    public bool Stiff => FrozenLevel >= ItemEffects.Freezing.StiffFromLevel;
}
