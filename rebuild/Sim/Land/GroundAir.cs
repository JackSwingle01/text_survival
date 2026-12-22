namespace Survival;

/// GLOSSARY: Ground air. Its water is in metres over the ground, as the layers under it count theirs. Mixing rates are starting values.
public static class GroundAir
{
    const double DepthM = 2;
    public const double OrdinaryHumidityLevel = 0.5;
    const double CalmMixingPerMinute = 0.03, GaleMixingPerMinute = 0.3;

    /// Never quite full to a drying thing: the last of a soak goes even on a damp night.
    const double FullestLevel = 0.98;

    static readonly double OrdinaryRoomM = CapacityM(50) * (1 - OrdinaryHumidityLevel);

    public static double CapacityM(double airF)
    {
        double airC = (airF - 32) * 5 / 9;
        double magnusVapourPressurePa = 611.2 * Math.Exp(17.62 * airC / (243.12 + airC));
        return magnusVapourPressurePa / (461.5 * (airC + 273.15)) * DepthM / 1000;
    }

    public static double HumidityLevel(double waterM, double airF) => Math.Clamp(waterM / CapacityM(airF), 0, FullestLevel);

    /// Against ordinary air at the same warmth, which the drying rules already count.
    public static double DryingFactor(double waterM, double airF) => (1 - HumidityLevel(waterM, airF)) / (1 - OrdinaryHumidityLevel);

    public static double EvaporationFactor(double waterM, double airF) => Math.Max(0, CapacityM(airF) - waterM) / OrdinaryRoomM;

    public static double Mixed(double waterM, double widerWaterM, double windLevel, int minutes) =>
        widerWaterM + (waterM - widerWaterM) * Math.Exp(-(CalmMixingPerMinute + (GaleMixingPerMinute - CalmMixingPerMinute) * windLevel) * minutes);
}
