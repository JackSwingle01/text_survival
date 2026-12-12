using Survival;
using Xunit.Abstractions;

/// How often animals decide, and whether the valley holds together: for each seed of ANIMAL_DECIDES_SEEDS, a valley lived
/// ANIMAL_DECIDES_HOURS hours a minute at a time, counting each new choice an animal's mind makes, the animals that died by
/// species, the company plans taken, each one an animal setting out to regroup, and the herd spread: the mean tiles from each
/// herd animal to its nearest living kin, read hourly. It reports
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
        long decides = 0, animalMinutes = 0, regroups = 0, herdMinutes = 0, jobPlans = 0;
        double spread = 0, centre = 0;
        int centreReads = 0;
        int spreadReads = 0;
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
                if (a.Mind.Plan is { Stat: Stat.Company } && plans.GetValueOrDefault(a.Id) is not { Stat: Stat.Company }) regroups++;
                if (a.Mind.Plan is { Stat: Stat.Job } && plans.GetValueOrDefault(a.Id) is not { Stat: Stat.Job }) jobPlans++;
                if (Herds(a)) herdMinutes++;
                plans[a.Id] = a.Mind.Plan;
            }
            if (minute % 60 == 59 && HerdSpread(w) is double mean)
            {
                spread += mean;
                spreadReads++;
            }
            if (minute % 60 == 59 && FromCentre(w) is double fromCentre)
            {
                centre += fromCentre;
                centreReads++;
            }
        }
        return $"seed {seed}, {hours} h: {decides} animal decides over {animalMinutes} animal-minutes ({1000.0 * decides / animalMinutes:F1} a thousand), {regroups} company plans, "
            + $"herd spread {spread / Math.Max(1, spreadReads):F2} tiles, {centre / Math.Max(1, centreReads):F2} from the herd's centre, "
            + $"{regroups / Math.Max(1.0, herdMinutes / 1440.0):F2} company plans and {jobPlans / Math.Max(1.0, herdMinutes / 1440.0):F2} job plans a herd animal-day, died: {string.Join(", ", died.Select(d => $"{d.Key} {d.Value}"))}; killed: {string.Join(", ", killed.Select(d => $"{d.Key} {d.Value}"))}; "
            + $"moves: {string.Join(", ", moved.Select(d => $"{d.Key} {d.Value}"))}; "
            + $"{clock.Elapsed.TotalSeconds:F0} s";
    }

    static bool Herds(Agent a) => Company.FormsHerds(a.Species) && SpeciesTable.Of(a.Species).Cohesion > 0;

    /// Herds as clusters of one species, each animal within 3 tiles of another of it; the mean tiles from each animal in a
    /// cluster of two or more to its cluster's centre.
    static double? FromCentre(World w)
    {
        var left = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a) && Herds(a)).OrderBy(a => a.Id).ToList();
        var distances = new List<double>();
        while (left.Count > 0)
        {
            var cluster = new List<Agent> { left[0] };
            left.RemoveAt(0);
            for (int i = 0; i < cluster.Count; i++)
                foreach (var k in left.Where(k => k.Species == cluster[i].Species && MapGen.Chebyshev(k.Tile, cluster[i].Tile) <= 3).ToList())
                {
                    cluster.Add(k);
                    left.Remove(k);
                }
            if (cluster.Count < 2) continue;
            double cx = cluster.Average(a => a.Tile.X), cy = cluster.Average(a => a.Tile.Y);
            distances.AddRange(cluster.Select(a => Math.Max(Math.Abs(a.Tile.X - cx), Math.Abs(a.Tile.Y - cy))));
        }
        return distances.Count == 0 ? null : distances.Average();
    }

    static double? HerdSpread(World w)
    {
        var herd = w.Agents.Values.Where(a => TestKit.IsAnimal(a) && Sim.IsAlive(a) && Company.FormsHerds(a.Species) && SpeciesTable.Of(a.Species).Cohesion > 0).ToList();
        var distances = herd.Select(a => herd.Where(k => k.Id != a.Id && k.Species == a.Species).Select(k => MapGen.Chebyshev(k.Tile, a.Tile)).DefaultIfEmpty(-1).Min())
            .Where(d => d >= 0).ToList();
        return distances.Count == 0 ? null : distances.Average();
    }
}
