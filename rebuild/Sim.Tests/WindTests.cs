namespace Survival.Tests;

/// Wind counted once (#444, spec 2026-11-30-body-and-survival-flags): the wind cools a body through its skin and
/// clothing only, as much as the rebuild's wind chill and convection together did. The expected numbers are the spec's
/// and ISO 9920's, not this code's.
public class WindTests
{
    /// The starting player standing still at 32 °F, where the spec measured.
    static double LossAgainstStillAir(double mph)
    {
        var body = BodyState.BaselineHuman();
        var still = new SurvivalContext { AirTempF = 32, ClothingClo = body.ClothingClo, ActivityFactor = 1.0 };
        double Loss(SurvivalContext c) => Body.CalculateHeatBalance(body, c).SensibleLossKcalPerHour;
        return Loss(still with { WindLevel = mph / Weather.MaxWindMph }) / Loss(still);
    }

    /// The spec's measurement of the rebuild with wind chill and convection both: a windy day stays about as dangerous.
    [Theory]
    [InlineData(9, 1.37)]
    [InlineData(22, 1.82)]
    [InlineData(45, 2.56)]
    public void SensibleLoss_AgainstStillAir_StaysNearTodays(double mph, double spec) =>
        Assert.InRange(LossAgainstStillAir(mph), spec * 0.85, spec * 1.15);

    /// ISO 9920:2007's correction of total insulation for clothed people (Icl ≥ 0.6 clo) standing in wind, valid from
    /// 0.15 to 3.5 m/s: CorrIT = exp(−0.281(v − 0.15) + 0.044(v − 0.15)²), 0.639 at 3.5 m/s. Loss goes as its inverse.
    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    [InlineData(3.0)]
    [InlineData(3.5)]
    public void AtEightMphAndBelow_TheLoss_FollowsIso9920(double metresPerSecond)
    {
        double x = metresPerSecond - 0.15, iso = 1 / Math.Exp(-0.281 * x + 0.044 * x * x);
        Assert.InRange(LossAgainstStillAir(metresPerSecond * 2.23694), iso * 0.85, iso * 1.15);
    }

    [Fact]
    public void MoreWind_NeverLosesLess()
    {
        double previous = 1;
        for (double mph = 0; mph <= 120; mph += 0.5)
        {
            double here = LossAgainstStillAir(mph);
            Assert.True(here >= previous, $"{mph} mph loses {here:F3}x, less than {previous:F3}x");
            previous = here;
        }
    }
}
