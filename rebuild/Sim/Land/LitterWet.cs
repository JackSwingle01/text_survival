namespace Survival;

/// How wet, and how frozen, what lies loose on a ground is. A stick, a log and a berry, all water of its own, stand for it; the rest are read between them.
public readonly record struct LitterWet(double StickLevel, double LogLevel, double StickFrozenLevel = 0, double LogFrozenLevel = 0, double MoistFrozenLevel = 0)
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
        ItemWater Step(ItemWater water, Resource r, double kg) => Wetness.ItemNext(water, lying with
        {
            SoakPerMinute = ground.LyingWettingRate + Math.Max(0, ground.DampnessLevel - water.WetLevel) * SoilWettingPerHour / 60,
        }, minutes, r, kg);
        var stick = Step(new(StickLevel, StickFrozenLevel), Resource.Stick, Wetness.StickKg);
        var log = Step(new(LogLevel, LogFrozenLevel), Resource.PineBranch, LogKg);
        return new(stick.WetLevel, log.WetLevel, stick.FrozenLevel, log.FrozenLevel,
            Step(new(0, MoistFrozenLevel), Resource.Berries, Wetness.StickKg).FrozenLevel);
    }

    public ItemWater Found(Resource r, double kg, Surface ground)
    {
        var def = Items.Resources[r];
        double stickPct = Math.Clamp((Wetness.PaceFactor(r, kg) - LogPaceFactor) / (1 - LogPaceFactor), 0, 1);
        double wet = def.SoaksUpPerKg > 0 ? LogLevel + (StickLevel - LogLevel) * stickPct : 0, woodFrozen = LogFrozenLevel + (StickFrozenLevel - LogFrozenLevel) * stickPct;
        if (def.SoaksUpPerKg > 0 && ground.SnowDepthM > BuriedAtDepthM && wet < SnowClingLevel) (wet, woodFrozen) = (SnowClingLevel, 1);
        double ownPct = def.WaterPct > 0 ? def.WaterPct / def.WaterAt(wet) : 0;
        return ItemWater.Of(r, wet, woodFrozen + (MoistFrozenLevel - woodFrozen) * ownPct);
    }
}
