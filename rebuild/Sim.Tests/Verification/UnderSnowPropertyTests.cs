using CsCheck;
using Survival;
using Survival.Tests.Verification;

/// What a thing under snow feels (#433; item effects spec, "Exposure for things"): the air blended toward a steady
/// value near freezing by depth, never above freezing; with no snow, the air.
public class UnderSnowPropertyTests
{
    static readonly Gen<double> Air = Gen.Double[-60, 110];
    static readonly Gen<double> Depth = Gen.Frequency((1, Gen.Const(0.0)), (4, Gen.Double[0, 3]));

    [Fact]
    public void UnderAnySnow_ItIsNeverAboveFreezing()
    {
        Gen.Select(Air, Gen.Double[1e-6, 3]).Check(t => Assert.True(Exposure.UnderSnowF(t.Item1, t.Item2) <= 32));
    }

    [Fact]
    public void WithNoSnow_ItIsTheAir()
    {
        Air.Check(air => Assert.Equal(air, Exposure.UnderSnowF(air, 0)));
    }

    /// A swing in the frozen air moves it less under deeper snow, and not at all at the full depth; no swing is ever
    /// made larger. (Above freezing the 32 F cap can flatten a swing at shallow depth more than the blend does deeper.)
    [Fact]
    public void ItMovesLessWithTheAir_AsDepthGrows()
    {
        Gen.Select(Air, Air, Depth).Check(t =>
        {
            var (a, b, depth) = t;
            Assert.True(Math.Abs(Exposure.UnderSnowF(a, depth) - Exposure.UnderSnowF(b, depth)) <= Math.Abs(a - b) + 1e-9);
        });
        var frozen = Gen.Double[-60, 32];
        Gen.Select(frozen, frozen, Depth, Gen.Double[0, 1]).Check(t =>
        {
            var (a, b, depth, more) = t;
            double Swing(double d) => Math.Abs(Exposure.UnderSnowF(a, d) - Exposure.UnderSnowF(b, d));
            Assert.True(Swing(depth + more) <= Swing(depth) + 1e-9, $"{Swing(depth + more)} at {depth + more} m, {Swing(depth)} at {depth} m");
        });
        Gen.Select(Air, Gen.Double[0, 2]).Check(t =>
            Assert.Equal(Content.Tables.UnderSnow.SteadyF, Exposure.UnderSnowF(t.Item1, Content.Tables.UnderSnow.FullDepthM + t.Item2), 9));
    }
}
