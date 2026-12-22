using Survival;
using Xunit.Abstractions;

/// What the band's people do with the minutes they hold a job: the job, their own Wants, their own Needs, or nothing planned; and
/// how many jobs are met, how soon, and who is dead at the end. Each of Band.Start's people is asked one job at the first dawn.
/// JOB_TIME_SEEDS, how many, and JOB_TIME_DAYS change its size. It reports and never gates; it runs only with JOB_TIME set:
/// JOB_TIME=1 dotnet test rebuild/Sim.Tests -c Release --filter JobTimeReport --logger "console;verbosity=detailed"
public class JobTimeReport(ITestOutputHelper output)
{
    static readonly string[] Jobs = ["hunt", "forage:food", "trap", "water", "forage:fuel", "forage:materials", "explore"];

    [ReportFact("JOB_TIME")]
    public void Print()
    {
        int seeds = Size("JOB_TIME_SEEDS", 32), days = Size("JOB_TIME_DAYS", 3);
        var held = Enumerable.Range(1, seeds).AsParallel().AsOrdered().SelectMany(seed => Run(seed, days)).ToList();
        output.WriteLine($"one job each, {Band.People} people a seed, {seeds} seeds, {days} days");
        output.WriteLine("job                 held h  on it  own Wants  own Needs  no plan  met     h to meet  dead");
        foreach (var job in held.GroupBy(h => h.Job)) output.WriteLine(Row(job.Key, [.. job]));
        output.WriteLine(Row("all", held));
    }

    static int Size(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out int n) ? n : otherwise;

    sealed record Held(string Job)
    {
        public int OnIt, OwnWants, OwnNeeds, NoPlan;
        public int? MetAfterMinutes;
        public bool Dead;
        public int Minutes => OnIt + OwnWants + OwnNeeds + NoPlan;
    }

    static string Row(string name, IReadOnlyList<Held> held)
    {
        double total = Math.Max(1, held.Sum(h => h.Minutes));
        string Pct(Func<Held, int> of) => (held.Sum(of) / total).ToString("0%");
        var met = held.Where(h => h.MetAfterMinutes != null).ToList();
        return $"{name,-18}  {total / 60,6:0}  {Pct(h => h.OnIt),5}  {Pct(h => h.OwnWants),9}  {Pct(h => h.OwnNeeds),9}  {Pct(h => h.NoPlan),7}  "
            + $"{met.Count,3}/{held.Count,-3} {(met.Count > 0 ? met.Average(h => h.MetAfterMinutes!.Value) / 60 : double.NaN),9:0.0}  {held.Count(h => h.Dead),4}";
    }

    static List<Held> Run(int seed, int days)
    {
        var w = Band.Start(seed);
        long began = w.Minute;
        var people = Band.Members(w).Select((who, i) => (Who: who, Held: new Held(Jobs[(seed + i) % Jobs.Length]))).ToList();
        foreach (var (who, held) in people) Band.Ask(w, who, AskableJobs.GoalOf(w, AskableJobs.ById(held.Job), Map.Of(w).Camp));
        while (w.Minute < began + days * 1440)
        {
            var events = Sim.Advance(w, 1);
            foreach (var (who, held) in people)
            {
                if (events.Any(e => e is GoalMet m && m.Who == who)) held.MetAfterMinutes ??= (int)(w.Minute - began);
                var person = w.Agent(who);
                if (!Sim.IsAlive(person) || person.Mind.AskedGoal == null) continue;
                if (person.Mind.Plan is not { } plan) held.NoPlan++;
                else if (plan.Goal.Asked) held.OnIt++;
                else if (plan.Priority >= Priority.Need) held.OwnNeeds++;
                else held.OwnWants++;
            }
        }
        foreach (var (who, held) in people) held.Dead = !Sim.IsAlive(w.Agent(who));
        return [.. people.Select(p => p.Held)];
    }
}
