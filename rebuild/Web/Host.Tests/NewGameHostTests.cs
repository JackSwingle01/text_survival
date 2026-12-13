using System.Text.Json;
using Survival.Cli;

namespace Survival.Web.Tests;

/// A new game as the new-game screen chooses it: the people at the camp and the season, through the host's
/// one new-game path and the CLI's options.
public class NewGameHostTests
{
    const int Seed = 1;

    static ViewDto View(string json) => JsonSerializer.Deserialize(json, HostJson.Default.ViewDto)!;
    static SettlingDto Progress(string json) => JsonSerializer.Deserialize(json, HostJson.Default.SettlingDto)!;

    static List<Agent> AtCamp(GameHost h) =>
        [.. h.World.Agents.Values.Where(a => !a.Mind.FromInput && a.Species == Species.Human && a.Tile == Map.Of(h.World).Camp)];

    [Fact]
    public void The_page_posts_one_record_and_its_defaults_are_todays_start()
    {
        var chosen = new GameHost();
        string json = chosen.NewGame("""{"seed":1}""");
        var v = View(json);
        Assert.Equal(new GameHost().NewGame(Seed), json);
        Assert.Equal((0L, "Summer"), (v.Minute, v.Clock.Season));
        Assert.Single(AtCamp(chosen));
    }

    [Fact]
    public void Nobody_at_camp_and_the_opening_line_says_so()
    {
        var h = new GameHost();
        var v = View(h.NewGame("""{"seed":1,"camp":0}"""));
        Assert.Empty(AtCamp(h));
        Assert.Equal("Separated from the tribe in the crossing. You are alone at the camp.", v.Log[0].Text);
    }

    [Fact]
    public void Ten_at_camp_in_winter_are_named_in_the_opening_line_on_a_winter_morning()
    {
        var h = new GameHost();
        var v = View(h.NewGame("""{"seed":1,"camp":10,"season":"winter"}"""));
        var people = AtCamp(h);
        Assert.Equal(10, people.Count);
        Assert.Equal("Winter", v.Clock.Season);
        Assert.Equal(Weather.StartMinute(Season.Winter), v.Minute);
        Assert.Equal(9 * 60, v.Clock.MinuteOfDay);
        foreach (var p in people) Assert.Contains(Names.Person(h.World, p.Id), v.Log[0].Text);
        Assert.Matches(@"^Separated from the tribe in the crossing\. (\w+, ){8}\w+ and \w+ made it to the camp with you\.$", v.Log[0].Text);
    }

    [Theory]
    [InlineData("""{"seed":1,"camp":11}""")]
    [InlineData("""{"seed":1,"camp":-1}""")]
    [InlineData("""{"seed":1,"season":"monsoon"}""")]
    [InlineData("""{"seed":1,"season":"2"}""")]
    public void A_choice_out_of_range_is_refused(string json) =>
        Assert.ThrowsAny<ArgumentException>(() => new GameHost().NewGame(json));

    /// The pass begins on the season's morning; stopped at once, the player arrives then with the people chosen.
    [Fact]
    public void A_settled_game_takes_the_same_record_and_keeps_both_choices()
    {
        var h = new GameHost();
        var begun = Progress(h.NewGame("""{"seed":1,"settle":true,"days":2,"people":4,"camp":3,"season":"Fall"}"""));
        Assert.Equal((2, 4), (begun.Days, begun.InValley));
        Progress(h.StopSettling());
        var v = View(h.View());
        Assert.Equal((Weather.StartMinute(Season.Fall), "Fall"), (v.Minute, v.Clock.Season));
        Assert.Equal(3, AtCamp(h).Count(p => Opinion.Of(p, h.World.Agent(AgentId.Player)) > 0.7));
    }

    [Fact]
    public void The_cli_takes_the_people_at_camp_and_the_season()
    {
        var output = new StringWriter();
        Assert.Equal(0, CommandLine.Run(["--seed", "1", "--people", "0", "--season", "winter", "status"], TextReader.Null, output, inputRedirected: true));
        Assert.Contains("You are alone at the camp.", output.ToString());
        Assert.Contains("Winter", output.ToString());
    }

    [Theory]
    [InlineData(new[] { "--people", "11" }, "--people takes from 0 to 10")]
    [InlineData(new[] { "--people", "two" }, "--people takes from 0 to 10")]
    [InlineData(new[] { "--season", "monsoon" }, "--season takes one of Winter, Spring, Summer, Fall")]
    public void The_cli_refuses_people_or_a_season_out_of_range(string[] args, string error)
    {
        var output = new StringWriter();
        Assert.Equal(1, CommandLine.Run([.. args, "status"], TextReader.Null, output, inputRedirected: true));
        Assert.Contains(error, output.ToString());
    }

    [Fact]
    public void The_cli_help_lists_both()
    {
        Assert.Contains("--people N", CommandLine.Options);
        Assert.Contains("--season NAME", CommandLine.Options);
    }
}
