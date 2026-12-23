namespace Survival;

/// Fire.MinutesItWillBurn's last answer, never saved: true while the fuel stands as recorded, since Fire.Tick carries it down.
/// LightTiles: how far it lights each minute from when it was first forecast; the last Minutes of them are to come.
readonly record struct BurnForecast(int Minutes, double[] LightTiles, double UnburnedKg, double BurningKg, double BurnedSinceLitKg, double WetLevels, PitType Pit, double WindLevel)
{
    public static BurnForecast Of(FireState f, int minutes, double[] lightTiles, double windLevel) =>
        new(minutes, lightTiles, Fire.UnburnedKg(f), Fire.BurningKg(f), f.BurnedSinceLitKg, f.WetLevel?.Values.Sum() ?? 0, f.Pit, windLevel);
    public bool Holds(FireState f, double windLevel) => this == Of(f, Minutes, LightTiles, windLevel);
}
