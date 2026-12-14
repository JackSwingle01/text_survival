namespace Survival;

/// What a forage table holds of each pasture field at density 1, in an average tile's grazing intake; none by default.
public readonly record struct PastureShares(double Grass, double Shrub)
{
    public double this[Pasture field] => field == Pasture.Grass ? Grass : Shrub;

    /// None of an item: only a field is pasture.
    public double Of(Fodder f) => f.Field is Pasture p ? this[p] : 0;
}
