using CsCheck;
using Survival.Tests.Verification;
using static Survival.Tests.Verification.ConservationWorlds;

namespace Survival.Tests;

/// Fire starting (#144; spec "Recipes that make sense", Fire): the strike-a-light paired by feel, each tinder's
/// catch bonus on the odds sheet, resin tinder made and struck, and no strike surer than 95%.
public class FireStartingTests
{
    static World Night(out Inventory pack)
    {
        var w = Bare(-2);
        w.Minute = 14 * 60; // eleven at night, and no fire
        pack = Items.Pack(w, P);
        TestKit.ClearResources(pack);
        pack.Gear.Clear();
        return w;
    }

    public static TheoryData<Resource> EveryTinder => [.. Fire.Tinders];

    /// Tinder starts a fire and never feeds one: a burning or a cold pit is not offered it, and embers, waiting to be started again, are.
    [Theory]
    [MemberData(nameof(EveryTinder))]
    public void Tinder_StartsAFireOrItsEmbers_AndFeedsNone(Resource tinder)
    {
        var w = Night(out var pack);
        if (Items.IsDiscrete(tinder)) TestKit.GivePieces(pack, tinder, 2);
        else TestKit.Give(pack, tinder, 0.5);
        TestKit.GivePieces(pack, Resource.BirchFirewood, 1);
        var pit = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open, BurningKg = { [Resource.Stick] = 1 } };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        var add = new AddFuel(P, tinder, 0.2);
        bool Offered() => Verbs.At(w, P).LocationFeatures.SelectMany(t => t.Menu).Any(v => v.Activity is AddFuel a && a.Fuel == tinder);
        Refused($"{Names.Of(tinder)} lights a fire and is no use on a burning one");
        Assert.Equal(Resource.BirchFirewood, Fire.NextFuel(pit, pack)?.Fuel);
        pack.Pieces.Remove(Resource.BirchFirewood);
        Assert.Null(Fire.NextFuel(pit, pack));

        pit.BurningKg.Clear();
        Refused($"{Names.Of(tinder)} lights a fire: strike it");

        (pit.HasEmbers, pit.EmberHoursRemaining, pit.EmberDurationHours, pit.EmberStartTempF) = (true, 1, 1, 600);
        Assert.Null(Sim.Refusal(w, add));
        Assert.True(Offered());
        Assert.Null(Next()); // nothing for it to light
        pit.EmberHoursRemaining = 0.05; // too cool for the log
        TestKit.GivePieces(pack, Resource.PineFirewood, 1);
        Assert.Equal(tinder, Next()?.Fuel);
        double had = Items.Have(pack, tinder), aStrikes = Items.WouldMoveKg(pack, tinder, Verbs.TinderKg);
        Sim.Step(w, add, 1);
        Assert.True(Fire.IsActive(pit));
        Assert.Equal(aStrikes, had - Items.Have(pack, tinder), 9);

        FuelToAdd? Next() => Fire.Forecast(new FireAsk(pit, pit.Pit, pack, null, 12, WindLevel: 0)).Next;
        void Refused(string why)
        {
            Assert.Equal(Names.Cap(why), Sim.Refusal(w, add)?.Reason);
            Assert.False(Offered());
        }
    }

    /// A strike's worth burns at half its peak heat, too cool for birch but for the hottest tinders.
    [Theory]
    [MemberData(nameof(EveryTinder))]
    public void Tinder_IsLaidOnEmbers_OnlyWhereTheWoodThenCatches(Resource tinder)
    {
        var w = Night(out var pack);
        if (Items.IsDiscrete(tinder)) TestKit.GivePieces(pack, tinder, 2);
        else TestKit.Give(pack, tinder, 0.5);
        TestKit.GivePieces(pack, Resource.BirchFirewood, 1);
        var pit = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open, HasEmbers = true, EmberHoursRemaining = 0.1, EmberDurationHours = 1, EmberStartTempF = 600 };
        w.Fires[new FireId(w.NextFireId++)] = pit;
        var next = Fire.Forecast(new FireAsk(pit, pit.Pit, pack, null, 12, WindLevel: 0)).Next;
        if (tinder == Resource.Tinder) Assert.Null(next);
        if (next == null) return;
        for (int minute = 0; minute < 10; minute++, next = Fire.NextFuel(pit, pack))
        {
            if (next is { } step) Assert.Null(Sim.Refusal(w, new AddFuel(P, step.Fuel, step.Kg)));
            Sim.Step(w, next is { } put ? new AddFuel(P, put.Fuel, put.Kg) : new Wait(P), 1);
        }
        Assert.True(pit.BurningKg.ContainsKey(Resource.BirchFirewood));
    }

    [Fact]
    public void TheStrikeALight_IsPairedInTheDark_WithNoTool()
    {
        var w = Night(out var pack);
        Assert.True(Weather.IsDark(Weather.LightLevel(w, w.Agent(P).Tile)));
        var r = Recipes.Get("fire_striker");
        Assert.Empty(r.Tools);
        Assert.Equal(5, r.Minutes);
        TestKit.GivePieces(pack, Resource.Flint, 1);
        TestKit.GivePieces(pack, Resource.Pyrite, 1);
        Assert.Null(Sim.Refusal(w, new Make(P, "fire_striker")));
        var step = Sim.Step(w, new Make(P, "fire_striker"), Verbs.UntilDoneMinutes);
        Assert.True(Assert.Single(step.Events.OfType<Made>()).Succeeded);
        Assert.NotNull(Items.Tool(pack, ToolType.FireStriker));
    }

    [Theory]
    [InlineData(Resource.Tinder, 0.15)]
    [InlineData(Resource.BirchBark, 0.30)]
    [InlineData(Resource.Amadou, 0.40)]
    [InlineData(Resource.ResinTinder, 0.45)]
    public void TheOddsSheet_ShowsEachTindersCatchBonus(Resource tinder, double bonusPct)
    {
        var w = Bare(-2);
        w.Minute = 3 * 60; // noon: no darkness on the hands
        var odds = Fire.StartOdds(w, w.Agent(P), ToolType.HandDrill, tinder);
        var term = Assert.Single(odds.Contributions, c => c.Factor == Names.Title(tinder));
        Assert.Equal(bonusPct, term.DeltaPct, 12);
        Assert.Contains(tinder, Fire.Tinders);
    }

    [Fact]
    public void ResinTinder_IsMadeFromTinderAndResin_AndLightsAFire()
    {
        var w = Night(out var pack);
        var r = Recipes.Get("resin_tinder");
        Assert.Empty(r.Tools);
        Assert.Equal(5, r.Minutes);
        TestKit.Give(pack, Resource.Tinder, 0.04);
        Items.Add(pack, Resource.PineResin, 0.01);
        Sim.Step(w, new Make(P, "resin_tinder"), Verbs.UntilDoneMinutes);
        Assert.Equal(0.05, Items.Have(pack, Resource.ResinTinder), 9);
        Assert.Equal(0, Items.Have(pack, Resource.Tinder), 9);
        Assert.Equal(0, Items.Have(pack, Resource.PineResin), 9);

        pack.Gear.Add(Items.Make("fire_striker"));
        var strike = new StartFire(P, ToolType.FireStriker, Resource.ResinTinder, Verbs.TinderKg, 0);
        Assert.Null(Sim.Refusal(w, strike));
        for (int tries = 0; !Sim.Step(w, strike, 1).Events.OfType<FireLit>().Any(); tries++)
        {
            Assert.True(tries < 4, "the striker kept failing");
            TestKit.Give(pack, Resource.ResinTinder, Verbs.TinderKg);
        }
        Assert.NotNull(Fire.PitAt(w, w.Agent(P).Tile));
    }

    static readonly Resource[] Fuels = [.. Fire.Props.Keys.Where(r => Fire.Props[r].MinFireTempF == 0).Order()];

    /// Any tool, any tinder, any practice, dazed or not, any hour of light or dark, any wetness of the hands (weather
    /// reaches the odds only through dexterity: darkness and wet): the forecast a person reads before striking never
    /// promises more than 95%.
    [Fact]
    public void NoStrike_IsForecastAbove95Pct()
    {
        Gen.Select(Gen.Int[0, Fire.Starters.Count - 1], Gen.Int[0, Fuels.Length - 1], Gen.Int[0, Skills.MaxLevel], Gen.Int[0, 2 * 1440 - 1],
            Gen.Double[0, 1], Gen.Bool).Check(c =>
        {
            var (tool, tinder, level, minute, wet, dazed) = c;
            var w = Bare(-5);
            w.Minute = minute;
            var me = w.Agent(P);
            var pack = Items.Pack(w, P);
            TestKit.ClearResources(pack);
            pack.Gear.Clear();
            pack.Gear.Add(Items.Make(Fire.Starters[tool] switch { ToolType.FireStriker => "fire_striker", ToolType.BowDrill => "bow_drill", _ => "hand_drill" }));
            TestKit.Give(pack, Fuels[tinder], 1);
            (me.Mind).Skills[Skill.Firecraft] = new SkillProgress { Level = level };
            if (wet > 0) Effects.Set(me.Body, EffectKind.Wet, wet);
            if (dazed) Effects.Set(me.Body, EffectKind.Dazed, 1.0);
            var strike = new StartFire(P, Fire.Starters[tool], Fuels[tinder], Verbs.TinderKg, 0);
            Assert.InRange(Fire.StartOdds(w, me, strike.Tool, strike.Tinder).TotalPct, 0.0, 0.95);
        }, iter: 60);
    }

    /// The same bound over the formula alone, every combination of its inputs.
    [Fact]
    public void NoStartOdds_AreAbove95Pct()
    {
        Gen.Select(Gen.Int[0, Fire.Starters.Count - 1], Gen.Int[0, Fuels.Length - 1], Gen.Int[0, Skills.MaxLevel], Gen.Double[0, 1])
            .Check(c => Assert.InRange(Fire.StartOdds(Fire.Starters[c.Item1], Fuels[c.Item2], c.Item3, c.Item4).TotalPct, 0.05, 0.95), iter: 1000);
    }

    [Fact]
    public void ThereIsNoTinderBundle()
    {
        static bool Bundle(string s) => s.Replace("_", "").Replace(" ", "").Contains("tinderbundle", StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Enum.GetNames<Resource>(), Bundle);
        Assert.DoesNotContain(Recipes.All, r => Bundle(r.Id) || Bundle(r.Name));
        Assert.DoesNotContain(Items.GearKinds.Keys, Bundle);
    }
}
