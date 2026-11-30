using CsCheck;
using Survival;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// Sore from hard work and Stiff from a night on the ground: the survival minute builds and fades both
/// (documentation/specs/2026-11-30-body-and-survival-flags.md, "Sore and Stiff").
public class SoreAndStiffTests
{
    static Rng TestRng() => Rng.ForSystem(1, "test");
    static SurvivalContext Awake(double activityFactor) => new() { AirTempF = 70, ActivityFactor = activityFactor };
    static SurvivalContext AsleepOnGround(double groundProtectionLevel = 0) => new()
    {
        AirTempF = 70,
        ActivityFactor = 0.5,
        IsSleeping = true,
        Contact = SurfaceContact.RestingOnGround,
        GroundProtectionLevel = groundProtectionLevel,
    };

    static BodyState With(EffectKind kind, double severity)
    {
        var b = BodyState.BaselineHuman();
        Effects.Set(b, kind, severity);
        return b;
    }

    static double After(BodyState b, SurvivalContext ctx, int minutes, EffectKind kind)
    {
        var rng = TestRng();
        for (int i = 0; i < minutes; i++) Body.Update(b, ctx, rng);
        return Effects.Severity(b, kind);
    }

    // ---- Sore ----

    /// Above the idle hour's (which only fades), an hour builds 2% per activity level over 1.
    [Theory]
    [InlineData(1.5, 0.01)] // walking, foraging, butchering
    [InlineData(1.8, 0.016)] // chopping
    [InlineData(1.0, 0.0)] // idle, crafting, waiting, fighting
    public void AnHourOfWork_BuildsSore_ByItsActivityLevel(double activityFactor, double built)
    {
        double idle = After(With(EffectKind.Sore, 0.5), Awake(1.0), 60, EffectKind.Sore);
        double worked = After(With(EffectKind.Sore, 0.5), Awake(activityFactor), 60, EffectKind.Sore);
        Assert.Equal(built, worked - idle, 9);
        Assert.Equal(0.5 - 0.005, idle, 9);
    }

    [Fact]
    public void Idling_BuildsNoSore()
    {
        Assert.Equal(0, After(BodyState.BaselineHuman(), Awake(1.0), 8 * 60, EffectKind.Sore));
    }

    [Fact]
    public void EightHoursAsleep_ClearAbout48PointsOfSore()
    {
        Assert.Equal(1 - 0.48, After(With(EffectKind.Sore, 1), AsleepOnGround(), 8 * 60, EffectKind.Sore), 9);
    }

    // ---- Stiff ----

    [Fact]
    public void EightHoursAsleep_OnBareGround_GiveAbout60PctStiff()
    {
        Assert.Equal(0.6, After(BodyState.BaselineHuman(), AsleepOnGround(), 8 * 60, EffectKind.Stiff), 9);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(0.95)]
    public void Bedding_CutsStiff_InProportionToItsGroundProtection(double groundProtectionLevel)
    {
        double stiff = After(BodyState.BaselineHuman(), AsleepOnGround(groundProtectionLevel), 8 * 60, EffectKind.Stiff);
        Assert.Equal(0.6 * (1 - groundProtectionLevel), stiff, 9);
    }

    [Fact]
    public void AwakeAndStanding_BuildsNoStiff()
    {
        Assert.Equal(0, After(BodyState.BaselineHuman(), Awake(1.0), 8 * 60, EffectKind.Stiff));
    }

    [Fact]
    public void AnHourAwake_Fades60PointsOfStiff()
    {
        Assert.Equal(1 - 0.6, After(With(EffectKind.Stiff, 1), Awake(1.0), 60, EffectKind.Stiff), 9);
    }

    // ---- both ----

    /// Any start, any run of conditions: both stay in 0 to 1.
    [Fact]
    public void Severity_StaysWithinZeroAndOne()
    {
        Gen.Select(Gen.Double[0, 1], Gen.Double[0, 1], Gen.Select(Gens.Contexts, Gen.Int[1, 600]).Array[1, 4]).Check(t =>
        {
            var (sore, stiff, stretches) = t;
            var b = With(EffectKind.Sore, sore);
            Effects.Set(b, EffectKind.Stiff, stiff);
            foreach (var (ctx, minutes) in stretches)
            {
                var d = Body.Process(b, ctx, minutes, TestRng());
                foreach (var (kind, severity, _) in d.Effects.Where(e => e.Kind is EffectKind.Sore or EffectKind.Stiff))
                {
                    Assert.InRange(severity, 0, 1);
                    Effects.Set(b, kind, severity);
                }
            }
        }, iter: 200);
    }

    [Theory]
    [InlineData(EffectKind.Sore, 0.3, 0.1)]
    [InlineData(EffectKind.Stiff, 0.3, 0.0)]
    public void AtFullSeverity_MovingAndManipulationFall_ByTheRow(EffectKind kind, double moving, double manipulation)
    {
        // Speed and dexterity scale with what is left of moving and manipulation (EffectsPropertyTests).
        BodyState whole = BodyState.BaselineHuman(), hurt = With(kind, 1);
        Assert.Equal(1 - moving, Body.Speed(hurt) / Body.Speed(whole), 9);
        Assert.Equal(1 - manipulation, Body.Dexterity(hurt) / Body.Dexterity(whole), 9);
    }

    [Fact]
    public void AnAnimalsMinute_LeavesNoSoreOrStiff()
    {
        var w = TestWorlds.New(1);
        var herds = w.Agents.Values.Where(a => a.Mind is HerdMind).ToList();
        Assert.NotEmpty(herds);
        Sim.Step(w, new Sleep(AgentId.Player), 60);
        foreach (var herd in herds)
            Assert.DoesNotContain(herd.Body.Effects, e => e.Kind is EffectKind.Sore or EffectKind.Stiff);
        Assert.True(Effects.Severity(w.Agent(AgentId.Player).Body, EffectKind.Stiff) > 0, "the sleeper beside them stiffens");
    }

    /// Sleep lies down; waiting stands.
    [Fact]
    public void Surroundings_CarryHowTheBodyTouchesTheGround()
    {
        var w = TestWorlds.New(1);
        var me = w.Agent(AgentId.Player);
        var ctx = Sim.Surroundings(w, me, new Sleep(AgentId.Player), []);
        Assert.Equal(SurfaceContact.RestingOnGround, ctx.Contact);
        Assert.Equal(SurfaceContact.Walking, Sim.Surroundings(w, me, new Wait(AgentId.Player), []).Contact);
    }

    /// Collapsed asleep where it stood, a body lies on the ground and stiffens as in sleep.
    [Fact]
    public void CollapsingAsleep_StiffensAsSleepDoes()
    {
        var w = TestWorlds.New(1);
        var me = w.Agent(AgentId.Player);
        Effects.Set(me.Body, EffectKind.Asleep, 1);
        var ctx = Sim.Surroundings(w, me, new Wait(AgentId.Player), []);
        Assert.True(ctx.IsSleeping);
        Assert.Equal(SurfaceContact.RestingOnGround, ctx.Contact);
        Assert.True(Body.Process(me.Body, ctx, 60, TestRng()).Effects.Single(e => e.Kind == EffectKind.Stiff).Severity > 0);
    }

    /// The rows the spec gives, read off the body's effects table.
    [Fact]
    public void Rows_FadeNothingByThemselves()
    {
        Assert.Equal(0, Content.Tables.Effects[EffectKind.Sore].SeverityPerHour);
        Assert.Equal(0, Content.Tables.Effects[EffectKind.Stiff].SeverityPerHour);
    }
}
