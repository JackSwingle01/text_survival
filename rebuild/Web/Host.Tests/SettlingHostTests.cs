using System.Text.Json;
using Survival.Cli;

namespace Survival.Web.Tests;

/// A game begun with a settling pass, through the host and the CLI: a small band and a short pass, down the same
/// path as the game's own (which takes minutes, and is run by SettlingTests' Slow test).
public class SettlingHostTests
{
    const int Seed = 1;

    static SettlingDto Progress(string json) => JsonSerializer.Deserialize(json, HostJson.Default.SettlingDto)!;
    static ViewDto View(string json) => JsonSerializer.Deserialize(json, HostJson.Default.ViewDto)!;

    static SettlingPass Small() => SettlingPass.Begin(World.New(Seed), people: 3, lengthMinutes: 90);

    [Fact]
    public void The_pass_runs_in_slices_that_say_how_far_it_has_got_and_the_last_begins_the_game()
    {
        var h = new GameHost();
        var begun = Progress(h.BeginSettling(Small()));
        Assert.Equal((0, 1, 1, false), (begun.DonePct, begun.Day, begun.Days, begun.Done));
        Assert.Throws<InvalidOperationException>(() => h.View());
        var half = Progress(h.Settle(45));
        Assert.Equal((0.5, false), (half.DonePct, half.Done));
        var done = Progress(h.Settle(600));
        Assert.Equal((1.0, true, 3), (done.DonePct, done.Done, done.Crossed + done.Dead + done.InValley));
        var v = View(h.View());
        Assert.Equal(90, v.Minute);
        Assert.Equal(["Separated from the tribe in the crossing.", "Your goal is to cross the dangerous mountain pass in the east.", "The tribe left this camp a day ago, for the pass."],
            v.Log.Select(l => l.Text.Split(". ")[0].TrimEnd('.') + "."));
        Assert.Contains("made it to the camp with you", v.Log[0].Text);
        Assert.DoesNotContain(" and ", v.Log[0].Text);
        Assert.Throws<InvalidOperationException>(() => h.Settle(1));
    }

    [Fact]
    public void Stop_begins_the_game_at_the_minute_the_pass_has_reached()
    {
        var h = new GameHost();
        h.BeginSettling(SettlingPass.Begin(World.New(Seed), people: 3, lengthMinutes: 3 * 1440));
        h.Settle(30);
        var stopped = Progress(h.StopSettling());
        Assert.Equal((1.0, true, 1, 1, 3, 30), (stopped.DonePct, stopped.Done, stopped.Day, stopped.Days, stopped.Crossed + stopped.Dead + stopped.InValley, stopped.Minutes));
        var v = View(h.View());
        Assert.Equal(30, v.Minute);
        Assert.Equal("The tribe left this camp a day ago, for the pass.", v.Log[^1].Text);
        Assert.Throws<InvalidOperationException>(() => h.StopSettling());
        Assert.Throws<InvalidOperationException>(() => h.Settle(1));
    }

    [Fact]
    public void A_pass_stopped_before_its_first_minute_begins_the_game_on_its_first()
    {
        var h = new GameHost();
        h.BeginSettling(Small());
        var stopped = Progress(h.StopSettling());
        Assert.Equal((1.0, true), (stopped.DonePct, stopped.Done));
        Assert.Equal(0, View(h.View()).Minute);
    }

    [Fact]
    public void The_days_and_band_size_shape_the_pass()
    {
        var h = new GameHost();
        var begun = Progress(h.NewGame(new NewGameDto(Seed, Settle: true, Days: 2, People: 4)));
        Assert.Equal((2, 4), (begun.Days, begun.InValley));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameHost().NewGame(new NewGameDto(Seed, Settle: true, Days: 0, People: 4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameHost().NewGame(new NewGameDto(Seed, Settle: true, Days: 2, People: 0)));
    }

    [Fact]
    public void A_plain_new_game_drops_a_pass_under_way()
    {
        var h = new GameHost();
        h.BeginSettling(Small());
        Assert.Equal(0, View(h.NewGame(Seed)).Minute);
        Assert.Throws<InvalidOperationException>(() => h.Settle(1));
    }

    [Fact]
    public void The_cli_refuses_to_settle_a_loaded_save()
    {
        string save = Path.GetTempFileName();
        var output = new StringWriter();
        try
        {
            Assert.Equal(1, CommandLine.Run(["--settle", "--load", save, "status"], TextReader.Null, output, inputRedirected: true));
            Assert.Contains("--settle, --people and --season make a new world; they do not go with --load", output.ToString());
        }
        finally { File.Delete(save); }
    }

    [Theory]
    [InlineData(new[] { "--settle", "status" }, SettlingPass.Days, SettlingPass.People, new[] { "status" })]
    [InlineData(new[] { "--settle", "3", "wait 60" }, 3, SettlingPass.People, new[] { "wait 60" })]
    [InlineData(new[] { "--settle", "3", "5", "--dev", "60" }, 3, 5, new[] { "--dev", "60" })]
    public void The_cli_settle_takes_its_days_then_its_band_size_when_they_follow_it(string[] args, int days, int people, string[] left)
    {
        var rest = args.Skip(1).ToList();
        Assert.Equal(new SettleOptions(days, people), SettleOptions.Take(rest));
        Assert.Equal(left, rest);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("3", "0")]
    [InlineData("99999999999")]
    public void The_cli_refuses_a_settle_of_no_days_or_nobody(params string[] numbers)
    {
        var output = new StringWriter();
        Assert.Equal(1, CommandLine.Run(["--settle", .. numbers, "status"], TextReader.Null, output, inputRedirected: true));
        Assert.Contains("--settle takes the days and the band size, each at least 1", output.ToString());
    }

    [Fact]
    public void The_cli_says_its_progress_apart_from_its_output()
    {
        var host = new GameHost();
        var (output, progress) = (new StringWriter(), new StringWriter());
        var cli = new TextFrontEnd(host, output, dev: false);
        host.BeginSettling(Small());
        cli.Settle(progress);
        Assert.Contains("settling: day 1 of 1, 100%", progress.ToString());
        Assert.Matches(@"settled: \d crossed, \d died, \d live on in the valley", progress.ToString());
        Assert.DoesNotContain("settl", output.ToString());
        Assert.Contains("The tribe left this camp", output.ToString());
        Assert.Contains("time: day 1", output.ToString());
    }
}
