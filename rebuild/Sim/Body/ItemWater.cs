namespace Survival;

/// A thing's water: how wet it is, and how much of all it holds is ice. One that holds too little to freeze holds no ice.
public readonly record struct ItemWater(double WetLevel, double FrozenLevel = 0)
{
    public static ItemWater Of(Resource r, double wet, double frozen) => new(wet, ItemEffects.Freezes(r, wet) ? Math.Clamp(frozen, 0, 1) : 0);

    public bool Stiff => FrozenLevel >= ItemEffects.Freezing.StiffFromLevel;
}
