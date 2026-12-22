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
        var lines = text.Split('\n');
        int first = Array.FindIndex(lines, l => l.Contains("Separated from the tribe"));
        Assert.Contains("Your goal is to cross the dangerous mountain pass in the east.", lines[first + 1]);
        Assert.Contains("time: day 1", text);
        Assert.Contains("place: ", text);
    }

    /// No one can take unfinished work off a pile, so no verb names it: the view and `verbs` say it is there themselves.
    [Fact]
    public void A_pile_holding_only_unfinished_work_says_so()
    {
        var (host, cli, output) = Start();
        var tile = host.World.Agent(AgentId.Player).Tile;
        foreach (var npc in host.World.Agents.Values.Where(a => a.Id != AgentId.Player).Select(a => a.Id).ToList())
            Agents.Remove(host.World, npc); // alone: no one puts anything more on it
        Items.PileAt(host.World, tile).Projects = [new MakeProject { Recipe = "stone_club" }];
        cli.Run("wait 1");
        var pile = Assert.Single(cli.View.LocationFeatures, f => f.Kind == "pile");
        Assert.Empty(pile.Menu);
        Assert.Equal(["unfinished: stone club"], pile.Unfinished);
        foreach (var command in (string[])["verbs", "verbs pile"])
        {
            output.GetStringBuilder().Clear();
            cli.Run(command);
            Assert.Contains("  [pile] unfinished: stone club", output.ToString());
            Assert.DoesNotContain("no heading", output.ToString());
        }
    }

    [Fact]
    public void Verbs_numbers_every_verb_of_the_view_in_its_order()
    {
        var (host, cli, output) = Start();
        // A refused recipe is left out of the plain listing, and keeps its number.
        var shown = AllVerbs(cli.View).Select((v, i) => (N: i + 1, v.Label, Left: cli.View.Make.Contains(v) && v.Refused != null)).Where(x => !x.Left).ToList();
        output.GetStringBuilder().Clear();
        cli.Run("verbs");
        var listed = output.ToString().Split('\n').Select(l => Regex.Match(l, @"^\s*(\d+)\. (.*?)(?: \(refused:| \[|$)")).Where(m => m.Success).ToList();
        Assert.Equal(shown.Select(x => x.N), listed.Select(m => int.Parse(m.Groups[1].Value)));
        Assert.Equal(shown.Select(x => x.Label), listed.Select(m => m.Groups[2].Value.TrimEnd()));
        output.GetStringBuilder().Clear();
        cli.Run("verbs make");
        Assert.Equal(cli.View.Make.Count, Regex.Matches(output.ToString(), @"(?m)^\s*\d+\. ").Count);
    }

    /// The sleep verb lists each length with the core forecast after it (#681).
    [Fact]
    public void Verbs_lists_each_sleep_length_with_its_core_forecast()
    {
        var (_, cli, output) = Start();
        var sleep = cli.View.Tile.Single(v => v.Kind == "sleep");
        output.GetStringBuilder().Clear();
        cli.Run("verbs");
        for (int i = 0; i < sleep.Durations!.Count; i++)
            Assert.Contains($"{sleep.Durations[i]} min: core {cli.View.Body.CoreTempF:0.0} → {sleep.CoreAfterDurationsF![i]:0.0}°F (est.)", output.ToString());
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
        Assert.Null(after.Underway is { Finished: false } ? after.Underway : null);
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
        Assert.False(after.Underway is { Finished: false }, "the CLI left the body's sleep under way");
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
        Assert.Throws<ArgumentException>(() => cli.Run("truth"));
    }

    [Fact]
    public void Dev_mode_adds_truth_rest_and_the_events_the_player_does_not_hear()
    {
        var (host, cli, output) = Start(dev: true);
        output.GetStringBuilder().Clear();
        cli.Run("truth");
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
            Assert.Matches(@"^([0-9a-f]{40}(\+dirty)?|unknown)$", lines[0].GetProperty("commit").GetString());

            var walk = lines[2];
            Assert.Equal("ok", walk.GetProperty("outcome").GetString());
            Assert.True(walk.GetProperty("after").GetProperty("minute").GetInt64() > walk.GetProperty("before").GetProperty("minute").GetInt64());
            Assert.Matches(@"^day \d+ \d\d:\d\d$", walk.GetProperty("after").GetProperty("clock").GetString());
            Assert.NotEqual(lines[1].GetProperty("tile").GetRawText(), walk.GetProperty("tile").GetRawText());
            Assert.NotEqual("", walk.GetProperty("place").GetString());
            // The second process carries on where the first's walk ended: its status is logged at the walk's place.
            Assert.Equal(walk.GetProperty("place").GetString(), lines[6].GetProperty("place").GetString());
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

    [Fact]
    public void The_status_says_where_each_walk_goes()
    {
        var (_, cli, output) = Start();
        foreach (var walk in cli.View.Walk)
            Assert.Matches($@"(?m)^{walk.Label.ToLowerInvariant()}: ({(walk.Refused != null ? "refused: " : $@"{walk.Trip!.TotalMinutes} min to {walk.Trip.To}")})", output.ToString());
    }

    /// A verb used up renumbers the ones after it: a number from an older listing must not run whatever holds it now.
    [Fact]
    public void A_number_names_the_verb_the_last_listing_gave_it_or_nothing()
    {
        var (_, cli, _) = Start();
        cli.Run("verbs");
        var numbered = VerbChoice.Numbered(cli.View);
        List<NumberedVerb> stale = [new("gone", new VerbDto("0.0", "Take the last stick", "take", 1, null)), .. numbered];
        var e = Assert.Throws<ArgumentException>(() => VerbChoice.ByNumber(numbered, stale, 2));
        Assert.Contains("Take the last stick", stale[0].Verb.Label);
        Assert.Contains($"was '{numbered[0].Verb.Label}'", e.Message);
        Assert.Same(numbered[1].Verb, VerbChoice.ByNumber(numbered, numbered, 2));
    }

    [Fact]
    public void Words_of_a_label_in_its_order_name_the_one_verb_that_holds_them()
    {
        VerbDto V(string id, string label) => new(id, label, "x", 1, null);
        List<NumberedVerb> verbs = [new("a", V("1.0", "Take 4 L water")), new("b", V("1.1", "Take 5 sticks, 82% wet")), new("c", V("1.2", "Put down sticks"))];
        Assert.Equal("1.0", VerbChoice.Resolve(verbs, "take water", fighting: false).Id);
        Assert.Equal("1.1", VerbChoice.Resolve(verbs, "Take sticks", fighting: false).Id);
        Assert.Throws<ArgumentException>(() => VerbChoice.Resolve(verbs, "sticks", fighting: false));
        Assert.Throws<ArgumentException>(() => VerbChoice.Resolve(verbs, "water take", fighting: false));
    }

    [Fact]
    public void Do_runs_a_duration_it_is_not_offered_for_the_nearest_it_is()
    {
        var (_, cli, output) = Start();
        cli.Run("stops off");
        long before = cli.View.Minute;
        cli.Run("do Sleep 180");
        Assert.Contains("120, the nearest", output.ToString());
        Assert.InRange(cli.View.Minute - before, 1, 120);
    }

    [Fact]
    public void Look_prints_the_sheet_the_page_opens_on_a_tile()
    {
        var (_, cli, output) = Start();
        output.GetStringBuilder().Clear();
        cli.Run("look");
        var menu = cli.View.Look!;
        var sheet = menu.Sheet!;
        string text = output.ToString();
        Assert.Contains($"{sheet.Title} at {sheet.X},{sheet.Y}, in sight", text);
        foreach (var g in sheet.Groups.Where(g => g.Entries.Count > 0)) Assert.Contains($"[{g.Title}]", text);
        Assert.Contains("[Who is here]", text);
        foreach (var a in menu.Actors)
        {
            Assert.Contains($"{a.Name}: {a.Doing}", text);
            if (a.Opinion is { } o)
                Assert.Contains($"Opinion of you: {(o.Value > 0 ? "+" : "")}{o.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}", text);
        }
        Assert.Contains(menu.Actors, a => a.Opinion != null);
        output.GetStringBuilder().Clear();
        cli.Run("look 0 0");
        Assert.Contains("0,0: never seen", output.ToString());
    }

    [Fact]
    public void The_map_names_its_codes_and_lists_the_cliffs_the_page_draws()
    {
        var (_, cli, _) = Start();
        var v = cli.View;
        var (x, y) = (v.Place.X, v.Place.Y);
        v = v with { Map = v.Map with { Edges = [new EdgeDto(x, y, x + 1, y, "cliff"), new EdgeDto(x + 9, y, x + 10, y, "ravine")] } };
        var whole = ViewText.Map(v).ToList();
        Assert.Contains(whole, l => l.StartsWith("legend: @ you, . never seen", StringComparison.Ordinal));
        Assert.Contains($"cliff: between {x},{y} and {x + 1},{y}", whole);
        Assert.Contains($"ravine: between {x + 9},{y} and {x + 10},{y}", whole);
        var near = ViewText.Map(v, 3).ToList();
        Assert.Contains($"cliff: between {x},{y} and {x + 1},{y}", near);
        Assert.DoesNotContain(near, l => l.StartsWith("ravine", StringComparison.Ordinal));
        Assert.Contains(near, l => l.StartsWith($"  {y,3} ", StringComparison.Ordinal) && l.Contains('@'));
    }

    /// As the page's player watching the clock would press Stop: a new alert (here the cold of a winter night with no
    /// fire) ends the wait, and the sleep, unless stops are off.
    [Theory]
    [InlineData("wait 600")]
    [InlineData("sleep 600")]
    public void A_job_stops_at_a_new_alert_while_stops_are_on(string command)
    {
        var (host, cli, output) = Start();
        Scenarios.Apply(host, "winter");
        foreach (var npc in host.World.Agents.Values.Where(a => (!a.Mind.FromInput && a.Species == Species.Human)).Select(a => a.Id).ToList())
            Agents.Remove(host.World, npc); // alone: no one lights a fire at camp
        host.World.Agent(AgentId.Player).Body.SleepDebtMinutes = 10 * 60; // tired enough to sleep on
        cli.Run("status");
        Assert.Empty(cli.View.Alerts);
        long before = cli.View.Minute;
        cli.Run(command);
        Assert.True(output.ToString().Contains("(stopping "), output.ToString());
        Assert.NotEmpty(cli.View.Alerts);
        Assert.InRange(cli.View.Minute - before, 1, 599);
    }

    [Fact]
    public void A_session_saves_on_exit_with_its_job_stopped()
    {
        var (host, cli, _) = Start();
        string path = Path.Combine(Path.GetTempPath(), $"cli-{Guid.NewGuid():N}.json");
        try
        {
            cli.Run("wait 20");
            cli.SaveOnExit(path);
            var again = new TextFrontEnd(new GameHost(), new StringWriter(), dev: false);
            again.Start(path);
            Assert.Equal(cli.View.Minute, again.View.Minute);
        }
        finally { File.Delete(path); }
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
