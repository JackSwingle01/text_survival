namespace Survival;

/// What takes days or weeks runs on the slow clock: a game day stands for Factor days of it. What takes minutes or hours
/// stays real. Decision record 2026-12-12-two-clocks.
public static class SlowClock
{
    public const int DaysPerSeason = 30, DaysPerYear = 4 * DaysPerSeason;
    public const int CalendarDaysPerYear = 365; // no leap years
    public const double Factor = (double)CalendarDaysPerYear / DaysPerYear;
}
