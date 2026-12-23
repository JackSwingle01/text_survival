namespace Survival.Tests;

/// One sun: light, warmth, the air's swing and animals' hours all follow its height.
public class SunTests
{
    const int MidSummer = 172, MidWinter = 355, Equinox = 80;

    static long Midnight(int dayOfYear) => Weather.MinuteOn(dayOfYear) - Weather.MinuteOfDay(0);
    static IEnumerable<long> MinutesOf(int dayOfYear) => Enumerable.Range(0, 1440).Select(m => Midnight(dayOfYear) + m);
    static double HoursUp(int dayOfYear) => MinutesOf(dayOfYear).Count(m => Sun.HeightDeg(m) > 0) / 60.0;

    [Theory]
    [InlineData(MidSummer, 16)]
    [InlineData(MidWinter, 8)]
    [InlineData(Equinox, 12)]
    public void TheDay_IsAsLongAsTheSeasonMakesIt(int dayOfYear, double hours) => Assert.InRange(HoursUp(dayOfYear), hours - 0.3, hours + 0.3);

    [Fact]
    public void TheDays_DrawInADayAtATime()
    {
        for (int day = MidSummer; day < MidWinter; day += 7)
            Assert.InRange(HoursUp(day) - HoursUp(day + 7), -0.05, 0.6);
    }

    [Fact]
    public void WintersNoon_WarmsFarLessThanSummers()
    {
        double summer = MinutesOf(MidSummer).Max(Sun.WarmthLevel), winter = MinutesOf(MidWinter).Max(Sun.WarmthLevel);
        Assert.InRange(winter / summer, 0.2, 0.5);
    }

    [Theory]
    [InlineData(MidSummer)]
    [InlineData(MidWinter)]
    public void TheSun_WarmsOnlyWhileItIsUp_AndLightOutlastsIt(int dayOfYear)
    {
        foreach (long m in MinutesOf(dayOfYear))
            Assert.Equal(Sun.HeightDeg(m) > 0, Sun.WarmthLevel(m) > 0);
        Assert.Contains(MinutesOf(dayOfYear), m => Sun.HeightDeg(m) < 0 && Sun.ClearSkyLevel(m) > 0.1);
    }

    [Theory]
    [InlineData(MidSummer, true)]
    [InlineData(MidSummer, false)]
    [InlineData(MidWinter, true)]
    [InlineData(MidWinter, false)]
    public void TheMinuteTheLightPasses_IsWhereItPasses(int dayOfYear, bool rising)
    {
        double at = Sun.MinuteOfDayAtLight(Midnight(dayOfYear), 0.3, rising);
        double before = Sun.ClearSkyLevel(Midnight(dayOfYear) + (long)Math.Floor(at)), after = Sun.ClearSkyLevel(Midnight(dayOfYear) + (long)Math.Ceiling(at));
        Assert.InRange(0.3, Math.Min(before, after), Math.Max(before, after));
        Assert.Equal(rising, before < after);
    }

    public static TheoryData<int, Species> CrepuscularDays()
    {
        var days = new TheoryData<int, Species>();
        foreach (var kind in Enum.GetValues<Species>().Where(s => SpeciesTable.Of(s).Activity == ActivityPattern.Crepuscular))
            foreach (int day in new[] { MidSummer, Equinox, MidWinter }) days.Add(day, kind);
        return days;
    }

    [Theory]
    [MemberData(nameof(CrepuscularDays))]
    public void ACrepuscularAnimal_IsAboutForItsWakingHours_InEverySeason_AndAsTheSunRisesAndSets(int dayOfYear, Species kind)
    {
        var minutes = MinutesOf(dayOfYear).ToList();
        Assert.Equal(24 - SpeciesTable.Of(kind).SleepHoursPerDay, minutes.Count(m => About(m, kind)) / 60.0, 0.1);
        for (int i = 1; i < minutes.Count; i++)
            if (Sun.HeightDeg(minutes[i]) > 0 != Sun.HeightDeg(minutes[i - 1]) > 0) Assert.True(About(minutes[i], kind));
    }

    [Theory]
    [InlineData(MidSummer, false, true)]
    [InlineData(Equinox, false, false)]
    [InlineData(MidWinter, true, false)]
    public void AWolf_IsAboutAllSummersNight_AndAllWintersDay(int dayOfYear, bool atNoon, bool atMidnight) =>
        Assert.Equal((atNoon, atMidnight), (About(Midnight(dayOfYear) + Sun.NoonMinuteOfDay, Species.Wolf), About(Midnight(dayOfYear), Species.Wolf)));

    static bool About(long minute, Species kind) => Sun.IsNearHorizon(minute, SleepDebt.WakingDayMinutes(SpeciesTable.Of(kind)));

    [Theory]
    [InlineData(MidSummer)]
    [InlineData(Equinox)]
    [InlineData(MidWinter)]
    public void TheAirsSwing_IsWarmestInTheAfternoon_ColdestNearDawn_AndEvenOverTheDay(int dayOfYear)
    {
        var swing = MinutesOf(dayOfYear).Select(m => (Minute: m, C: Sun.AirSwingC(m, 0))).ToList();
        Assert.InRange(Weather.MinuteOfDay(swing.MaxBy(x => x.C).Minute) / 60.0, 13, 17);
        Assert.InRange(Math.Abs(Sun.HeightDeg(swing.MinBy(x => x.C).Minute)), 0, 8);
        Assert.Equal(0, swing.Average(x => x.C), 1);
    }

    [Fact]
    public void Overcast_FlattensTheSwing()
    {
        double Range(double cloud) => MinutesOf(MidSummer).Max(m => Sun.AirSwingC(m, cloud)) - MinutesOf(MidSummer).Min(m => Sun.AirSwingC(m, cloud));
        Assert.True(Range(1) < Range(0) / 3);
        Assert.True(Range(0) > 10);
    }

    [Fact]
    public void ASeededSky_IsColderAtNightThanByDay()
    {
        var w = TestWorlds.Bare(17);
        double Mean(int hour) => Enumerable.Range(1, 60).Average(day => Weather.At(w, Midnight(182) + day * 1440L + hour * 60).TemperatureC);
        Assert.True(Mean(15) > Mean(3) + 8);
    }
}
