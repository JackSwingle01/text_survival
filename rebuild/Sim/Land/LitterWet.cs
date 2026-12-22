namespace Survival;

/// How wet the wood lying loose on a ground is. A stick and a log stand for all of it; the rest are read between them.
public readonly record struct LitterWet(double StickLevel, double LogLevel)
{
    const double LogKg = 2.5;
    static readonly double LogPaceFactor = Wetness.PaceFactor(Resource.PineBranch, LogKg);

    const double BuriedAtDepthM = 0.02;
    /// Starting values: what clings to a thing dug out of dry snow and melts, and how fast damp soil draws one up to its own dampness.
    const double SnowClingLevel = 0.1;
    const double SoilWettingPerHour = 0.3;

    public LitterWet Next(Surface ground, StandingExposure openAir, int minutes)
    {
        var lying = ground.SnowDepthM > BuriedAtDepthM
            ? new StandingExposure(Math.Min(openAir.AirF, Ground.FreezingPointF), 0, 0, Precipitation.None, openAir.AirDryingFactor) : openAir;
        double Step(double wet, double paceFactor) => Wetness.ItemNext(wet, lying with
        {
            SoakPerMinute = ground.LyingWettingRate + Math.Max(0, ground.DampnessLevel - wet) * SoilWettingPerHour / 60,
        }, minutes, paceFactor);
        return new(Step(StickLevel, 1), Step(LogLevel, LogPaceFactor));
    }

    public double FoundLevel(double paceFactor, Surface ground)
    {
        double wet = LogLevel + (StickLevel - LogLevel) * Math.Clamp((paceFactor - LogPaceFactor) / (1 - LogPaceFactor), 0, 1);
        return ground.SnowDepthM > BuriedAtDepthM ? Math.Max(wet, SnowClingLevel) : wet;
    }
}
