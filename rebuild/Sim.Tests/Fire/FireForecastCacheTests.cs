using System.Text.Json;

namespace Survival.Tests;

/// The cache answers as Fire.Forecast does for every ask, and keeps an answer only while every input stands.
public class FireForecastCacheTests
{
    static Inventory Fuel(double tinderKg = 0.2, double stickKg = 2, double wetLevel = 0)
    {
        var inv = new Inventory();
        Items.AddKg(inv, Resource.Tinder, tinderKg, wetLevel > 0 ? [new HeldEffect(EffectKind.Wet, wetLevel, false)] : null);
        TestKit.Give(inv, Resource.Stick, stickKg);
        TestKit.Give(inv, Resource.BirchFirewood, 6);
        return inv;
    }

    static FireState Burning(double kg = 3) => new() { Tile = default, BurningKg = { [Resource.BirchBranch] = kg } };

    static FireState Embers(double hoursLeft) => new()
    {
        Tile = default,
        HasEmbers = true,
        EmberDurationHours = 1,
        EmberHoursRemaining = hoursLeft,
        EmberStartTempF = 900,
    };

    static readonly FireAsk Base = new(null, PitType.Open, Fuel(), ToolType.FireStriker, 8, WindLevel: 0);

    static string Told(FireForecast f) => JsonSerializer.Serialize(f);

    [Fact]
    public void TheSameAsk_FromAnotherCopyOfTheFuel_IsAnsweredOnce()
    {
        var cache = new FireForecastCache();
        var first = cache.Of(Base);
        Assert.Same(first, cache.Of(Base with { Fuel = Items.CopyResources(Base.Fuel) }));
        Assert.Equal(Told(Fire.Forecast(Base)), Told(first));
    }

    static readonly Dictionary<string, FireAsk> Changed = new()
    {
        ["hours wanted"] = Base with { HoursWanted = 9 },
        ["no starter"] = Base with { Starter = null },
        ["another starter"] = Base with { Starter = ToolType.HandDrill },
        ["firecraft"] = Base with { FirecraftLevel = 3 },
        ["dexterity"] = Base with { DexterityPct = 0.5 },
        ["new pit type"] = Base with { NewPit = PitType.Stone },
        ["less kindling"] = Base with { Fuel = Fuel(stickKg: 1) },
        ["no tinder to spare"] = Base with { Fuel = Fuel(tinderKg: 0.01) },
        ["wet tinder"] = Base with { Fuel = Fuel(wetLevel: 0.9) },
        ["a cold pit"] = Base with { Pit = new FireState { Tile = default, Pit = PitType.Stone } },
        ["a burning pit"] = Base with { Pit = Burning() },
        ["embers"] = Base with { Pit = Embers(0.5) },
    };

    public static TheoryData<string> Changes => [.. Changed.Keys];

    [Theory]
    [MemberData(nameof(Changes))]
    public void AChangedInput_IsAskedAfresh(string change)
    {
        var cache = new FireForecastCache();
        var before = cache.Of(Base);
        var after = cache.Of(Changed[change]);
        Assert.NotSame(before, after);
        Assert.Equal(Told(Fire.Forecast(Changed[change])), Told(after));
    }

    /// The pit is the caller's own, burning down between asks: the answer follows it.
    [Fact]
    public void APitThatChangesBetweenAsks_IsAskedAfresh()
    {
        var cache = new FireForecastCache();
        void Follows(FireState pit, Action<FireState> change)
        {
            var ask = Base with { Pit = pit };
            var before = cache.Of(ask);
            change(pit);
            Assert.NotSame(before, cache.Of(ask));
            Assert.Equal(Told(Fire.Forecast(ask)), Told(cache.Of(ask)));
        }
        Follows(Burning(), p => Fire.Tick(p, default, 0, [], windLevel: 0));
        Follows(Burning(), p => p.UnburnedKg[Resource.BirchFirewood] = 2);
        Follows(Burning(), p => p.WetLevel = new() { [Resource.BirchBranch] = 0.4 });
        Follows(Burning(), p => p.Pit = PitType.Stone);
        Follows(Embers(0.5), p => Fire.Tick(p, default, 0, [], windLevel: 0));
        Follows(Embers(0.5), p => p.EmberStartTempF = 500);
        Follows(Embers(0.5), p => p.EmberDurationHours = 2);
    }

    [Fact]
    public void AnAskLongUnasked_MakesWay()
    {
        var cache = new FireForecastCache();
        var first = cache.Of(Base);
        for (int hours = 20; hours < 60; hours++) cache.Of(Base with { HoursWanted = hours });
        Assert.NotSame(first, cache.Of(Base));
    }
}
