namespace Survival;

/// GLOSSARY, Spoiling, Stagnant and Nauseous. The numbers are effects.json Nauseous's nausea row and items.json's nauseaChance.
public static class Nausea
{
    static NauseaDef Def => Effects.Nausea;

    /// Spoiling's chance and raw meat's own, either bringing it on: cooked meat keeps the first.
    public static double Chance(Resource food, double spoiling)
    {
        double fromSpoiling = spoiling >= Def.FromSpoilingLevel ? Def.ChanceAtSpoiled * (spoiling - Def.FromSpoilingLevel) / (1 - Def.FromSpoilingLevel) : 0;
        return 1 - (1 - fromSpoiling) * (1 - Items.Resources[food].NauseaChance);
    }

    public static double Chance(Inventory eaten, Resource food)
    {
        if (!Items.IsDiscrete(food)) return Chance(food, Effects.Severity(Items.AmountEffectsOf(eaten, food), EffectKind.Spoiling));
        var pieces = Items.PiecesOf(eaten, food).ToList();
        return pieces.Count == 0 ? Chance(food, 0) : pieces.Sum(p => p.Kg * Chance(food, p.Severity(EffectKind.Spoiling))) / pieces.Sum(p => p.Kg);
    }

    /// An NPC's (#432): the most spoiled piece still safe, then the least spoiled, so nothing is wasted and nothing sickens.
    public static IEnumerable<Piece> EatingOrder(IEnumerable<Piece> pieces) =>
        pieces.OrderBy(p => IsSafe(p) ? 0 : 1)
            .ThenBy(p => IsSafe(p) ? -Spoiling(p) : Spoiling(p))
            .ThenBy(p => p.Kg);

    static double Spoiling(Piece p) => p.Severity(EffectKind.Spoiling);

    static bool IsSafe(Piece p) => Spoiling(p) < Def.FromSpoilingLevel;

    public static bool TooSickToEat(BodyState body) => Effects.Severity(body, EffectKind.Nauseous) > Def.RefusesEatingAbove;

    public static int MinutesUntilCanEat(BodyState body) =>
        TooSickToEat(body)
            ? (int)Math.Ceiling((Effects.Severity(body, EffectKind.Nauseous) - Def.RefusesEatingAbove) / -Effects.SeverityPerHour(EffectKind.Nauseous) * 60)
            : 0;

    public const string TooSick = "too sick to eat";

    internal static bool AfterMeal(BodyState body, Resource food, Inventory eaten, Rng rng) => Roll(body, Chance(eaten, food), rng);

    public static double DrinkChance(double stagnant, double liters) =>
        stagnant <= 0 || liters <= 0 ? 0 : 1 - Math.Pow(1 - Def.StagnantChancePerLiter * Math.Min(stagnant, 1), liters);

    /// The least water priority at which someone with hands drinks Stagnant water.
    public static Priority StagnantDrunkFrom => Def.StagnantDrunkFrom;

    internal static bool AfterDrink(BodyState body, double stagnant, double liters, Rng rng) => Roll(body, DrinkChance(stagnant, liters), rng);

    /// Draws only when the meal or drink could bring it on. Only an onset empties the stomach; returns whether there was one.
    static bool Roll(BodyState body, double chance, Rng rng)
    {
        if (chance <= 0 || rng.NextDouble() >= chance) return false;
        bool onset = !Effects.Has(body, EffectKind.Nauseous);
        Effects.Add(body, EffectKind.Nauseous, Def.OnsetSeverity);
        if (!onset) return false;
        body.CaloriesKcal *= 1 - Def.StomachLostLevel;
        body.HydrationMl = Math.Max(0, body.HydrationMl - Def.WaterLostMl);
        return true;
    }
}
