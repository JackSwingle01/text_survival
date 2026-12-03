using System.Reflection;
using System.Text.RegularExpressions;
using Survival.Cli;

namespace Survival.Web.Tests;

/// The CLI is a text front end over GameHost (#617): what it offers and runs is what the view offers,
/// and its default mode reads nothing but views.
public class CliTests
{
    const int Seed = 1;

    static (GameHost Host, TextFrontEnd Cli, StringWriter Out) Start(bool dev = false)
    {
        var host = new GameHost();
        var output = new StringWriter();
        var cli = new TextFrontEnd(host, output, dev);
        cli.Start(Seed);
        return (host, cli, output);
    }

    static IEnumerable<VerbDto> AllVerbs(ViewDto v) =>
        v.LocationFeatures.SelectMany(t => t.Menu).Concat(v.Walk).Concat(v.Tile).Concat(v.PackVerbs).Concat(v.Make);

    [Fact]
    public void The_opening_line_and_the_status_come_first()
    {
        var (_, _, output) = Start();
        string text = output.ToString();
        Assert.Contains("Separated from the tribe in the crossing.", text);
        Assert.Contains("time: day 1", text);
        Assert.Contains("place: ", text);
    }

    [Fact]
    public void Verbs_numbers_every_verb_of_the_view_in_its_order()
    {
        var (host, cli, output) = Start();
        var labels = AllVerbs(cli.View).Select(v => v.Label).ToList();
        output.GetStringBuilder().Clear();
        cli.Run("verbs");
        var listed = output.ToString().Split('\n').Select(l => Regex.Match(l, @"^\s*(\d+)\. (.*?)(?: \(refused:| \[|$)")).Where(m => m.Success).ToList();
        Assert.Equal(Enumerable.Range(1, labels.Count), listed.Select(m => int.Parse(m.Groups[1].Value)));
        Assert.Equal(labels, listed.Select(m => m.Groups[2].Value.TrimEnd()));
    }

    [Fact]
    public void Do_by_label_runs_the_forage_and_prints_its_log()
    {
        var (host, cli, output) = Start();
        var before = cli.View;
        var forage = AllVerbs(before).First(v => v.Label.StartsWith("Forage for", StringComparison.Ordinal) && v.Refused == null);
        output.GetStringBuilder().Clear();
        cli.Run($"do {forage.Label.ToUpperInvariant()}");
        var after = cli.View;
        Assert.True(after.Minute - before.Minute >= forage.Minutes!.Value, "the forage ran its time");
        string text = output.ToString();
        Assert.Contains($"{forage.Label}: finished after", text);
        foreach (var line in after.Log.Except(before.Log)) Assert.Contains(line.Text, text);
        Assert.Contains("time: day 1", text);
    }

    [Fact]
    public void Do_by_number_takes_a_duration_the_verb_offers()
    {
        var (host, cli, _) = Start();
        var view = cli.View;
        var all = AllVerbs(view).ToList();
        int n = all.FindIndex(v => v.Durations is { Count: > 1 } && v.Variants == null && v.Refused == null && v.Kind == "gather");
        int minutes = all[n].Durations![^1];
        cli.Run("verbs");
        cli.Run($"do {n + 1} {minutes}");
        Assert.True(cli.View.Minute - view.Minute >= minutes);
    }

    [Fact]
    public void A_label_matching_no_verb_names_the_near_ones()
    {
        var (_, cli, _) = Start();
        var e = Assert.Throws<ArgumentException>(() => cli.Run("do Walk"));
        Assert.Contains("Walk north", e.Message);
    }

    [Fact]
    public void A_label_matching_several_verbs_names_them_with_their_numbers()
    {
        VerbDto V(string id, string label) => new(id, label, "x", 1, null);
        List<NumberedVerb> verbs = [new("a", V("1.0", "Add stick")), new("b", V("1.1", "Wait")), new("c", V("1.2", "add stick"))];
        var e = Assert.Throws<ArgumentException>(() => VerbChoice.Resolve(verbs, "ADD STICK", fighting: false));
        Assert.Contains("1. Add stick", e.Message);
        Assert.Contains("3. add stick", e.Message);
        Assert.Equal("1.1", VerbChoice.Resolve(verbs, "wait", fighting: false).Id);
    }

    [Fact]
    public void In_a_fight_a_label_names_the_fights_move_first()
    {
        VerbDto V(string id, string label) => new(id, label, "x", 1, null);
        List<NumberedVerb> verbs = [new("here", V("1.0", "Wait")), new(TextFrontEnd.FightGroup, V("1.1", "Wait"))];
        Assert.Equal("1.1", VerbChoice.Resolve(verbs, "Wait", fighting: true).Id);
        Assert.Throws<ArgumentException>(() => VerbChoice.Resolve(verbs, "Wait", fighting: false));
    }

    [Theory]
    [InlineData(500, 480)]
    [InlineData(30, 60)]
    [InlineData(9999, 600)]
    [InlineData(180, 120)] // halfway: the shorter
    public void Sleep_takes_the_nearest_offered_duration(int asked, int expected) =>
        Assert.Equal(expected, VerbChoice.Nearest([60, 120, 240, 360, 480, 600], asked));

    [Fact]
    public void Wait_runs_the_wait_verb_until_the_minutes_asked_have_passed()
    {
        var (host, cli, _) = Start();
        long before = cli.View.Minute;
        cli.Run("wait 60");
        var after = cli.View;
        Assert.Null(after.Job is { Finished: false } ? after.Job : null);
        Assert.Equal(60, after.Minute - before);
    }

    [Fact]
    public void An_alert_prints_with_the_status()
    {
        var (host, cli, output) = Start();
        Scenarios.Apply(host, "bleeding");
        cli.Run("status");
        Assert.NotEmpty(cli.View.Alerts);
        foreach (var a in cli.View.Alerts) Assert.Contains($"alert: {a.Text}", output.ToString());
    }

    /// As the page does: the body's own sleep runs out in the CLI's chunks, and the verbs are back after it.
    [Fact]
    public void Running_into_exhaustion_sleeps_through_the_bodys_sleep()
    {
        var (host, cli, output) = Start();
        host.World.Agent(AgentId.Player).Body.SleepDebtMinutes = 48 * 60;
        for (int tries = 0; !output.ToString().Contains("Asleep"); tries++)
        {
            Assert.True(tries < 30, "never dropped asleep at zero energy");
            var forage = AllVerbs(cli.View).First(v => v.Kind == "gather" && v.Refused == null);
            cli.Run($"do {forage.Label}");
        }
        var after = cli.View;
        Assert.False(after.Job is { Finished: false }, "the CLI left the body's sleep under way");
        Assert.False(Body.IsAsleep(host.World.Agent(AgentId.Player).Body));
        Assert.Contains("You are no longer asleep.", output.ToString());
    }

    [Fact]
    public void Save_and_load_round_trip_the_world()
    {
        var (host, cli, output) = Start();
        string path = Path.Combine(Path.GetTempPath(), $"cli-{Guid.NewGuid():N}.json");
        try
        {
            cli.Run("wait 20");
            byte[] saved = host.Save();
            cli.Run($"save {path}");
            Assert.Equal(saved, File.ReadAllBytes(path));
            cli.Run("wait 20");
            cli.Run($"load {path}");
            Assert.Equal(saved, host.Save());
            Assert.Contains($"Loaded {path}", output.ToString());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_dropped_command_is_refused()
    {
        var (_, cli, _) = Start();
        Assert.Throws<ArgumentException>(() => cli.Run("eat Berries 0.2"));
        Assert.Throws<ArgumentException>(() => cli.Run("look"));
    }

    [Fact]
    public void Dev_mode_adds_look_rest_and_the_events_the_player_does_not_hear()
    {
        var (host, cli, output) = Start(dev: true);
        output.GetStringBuilder().Clear();
        cli.Run("look");
        Assert.NotEqual("", output.ToString().Trim());
        long before = cli.View.Minute;
        cli.Run("rest 30");
        Assert.Equal(30, cli.View.Minute - before);
        output.GetStringBuilder().Clear();
        cli.Run("wait 60");
        Assert.Contains("[raw ", output.ToString());
    }

    /// The default mode never reaches past the view: no Sim step, no verb list of its own, no activity
    /// built, no world read. Only the dev files may (Dev.cs, ReportCommand.cs).
    [Fact]
    public void Outside_dev_code_the_cli_reads_only_views()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "rebuild", "Cli"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var activities = typeof(Activity).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Activity))).Select(t => t.Name).ToList();
        var forbidden = new Regex($@"\bSim\b|\bVerbs\.|\bWorld\b|\bStep\(|\bnew ({string.Join("|", activities)})\(");
        var files = Directory.GetFiles(Path.Combine(dir.FullName, "rebuild", "Cli"), "*.cs")
            .Where(f => Path.GetFileName(f) is not ("Dev.cs" or "ReportCommand.cs")).ToList();
        Assert.NotEmpty(files);
        foreach (var file in files)
            foreach (var (line, i) in File.ReadLines(file).Select((l, i) => (Regex.Replace(l, "//.*$", ""), i + 1)))
                Assert.False(forbidden.IsMatch(line), $"{Path.GetFileName(file)}:{i} reaches past the view: {line.Trim()}");
    }
}
