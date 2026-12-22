using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Sim.Tests")]

namespace Survival;

public enum WeatherCondition { Clear, Cloudy, Misty, LightSnow, HeavySnow, Rainy, FreezingRain, Blizzard, Whiteout, Stormy }
public enum Season { Winter, Spring, Summer, Fall }
public enum WindDirection { North, Northeast, East, Southeast, South, Southwest, West, Northwest, Calm }
public enum FrontType { ClearSpell, StormSystem, ColdSnap, Warming, UnsettledPeriod, ProlongedBlizzard, IceStorm }

public sealed record WeatherRow(double? FootingDelta = null, double VisibilityFactor = 1, double SunlightCutPct = 0,
    double SnowfallWeMPerHour = 0, double RainfallMPerHour = 0,
    IReadOnlyList<double>? UnsettledPrecipPct = null, IReadOnlyList<double>? UnsettledCloudPct = null);

/// Air temperature is flat through a front state; the day/night swing reaches a person through Exposure.WeatheredAirF's sun.
public readonly record struct WeatherSample(
    long Minute, WeatherCondition Rolled, double TemperatureC, double WindLevel,
    double PrecipitationPct, double CloudCoverPct, WindDirection Heading, FrontType Front = FrontType.ClearSpell)
{
    /// Rolled condition with its phase set by air temperature. Derived, never stored, so a `with` on
    /// TemperatureC can't leave it stale; wetting, ground, visibility and sun all read this one value.
    [System.Text.Json.Serialization.JsonIgnore] public WeatherCondition Condition => Weather.PhaseOf(Rolled, TemperatureC);

    public double TemperatureF => TemperatureC * 9 / 5 + 32;
    public double WindMph => WindLevel * Weather.MaxWindMph;
    public WindDirection WindDirection => WindMph < 3.0 ? WindDirection.Calm : Heading;

    public double VisibilityFactor => Content.Tables.Weather[Condition].VisibilityFactor;

    public double SunlightLevel => Weather.Sunlight(Minute, Condition, CloudCoverPct);

    public Precipitation Precipitation => Condition switch
    {
        WeatherCondition.Rainy or WeatherCondition.Stormy or WeatherCondition.FreezingRain => Precipitation.Rain,
        WeatherCondition.Blizzard => Precipitation.Blizzard,
        WeatherCondition.LightSnow or WeatherCondition.HeavySnow => Precipitation.Snow,
        _ => Precipitation.None,
    };

    public double SnowfallWeMPerMinute => PrecipitationPct * Content.Tables.Weather[Condition].SnowfallWeMPerHour / 60;
    public double RainfallMPerMinute => PrecipitationPct * Content.Tables.Weather[Condition].RainfallMPerHour / 60;
}

public enum LightPhase { Day, Dawn, Dusk, LastLight, Night }

/// Weather is a pure function of (seed, minute): any minute answers the same whenever or in
/// whatever order it is asked, and nothing about the weather is saved.
public static class Weather
{
    public const double MaxWindMph = 45.0;

    /// Between the two edges either phase is plausible and the front's own choice stands.
    public const double RainAboveC = 1.0, SnowBelowC = -1.0;

    /// Front patterns have no rain state, so the phase follows the air: a July front rains at +15 °C.
    public static WeatherCondition PhaseOf(WeatherCondition c, double temperatureC) => c switch
    {
        WeatherCondition.LightSnow or WeatherCondition.HeavySnow when temperatureC > RainAboveC => WeatherCondition.Rainy,
        WeatherCondition.Blizzard when temperatureC > RainAboveC => WeatherCondition.Stormy,
        // A whiteout is fallen snow blown about; above freezing nothing drifts, and the murk is fog.
        WeatherCondition.Whiteout when temperatureC > RainAboveC => WeatherCondition.Misty,
        WeatherCondition.Rainy when temperatureC < SnowBelowC => WeatherCondition.LightSnow,
        WeatherCondition.Stormy when temperatureC < SnowBelowC => WeatherCondition.Blizzard,
        _ => c,
    };

    // ---- calendar: world minute 0 is July 1, 09:00 ----

    const int StartDayOfYear = 182, StartMinuteOfDay = 9 * 60;
    /// The timeline starts 30 days before minute 0, so turn 1 opens a month into the fronts, long past the gentle Initial one.
    public const long PreRollMinutes = 30 * 1440L;
    /// Relative to game start: the whole pre-roll is inside it.
    internal const int GracePeriodMinutes = 7 * 1440;

    static long CalendarMinute(long minute) => minute + (StartDayOfYear - 1) * 1440L + StartMinuteOfDay;
    /// The calendar day a game day stands for: on the slow clock, each game day moves the calendar SlowClock.Factor days.
    public static int DayOfYear(long minute)
    {
        long gameDay = (long)Math.Floor((minute + StartMinuteOfDay) / 1440.0);
        long day = StartDayOfYear - 1 + (long)Math.Floor(gameDay * SlowClock.Factor);
        return (int)InYear(day) + 1;
    }
    static long InYear(long day) => ((day % SlowClock.CalendarDaysPerYear) + SlowClock.CalendarDaysPerYear) % SlowClock.CalendarDaysPerYear;
    /// The 09:00 of the first game day that stands for dayOfYear or a day after it.
    public static long MinuteOn(int dayOfYear)
    {
        long ahead = InYear(dayOfYear - StartDayOfYear);
        return (long)Math.Ceiling(ahead / SlowClock.Factor) * 1440;
    }

    /// Minutes of [from, to) on the calendar days that pass the test, counted on the days' own edges.
    public static long MinutesOnDays(long from, long to, Func<int, bool> onDay)
    {
        long total = 0;
        for (long m = from; m < to;)
        {
            long end = Math.Min(to, m - MinuteOfDay(m) + 1440);
            if (onDay(DayOfYear(m))) total += end - m;
            m = end;
        }
        return total;
    }

    /// The minute by which MinutesOnDays from `from` reaches `minutes`. A test no day of the year passes never gets there.
    public static long MinuteAfterDays(long from, long minutes, Func<int, bool> onDay)
    {
        long m = from;
        for (int days = 0; minutes > 0; days++)
        {
            if (days > SlowClock.DaysPerYear) throw new ArgumentException("no day of the year passes the test", nameof(onDay));
            long end = m - MinuteOfDay(m) + 1440;
            if (onDay(DayOfYear(m)))
            {
                if (end - m >= minutes) return m + minutes;
                minutes -= end - m;
                days = 0;
            }
            m = end;
        }
        return m;
    }

    public static int DayNumber(long minute) => (int)(CalendarMinute(minute) / 1440 - (StartDayOfYear - 1)) + 1;
    public static int MinuteOfDay(long minute) => (int)(CalendarMinute(minute) % 1440);

    public static Season SeasonAt(long minute) => DayOfYear(minute) switch
    {
        < SpringBegins => Season.Winter,
        < SummerBegins => Season.Spring,
        < FallBegins => Season.Summer,
        < WinterBegins => Season.Fall,
        _ => Season.Winter,
    };

    // Days of the year: spring from Mar 21, summer Jun 21, fall Sep 23, winter Dec 21.
    const int SpringBegins = 80, SummerBegins = 172, FallBegins = 266, WinterBegins = 355;

    static int FirstDayOf(Season season) => season switch
    {
        Season.Winter => WinterBegins,
        Season.Spring => SpringBegins,
        Season.Summer => SummerBegins,
        Season.Fall => FallBegins,
    };

    /// The 09:00 a game that opens in this season begins on: as far into the season as minute 0 is into summer, so a
    /// summer start is minute 0 and each other season's comes after it, within the year.
    public static long StartMinute(Season season) => MinuteOn(FirstDayOf(season) + StartDayOfYear - SummerBegins);

    static int SunriseHour(long minute) => SeasonAt(minute) switch { Season.Winter => 8, Season.Summer => 4, _ => 6 };
    static int SunsetHour(long minute) => SeasonAt(minute) switch { Season.Winter => 16, Season.Summer => 20, _ => 18 };

    // ---- light: the one source of how much there is to see and work by ----

    public const int SunRampMinutes = 60;
    /// An overcast noon is still light to work by.
    public const double CloudDarkeningLevel = 0.3;
    public const double FlameLightLevel = 0.6;
    const double DarkBelowLevel = 0.05;
    /// Eyes adapt: from half the day's light up, a person sees as well as at noon (an overcast day, firelight).
    const double FullSightLightLevel = 0.5;

    /// 0-1, how much of what there is to see is seen in this light: falls smoothly from FullSightLightLevel to none in the dark.
    public static double SeeingPct(double lightLevel) => Math.Min(1, lightLevel / FullSightLightLevel);

    /// The one definition of dark: too little light to see by, so work stops.
    public static bool IsDark(double lightLevel) => lightLevel < DarkBelowLevel;

    /// Dark under the open sky, whatever burns: night, as animals and plans read it.
    public static bool IsDarkOut(World world, long minute) => IsDark(DaylightLevel(world, minute));

    /// A forecast: the next minutes the open sky comes light and goes dark (one of them may be now).
    public static (long LightAt, long DarkAt) NextLightAndDark(World world, long minute)
    {
        int left = MinutesUntilDark(world, minute);
        long lightAt = minute + left + MinutesUntilDaylight(world, minute + left);
        return (lightAt, left > 0 ? minute + left : lightAt + MinutesUntilDark(world, lightAt));
    }

    /// 0-1 under a clear sky. The seasons change at midnight, where every season is dark, so the light never jumps.
    public static double SunLevel(long minute)
    {
        double m = MinuteOfDay(minute), rise = SunriseHour(minute) * 60, set = SunsetHour(minute) * 60;
        return Ramp((m - rise + SunRampMinutes) / (2.0 * SunRampMinutes)) * (1 - Ramp((m - set + SunRampMinutes) / (2.0 * SunRampMinutes)));
    }

    /// 0-1, how high the sun stands: 1 halfway between sunrise and sunset, 0 at either and all night.
    public static double SunHeightLevel(long minute)
    {
        double m = MinuteOfDay(minute), rise = SunriseHour(minute) * 60, set = SunsetHour(minute) * 60;
        return m <= rise || m >= set ? 0 : Math.Sin(Math.PI * (m - rise) / (set - rise));
    }

    static double Ramp(double t) => t <= 0 ? 0 : t >= 1 ? 1 : (1 - Math.Cos(Math.PI * t)) / 2;

    public static double DaylightLevel(World world, long minute)
    {
        // Every mind asks the same few hours over and over, so the sky keeps them.
        if (world.FixedWeather != null) return Daylight(world, minute);
        ref var kept = ref Timeline(world).DaylightCell(minute);
        if (kept.Minute != minute) kept = (minute, Daylight(world, minute));
        return kept.Level;
    }

    static double Daylight(World world, long minute) => SunLevel(minute) * (1 - CloudDarkeningLevel * At(world, minute).CloudCoverPct);

    public static double SkyLightLevel(World world, TileId tile, long minute) =>
        Map.IsDark(Map.Of(world), tile) ? 0 : DaylightLevel(world, minute);

    /// Now only: a later minute's flames are the fire's forecast.
    public static double LightLevel(World world, TileId tile) => LightNow(world).On(tile);

    public static LightNow LightNow(World world) => new(world);

    public static double SeeingPct(World world, TileId tile)
    {
        double sky = SeeingPct(SkyLightLevel(world, tile, world.Minute));
        return sky >= 1 ? 1 : SeeingPct(LightLevel(world, tile));
    }

    internal static double FlameLevel(double reachTiles, double tiles) =>
        FlameLightLevel * Math.Clamp((reachTiles - tiles) / (reachTiles * (1 - WholeFlameReachPct)), 0, 1);

    const double WholeFlameReachPct = 0.25;

    /// A forecast, reading the weather as it will be.
    public static int MinutesUntilDark(World world, long minute)
    {
        if (world.FixedWeather != null) return DarkIn(world, minute);
        var sky = Timeline(world);
        if (sky.DarkIn.Minute != minute) sky.DarkIn = (minute, DarkIn(world, minute));
        return sky.DarkIn.Left;
    }

    static int DarkIn(World world, long minute)
    {
        if (IsDark(DaylightLevel(world, minute))) return 0;
        long day = minute - MinuteOfDay(minute);
        long soonest = day + (long)Math.Floor(Crossing(minute, DarkBelowLevel / (1 - CloudDarkeningLevel), rising: false));
        for (long m = Math.Max(minute, soonest); ; m++)
            if (IsDark(DaylightLevel(world, m))) return (int)(m - minute);
    }

    public static int MinutesUntilDaylight(World world, long minute)
    {
        if (!IsDark(DaylightLevel(world, minute))) return 0;
        long day = minute - MinuteOfDay(minute);
        if (MinuteOfDay(minute) >= SunsetHour(minute) * 60) day += 1440;
        long soonest = day + (long)Math.Floor(Crossing(day, DarkBelowLevel, rising: true));
        for (long m = Math.Max(minute, soonest); ; m++)
            if (!IsDark(DaylightLevel(world, m))) return (int)(m - minute);
    }

    /// Dawn and dusk: within TwilightHours of 05:00 and 21:00 whatever the season, to the minute. #103 moves them onto the light.
    public static bool IsTwilight(long minute)
    {
        int minuteOfDay = MinuteOfDay(minute);
        return Math.Abs(minuteOfDay - TwilightDawnHour * 60) < TwilightHours * 60 || Math.Abs(minuteOfDay - TwilightDuskHour * 60) < TwilightHours * 60;
    }

    const int TwilightDawnHour = 5, TwilightDuskHour = 21;
    public const int TwilightHours = 3;

    static double Crossing(long minute, double sunLevel, bool rising)
    {
        double into = Math.Acos(1 - 2 * Math.Min(1, sunLevel)) / Math.PI * 2 * SunRampMinutes;
        return rising ? SunriseHour(minute) * 60 - SunRampMinutes + into : SunsetHour(minute) * 60 + SunRampMinutes - into;
    }

    /// 0-1 sunlight's warmth on open ground. The sine is anchored at 06:00-18:00 whatever the season.
    public static double Sunlight(long minute, WeatherCondition condition, double cloudCoverPct)
    {
        double angle = (MinuteOfDay(minute) - 6 * 60) / (12.0 * 60) * Math.PI;
        double byTime = Math.Max(0, Math.Sin(angle)) * SunLevel(minute);
        return byTime * (1 - cloudCoverPct * 0.9) * (1 - Content.Tables.Weather[condition].SunlightCutPct);
    }

    /// How dim the open sky is for eyes and hands: 0 in full sight, 1 in the dark. What the light chip and the map show.
    public static double DimLevel(World world, long minute) => 1 - SeeingPct(DaylightLevel(world, minute));

    public static LightPhase LightPhaseAt(World world, long minute)
    {
        double dim = DimLevel(world, minute);
        if (IsDarkOut(world, minute)) return LightPhase.Night;
        if (dim <= 0) return LightPhase.Day;
        if (MinuteOfDay(minute) < 12 * 60) return LightPhase.Dawn;
        return dim < LastLightDimLevel ? LightPhase.Dusk : LightPhase.LastLight;
    }

    const double LastLightDimLevel = 0.5;

    /// A forecast: the minute this day's evening light first falls short of full sight, still to come or already past.
    public static long DuskAt(World world, long minute)
    {
        long day = minute - MinuteOfDay(minute);
        for (long m = day + (long)Math.Floor(Crossing(minute, FullSightLightLevel / (1 - CloudDarkeningLevel), rising: false)); ; m++)
            if (DimLevel(world, m) > 0) return m;
    }

    // Everything the sky does at a tile to a body or thing is Exposure's (Exposure.cs).

    public static WeatherSample At(World world, long minute)
    {
        if (minute < -PreRollMinutes) throw new ArgumentOutOfRangeException(nameof(minute), minute, "Weather starts with the pre-roll");
        if (world.FixedWeather is WeatherSample fixedSky) return fixedSky with { Minute = minute };
        return Timeline(world).At(minute);
    }

    /// For systems that integrate over the sky (erosion), which is piecewise constant per state.
    internal static IEnumerable<Spell> SpellsUntil(World world, long minute) => Timeline(world).SpellsUntil(minute);

    static WeatherTimeline Timeline(World world) => world.WeatherCache ??= new WeatherTimeline(world.Seed, GracePeriodMinutes + world.PlayerBeganMinute);

    /// One realised state of a front: its values hold from Start until the next state's Start.
    internal readonly record struct Spell(long Start, int FrontIndex, FrontType Front, WeatherCondition Condition,
        double TemperatureC, double WindLevel, double PrecipitationPct, double CloudCoverPct, WindDirection Heading);

    readonly record struct State(WeatherCondition Condition, (double Min, double Max) Temp, (double Min, double Max) Wind,
        (double Min, double Max) Precip, (double Min, double Max) Cloud, int DurationMinutes, double SkipPct = 0);

    /// Front k's private stream. Derived, never stored: front k reads the same whatever was asked before it.
    internal static Rng FrontRng(int seed, int k)
    {
        // Hash the seed before mixing in k: ForSystem only XORs the seed into the low bits, so
        // seed ^ k alone would hand one seed's front 0 to the next seed's front 1.
        var r = Rng.ForSystem(seed, "weather");
        r.State = r.NextUlong() ^ (ulong)k;
        r.State = r.NextUlong();
        return r;
    }

    /// Each front is drawn when the front before it begins, so season and grace period are read at that minute.
    static (FrontType Type, List<State> States) Generate(Rng r, int k, long generatedAtMinute, long graceMinutes)
    {
        var season = SeasonAt(generatedAtMinute);
        if (k == 0) return Initial(r, season);
        return generatedAtMinute < graceMinutes ? Gentle(r, season) : Any(r, season);
    }

    /// Returns the minute the front ends. A skip past the last state ends the front early.
    internal static long Realise(int seed, int k, long start, long generatedAt, long graceMinutes, List<Spell> into)
    {
        var r = FrontRng(seed, k);
        var (type, states) = Generate(r, k, generatedAt, graceMinutes);
        long t = start;
        int i = 0;
        while (i < states.Count)
        {
            var s = states[i];
            into.Add(new Spell(t, k, type, s.Condition, Roll(r, s.Temp), Roll(r, s.Wind), Roll(r, s.Precip), Roll(r, s.Cloud),
                (WindDirection)r.NextInt(8)));
            t += s.DurationMinutes;
            i++;
            while (i < states.Count && r.NextDouble() < states[i].SkipPct) i++;
        }
        return t;
    }

    static double Roll(Rng r, (double Min, double Max) range) => r.NextDouble() * (range.Max - range.Min) + range.Min;
    static int RollDie(Rng r, int sides) => r.NextInt(sides) + 1;
    static bool Chance(Rng r, double pct) => r.NextDouble() < pct;

    /// Three dice averaged: the middle is common, the ends rare.
    static int TriangularMinutes(Rng r, int minHours, int maxHours)
    {
        int range = maxHours - minHours + 1;
        double average = (RollDie(r, range) + RollDie(r, range) + RollDie(r, range)) / 3.0;
        return (int)((minHours - 1 + average) * 60);
    }

    static (double Min, double Max, double BlizzardChance) SeasonalRanges(Season season) => season switch
    {
        Season.Winter => (-30, -5, 0.95),
        Season.Spring => (-15, 5, 0.6),
        Season.Summer => (-5, 15, 0.2),
        _ => (-10, 5, 0.7),
    };

    static (FrontType, List<State>) Any(Rng r, Season season)
    {
        double roll = r.NextDouble();
        if (roll < 0.35) return ClearSpell(r, season);
        if (roll < 0.60) return StormSystem(r, season);
        if (roll < 0.70) return ColdSnap(r, season);
        if (roll < 0.80) return season is Season.Spring or Season.Fall ? IceStorm(r) : ColdSnap(r, season);
        if (roll < 0.90) return Warming(r, season);
        if (roll < 0.95) return ProlongedBlizzard(r, season);
        return Unsettled(r, season);
    }

    /// The early-game grace period: no blizzards, cold snaps, ice storms or whiteouts.
    static (FrontType, List<State>) Gentle(Rng r, Season season)
    {
        double roll = r.NextDouble();
        if (roll < 0.50) return ClearSpell(r, season);
        if (roll < 0.80) return MildStorm(r, season);
        return Warming(r, season);
    }

    static (FrontType, List<State>) Initial(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        return (FrontType.StormSystem, [new(WeatherCondition.LightSnow, (lo, hi), (0.1, 0.3), (0.1, 0.3), (0.5, 0.8), TriangularMinutes(r, 24, 48))]);
    }

    static (FrontType, List<State>) MildStorm(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        return (FrontType.StormSystem, [
            new(WeatherCondition.LightSnow, (lo, hi), (0.2, 0.4), (0.2, 0.4), (0.5, 0.8), TriangularMinutes(r, 4, 8)),
            new(WeatherCondition.HeavySnow, (lo - 2, hi), (0.4, 0.6), (0.5, 0.7), (0.8, 1.0), TriangularMinutes(r, 3, 6)),
            new(WeatherCondition.LightSnow, (lo - 1, hi), (0.2, 0.4), (0.1, 0.3), (0.6, 0.8), TriangularMinutes(r, 4, 8), 0.2),
            new(WeatherCondition.Cloudy, (lo, hi + 1), (0.2, 0.3), (0, 0.1), (0.3, 0.6), TriangularMinutes(r, 3, 6)),
        ]);
    }

    static (FrontType, List<State>) StormSystem(Rng r, Season season)
    {
        var (lo, hi, blizzardChance) = SeasonalRanges(season);
        var building = new State(WeatherCondition.HeavySnow, (lo - 2, hi), (0.3, 0.6), (0.3, 0.5), (0.6, 0.9), TriangularMinutes(r, 4, 8));
        bool blizzard = season == Season.Winter || r.NextDouble() < blizzardChance;
        return (FrontType.StormSystem, [
            building,
            new(blizzard ? WeatherCondition.Blizzard : WeatherCondition.Stormy, (lo - 5, hi - 2), (0.7, 1.0), (0.7, 1.0), (0.9, 1.0), TriangularMinutes(r, 2, 6)),
            new(WeatherCondition.Whiteout, (lo - 3, hi - 1), (0.6, 0.8), (0, 0.2), (0.5, 0.7), TriangularMinutes(r, 2, 4), 0.2),
            new(WeatherCondition.LightSnow, (lo - 2, hi), (0.2, 0.4), (0.1, 0.3), (0.6, 0.8), TriangularMinutes(r, 3, 8), 0.2),
            new(WeatherCondition.Cloudy, (lo - 1, hi + 1), (0.2, 0.4), (0, 0.1), (0.3, 0.6), TriangularMinutes(r, 2, 4)),
        ]);
    }

    static (FrontType, List<State>) ClearSpell(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        if (Chance(r, 0.6))
            return (FrontType.ClearSpell, [new(WeatherCondition.Clear, (lo, hi), (0.1, 0.5), (0, 0), (0, 0.2), TriangularMinutes(r, 12, 36))]);
        return (FrontType.ClearSpell, [
            new(WeatherCondition.Cloudy, (lo, hi), (0.2, 0.6), (0, 0), (0.5, 0.8), TriangularMinutes(r, 6, 12)),
            new(WeatherCondition.Clear, (lo, hi), (0.1, 0.4), (0, 0), (0, 0.3), TriangularMinutes(r, 6, 24)),
        ]);
    }

    static (FrontType, List<State>) ColdSnap(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        var drop = Chance(r, 0.5) ? WeatherCondition.Cloudy : WeatherCondition.Clear;
        return (FrontType.ColdSnap, [
            new(drop, (lo - 5, hi - 5), (0.3, 0.6), (0, 0.1), (0.2, 0.7), TriangularMinutes(r, 8, 12)),
            new(WeatherCondition.Clear, (lo - 10, hi - 8), (0.2, 0.5), (0, 0), (0, 0.3), TriangularMinutes(r, 12, 36)),
            new(WeatherCondition.Cloudy, (lo - 3, hi - 2), (0.2, 0.4), (0, 0.1), (0.4, 0.7), TriangularMinutes(r, 8, 16), 0.15),
        ]);
    }

    static (FrontType, List<State>) Warming(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        var states = new List<State>();
        if (Chance(r, 0.5))
            states.Add(new(WeatherCondition.Cloudy, (lo + 2, hi + 3), (0.2, 0.4), (0, 0.1), (0.5, 0.8), TriangularMinutes(r, 6, 12)));
        var peak = Chance(r, 0.7) ? WeatherCondition.Clear : WeatherCondition.Cloudy;
        states.Add(new(peak, (lo + 5, hi + 5), (0.1, 0.3), (0, 0), (0, 0.5), TriangularMinutes(r, 12, 24)));
        return (FrontType.Warming, states);
    }

    internal static readonly WeatherCondition[] UnsettledConditions =
        [WeatherCondition.Cloudy, WeatherCondition.Misty, WeatherCondition.LightSnow, WeatherCondition.HeavySnow, WeatherCondition.Whiteout, WeatherCondition.Clear];

    static (double Min, double Max) Range(IReadOnlyList<double> minMax) => (minMax[0], minMax[1]);

    static (FrontType, List<State>) Unsettled(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        var states = new List<State>();
        int count = RollDie(r, 3) + 2;
        for (int i = 0; i < count; i++)
        {
            var c = r.NextDouble() switch
            {
                < 0.3 => WeatherCondition.Cloudy,
                < 0.5 => WeatherCondition.Misty,
                < 0.7 => WeatherCondition.LightSnow,
                < 0.85 => WeatherCondition.HeavySnow,
                < 0.95 => WeatherCondition.Whiteout,
                _ => WeatherCondition.Clear,
            };
            var row = Content.Tables.Weather[c];
            states.Add(new(c, (lo, hi), (0.1, 0.6), Range(row.UnsettledPrecipPct!), Range(row.UnsettledCloudPct!), TriangularMinutes(r, 3, 8)));
        }
        return (FrontType.UnsettledPeriod, states);
    }

    static (FrontType, List<State>) ProlongedBlizzard(Rng r, Season season)
    {
        var (lo, hi, _) = SeasonalRanges(season);
        return (FrontType.ProlongedBlizzard, [
            new(WeatherCondition.Clear, (lo + 2, hi + 3), (0.0, 0.2), (0, 0), (0.0, 0.3), TriangularMinutes(r, 20, 28)),
            new(WeatherCondition.HeavySnow, (lo - 5, hi - 3), (0.6, 0.8), (0.7, 0.9), (0.9, 1.0), TriangularMinutes(r, 8, 12)),
            new(WeatherCondition.Blizzard, (lo - 10, hi - 7), (0.8, 1.0), (0.9, 1.0), (1.0, 1.0), TriangularMinutes(r, 30, 50)),
            new(WeatherCondition.Whiteout, (lo - 7, hi - 5), (0.7, 0.9), (0, 0.2), (0.5, 0.8), TriangularMinutes(r, 8, 16)),
            new(WeatherCondition.Cloudy, (lo - 3, hi - 1), (0.3, 0.5), (0, 0), (0.5, 0.7), TriangularMinutes(r, 6, 12)),
        ]);
    }

    /// Spring and fall only, near freezing whatever the season's range.
    static (FrontType, List<State>) IceStorm(Rng r) => (FrontType.IceStorm, [
        new(WeatherCondition.Cloudy, (-2, 2), (0.2, 0.4), (0.1, 0.3), (0.8, 1.0), TriangularMinutes(r, 4, 8)),
        new(WeatherCondition.FreezingRain, (-1, 1), (0.2, 0.5), (0.4, 0.7), (0.9, 1.0), TriangularMinutes(r, 12, 24)),
        new(WeatherCondition.Clear, (-5, -2), (0.1, 0.3), (0, 0), (0, 0.3), TriangularMinutes(r, 6, 12)),
    ]);
}

/// The front sequence, realised in order on demand. Pure derived data: rebuilt from the seed
/// after a load, never saved, so it cannot disagree with the seed.
internal sealed class WeatherTimeline(int seed, long graceMinutes = Weather.GracePeriodMinutes)
{
    readonly List<Weather.Spell> spells = [];
    int nextFront;
    // Front k is drawn when front k-1 begins; fronts 0 and 1 both at the pre-roll start.
    long nextStart = -Weather.PreRollMinutes, nextGeneratedAt = -Weather.PreRollMinutes;

    const int DaylightKept = 4096; // a power of two past two days of minutes
    readonly (long Minute, double Level)[] daylight = [.. Enumerable.Repeat((long.MinValue, 0.0), DaylightKept)];

    /// Where Weather.DaylightLevel keeps a minute's light, whichever minute it holds now.
    internal ref (long Minute, double Level) DaylightCell(long minute) => ref daylight[minute & DaylightKept - 1];

    /// The last minute Weather.MinutesUntilDark was asked of, and its answer.
    internal (long Minute, int Left) DarkIn = (long.MinValue, 0);

    public WeatherSample At(long minute)
    {
        if (minute < -Weather.PreRollMinutes)
            throw new ArgumentOutOfRangeException(nameof(minute), minute, "Weather starts with the pre-roll");
        while (nextStart <= minute) ExtendOneFront();
        int lo = 0, hi = spells.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (spells[mid].Start <= minute) lo = mid; else hi = mid - 1;
        }
        var s = spells[lo];
        return new WeatherSample(minute, s.Condition, s.TemperatureC, s.WindLevel, s.PrecipitationPct, s.CloudCoverPct, s.Heading, s.Front);
    }

    public IEnumerable<Weather.Spell> SpellsUntil(long minute)
    {
        At(minute);
        return spells.TakeWhile(s => s.Start <= minute);
    }

    void ExtendOneFront()
    {
        long start = nextStart;
        nextStart = Weather.Realise(seed, nextFront, start, nextGeneratedAt, graceMinutes, spells);
        nextGeneratedAt = start;
        nextFront++;
    }
}
