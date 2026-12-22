using System.Runtime.InteropServices;

namespace Survival;

/// Fire.Forecast's answers, kept by everything it reads of an ask, so a changed input is a miss and nothing has to
/// clear it. Never saved. The key leaves out what the forecast never reads: the fuel's gear and projects, and the
/// pit's tile, charcoal, lighter and maker, its burn since lit and last temperature (Fire.BurnCopy starts those afresh).
sealed class FireForecastCache
{
    /// One decision asks of a few sites at a few hours each; the oldest answer makes way.
    const int Kept = 16;

    readonly (long[]? Key, FireForecast Forecast)[] kept = new (long[]?, FireForecast)[Kept];
    readonly List<long> key = [];
    int next;

    public FireForecast Of(FireAsk ask)
    {
        key.Clear();
        Write(ask);
        var asked = CollectionsMarshal.AsSpan(key);
        foreach (var (known, forecast) in kept)
            if (known != null && asked.SequenceEqual(known)) return forecast;
        var fresh = Fire.Forecast(ask);
        kept[next] = (asked.ToArray(), fresh);
        next = (next + 1) % Kept;
        return fresh;
    }

    const long End = -1;

    void Write(FireAsk ask)
    {
        key.Add(ask.Pit == null ? 0 : 1);
        if (ask.Pit is { } pit)
        {
            key.Add((long)pit.Pit);
            key.Add(pit.CarriedBy == null ? 0 : 1);
            Write(pit.TorchMinutesLeft);
            key.Add(pit.HasEmbers ? 1 : 0);
            Write(pit.EmberDurationHours);
            Write(pit.EmberHoursRemaining);
            Write(pit.EmberStartTempF);
            Write(pit.UnburnedKg);
            Write(pit.BurningKg);
            key.Add(pit.WetLevel == null ? 0 : 1);
            if (pit.WetLevel != null) Write(pit.WetLevel);
        }
        key.Add((long)ask.NewPit);
        key.Add(ask.Starter is ToolType starter ? (long)starter : End);
        Write(ask.HoursWanted);
        key.Add(ask.Reckoned ? 1 : 0);
        key.Add(ask.FirecraftLevel);
        Write(ask.DexterityPct);
        Write(ask.WindLevel);
        foreach (var (held, kg) in ask.Fuel.Amounts)
        {
            key.Add((long)held);
            Write(kg);
            Write(Items.AmountEffectsOf(ask.Fuel, held));
        }
        key.Add(End);
        foreach (var (held, pieces) in ask.Fuel.Pieces)
        {
            key.Add((long)held);
            key.Add(pieces.Count);
            var effects = ask.Fuel.PieceEffects?.GetValueOrDefault(held);
            for (int i = 0; i < pieces.Count; i++)
            {
                Write(pieces[i]);
                Write(effects?[i] ?? []);
            }
        }
        key.Add(End);
    }

    /// By its bits: a key is the very numbers, with no rounding and no tolerance.
    void Write(double value) => key.Add(BitConverter.DoubleToInt64Bits(value));

    void Write(SortedDictionary<Resource, double> kgs)
    {
        key.Add(kgs.Count);
        foreach (var (fuel, kg) in kgs)
        {
            key.Add((long)fuel);
            Write(kg);
        }
    }

    void Write(HeldEffect[] effects)
    {
        key.Add(effects.Length);
        foreach (var e in effects)
        {
            key.Add((long)e.Kind);
            Write(e.Severity);
            key.Add(e.RequiresTreatment ? 1 : 0);
            key.Add(e.MinutesLeft == null ? 0 : 1);
            Write(e.MinutesLeft ?? 0);
        }
    }
}
