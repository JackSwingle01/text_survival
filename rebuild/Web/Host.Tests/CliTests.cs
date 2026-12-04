using System.Reflection;
using System.Text.Json;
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
        List<NumberedVerb> verbs = [new("here", V("1.0", "Wait")), new(VerbChoice.FightGroup, V("1.1", "Wait"))];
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

    static string TempPath(string name) => Path.Combine(Path.GetTempPath(), $"cli-{Guid.NewGuid():N}-{name}");

    static List<JsonElement> LogLines(string path) =>
        File.ReadAllLines(path).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();

    /// Two processes append to one log (#668): a session line each, then a line per command, the failed one last.
    [Fact]
    public void A_run_split_over_processes_appends_to_one_log()
    {
        string log = TempPath("run.log"), save = TempPath("s.json");
        try
        {
            Assert.Equal(0, CommandLine.Run(["--seed", "7", "--log", log, "wait 30", "do Walk east", $"save {save}"], TextReader.Null, new StringWriter(), inputRedirected: true));
            Assert.Equal(1, CommandLine.Run(["--seed", "7", "--log", log, $"load {save}", "status", "do Nonsense"], TextReader.Null, new StringWriter(), inputRedirected: true));
            var lines = LogLines(log);
            Assert.Equal(["session", "command", "command", "command", "session", "command", "command", "command"], lines.Select(l => l.GetProperty("type").GetString()));
            Assert.Equal(["wait 30", "do Walk east", $"save {save}", $"load {save}", "status", "do Nonsense"],
                lines.Where(l => l.GetProperty("type").GetString() == "command").Select(l => l.GetProperty("command").GetString()));
            var times = lines.Select(l => DateTimeOffset.Parse(l.GetProperty("time").GetString()!, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            Assert.Equal(times.Order(), times);
            Assert.Equal(7, lines[0].GetProperty("seed").GetInt32());
            Assert.False(lines[0].GetProperty("dev").GetBoolean());
            Assert.Matches("^([0-9a-f]{40}|unknown)$", lines[0].GetProperty("commit").GetString());

            var walk = lines[2];
            Assert.Equal("ok", walk.GetProperty("outcome").GetString());
            Assert.True(walk.GetProperty("after").GetProperty("minute").GetInt64() > walk.GetProperty("before").GetProperty("minute").GetInt64());
            Assert.Matches(@"^day \d+ \d\d:\d\d$", walk.GetProperty("after").GetProperty("clock").GetString());
            Assert.NotEqual(lines[1].GetProperty("tile").GetRawText(), walk.GetProperty("tile").GetRawText());
            Assert.NotEqual("", walk.GetProperty("place").GetString());
            Assert.NotEmpty(walk.GetProperty("journal").EnumerateArray());
            Assert.Equal(save, lines[3].GetProperty("path").GetString());
            Assert.Equal(save, lines[5].GetProperty("path").GetString());
            Assert.Equal(lines[3].GetProperty("tile").GetRawText(), lines[5].GetProperty("tile").GetRawText());

            var last = lines[^1];
            Assert.Equal("error", last.GetProperty("outcome").GetString());
            Assert.Contains("Nonsense", last.GetProperty("message").GetString());
        }
        finally { File.Delete(log); File.Delete(save); }
    }

    [Fact]
    public void A_try_of_a_verb_not_offered_is_logged_as_skipped_and_the_run_goes_on()
    {
        string log = TempPath("run.log");
        try
        {
            Assert.Equal(0, CommandLine.Run(["--log", log, "try do Fly to the moon", "status"], TextReader.Null, new StringWriter(), inputRedirected: true));
            var lines = LogLines(log);
            Assert.Equal(3, lines.Count);
            Assert.Equal("skipped", lines[1].GetProperty("outcome").GetString());
            Assert.Contains("Fly to the moon", lines[1].GetProperty("message").GetString());
            Assert.Equal("ok", lines[2].GetProperty("outcome").GetString());
        }
        finally { File.Delete(log); }
    }

    [Theory]
    [InlineData("won", "The run is won.")]
    [InlineData("dead", "The run is over.")]
    public void An_ending_is_logged_and_stops_the_list(string scenario, string ending)
    {
        string log = TempPath("run.log"), save = TempPath("s.json");
        try
        {
            var (host, cli, output) = Start();
            Scenarios.Apply(host, scenario);
            Assert.Equal(0, CommandLine.Play(cli, ["status", $"save {save}"], output, interactive: false, new PlaytestLog(log)));
            var line = Assert.Single(LogLines(log));
            Assert.Equal("ended", line.GetProperty("outcome").GetString());
            Assert.Contains(ending, line.GetProperty("message").GetString());
            Assert.False(File.Exists(save));
        }
        finally { File.Delete(log); File.Delete(save); }
    }

    [Fact]
    public void Help_names_the_options()
    {
        var output = new StringWriter();
        Assert.Equal(0, CommandLine.Run(["help"], TextReader.Null, output, inputRedirected: true));
        Assert.Contains("--log FILE", output.ToString());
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
