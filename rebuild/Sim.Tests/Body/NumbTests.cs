namespace Survival.Tests;

/// The skin of hands and feet cools and warms over minutes, numb comes before frostbite, and hands with nothing to do are tucked away.
public class NumbTests
{
    static readonly AgentId P = AgentId.Player;

    static SurvivalContext Cold(double airF = -25, double handsClo = 0.3, double windLevel = 0.1) =>
        new() { AirTempF = airF, WindLevel = windLevel, ClothingClo = 4, ActivityFactor = 1.0, HandsClo = handsClo, FeetClo = 4 };

    static double Numb(BodyState b) => Effects.Severity(b, EffectKind.NumbHands);

    static void Live(BodyState b, SurvivalContext ctx, int minutes)
    {
        var rng = Rng.ForSystem(3, "numb");
        for (int m = 0; m < minutes; m++)
        {
            b.CoreTempF = Body.BaseCoreTempF;
            Body.Update(b, ctx, rng);
        }
    }

    static int MinutesTo(Func<BodyState, bool> reached, SurvivalContext ctx)
    {
        var b = BodyState.BaselineHuman();
        for (int m = 1; m <= 12 * 60; m++)
        {
            Live(b, ctx, 1);
            if (reached(b)) return m;
        }
        return int.MaxValue;
    }

    static bool Bitten(BodyState b) => b.Regions.Any(r => r.IsArm && r.FrostbiteInjury != null);

    [Fact]
    public void HandsGoNumb_WellBeforeTheyFreeze()
    {
        int numb = MinutesTo(b => Numb(b) > 0, Cold(-40)), bitten = MinutesTo(Bitten, Cold(-40));
        Assert.InRange(numb, 5, 40);
        Assert.True(bitten >= numb + 10, $"numb at {numb} min, frostbitten at {bitten}");
    }

    [Fact]
    public void NumbHands_CostDexterity_AndComeBackWarm()
    {
        var b = BodyState.BaselineHuman();
        double fresh = Body.Dexterity(b);
        Live(b, Cold(-10), 45);
        Assert.False(Bitten(b));
        Assert.True(Body.Dexterity(b) < fresh * 0.95, $"dexterity {Body.Dexterity(b):F2}, was {fresh:F2}");
        Assert.Contains("numb in the hands", Body.DexterityCosts(b));
        Live(b, Cold(75), 60);
        Assert.Equal(0, Numb(b));
        Assert.Equal(fresh, Body.Dexterity(b), 2);
    }

    [Fact]
    public void Gloves_HoldTheNumbnessOff()
    {
        int wraps = MinutesTo(b => Numb(b) > 0, Cold()), gloves = MinutesTo(b => Numb(b) > 0, Cold(handsClo: 1.5));
        Assert.True(gloves > 2 * wraps, $"wraps {wraps} min, gloves {gloves}");
    }

    [Fact]
    public void NumbFeet_SlowTheWalk()
    {
        var b = BodyState.BaselineHuman();
        double fresh = Body.Speed(b);
        Live(b, Cold(-10) with { FeetClo = 0 }, 60);
        Assert.True(Body.Speed(b) < fresh);
        Assert.True(Effects.Severity(b, EffectKind.NumbFeet) > 0);
    }

    [Theory]
    [MemberData(nameof(Holds))]
    public void HandsAreTucked_OnlyWhereTheActivityLeavesThemNothingToDo(Hold hold, bool tucked) => Assert.Equal(tucked, hold.HandsTucked);

    public static TheoryData<Hold, bool> Holds => new()
    {
        { Hold.Walking, true }, { Hold.Idle, true }, { Hold.Asleep, true },
        { Hold.Hunting, false }, { Hold.Busy, false }, { Hold.Labouring, false }, { Hold.Chopping, false }, { Hold.Fighting, false },
    };

    [Fact]
    public void TuckedHands_WearTheChestsClothing_AndNoneWithABareChest()
    {
        var w = TestWorlds.Bare(17);
        var me = w.Agent(P);
        double chest = Items.SlotClo(me.Body.Worn, EquipSlot.Chest), wraps = Items.SlotClo(me.Body.Worn, EquipSlot.Hands);
        Assert.True(chest > 0);
        Assert.Equal(wraps + chest, Sim.Surroundings(w, me, new Rest(P)).HandsClo, 9);
        Assert.Equal(wraps, Sim.Surroundings(w, me, new HuntSmallGame(P)).HandsClo, 9);
        me.Body.Worn.RemoveAll(g => Items.Def(g).Slot == EquipSlot.Chest);
        Assert.Equal(wraps, Sim.Surroundings(w, me, new Rest(P)).HandsClo, 9);
    }

    [Fact]
    public void GoingNumb_IsTold()
    {
        var w = TestWorlds.Bare(17);
        var events = new List<WorldEvent>();
        for (int m = 0; m < 60; m++) Body.Tick(w, w.Agent(P), Cold(-30), events);
        var told = events.OfType<EffectStarted>().Single(e => e.Kind == EffectKind.NumbHands);
        Assert.Equal(("You are numb in the hands.", Tone.Bad), Narration.ForPlayer(w, told) is { } s ? (s.Text, s.Tone) : default);
    }
}
