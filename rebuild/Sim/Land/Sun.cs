using System.Collections.Concurrent;

namespace Survival;

/// GLOSSARY: Sun. Read from the date and the clock, never saved.
public static class Sun
{
    const double LatitudeDeg = 50, AxialTiltDeg = 23.44;
    public const int NoonMinuteOfDay = 12 * 60;
    const double DegPerMinute = 360.0 / 1440;

    const double LightRampDeg = 8;

    /// The sine of the sun's height is Offset + Swing * cos(hour angle).
    static readonly (double Offset, double Swing)[] Days = [.. Enumerable.Range(0, SlowClock.CalendarDaysPerYear + 1).Select(OfDay)];

    static (double, double) OfDay(int dayOfYear)
    {
        double tilt = double.DegreesToRadians(-AxialTiltDeg * Math.Cos(2 * Math.PI * (dayOfYear + 10) / SlowClock.CalendarDaysPerYear));
        double latitude = double.DegreesToRadians(LatitudeDeg);
        return (Math.Sin(latitude) * Math.Sin(tilt), Math.Cos(latitude) * Math.Cos(tilt));
    }

    static double SineOfHeight(int dayOfYear, double minuteOfDay)
    {
        var (offset, swing) = Days[dayOfYear];
        return offset + swing * Math.Cos(double.DegreesToRadians((minuteOfDay - NoonMinuteOfDay) * DegPerMinute));
    }

    static double SineOfHeight(long minute) => SineOfHeight(Weather.DayOfYear(minute), Weather.MinuteOfDay(minute));

    public static double HeightDeg(long minute) => double.RadiansToDegrees(Math.Asin(SineOfHeight(minute)));

    public static double ClearSkyLevel(long minute)
    {
        double t = (HeightDeg(minute) + LightRampDeg) / (2 * LightRampDeg);
        return t <= 0 ? 0 : t >= 1 ? 1 : (1 - Math.Cos(Math.PI * t)) / 2;
    }

    public static double MinuteOfDayAtLight(long minute, double level, bool rising)
    {
        double heightDeg = Math.Acos(1 - 2 * Math.Min(1, level)) / Math.PI * 2 * LightRampDeg - LightRampDeg;
        double fromNoon = FromNoon(Days[Weather.DayOfYear(minute)], Math.Sin(double.DegreesToRadians(heightDeg)));
        return rising ? NoonMinuteOfDay - fromNoon : NoonMinuteOfDay + fromNoon;
    }

    /// 0-1, the sun's warmth on level ground in a clear sky: a low sun spreads thin, so winter's noon is weak.
    public static double WarmthLevel(long minute) => Math.Max(0, SineOfHeight(minute));

    /// 0-1, how far up its own day's climb the sun is: 1 at noon whatever the season, 0 with it down.
    public static double ClimbLevel(long minute) => WarmthLevel(minute) / SineOfHeight(Weather.DayOfYear(minute), NoonMinuteOfDay);

    static readonly ConcurrentDictionary<double, double[]> NearHorizonSines = [];

    /// Within that many minutes of the day, those with the sun nearest the horizon, above or below.
    public static bool IsNearHorizon(long minute, double minutesPerDay) =>
        Math.Abs(SineOfHeight(minute)) < NearHorizonSines.GetOrAdd(minutesPerDay, m => [.. Days.Select(d => SineSpanning(d, m))])[Weather.DayOfYear(minute)];

    static double SineSpanning((double Offset, double Swing) day, double minutes)
    {
        double least = 0, most = 1;
        for (int i = 0; i < 40; i++)
        {
            double sine = (least + most) / 2;
            if (FromNoon(day, -sine) - FromNoon(day, sine) < minutes / 2) least = sine;
            else most = sine;
        }
        return most;
    }

    /// Minutes from noon to when the sun has sunk to that sine: none if it never climbs there, half a day if it never sinks there.
    static double FromNoon((double Offset, double Swing) day, double sine) =>
        double.RadiansToDegrees(Math.Acos(Math.Clamp((sine - day.Offset) / day.Swing, -1, 1))) / DegPerMinute;

    /// Kasten and Czeplak 1980: thin cloud takes little, and full overcast still passes a quarter.
    public static double ThroughCloudPct(double cloudCoverPct) => 1 - 0.75 * Math.Pow(cloudCoverPct, 3.4);

    /// Starting value: a clear midsummer day swings as dry steppe does.
    const double AirRiseC = 24;
    const double AirLagMinutes = 230;
    const int SwingStepMinutes = 15;

    static readonly double[]?[] Swings = new double[]?[Days.Length];

    /// Cloud holds back the sun by day and the ground's warmth by night alike.
    public static double AirSwingC(long minute, double cloudCoverPct)
    {
        int day = Weather.DayOfYear(minute);
        var swing = Swings[day] ??= SwingOf(day);
        double step = Weather.MinuteOfDay(minute) / (double)SwingStepMinutes;
        int i = (int)step;
        return (swing[i] + (swing[i + 1] - swing[i]) * (step - i)) * ThroughCloudPct(cloudCoverPct);
    }

    static double[] SwingOf(int dayOfYear)
    {
        const int DaysToSettle = 5, Steps = 1440 / SwingStepMinutes;
        var air = new double[Steps + 1];
        double kept = Math.Exp(-SwingStepMinutes / AirLagMinutes), airC = 0;
        for (int i = 0; i <= DaysToSettle * Steps; i++)
        {
            int step = i % Steps;
            air[step] = airC;
            double sunC = AirRiseC * Math.Max(0, SineOfHeight(dayOfYear, (step + 0.5) * SwingStepMinutes));
            airC = sunC + (airC - sunC) * kept;
        }
        air[Steps] = air[0];
        double mean = air.Take(Steps).Average();
        return [.. air.Select(c => c - mean)];
    }
}
