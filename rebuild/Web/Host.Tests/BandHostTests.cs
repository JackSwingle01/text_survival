using System.Text.Json;
using Survival;
using Survival.Web;

namespace Survival.Web.Tests;

/// The band prototype's host: a view of four people at dawn, a day turned on the duties set, and a
/// dusk report for each.
public class BandHostTests
{
    static BandViewDto View(string json) => JsonSerializer.Deserialize(json, HostJson.Default.BandViewDto)!;

    [Fact]
    public void A_day_of_duties_comes_back_with_a_line_for_each_person_and_the_camp_pile()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        Assert.Equal(4, dawn.People.Count);
        Assert.Contains(dawn.Builds, b => b.Id == "lean_to" && b.Name.Length > 0);
        var ground = dawn.Grounds[0];
        var duties = new DayDto([
            new DutyDto(dawn.People[0].Id, "Forage", ground.X, ground.Y, Focus: "Food"),
            new DutyDto(dawn.People[1].Id, "Build", Recipe: "lean_to"),
        ]);
        var dusk = View(host.Day(JsonSerializer.Serialize(duties, HostJson.Default.DayDto)));
        Assert.StartsWith("Dusk. Day 1:", dusk.Report[0]);
        foreach (var p in dawn.People) Assert.Contains(dusk.Report, line => line.StartsWith($"  {p.Name}: "));
        Assert.Contains(dusk.Report, line => line.StartsWith("  Camp pile: "));
        Assert.StartsWith("Day 2:", dusk.When);
    }

    [Fact]
    public void A_build_duty_with_nothing_to_build_is_refused()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var day = new DayDto([new DutyDto(dawn.People[0].Id, "Build")]);
        Assert.Throws<ArgumentException>(() => host.Day(JsonSerializer.Serialize(day, HostJson.Default.DayDto)));
    }

    /// A watched day: the band on the live map by name and duty while it runs, then the same dusk report as a day lived whole.
    [Fact]
    public void A_watched_day_shows_the_band_at_work_then_stops_at_dusk_with_the_report()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var duties = new DayDto([new DutyDto(dawn.People[0].Id, "Water")]);
        Assert.Throws<InvalidOperationException>(() => host.Watch(60));
        var start = JsonSerializer.Deserialize(host.Dawn(JsonSerializer.Serialize(duties, HostJson.Default.DayDto)), HostJson.Default.BandWatchDto)!;
        Assert.False(start.Dusk);
        var first = Assert.Single(start.Live.Actors, a => a.Name == dawn.People[0].Name);
        Assert.StartsWith("To fetch water for the camp", first.State);
        Assert.StartsWith($"{first.Name}: ", first.Doing);
        BandWatchDto watched = start;
        int calls = 0;
        while (!watched.Dusk && calls++ < 200) watched = JsonSerializer.Deserialize(host.Watch(30), HostJson.Default.BandWatchDto)!;
        Assert.True(watched.Dusk, "no dusk in 100 hours");
        var dusk = View(host.View());
        Assert.StartsWith("Dusk. Day 1:", dusk.Report[0]);
        Assert.Contains(dusk.Report, line => line.StartsWith($"  {dawn.People[0].Name}: fetch water for the camp"));
        Assert.StartsWith("Day 2:", dusk.When);
        Assert.Throws<InvalidOperationException>(() => host.Watch(30));
    }
}
