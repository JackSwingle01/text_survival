namespace Survival;

public enum CoverKind
{
    Open,
    Sheltered,
    /// The carrier's air and fires: no shelter or ground, and nothing falls on it.
    Packed,
    Worn,
}

/// Holder: whose torch warms it (the body, or a pack's carrier); null for a thing on the ground.
public readonly record struct Cover(CoverKind Kind, ShelterCover Shelter = default, AgentId? Holder = null)
{
    public static Cover Open(AgentId? holder = null) => new(CoverKind.Open, default, holder);
    public static Cover In(ShelterCover shelter, AgentId? holder = null) =>
        shelter == default ? Open(holder) : new(CoverKind.Sheltered, shelter, holder);
    public static Cover Packed(AgentId carrier) => new(CoverKind.Packed, default, carrier);
    public static Cover Worn(AgentId wearer) => new(CoverKind.Worn, default, wearer);
}

/// Not what a person feels: clothing and fire melt no snow.
public readonly record struct SurfaceWeather(
    double AirTemperatureF, double WindLevel, double SunlightLevel, double SnowfallWeMPerMinute, double RainfallMPerMinute, double WiderAirWaterM);

/// AirHeatF: the pit's warming of the air alone; FireHeatF adds its radiant heat. FallingPct is under the tile's canopy. AirDryingFactor: GroundAir's, before any fire.
public readonly record struct StandingExposure(double AirF, double FireHeatF, double WindLevel, Precipitation Falling, double AirDryingFactor, double AirHeatF = 0,
    double FallingPct = 0, double SoakPerMinute = 0, double InsulationLevel = 0, double SunF = 0)
{
    public double ItemAirF => AirF + AirHeatF;

    public double HeatedAirF => AirF + SunF + FireHeatF;
}

/// GLOSSARY: Exposure. The airs hold no wind: it reaches a body only through skin and clothing. Radiant heat (Warmth)
/// is the activity's to take, by how close it keeps the body.
public sealed record Exposure(
    WeatherSample Sky,
    double PlaceF,
    double SurfaceAirF,
    double SunF,
    double FallingF,
    double AirBeforeFireF,
    double AirF,
    double WindLevel,
    double FireDryingWindLevel,
    Fire.Warmth Warmth,
    double ShelterInsulationLevel,
    double OverheadCoverLevel,
    double SunlightLevel,
    double GroundWettingPctPerMinute,
    double AirDryingFactor)
{
    public Precipitation Precipitation => Sky.Precipitation;
    public double PrecipitationPct => Sky.PrecipitationPct;

    /// No held body heat or radiant heat (item effects spec, "Exposure for things").
    public double ItemAirF => SurfaceAirF + Warmth.AirHeatF;

    /// A pack's contents (Cover.Packed): nothing falls on them and no ground wets them, fording included. They are as near the
    /// fire as whoever carries them keeps to it, and no farther than what lies beside it.
    public StandingExposure Packed(double fireProximityFactor) => new(SurfaceAirF, Warmth.AirHeatF + Warmth.PitHeatF * Math.Max(1, fireProximityFactor), WindLevel, Precipitation.None, AirDryingFactor, Warmth.AirHeatF);
    public static Exposure At(World world, TileId tile, Cover cover, double? bodyOnTheGroundWetPct = null, WeatherSample? forecastSky = null)
    {
        if (cover.Kind is CoverKind.Worn)
            throw new NotSupportedException($"Exposure under {cover.Kind} cover comes with effects on things");
        var m = Map.Of(world);
        var sky = forecastSky ?? Weather.At(world, world.Minute);
        var fires = Fire.Around(world, tile, cover.Holder);
        var ground = Ground.Ashore(world, tile);
        double overhead = Map.OverheadCover(m, tile), deltaF = Map.TemperatureDeltaF(m, tile), tileWind = Map.WindFactor(m, tile);
        double wind = WindAt(sky, tileWind, fires.WallsLevel, cover.Shelter.WindLevel);
        var (sunF, fallingF) = Weathering(sky, overhead, deltaF);
        var (beforeFireF, insulation) = ShelterStep(SiteAirF(sky, deltaF) + sunF + fallingF, sky, cover.Shelter.InsulationLevel, wind, RainCoverLevel(overhead));
        var warmth = Fire.WarmthAgainst(fires, beforeFireF, insulation);
        return new Exposure(
            Sky: sky,
            PlaceF: deltaF,
            SurfaceAirF: SiteAirF(sky, deltaF),
            SunF: sunF,
            FallingF: fallingF,
            AirBeforeFireF: beforeFireF,
            AirF: beforeFireF + warmth.AirHeatF,
            WindLevel: wind,
            // Drying at a fire reads the wind past the pit's walls, not the shelter's.
            FireDryingWindLevel: WindAt(sky, tileWind, fires.WallsLevel, 0),
            Warmth: warmth,
            ShelterInsulationLevel: insulation,
            OverheadCoverLevel: Math.Max(RainCoverLevel(overhead), cover.Shelter.OverheadLevel),
            SunlightLevel: sky.SunlightLevel * (1 - overhead),
            GroundWettingPctPerMinute: bodyOnTheGroundWetPct is double wet && cover.Kind != CoverKind.Packed ? ground.ContactWettingRate(wet) : 0,
            AirDryingFactor: DryingFactorOf(ground.AirWaterM, sky, SiteAirF(sky, deltaF) + sunF));
    }

    /// Leaves drip, so a broken cover stops less rain than sun; a whole one stops both.
    public static double RainCoverLevel(double overheadCoverLevel) => overheadCoverLevel * overheadCoverLevel;

    /// 1 is a 45 mph gale; a funnelled tile can exceed it.
    public static double WindAt(WeatherSample sky, double tileWindFactor, double pitWallsLevel, double shelterWindLevel) =>
        sky.WindLevel * tileWindFactor * (1 - pitWallsLevel) * (1 - shelterWindLevel);

    public static double SiteAirF(WeatherSample sky, double temperatureDeltaF) => sky.TemperatureF + temperatureDeltaF;

    /// By minute, so lazy catch-ups read the same weather however often run. Wind capped at a gale, unlike WindAt.
    public static SurfaceWeather Surface(World world, TileId tile, long minute) => Surface(Map.Of(world), tile, Weather.At(world, minute));

    static SurfaceWeather Surface(GeneratedMap m, TileId tile, WeatherSample s)
    {
        double cover = Map.OverheadCover(m, tile), rainedOn = 1 - RainCoverLevel(cover);
        return new SurfaceWeather(
            AirTemperatureF: SiteAirF(s, Map.TemperatureDeltaF(m, tile)),
            WindLevel: Math.Clamp(s.WindLevel * Map.WindFactor(m, tile), 0, 1),
            SunlightLevel: s.SunlightLevel * (1 - cover),
            SnowfallWeMPerMinute: s.SnowfallWeMPerMinute * rainedOn,
            RainfallMPerMinute: s.RainfallMPerMinute * rainedOn,
            WiderAirWaterM: s.AirWaterM);
    }

    public readonly record struct SkyReachOf(double OverheadCoverLevel, double DeltaF);

    public static SkyReachOf SkyReach(World world, TileId tile)
    {
        var m = Map.Of(world);
        return new(Map.OverheadCover(m, tile), Map.TemperatureDeltaF(m, tile));
    }

    /// The sky as the tile lets it in: precipitation and wind by its exposure, so thaw reads the tile's own air.
    public static WeatherSample ReachingTile(WeatherSample s, SkyReachOf reach) => s with
    {
        PrecipitationPct = s.PrecipitationPct * (1 - RainCoverLevel(reach.OverheadCoverLevel)),
        WindLevel = s.WindLevel * (1 - reach.OverheadCoverLevel),
        TemperatureC = s.TemperatureC + reach.DeltaF * 5 / 9,
    };

    /// A roof this good keeps rain and snow off; Make's Dry requirement asks the same.
    public const double DryRoofLevel = 0.5;

    public static bool FallsOn(SurfaceWeather s, double roofLevel) => s.SnowfallWeMPerMinute + s.RainfallMPerMinute > 0 && roofLevel < DryRoofLevel;

    /// No insulation: a thing has no body heat to keep.
    public static StandingExposure Standing(World world, TileId tile, long minute, FireState? pit, ShelterCover shelter, bool onGround = false) =>
        Standing(world, tile, Weather.At(world, minute), pit, shelter, onGround);

    public static StandingExposure Standing(World world, TileId tile, WeatherSample sky, FireState? pit, ShelterCover shelter, bool onGround = false)
    {
        var ground = Ground.Ashore(world, tile);
        return Standing(world, tile, sky, pit, shelter, ground.AirWaterM, onGround ? ground.LyingWettingRate : 0);
    }

    /// For the ground's own step, which cannot read itself.
    internal static StandingExposure OpenAir(World world, TileId tile, long minute, double? airWaterM) =>
        Standing(world, tile, Weather.At(world, minute), null, default, airWaterM, 0);

    static double DryingFactorOf(double? airWaterM, WeatherSample sky, double airF) => GroundAir.DryingFactor(airWaterM ?? sky.AirWaterM, airF);

    static StandingExposure Standing(World world, TileId tile, WeatherSample sky, FireState? pit, ShelterCover shelter, double? airWaterM, double soakPerMinute)
    {
        var m = Map.Of(world);
        var fires = Fire.Beside(pit);
        double cover = Map.OverheadCover(m, tile), deltaF = Map.TemperatureDeltaF(m, tile), airF = SiteAirF(sky, deltaF);
        var warmth = Fire.WarmthAgainst(fires, airF, 0);
        double sunF = Weathering(sky, cover, deltaF).SunF * (1 - shelter.OverheadLevel);
        bool falls = FallsOn(Surface(m, tile, sky), shelter.OverheadLevel);
        return new StandingExposure(airF, warmth.AirHeatF + warmth.PitHeatF,
            WindAt(sky, Map.WindFactor(m, tile), fires.WallsLevel, shelter.WindLevel),
            falls ? sky.Precipitation : Precipitation.None, DryingFactorOf(airWaterM, sky, airF + sunF), warmth.AirHeatF,
            FallingPct: falls ? sky.PrecipitationPct * (1 - RainCoverLevel(cover)) : 0,
            SoakPerMinute: soakPerMinute,
            InsulationLevel: shelter.InsulationLevel,
            SunF: sunF);
    }

    public static StandingExposure InCache(World world, CacheState c, long minute)
    {
        var tile = Shelters.CoverNow(world, c.Tile, stationary: true);
        var row = Caches.Row(c.Kind);
        var own = row.Cover;
        var standing = Standing(world, c.Tile, minute, null, new ShelterCover(Math.Min(1, tile.InsulationLevel + own.InsulationLevel),
            Math.Min(1, tile.OverheadLevel + own.OverheadLevel), Math.Min(1, tile.WindLevel + own.WindLevel)), row.OnGround);
        return Caches.SnowOverM(world, c) is double depthM ? standing with { AirF = UnderSnowF(standing.ItemAirF, depthM), AirHeatF = 0, SunF = 0 } : standing;
    }

    public static double UnderSnowF(double airF, double snowDepthM)
    {
        if (snowDepthM <= 0) return airF;
        var row = Content.Tables.UnderSnow;
        double heldPct = Math.Min(1, snowDepthM / row.FullDepthM);
        return Math.Min(Ground.FreezingPointF, airF + (row.SteadyF - airF) * heldPct);
    }

    public static double SnowfallWeSince(World world, TileId tile, long minute) =>
        (Tracks.SnowfallWeAt(world, world.Minute) - Tracks.SnowfallWeAt(world, minute)) * (1 - RainCoverLevel(Map.OverheadCover(Map.Of(world), tile)));

    /// No wind chill: wind is counted once, in the body's heat loss.
    public static double WeatheredAirF(WeatherSample s, double overheadCoverLevel = 0, double temperatureDeltaF = 0)
    {
        var (sunF, fallingF) = Weathering(s, overheadCoverLevel, temperatureDeltaF);
        return SiteAirF(s, temperatureDeltaF) + sunF + fallingF;
    }

    static (double SunF, double FallingF) Weathering(WeatherSample s, double overheadCoverLevel, double temperatureDeltaF)
    {
        double t = SiteAirF(s, temperatureDeltaF);
        double coldSunFactor = Math.Clamp((50 - t) / 30, 0.5, 1);
        double sunF = s.SunlightLevel * (1 - overheadCoverLevel) * 15 * coldSunFactor;
        return (sunF, -s.PrecipitationPct * (1 - RainCoverLevel(overheadCoverLevel)) * 5);
    }

    /// No fire or shelter: a walker keeps still under neither and leaves a fire's warmth at the first step.
    public static (double AirF, double WindLevel) Walking(World world, TileId tile, WeatherSample s)
    {
        var m = Map.Of(world);
        double wind = OpenWindLevel(m, tile, s);
        return (WeatheredAirF(s, Map.OverheadCover(m, tile), Map.TemperatureDeltaF(m, tile)), wind);
    }

    public static double OpenWindLevel(GeneratedMap m, TileId tile, WeatherSample s) => WindAt(s, Map.WindFactor(m, tile), 0, 0);

    public static double PitWindLevel(World world, TileId tile, double pitWallsLevel) =>
        WindAt(Weather.At(world, world.Minute), Map.WindFactor(Map.Of(world), tile), pitWallsLevel, 0);

    public const double MaxInsulationLevel = 0.9;

    /// Body heat keeps a good shelter at 40 F. The insulation left also keeps a fire's heat in (Fire.WarmthAgainst).
    public static (double AirF, double InsulationLevel) ShelterStep(double airF, WeatherSample s, double insulationLevel,
        double windLevel, double overheadCoverLevel)
    {
        double ins = Math.Clamp(insulationLevel, 0, MaxInsulationLevel);
        ins *= 1 - s.PrecipitationPct * (1 - overheadCoverLevel) * 0.3;
        ins *= 1 - windLevel * 0.3;
        return (airF + Math.Max(0, 40 - airF) * ins, ins);
    }
}
