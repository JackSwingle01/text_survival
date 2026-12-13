namespace Survival;

/// What a forage table holds of each pasture field at density 1, in an average tile's grazing intake; none by default.
public readonly record struct PastureShares(double Grass, double Shrub)
{
    public double this[Pasture field] => field == Pasture.Grass ? Grass : Shrub;
}
