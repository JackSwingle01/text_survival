using Survival;
using Xunit.Abstractions;

/// How often animals decide, and whether the valley holds together: for each seed of ANIMAL_DECIDES_SEEDS, a valley lived
/// ANIMAL_DECIDES_HOURS hours a minute at a time, counting each new choice an animal's mind makes, the animals that died, were
/// killed and moved a tile, by species, the company plans taken, each one an animal setting out to regroup, and the herd spread:
/// the mean tiles from each herd animal to its nearest living kin, read hourly, and its groups: kind by kind, those standing
/// within a tile of one another, their mean size and the groups of two, read hourly. It reports
/// and never gates; it runs only with ANIMAL_DECIDES set:
/// ANIMAL_DECIDES=1 dotnet test rebuild/Sim.Tests -c Release --filter AnimalDecidesReport --logger "console;verbosity=detailed"
public class AnimalDecidesReport(ITestOutputHelper output)
{
    [Trait("Category", TestCategories.Slow)]
    [ReportFact("ANIMAL_DECIDES")]
    public void Print()
    {
        var seeds = (Environment.GetEnvironmentVariable("ANIMAL_DECIDES_SEEDS") ?? "17,42,123,23").Split(',').Select(int.Parse);
        int hours = int.TryParse(Environment.GetEnvironmentVariable("ANIMAL_DECIDES_HOURS"), out int h) ? h : 72;
        foreach (var line in seeds.AsParallel().AsOrdered().Select(seed => Run(seed, hours))) output.WriteLine(line);
    }

    static string Run(int seed, int hours)
    {
        var w = TestWorlds.New(seed);
        var choices = new Dictionary<AgentId, Activity?>();
        var plans = new Dictionary<AgentId, Plan?>();
        var species = new Dictionary<AgentId, Species>();
        var died = new SortedDictionary<Species, int>();
        var killed = new SortedDictionary<Species, int>();
        var moved = new SortedDictionary<Species, int>();
        long decides = 0, animalMinutes = 0, regroups = 0;
        double spread = 0;
        int spreadReads = 0;
        var groups = new SortedDictionary<Species, (long Groups, long Members, long Pairs)>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int minute = 0; minute < hours * 60; minute++)
        {
            foreach (var a in w.Agents.Values.Where(TestKit.IsAnimal)) species.TryAdd(a.Id, a.Species);
            foreach (var e in Sim.Advance(w, 1))
            {
                if (e is Died d && species.TryGetValue(d.Who, out var s)) died[s] = died.GetValueOrDefault(s) + 1;
                if (e is Killed k && k.Species != Species.Human) killed[k.Species] = killed.GetValueOrDefault(k.Species) + 1;
                if (e is Moved mv && w.Agents.TryGetValue(mv.Who, out var mover) && TestKit.IsAnimal(mover)) moved[mover.Species] = moved.GetValueOrDefault(mover.Species) + 1;
            }
            foreach (var a in w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a)))
            {
                animalMinutes++;
                if (choices.TryGetValue(a.Id, out var was) && !ReferenceEquals(was, a.Mind.Choice)) decides++;
                choices[a.Id] = a.Mind.Choice;
                if (a.Mind.Plan is { Goal.Kind: GoalKind.Company } && plans.GetValueOrDefault(a.Id) is not { Goal.Kind: GoalKind.Company }) regroups++;
                plans[a.Id] = a.Mind.Plan;
            }
            if (minute % 60 == 59 && HerdSpread(w) is double mean)
            {
                spread += mean;
                spreadReads++;
                foreach (var (kind, sizes) in GroupSizes(w))
                {
                    var g = groups.GetValueOrDefault(kind);
                    groups[kind] = (g.Groups + sizes.Count, g.Members + sizes.Sum(), g.Pairs + sizes.Count(n => n == 2));
                }
            }
        }
        return $"seed {seed}, {hours} h: {decides} animal decides over {animalMinutes} animal-minutes ({1000.0 * decides / animalMinutes:F1} a thousand), {regroups} company plans, "
            + $"herd spread {spread / Math.Max(1, spreadReads):F2} tiles, groups (mean size, pairs an hour): {string.Join(", ", groups.Select(g => $"{g.Key} {(double)g.Value.Members / g.Value.Groups:F1} {(double)g.Value.Pairs / Math.Max(1, spreadReads):F1}"))}, died: {string.Join(", ", died.Select(d => $"{d.Key} {d.Value}"))}; "
            + $"killed: {string.Join(", ", killed.Select(d => $"{d.Key} {d.Value}"))}; moves: {string.Join(", ", moved.Select(d => $"{d.Key} {d.Value}"))}; "
            + $"{clock.Elapsed.TotalSeconds:F0} s";
    }

    static IEnumerable<(Species Kind, List<int> Sizes)> GroupSizes(World w)
    {
        var herd = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a) && Company.FormsHerds(a.Species) && SpeciesTable.Of(a.Species).Cohesion > 0).ToList();
        foreach (var kind in herd.GroupBy(a => a.Species))
        {
            var left = kind.ToList();
            var sizes = new List<int>();
            while (left.Count > 0)
            {
                var group = new List<Agent> { left[0] };
                left.RemoveAt(0);
                for (int i = 0; i < group.Count; i++)
                {
                    var near = left.Where(k => MapGen.Chebyshev(k.Tile, group[i].Tile) <= 1).ToList();
                    group.AddRange(near);
                    left.RemoveAll(near.Contains);
                }
                sizes.Add(group.Count);
            }
            yield return (kind.Key, sizes);
        }
    }

    static double? HerdSpread(World w)
    {
        var herd = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a) && Company.FormsHerds(a.Species) && SpeciesTable.Of(a.Species).Cohesion > 0).ToList();
        var distances = herd.Select(a => herd.Where(k => k.Id != a.Id && k.Species == a.Species).Select(k => MapGen.Chebyshev(k.Tile, a.Tile)).DefaultIfEmpty(-1).Min())
            .Where(d => d >= 0).ToList();
        return distances.Count == 0 ? null : distances.Average();
    }
}
