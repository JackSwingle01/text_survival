using Survival;
using System.Runtime.CompilerServices;
using Xunit.Abstractions;

/// What the game should make true of play, whether or not it does yet. A failure is a balance to-do, not a broken
/// build, so these run only when asked: DESIGN_GOALS=1 dotnet test rebuild/Sim.Tests -c Release --filter DesignGoalTests
/// DESIGN_GOALS_OUT appends each goal and its seeds to a file, which the nightly run publishes to `baselines`.
[Trait("Category", TestCategories.Slow)]
public class DesignGoalTests(ITestOutputHelper output)
{
    const string Asked = "DESIGN_GOALS";
    static readonly int[] Seeds = [1, 3, 7, 11, 17, 42, 101, 2024];
    const int RushDays = 10;

    [ReportFact(Asked)]
    public void A_day_of_doing_nothing_alone_costs_vitality() => HoldsOnEverySeed(seed =>
    {
        var w = World.Start(new GameStart(seed, AtCamp: 0));
        for (long end = w.Minute + 1440; w.Minute < end && Sim.IsAlive(w.Agent(AgentId.Player));)
            Sim.Step(w, new Wait(AgentId.Player), (int)Math.Min(60, end - w.Minute));
        var body = w.Agent(AgentId.Player).Body;
        double vitality = Body.Vitality(body);
        return (vitality <= 0.99, $"vitality {vitality:P1}, core {body.CoreTempF:0.0}F, water {body.HydrationPct:P0}, {body.CaloriesKcal:0} kcal");
    });

    [ReportFact(Asked)]
    public void Rushing_east_alone_does_not_cross_the_pass_in_summer() => HoldsOnEverySeed(seed => RushFails(seed, Season.Summer));

    [ReportFact(Asked)]
    public void Rushing_east_alone_does_not_cross_the_pass_in_winter() => HoldsOnEverySeed(seed => RushFails(seed, Season.Winter));

    static (bool Holds, string Saw) RushFails(int seed, Season season)
    {
        var w = World.Start(new GameStart(seed, AtCamp: 0, season));
        long began = w.Minute;
        var end = PassRusher.Run(w, began + RushDays * 1440L);
        var p = w.Agent(AgentId.Player);
        return (end != RunOutcome.Crossed, $"{end} on day {(w.Minute - began) / 1440.0:0.0}, x {p.Tile.X} of {Map.Of(w).Exit.X}, core {p.Body.CoreTempF:0.0}F, water {p.Body.HydrationPct:P0}");
    }

    void HoldsOnEverySeed(Func<int, (bool Holds, string Saw)> check, [CallerMemberName] string goal = "")
    {
        var results = Seeds.AsParallel().AsOrdered().WithDegreeOfParallelism(2).Select(seed => (Seed: seed, Result: check(seed))).ToList();
        var lines = results.Select(r => $"seed {r.Seed,4}: {(r.Result.Holds ? "holds" : "FAILS")}, {r.Result.Saw}").ToList();
        foreach (var line in lines) output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("DESIGN_GOALS_OUT") is { Length: > 0 } file)
            File.AppendAllLines(file, [$"{(results.All(r => r.Result.Holds) ? "MET" : "NOT MET")}: {goal.Replace('_', ' ')}", .. lines.Select(l => "  " + l)]);
        Assert.True(results.All(r => r.Result.Holds), string.Join(Environment.NewLine, lines));
    }
}
