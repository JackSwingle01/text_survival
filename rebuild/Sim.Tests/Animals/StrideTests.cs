namespace Survival.Tests;

public class StrideTests
{
    static (World World, Agent Caribou) Resting()
    {
        var w = PlannerTests.Strip();
        w.PoolCache = null;
        var caribou = PlannerTests.Animal(w, Species.Caribou, new TileId(20, 1));
        while (w.Minute % Fauna.StrideMinutes != 0) Sim.Advance(w, 1);
        return (w, caribou);
    }

    static void Lies(Agent a, int minutes) => a.Doing = new Doing { Plain = new Rest(a.Id), MinutesLeft = minutes };

    [Fact]
    public void ACalmAnimal_LivesItsStrideAtOnce_ThenCountsItDown()
    {
        var (w, caribou) = Resting();
        Lies(caribou, 30);
        double water = caribou.Body.HydrationMl;
        Sim.Advance(w, 1);
        double lived = caribou.Body.HydrationMl;
        Assert.True(lived < water);
        Assert.Equal(Fauna.StrideMinutes - 1, caribou.Doing!.LivedAhead);
        Sim.Advance(w, Fauna.StrideMinutes - 1);
        Assert.Equal(lived, caribou.Body.HydrationMl);
        Assert.Equal(0, caribou.Doing!.LivedAhead);
        Sim.Advance(w, 1);
        Assert.True(caribou.Body.HydrationMl < lived);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFrightenedOrWindedAnimal_LivesMinuteByMinute(bool frightened)
    {
        var (w, caribou) = Resting();
        Lies(caribou, 30);
        if (frightened) caribou.Mind.Fear = 1;
        else caribou.Body.SprintSpentLevel = 0.5;
        Assert.Equal(1, Fauna.Stride(w, caribou, caribou.Doing!));
    }

    /// Cut short, its stride is still lived: what it does next lives none of those minutes again.
    [Fact]
    public void AStrideCutShort_IsNotLivedTwice()
    {
        var (w, caribou) = Resting();
        Lies(caribou, 30);
        double before = caribou.Body.HydrationMl;
        Sim.Advance(w, 1);
        double perMinute = (before - caribou.Body.HydrationMl) / Fauna.StrideMinutes;
        Lies(caribou, 30);
        Sim.Advance(w, 2 * Fauna.StrideMinutes - 1);
        Assert.Equal(2 * Fauna.StrideMinutes * perMinute, before - caribou.Body.HydrationMl, 0.01 * perMinute);
    }

    /// A stride lives its bite and its company with its body: frightened out of one, it has none of them again in the same minutes.
    [Fact]
    public void AStrideCutShort_BitesAndKeepsCompanyOnce()
    {
        var (w, caribou) = Resting();
        TestKit.SetHunger(caribou, 0.5);
        caribou.Body.CompanyPct = 0.5;
        caribou.Doing = new Doing { Plain = TestKit.Grazing(caribou.Id, caribou.Tile), MinutesLeft = 30 };
        double hungry = caribou.Body.CaloriesKcal;
        Sim.Advance(w, 1);
        var (fed, company) = (caribou.Body.CaloriesKcal, caribou.Body.CompanyPct);
        Assert.True(fed > hungry && company < 0.5);
        caribou.Mind.Fear = 1;
        Sim.Advance(w, Fauna.StrideMinutes - 1);
        Assert.IsType<Eat>(caribou.Doing?.Activity);
        Assert.Equal((fed, company), (caribou.Body.CaloriesKcal, caribou.Body.CompanyPct));
        Sim.Advance(w, 1);
        Assert.True(caribou.Body.CaloriesKcal > fed && caribou.Body.CompanyPct < company);
    }

    /// A stride lives no wounds, so what is dealt in the middle of one runs from the next minute, while its water is not lost twice.
    [Fact]
    public void AnAnimalHurtMidStride_LivesItsWoundsAtOnce()
    {
        var (w, caribou) = Resting();
        Lies(caribou, 30);
        Sim.Advance(w, 1);
        double water = caribou.Body.HydrationMl;
        caribou.Body.SprintSpentLevel = 0.5;
        Sim.Advance(w, 1);
        Assert.True(caribou.Body.SprintSpentLevel < 0.5);
        Assert.Equal(water, caribou.Body.HydrationMl);
    }

    [Fact]
    public void ASaveMidStride_LivesOnTheSame()
    {
        var w = TestWorlds.New(3);
        Sim.Advance(w, 62);
        Assert.Contains(w.Agents.Values, a => a.Doing?.LivedAhead > 0);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Sim.Advance(w, 60);
        Sim.Advance(loaded, 60);
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }

    /// While the scheduler lives a minute a herd on one tile shares one look; between minutes nothing old is read.
    [Fact]
    public void ALookIsShared_OnlyWhileAMinuteIsLived()
    {
        var (w, caribou) = Resting();
        var wolf = PlannerTests.Animal(w, Species.Wolf, new TileId(21, 1));
        w.Looks = new();
        var look = Noticing.Of(w, caribou).Groups();
        Assert.Same(look, Noticing.Of(w, caribou).Groups());
        wolf.Tile = new TileId(22, 1);
        Assert.NotSame(look, Noticing.Of(w, caribou).Groups());
        Sim.Advance(w, 1);
        Assert.Null(w.Looks);
    }
}
