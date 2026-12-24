namespace Survival;

/// AirHeatF: the pit's warming of the air alone; FireHeatF adds its radiant heat. FallingPct is under the tile's canopy. AirDryingFactor: GroundAir's, before any fire.
public readonly record struct StandingExposure(double AirF, double FireHeatF, double WindLevel, Precipitation Falling, double AirDryingFactor, double AirHeatF = 0,
    double FallingPct = 0, double SoakPerMinute = 0, double InsulationLevel = 0, double SunF = 0)
{
    public double ItemAirF => AirF + AirHeatF;

    public double HeatedAirF => AirF + SunF + FireHeatF;
}
