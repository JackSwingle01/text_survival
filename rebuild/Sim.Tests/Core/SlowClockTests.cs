namespace Survival.Tests;

public class SlowClockTests
{
    static int GameDaysIn(Season season)
    {
        int days = 0;
        for (int day = 0; day < SlowClock.DaysPerYear; day++)
            if (Weather.SeasonAt(day * 1440L) == season) days++;
        return days;
    }

    [Theory]
    [InlineData(Season.Spring)]
    [InlineData(Season.Summer)]
    [InlineData(Season.Fall)]
    [InlineData(Season.Winter)]
    public void EachSeason_LastsAboutThirtyGameDays(Season season) => Assert.InRange(GameDaysIn(season), 29, 31);

    [Fact]
    public void AGameYear_LaterIsTheSameDayOfTheYear()
    {
        Assert.Equal(182, Weather.DayOfYear(0));
        Assert.Equal(182, Weather.DayOfYear(120 * 1440L));
    }

    [Fact]
    public void BeforeTheStart_TheCalendarRunsBackward() => Assert.Equal(Weather.DayOfYear(119 * 1440L), Weather.DayOfYear(-1440));

    // A year's 365 days played in 120 game days: each slow rate is the real one, 365/120 times as fast.

    [Fact]
    public void AKiloOfFat_HoldsThe120DayYearsShareOf7700Kcal() => Assert.Equal(7700 * 120 / 365.0, Body.KcalPerKgFat, 6);

    [Fact]
    public void AKiloOfMuscle_HoldsThe120DayYearsShareOf1320Kcal() => Assert.Equal(1320 * 120 / 365.0, Body.KcalPerKgMuscle, 6);

    [Fact]
    public void WorkedGround_RegrowsInThe120DayYearsShareOfFourWeeks() => Assert.Equal(672 * 120 / 365.0, Pools.ForageRespawnHours, 6);

    // The food lines are kcal the body is short, so a day's eating missed still means the same hunger.
    [Theory]
    [InlineData(2200, Priority.Want)]
    [InlineData(2400, Priority.Need)]
    public void AFedPerson_ShortAboutADaysFood_NeedsFood(double shortKcal, Priority expected)
    {
        var body = BodyState.BaselineHuman();
        double targetFatKg = body.FatKg;
        body.FatKg -= shortKcal / Body.KcalPerKgFat * body.WeightKg / Body.BaselineWeightKg;
        Assert.Equal(expected, Priorities.FoodPriority(body, Species.Human, targetFatKg, seeingTo: false));
    }

    [Fact]
    public void MinuteOn_IsTheFirstGameDayStandingForThatCalendarDay()
    {
        long autumn = Weather.MinuteOn(266);
        Assert.True(Weather.DayOfYear(autumn) >= 266);
        Assert.True(Weather.DayOfYear(autumn - 1440) < 266);
        Assert.Equal(Season.Fall, Weather.SeasonAt(autumn));
        Assert.Equal(9 * 60, Weather.MinuteOfDay(autumn));
    }

    [Fact]
    public void ACaribouCalvesAt365Over120TimesItsRealDailyChance() =>
        Assert.Equal(0.030 * 365 / 120, Population.BirthsPerHeadPerGameDay(Species.Caribou)!.Value, 9);
}
