namespace Survival;

/// How far eyes reach from where they are: the budget is what full light gives, cut by how little light shows the tile
/// looked at; the floor is what the dark never takes. DarkSightPct is the share of the budget these eyes keep in full dark.
public readonly record struct SightReach(double BudgetTiles, double FloorTiles, double DarkSightPct)
{
    public static SightReach operator *(SightReach reach, double factor) =>
        reach with { BudgetTiles = reach.BudgetTiles * factor, FloorTiles = reach.FloorTiles * factor };

    public static SightReach operator /(SightReach reach, double by) => reach * (1 / by);

    public double MostTiles => Math.Max(BudgetTiles, FloorTiles);

    public double BudgetAt(double shownPct) => BudgetTiles * (DarkSightPct + (1 - DarkSightPct) * shownPct);

    public double TilesAt(double shownPct) => Math.Max(FloorTiles, BudgetAt(shownPct));
}
