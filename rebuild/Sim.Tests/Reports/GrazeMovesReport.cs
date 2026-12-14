using Survival;
using Xunit.Abstractions;

/// How far grazers go a day (#397): a valley lived GRAZE_MOVES_DAYS (30) days for each seed of GRAZE_MOVES_SEEDS
/// (17,23,42,123), and for each species that grazes the median and mean tiles an animal moved in a day, over the days it
/// lived whole, with the run's time and allocation, and the share of the grazers' minutes eating forage on each terrain. It reports and never gates; it runs only with GRAZE_MOVES set:
/// GRAZE_MOVES=1 dotnet test rebuild/Sim.Tests -c Release --filter GrazeMovesReport --logger "console;verbosity=detailed"
public class GrazeMovesReport(ITestOutputHelper output)
{
    [Trait("Category", TestCategories.Slow)]
    [ReportFact("GRAZE_MOVES")]
    public void Print()
    {
        var seeds = (Environment.GetEnvironmentVariable("GRAZE_MOVES_SEEDS") ?? "17,23,42,123").Split(',').Select(int.Parse);
        int days = int.TryParse(Environment.GetEnvironmentVariable("GRAZE_MOVES_DAYS"), out int d) ? d : 30;
        foreach (int seed in seeds)
        {
            var w = TestWorlds.New(seed);
            var daily = new Dictionary<Species, List<int>>();
            var grazing = new SortedDictionary<Terrain, int>();
            long before = GC.GetAllocatedBytesForCurrentThread();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int day = 0; day < days; day++)
            {
                var living = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Fauna.Grazes(a.Species).Count > 0 && Sim.IsAlive(a)).ToDictionary(a => a.Id, _ => 0);
                for (int minute = 0; minute < 1440; minute++)
                {
                    foreach (var m in Sim.Advance(w, 1).OfType<Moved>())
                        if (living.ContainsKey(m.Who)) living[m.Who]++;
                    foreach (var id in living.Keys)
                        if (w.Agents.TryGetValue(id, out var a) && Sim.ActivityOf(a) is Eat { From: { Kind: LocationFeatureKind.Pool } from } eat && Fauna.Grazes(a.Species).Contains(eat.Food))
                        {
                            var terrain = Map.Of(w).TerrainAt(from.Tile);
                            grazing[terrain] = grazing.GetValueOrDefault(terrain) + 1;
                        }
                }
                foreach (var (id, moves) in living)
                    if (w.Agents.TryGetValue(id, out var a) && Sim.IsAlive(a))
                        (daily.TryGetValue(a.Species, out var list) ? list : daily[a.Species] = []).Add(moves);
            }
            long mb = (GC.GetAllocatedBytesForCurrentThread() - before) >> 20;
            output.WriteLine($"seed {seed}, {days} days: {clock.Elapsed.TotalSeconds:F1} s, {mb / days} MB a day");
            double grazed = Math.Max(1, grazing.Values.Sum());
            output.WriteLine($"seed {seed} grazing by terrain: {string.Join(", ", grazing.Select(g => $"{g.Key} {g.Value / grazed:P0}"))}, over {grazed / 60:F0} animal-hours");
            foreach (var (species, list) in daily.OrderBy(p => p.Key))
            {
                list.Sort();
                output.WriteLine($"seed {seed} {species}: median {list[list.Count / 2]} tiles a day, mean {list.Average():F2}, " +
                    $"days with no move {list.Count(m => m == 0) / (double)list.Count:P0}, over {list.Count} animal-days");
            }
        }
    }
}
