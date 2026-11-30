namespace Survival;

/// GLOSSARY, Decay and Nauseous. The numbers are effects.json Nauseous's nausea row and items.json's nauseaChance.
public static class Nausea
{
    static NauseaDef Def => Effects.Nausea;

    public static bool GoingOff(double decay) => decay >= Def.GoingOffDecayLevel;

    /// The decay's chance and raw meat's own, either bringing it on: cooked meat keeps the first.
    public static double Chance(Resource food, double decay)
    {
        double fromDecay = GoingOff(decay) ? Def.ChanceAtSpoiled * (decay - Def.GoingOffDecayLevel) / (1 - Def.GoingOffDecayLevel) : 0;
        return 1 - (1 - fromDecay) * (1 - Items.Resources[food].NauseaChance);
    }

    public static double Chance(Inventory eaten, Resource food)
    {
        var pieces = Items.PiecesOf(eaten, food).ToList();
        return pieces.Count == 0 ? Chance(food, 0) : pieces.Sum(p => p.Kg * Chance(food, p.DecayLevel)) / pieces.Sum(p => p.Kg);
    }

    public static bool TooSickToEat(BodyState body) => Effects.Severity(body, EffectKind.Nauseous) > Def.RefusesEatingAbove;

    public static int MinutesUntilCanEat(BodyState body) =>
        TooSickToEat(body)
            ? (int)Math.Ceiling((Effects.Severity(body, EffectKind.Nauseous) - Def.RefusesEatingAbove) / -Effects.SeverityPerHour(EffectKind.Nauseous) * 60)
            : 0;

    public const string TooSick = "too sick to eat";

    /// Draws only when the meal could bring it on. Only an onset empties the stomach; returns whether there was one.
    internal static bool AfterMeal(BodyState body, Resource food, Inventory eaten, Rng rng)
    {
        double chance = Chance(eaten, food);
        if (chance <= 0 || rng.NextDouble() >= chance) return false;
        bool onset = !Effects.Has(body, EffectKind.Nauseous);
        Effects.Add(body, EffectKind.Nauseous, Def.OnsetSeverity);
        if (!onset) return false;
        body.CaloriesKcal *= 1 - Def.StomachLostLevel;
        body.HydrationMl = Math.Max(0, body.HydrationMl - Def.WaterLostMl);
        return true;
    }
}
