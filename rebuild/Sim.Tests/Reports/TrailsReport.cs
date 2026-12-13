using Survival;
using Xunit.Abstractions;

/// Whether use builds trails and trails draw use: the NPC bench's lone NPC at the start camp of each seed of
/// TRAILS_REPORT_SEEDS, by default the twenty the nightly NPC bench runs, lived TRAILS_REPORT_DAYS days among the valley's animals. At each
/// thirtieth day it prints the edges at each tier, and over each thirty days the NPC's minutes a day walking. It
/// reports and never gates; it runs only with TRAILS_REPORT set:
/// TRAILS_REPORT=1 dotnet test rebuild/Sim.Tests -c Release --filter TrailsReport --logger "console;verbosity=detailed"
public class TrailsReport(ITestOutputHelper output)
{
    const string BenchSeeds = "1,3,5,7,11,17,42,777,2024,101,202,303,404,505,606,707,808,909,1111,1212";

    [Trait("Category", TestCategories.Slow)]
    [ReportFact("TRAILS_REPORT")]
    public void Print()
    {
        var seeds = (Environment.GetEnvironmentVariable("TRAILS_REPORT_SEEDS") ?? BenchSeeds).Split(',').Select(int.Parse);
        int days = int.TryParse(Environment.GetEnvironmentVariable("TRAILS_REPORT_DAYS"), out int d) ? d : 60;
        foreach (var line in seeds.AsParallel().AsOrdered().Select(seed => Run(seed, days)).ToList()) output.WriteLine(line);
    }

    static string Run(int seed, int days)
    {
        var w = TestWorlds.New(seed);
        var agent = w.Agent(NpcBench.Spawn(w, Map.Of(w).Camp));
        var line = new System.Text.StringBuilder($"seed {seed,5}:");
        int walking = 0;
        for (int day = 1; day <= days && Sim.IsAlive(agent); day++)
        {
            for (int minute = 0; minute < 1440 && Sim.IsAlive(agent); minute++)
            {
                if (Sim.ActivityOf(agent) is Travel) walking++;
                Sim.Advance(w, 1);
            }
            if (day % 30 != 0) continue;
            var tiers = w.Trails.Keys.Select(e => Tracks.TierOf(w, e.A, e.B)).ToList();
            line.Append($" day {day}: trace {tiers.Count(t => t == TrailTier.Trace),5}, path {tiers.Count(t => t == TrailTier.Path),5}, " +
                $"trail {tiers.Count(t => t == TrailTier.Trail),5}, NPC walking {walking / 30.0,5:0.0} min/day;");
            walking = 0;
        }
        return Sim.IsAlive(agent) ? line.ToString() : $"{line} NPC dead day {w.Minute / 1440.0:0.0}";
    }
}
