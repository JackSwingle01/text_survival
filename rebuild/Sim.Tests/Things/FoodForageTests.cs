namespace Survival.Tests;

/// Food foraging is a steady trickle, as documentation/decisions/2026-12-13-foraging-trickles-hunting-gambles.md says:
/// on every ground that holds food, a food-focused half hour finds some at least nine times in ten, and the
/// ground's food kcal an hour is what it was before the finds were split.
public class FoodForageTests
{
    /// Each ground's food kcal a fresh hour at density 1, General focus, before #1078, by the food it holds: the
    /// forest kinds, the berry thicket, open land and wetland.
    static readonly Dictionary<string, double> KcalBefore = new()
    {
        ["Berries Nuts Roots"] = 345.384,
        ["Berries"] = 345.6,
        ["Berries Roots"] = 87.48,
        ["Roots"] = 77.76,
    };

    static IEnumerable<(string Ground, IReadOnlyList<ForageItem> Items)> Grounds() =>
        Content.Tables.Forage.Select(t => ($"forage.json {t.Key}", t.Value.Items))
            .Concat(Content.Tables.Locations.SelectMany(l => l.All.OfType<SiteForage>().Select(f => ($"locations.json {l.Id}", f.Items))));

    static bool IsFood(ForageItem i) => Items.Resources[i.Resource].Category == ResourceCategory.Food;

    [Fact]
    public void EveryGroundWithFood_AFocusedHalfHour_FindsSomeNineTimesInTen()
    {
        int grounds = 0;
        foreach (var (ground, items) in Grounds())
        {
            var food = items.Where(IsFood).ToList();
            if (food.Count == 0) continue;
            grounds++;
            // Pools.Forage at density 1 and luck 1: each minute, each row turns up with its chance.
            double nonePct = Math.Pow(food.Aggregate(1.0, (p, i) => p * (1 - i.Abundance * Work.FocusAbundanceFactor(i.Resource, ForageFocus.Food) / 60)), 30);
            Assert.True(nonePct <= 0.10, $"{ground}: a focused half hour finds no food {nonePct:P1} of the time");
        }
        Assert.True(grounds >= 26, $"only {grounds} grounds hold food");
    }

    [Fact]
    public void EveryGroundWithFood_KeepsItsKcalAnHour()
    {
        foreach (var (ground, items) in Grounds())
        {
            var food = items.Where(IsFood).ToList();
            if (food.Count == 0) continue;
            string held = string.Join(" ", food.Select(i => i.Resource.ToString()).Order(StringComparer.Ordinal));
            Assert.True(KcalBefore.TryGetValue(held, out double before), $"{ground}: no figure from before for {held}");
            double kcal = food.Sum(i => i.Abundance * (i.MinKg + i.MaxKg) / 2 * Items.Resources[i.Resource].KcalPerKg);
            Assert.InRange(kcal, before * 0.98, before * 1.02);
        }
    }
}
