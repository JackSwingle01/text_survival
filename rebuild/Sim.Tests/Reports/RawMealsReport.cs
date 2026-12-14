using Survival;
using Xunit.Abstractions;

/// The band's meat meals over days of Band.Start, raw against cooked, and whether a fire burned where each was eaten and at
/// camp. Two runs a seed: "free", every member on their own mind, and "jobs", each set a gathering job in turn.
/// RAW_MEALS_SEEDS and RAW_MEALS_DAYS change its size. It reports and never gates; it runs only with RAW_MEALS set:
/// RAW_MEALS=1 dotnet test rebuild/Sim.Tests -c Release --filter RawMealsReport --logger "console;verbosity=detailed"
public class RawMealsReport(ITestOutputHelper output)
{
    static readonly string[] Jobs = ["hunt", "forage:food", "trap", "water"];

    [ReportFact("RAW_MEALS")]
    public void Print()
    {
        int[] seeds = Environment.GetEnvironmentVariable("RAW_MEALS_SEEDS") is { Length: > 0 } s ? [.. s.Split(',').Select(int.Parse)] : [3, 7, 11, 17, 42];
        int days = int.TryParse(Environment.GetEnvironmentVariable("RAW_MEALS_DAYS"), out int d) ? d : 5;
        var rows = seeds.AsParallel().AsOrdered().SelectMany(seed => new[] { "free", "jobs" }.Select(day => Run(seed, days, day))).ToList();
        output.WriteLine($"meat meals by the band, {days} days of Band.Start a seed");
        output.WriteLine("seed  kind    raw  cooked  raw kcal  cooked kcal  raw at a fire  raw, camp fire burning  raw at Critical");
        foreach (var r in rows) output.WriteLine(r.Line);
        var t = rows.Aggregate(new Tally(), (a, r) => a.Add(r.Tally));
        output.WriteLine($"all   {"",6}  {t.Raw,5}  {t.Cooked,6}  {t.RawKcal,8:0}  {t.CookedKcal,11:0}  {t.RawAtFire,13}  {t.RawCampFire,22}  {t.RawCritical,15}");
    }

    sealed record Tally(int Raw = 0, int Cooked = 0, double RawKcal = 0, double CookedKcal = 0, int RawAtFire = 0, int RawCampFire = 0, int RawCritical = 0)
    {
        public Tally Add(Tally o) => new(Raw + o.Raw, Cooked + o.Cooked, RawKcal + o.RawKcal, CookedKcal + o.CookedKcal, RawAtFire + o.RawAtFire,
            RawCampFire + o.RawCampFire, RawCritical + o.RawCritical);
    }

    static (string Line, Tally Tally) Run(int seed, int days, string kind)
    {
        var w = Band.Start(seed);
        var camp = Map.Of(w).Camp;
        var members = Band.Members(w).ToHashSet();
        var tally = new Tally();
        void Note(IReadOnlyList<WorldEvent> evs)
        {
            foreach (var a in evs.OfType<Ate>())
            {
                if (!members.Contains(a.Who)) continue;
                if (a.Food == Resource.CookedMeat) tally = tally with { Cooked = tally.Cooked + 1, CookedKcal = tally.CookedKcal + a.Kcal };
                if (a.Food != Resource.RawMeat) continue;
                bool fireHere = Fire.CurrentPitAt(w, a.Tile) is { } p && Fire.IsActive(p), campFire = Fire.CurrentPitAt(w, camp) is { } c && Fire.IsActive(c);
                bool critical = Priorities.FoodPriority(w.Agent(a.Who), seeingTo: true) == Priority.Critical;
                tally = tally with
                {
                    Raw = tally.Raw + 1,
                    RawKcal = tally.RawKcal + a.Kcal,
                    RawAtFire = tally.RawAtFire + (fireHere ? 1 : 0),
                    RawCampFire = tally.RawCampFire + (campFire && !fireHere ? 1 : 0),
                    RawCritical = tally.RawCritical + (critical ? 1 : 0),
                };
            }
        }
        for (int day = 0; day < days; day++)
        {
            var living = members.Where(m => Sim.IsAlive(w.Agent(m))).Order().ToList();
            var jobs = kind == "jobs" ? living.Select((m, i) => (m, (Goal?)AskableJobs.GoalOf(w, AskableJobs.ById(Jobs[i % Jobs.Length]), Map.Of(w).Camp))).ToDictionary(x => x.m, x => x.Item2)
                : new Dictionary<AgentId, Goal?>();
            var dawn = Band.Dawn(w, jobs);
            var evs = new List<WorldEvent>();
            while (w.Minute < dawn.ReportMinute)
            {
                var e = Sim.Advance(w, 1);
                evs.AddRange(e);
                Note(e);
            }
            var bd = Band.Dusk(w, dawn, evs);
            long firstLight = Band.FirstLight(w);
            var night = new List<WorldEvent>();
            while (w.Minute < firstLight)
            {
                var e = Sim.Advance(w, 1);
                night.AddRange(e);
                Note(e);
            }
            Band.Night(w, bd, night);
        }
        return ($"{seed,4}  {kind,-6}  {tally.Raw,5}  {tally.Cooked,6}  {tally.RawKcal,8:0}  {tally.CookedKcal,11:0}  {tally.RawAtFire,13}  {tally.RawCampFire,22}  {tally.RawCritical,15}", tally);
    }
}
