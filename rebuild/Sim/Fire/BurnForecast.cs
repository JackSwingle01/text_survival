namespace Survival;

/// Fire.MinutesItWillBurn's last answer, never saved: true while the fuel stands as recorded, since Fire.Tick carries it down.
readonly record struct BurnForecast(int Minutes, double UnburnedKg, double BurningKg, double BurnedSinceLitKg, double WetLevels, PitType Pit, double WindLevel)
{
    public static BurnForecast Of(FireState f, int minutes, double windLevel) =>
        new(minutes, Fire.UnburnedKg(f), Fire.BurningKg(f), f.BurnedSinceLitKg, f.WetLevel?.Values.Sum() ?? 0, f.Pit, windLevel);
    public bool Holds(FireState f, double windLevel) => this == Of(f, Minutes, windLevel);
}
