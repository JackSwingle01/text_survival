namespace Survival.Tests;

/// A new game's choices: how many people are at the camp with the player, and the season it opens in.
public class GameStartTests
{
    const int Seed = 17;

    static List<Agent> AtCamp(World w) => [.. w.Agents.Values.Where(a => TestKit.IsNpc(a) && a.Tile == Map.Of(w).Camp)];

    [Fact]
    public void The_default_start_is_todays_one_companion_in_summer_at_minute_0()
    {
        var w = World.Start(new GameStart(Seed));
        Assert.Equal((0L, Season.Summer), (w.Minute, Weather.SeasonAt(w.Minute)));
        Assert.Single(AtCamp(w));
        Assert.Equal(Save.ToJson(World.Start(Seed)), Save.ToJson(w));
    }

    [Fact]
    public void Nobody_at_camp_leaves_the_player_alone()
    {
        var w = World.Start(new GameStart(Seed, AtCamp: 0));
        Assert.DoesNotContain(w.Agents.Values, TestKit.IsNpc);
    }

    /// Each as today's one: the companion's body and kit, its opinion of the player; and of each other, as they crossed together.
    [Fact]
    public void Ten_at_camp_are_ten_companions_each_as_todays_one_with_their_own_names()
    {
        var w = World.Start(new GameStart(Seed, AtCamp: GameStart.MostAtCamp));
        var people = AtCamp(w);
        Assert.Equal(10, people.Count);
        Assert.Equal(10, people.Select(p => Names.Person(w, p.Id)).Distinct().Count());
        var player = w.Agent(AgentId.Player);
        foreach (var p in people)
        {
            Assert.Equal(Map.Of(w).Camp, p.Mind.Camp);
            Assert.Contains(p.Mind.Pack.Gear, i => i.Kind == "flint_knife");
            Assert.Equal(0.8, Opinion.Of(p, player), 6);
            Assert.True(Company.IsCompany(p, player));
            foreach (var other in people.Where(o => o != p)) Assert.Equal(0.8, Opinion.Of(p, other), 6);
            Assert.Contains(p.Id, Memory.Of(player).Sightings.Keys);
        }
    }

    /// The choices are the world's once it starts: its minute and its people, which a save already holds.
    [Fact]
    public void A_winter_start_with_ten_at_camp_saves_and_loads_as_it_was()
    {
        var w = World.Start(new GameStart(Seed, AtCamp: 10, Season: Season.Winter));
        string json = Save.ToJson(w);
        var loaded = TestWorlds.Load(json);
        Assert.Equal((w.Minute, w.PlayerBeganMinute, 10), (loaded.Minute, loaded.PlayerBeganMinute, AtCamp(loaded).Count));
        Assert.Equal(json, Save.ToJson(loaded));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void More_than_ten_or_fewer_than_none_is_refused(int atCamp) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => World.Start(new GameStart(Seed, AtCamp: atCamp)));

    /// As far into each season as today's start is into summer, at 09:00, so a summer start is today's.
    [Theory]
    [InlineData(Season.Winter)]
    [InlineData(Season.Spring)]
    [InlineData(Season.Summer)]
    [InlineData(Season.Fall)]
    public void Each_season_opens_on_a_morning_of_that_season(Season season)
    {
        long start = Weather.StartMinute(season);
        Assert.Equal(season, Weather.SeasonAt(start));
        Assert.Equal(9 * 60, Weather.MinuteOfDay(start));
        Assert.True(start >= 0);
        Assert.Equal(season == Season.Summer, start == 0);
    }

    /// Seed 1's camp is bare in July, as TileSheetTests has it; seed 17's keeps a little of the first front's snow even then.
    [Fact]
    public void A_winter_start_has_snow_at_camp_and_a_summer_start_none()
    {
        var winter = World.Start(new GameStart(1, Season: Season.Winter));
        var summer = World.Start(new GameStart(1, Season: Season.Summer));
        var camp = Map.Of(winter).Camp;
        Assert.Equal((Weather.StartMinute(Season.Winter), Season.Winter), (winter.Minute, Weather.SeasonAt(winter.Minute)));
        Assert.Equal(winter.Minute, winter.PlayerBeganMinute);
        Assert.True(Ground.Within(winter, camp).SnowDepthM > 0, $"{Ground.Within(winter, camp).SnowDepthM} m of snow in winter");
        Assert.Equal(0, Ground.Within(summer, camp).SnowDepthM);
        Assert.True(Weather.At(winter, winter.Minute).TemperatureC < Weather.At(summer, summer.Minute).TemperatureC);
    }

    /// The pass begins in the season and the player arrives after it with the people chosen.
    [Fact]
    public void A_settled_start_begins_its_pass_in_the_season_and_ends_with_the_people_at_camp()
    {
        var pass = SettlingPass.Begin(new GameStart(Seed, AtCamp: 3, Season: Season.Winter), days: 1, people: 2);
        pass.Stop();
        var w = pass.Finish();
        Assert.Equal(Weather.StartMinute(Season.Winter), w.Minute);
        Assert.Equal(3, AtCamp(w).Count(p => Opinion.Of(p, w.Agent(AgentId.Player)) > 0.7));
    }
}
