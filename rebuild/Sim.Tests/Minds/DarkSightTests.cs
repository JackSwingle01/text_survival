namespace Survival.Tests;

/// Darkness cuts sight down to a floor, and a fire lights the ground around it: what counts is the light on the
/// tile looked at, for people and animals alike. Open plain under a clear sky, so only the light changes a view.
public class DarkSightTests
{
    const long Midnight = 15 * 60;
    static readonly TileId Centre = NoticingTests.Centre;
    static TileId East(int tiles) => NoticingTests.East(tiles);

    static (World World, Agent Me) At(long minute, WeatherSample? sky = null, Action<Terrain[,]>? shape = null)
    {
        var w = NoticingTests.Plain(sky, shape);
        w.Minute = minute;
        return (w, NoticingTests.Person(w, Centre));
    }

    static FireState LightAPit(World w, TileId at, double kg = 2) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = at, BurningKg = { [Resource.BirchBranch] = kg } };

    static void GoOut(FireState f)
    {
        f.BurningKg.Clear();
        (f.HasEmbers, f.EmberDurationHours, f.EmberHoursRemaining, f.EmberStartTempF) = (true, 2, 2, 700);
    }

    static IEnumerable<TileId> StepAway(TileId t) =>
        from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } select new TileId(t.X + dx, t.Y + dy);

    static void SetBrain(Agent a, double condition) =>
        Body.SetCondition(a.Body, a.Body.Regions.SelectMany(r => r.Organs).Single(o => o.Name == "Brain"), condition);

    [Fact]
    public void AClearMidnight_ShowsOnlyTheTilesNextToYou_WhereNoonShowsElevenOut()
    {
        var (day, byDay) = At(3 * 60);
        Assert.True(Sight.InSight(day, byDay, East(11)));
        var (night, byNight) = At(Midnight);
        Assert.Equal(StepAway(Centre).Order(), Sight.InView(night, byNight).Order());
    }

    /// A whiteout or a wood cuts a clear day's sight below the next tile; the floor holds there too, by night and by day.
    [Theory]
    [InlineData(Midnight)]
    [InlineData(3 * 60)]
    public void InAWhiteoutAmongTrees_TheTilesNextToYouAreStillSeen(long minute)
    {
        var (w, me) = At(minute, NoticingTests.Clear with { Rolled = WeatherCondition.Whiteout, TemperatureC = -15 },
            ground => { foreach (var t in StepAway(Centre)) ground[t.X, t.Y] = Terrain.Forest; });
        Assert.Equal(StepAway(Centre).Order(), Sight.InView(w, me).Order());
    }

    [Fact]
    public void LightingAFire_BringsTheGroundAroundItIntoView_AndItGoingOut_TakesItAway()
    {
        var (w, me) = At(Midnight);
        var dark = Sight.InView(w, me);
        var pit = LightAPit(w, Centre);
        var lit = Sight.InView(w, me);
        Assert.Contains(East(2), lit);
        Assert.DoesNotContain(East(4), lit);
        GoOut(pit);
        Assert.Equal(dark, Sight.InView(w, me));
    }

    /// Eight tiles off, within the day's eleven: the fire and the ground beside it show from the dark, and the dark between
    /// does not. Past the day's reach no fire shows.
    [Fact]
    public void FromTheDark_AFireShows_ButNotTheDarkBetween()
    {
        var (w, me) = At(Midnight);
        LightAPit(w, East(8));
        var view = Sight.InView(w, me);
        Assert.Contains(East(8), view);
        Assert.Contains(East(9), view);
        Assert.DoesNotContain(East(3), view);
        var (far, you) = At(Midnight);
        LightAPit(far, East(12));
        Assert.DoesNotContain(East(12), Sight.InView(far, you));
    }

    [Fact]
    public void BesideAFire_ThePersonInTheDarkIsMissed_ButTheyNoticeWhoeverTheFireLights()
    {
        var (w, me) = At(Midnight);
        LightAPit(w, Centre);
        var out6 = NoticingTests.Person(w, East(6));
        Assert.False(Noticing.Of(w, me).Notices(out6));
        Assert.True(Noticing.Of(w, out6).Notices(me));
    }

    [Fact]
    public void ABlindBody_SeesNothing_EvenByAFire()
    {
        var (w, me) = At(Midnight);
        LightAPit(w, Centre);
        SetBrain(me, 0);
        Assert.Empty(Sight.InView(w, me));
    }

    /// Every minute of the evening shows no more than the last, by no great jump, from the day's view to the night's.
    [Fact]
    public void Dusk_ShrinksTheViewGradually()
    {
        var (w, me) = At(0);
        w.Minute = Weather.DuskAt(w, 0) - 1;
        int day = Sight.InView(w, me).Count, last = day, steps = 0;
        for (int minute = 0; minute < 4 * 60 && !Weather.IsDarkOut(w, w.Minute); minute++)
        {
            w.Minute++;
            int now = Sight.InView(w, me).Count;
            Assert.True(now <= last, $"the view grew from {last} to {now} at dusk");
            Assert.True(last - now <= day / 10, $"the view fell from {last} to {now} in a minute");
            if (now < last) steps++;
            last = now;
        }
        Assert.Equal(StepAway(Centre).Count(), last);
        Assert.True(steps >= 8, $"dusk fell in {steps} steps");
    }

    /// The wolf keeps half its day's sight, the raven none of it: by night the wolf sees a caribou five tiles off, and
    /// neither sees what it would by day.
    [Fact]
    public void Animals_SeeInTheDarkByTheirKind()
    {
        bool Sees(Species kind, int tiles, long minute)
        {
            var w = NoticingTests.Plain();
            w.Minute = minute;
            var animal = PlannerTests.Animal(w, kind, Centre);
            animal.Mind.Choice = null;
            return Noticing.Of(w, animal).Sees(East(tiles));
        }
        const long Late = 12 * 60 + 15;
        Assert.True(Weather.IsDarkOut(NoticingTests.Plain(), Late) && Fauna.ActiveNow(At(Late).World, Species.Wolf));
        Assert.True(Sees(Species.Wolf, 5, Late));
        Assert.False(Sees(Species.Wolf, 6, Late));
        Assert.True(Sees(Species.Raven, 11, 3 * 60));
        Assert.False(Sees(Species.Raven, 3, Late));
    }

    /// What the light shows an animal is what it shows a person: a person by a fire is seen from the day's distance.
    [Fact]
    public void APersonByAFire_IsSeenByAnAnimalInTheDark_FromFartherThanOneWithout()
    {
        bool Notices(bool fire)
        {
            var w = NoticingTests.Plain(NoticingTests.Clear with { WindLevel = 0.5, Heading = WindDirection.West });
            w.Minute = 12 * 60 + 15;
            var wolf = PlannerTests.Animal(w, Species.Wolf, Centre);
            var person = NoticingTests.Person(w, East(9));
            if (fire) LightAPit(w, East(9));
            return Noticing.Of(w, wolf).Sees(person.Tile);
        }
        Assert.True(Notices(fire: true));
        Assert.False(Notices(fire: false));
    }

    /// Dark inside by day, a bear's cave shows its rock from outside as any ground does; at night it does not.
    [Fact]
    public void ADarkSite_IsSeenFromOutsideByDay()
    {
        var w = TestWorlds.New(53); // the first seed whose valley has a Bear Cave
        w.FixedWeather = NoticingTests.Clear;
        var m = Map.Of(w);
        var cave = m.Sites.Single(site => site.Value.Id == "bear_cave").Key;
        var from = new TileId(cave.X + 2, cave.Y);
        w.Minute = 3 * 60;
        Assert.True(Weather.IsDark(Weather.LightLevel(w, cave)));
        Assert.Contains(cave, Sight.Visible(w, from));
        w.Minute = Midnight;
        Assert.DoesNotContain(cave, Sight.Visible(w, from));
    }

    /// The player's look comes every quarter hour, but ground never seen that a fire lights is taken in at once.
    [Fact]
    public void GroundAFireLights_IsOnThePlayersMap_TheNextMinute()
    {
        var w = TestWorlds.FreshPlayer(TestWorlds.Bare(17));
        w.FixedWeather = NoticingTests.Clear;
        w.Minute = Midnight + 1;
        var me = w.Agent(AgentId.Player);
        Memory.Of(me).Explored = null;
        Sim.Advance(w, 2);
        int before = Memory.Of(me).GroundSeenCount;
        LightAPit(w, me.Tile, 5);
        Sim.Advance(w, 1);
        Assert.True(Memory.Of(me).GroundSeenCount > before);
    }
}
