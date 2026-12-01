namespace Survival;

public enum CoverKind
{
    Open,
    Sheltered,
    /// In a carrier's pack: the carrier's air and the fires beside them, no shelter, no ground, and nothing falls on it.
    Packed,
    /// Worn: the wearer's body's exposure.
    Worn,
}

/// Shelter: the levels a shelter gives (default unless Sheltered). Holder: whose torch is in hand (the body, or a
/// pack's carrier); null for a thing on the ground.
public readonly record struct Cover(CoverKind Kind, ShelterCover Shelter = default, AgentId? Holder = null)
{
    public static Cover Open(AgentId? holder = null) => new(CoverKind.Open, default, holder);
    /// No shelter (or someone on the move) is the open.
    public static Cover In(ShelterCover shelter, AgentId? holder = null) =>
        shelter == default ? Open(holder) : new(CoverKind.Sheltered, shelter, holder);
    public static Cover Packed(AgentId carrier) => new(CoverKind.Packed, default, carrier);
    public static Cover Worn(AgentId wearer) => new(CoverKind.Worn, default, wearer);
}

/// Weather as the ground feels it: no body, fire or shelter. Not what a person feels: clothing and fire melt no snow.
public readonly record struct SurfaceWeather(
    double AirTemperatureF, double WindLevel, double SunlightLevel, double SnowfallWeMPerMinute, double RainfallMPerMinute);

/// AirHeatF: the pit's warming of the air alone; FireHeatF adds its radiant heat. FallingPct: how hard what falls on it
/// falls, under the tile's canopy. SoakPerMinute: what the ground it lies on wets it by.
public readonly record struct StandingExposure(double AirF, double FireHeatF, double WindLevel, Precipitation Falling, double AirHeatF = 0,
    double FallingPct = 0, double SoakPerMinute = 0)
{
    public double ItemAirF => AirF + AirHeatF;
}

/// What the world is doing to a body or thing in one place right now (GLOSSARY: Exposure).
/// SurfaceAirF: the sky's air with the tile's own cold (PlaceF), what snow and meat feel.
/// SunF, FallingF: what the sun and rain or snow add to a body's air on this tile (WeatheredAirF), before any shelter.
/// AirBeforeFireF: the air a body feels before any fire (sun, precipitation, shelter step). No wind: the wind reaches a
/// body only through its skin and clothing (Body.TotalThermalResistance).
/// AirF: that air plus the fire's warming (Warmth.AirHeatF). Radiant heat (PitHeatF, ShelterHeatF, TorchHeatF) is
/// the activity's to take, by how close it keeps the body.
/// WindLevel: the one wind, read by convection, clothing and drying alike.
/// FireDryingWindLevel: wind drying beside a fire, omitting the shelter's walls.
/// OverheadCoverLevel: the tile's overhead or the shelter's roof, whichever is more.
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
    double GroundWettingPctPerMinute)
{
    public Precipitation Precipitation => Sky.Precipitation;
    public double PrecipitationPct => Sky.PrecipitationPct;

    /// What an item spoils in: never the sun, a shelter's held body heat or radiant heat (item effects spec, "Exposure for things").
    public double ItemAirF => SurfaceAirF + Warmth.AirHeatF;

    /// A pack's contents (Cover.Packed): nothing falls on them and no ground wets them, fording included.
    public StandingExposure Packed => new(SurfaceAirF, Warmth.AirHeatF + Warmth.PitHeatF, WindLevel, Precipitation.None, Warmth.AirHeatF);

    /// contact and wetnessPct: how a body touches the ground and how wet it is; without a contact the ground wets nothing.
    /// Nothing else in the sim combines the sky with the tile, a shelter or a fire for a body (ArchitectureTests).
    public static Exposure At(World world, TileId tile, Cover cover, SurfaceContact? contact = null, double wetnessPct = 0)
    {
        if (cover.Kind is CoverKind.Worn)
            throw new NotSupportedException($"Exposure under {cover.Kind} cover comes with effects on things");
        var m = Map.Of(world);
        var sky = Weather.At(world, world.Minute);
        var fires = Fire.Around(world, tile, cover.Holder);
        double overhead = Map.OverheadCover(m, tile), deltaF = Map.TemperatureDeltaF(m, tile), tileWind = Map.WindFactor(m, tile);
        double wind = WindAt(sky, tileWind, fires.WallsLevel, cover.Shelter.WindLevel);
        var (sunF, fallingF) = Weathering(sky, overhead, deltaF);
        var (beforeFireF, insulation) = ShelterStep(SiteAirF(sky, deltaF) + sunF + fallingF, sky, cover.Shelter.InsulationLevel, wind, overhead);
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
            // A roof over someone keeping still, or the sky's own cover, whichever is more.
            OverheadCoverLevel: Math.Max(overhead, cover.Shelter.OverheadLevel),
            SunlightLevel: sky.SunlightLevel * (1 - overhead),
            GroundWettingPctPerMinute: contact is SurfaceContact c && cover.Kind != CoverKind.Packed ? Ground.Within(world, tile).ContactWettingRate(c, wetnessPct) : 0);
    }

    /// The one wind at a body or thing: regional wind reaching this tile, less a pit's walls and a shelter's.
    /// 1 is a 45 mph gale; a funnelled tile can exceed it. Convection, clothing and drying read it.
    public static double WindAt(WeatherSample sky, double tileWindFactor, double pitWallsLevel, double shelterWindLevel) =>
        sky.WindLevel * tileWindFactor * (1 - pitWallsLevel) * (1 - shelterWindLevel);

    /// The sky's air with the tile's own cold (pass stages, Wind Gap); the one place the two are added.
    public static double SiteAirF(WeatherSample sky, double temperatureDeltaF) => sky.TemperatureF + temperatureDeltaF;

    /// Minute-addressable so lazy catch-ups (ground, snow shelter melt) read the same weather however often run.
    /// A whiteout deposits nothing. The ground's wind is capped at a gale; a body's (WindAt) is not.
    public static SurfaceWeather Surface(World world, TileId tile, long minute)
    {
        var m = Map.Of(world);
        var s = Weather.At(world, minute);
        double exposure = 1 - Map.OverheadCover(m, tile);
        return new SurfaceWeather(
            AirTemperatureF: SiteAirF(s, Map.TemperatureDeltaF(m, tile)),
            WindLevel: Math.Clamp(s.WindLevel * Map.WindFactor(m, tile), 0, 1),
            SunlightLevel: s.SunlightLevel * exposure,
            SnowfallWeMPerMinute: s.SnowfallWeMPerMinute * exposure,
            RainfallMPerMinute: s.RainfallMPerMinute * exposure);
    }

    /// A rack's roof must be this good to keep rain and snow off; Make's Dry requirement asks the same.
    public const double DryRoofLevel = 0.5;

    /// Rain or snow reaching the tile (its overhead already counted) falls on what stands there, unless a roof keeps it off.
    public static bool FallsOn(SurfaceWeather s, double roofLevel) => s.SnowfallWeMPerMinute + s.RainfallMPerMinute > 0 && roofLevel < DryRoofLevel;

    /// A thing standing on a tile (a rack) at a minute: the site's air, a pit's air and radiant heat beside it (nothing
    /// held in: a thing has no body heat to keep), the wind past its walls and the shelter's, and what falls on it.
    public static StandingExposure Standing(World world, TileId tile, long minute, FireState? pit, ShelterCover shelter, bool onGround = false)
    {
        var m = Map.Of(world);
        var sky = Weather.At(world, minute);
        var fires = Fire.Beside(pit);
        double airF = SiteAirF(sky, Map.TemperatureDeltaF(m, tile));
        var warmth = Fire.WarmthAgainst(fires, airF, 0);
        bool falls = FallsOn(Surface(world, tile, minute), shelter.OverheadLevel);
        return new StandingExposure(airF, warmth.AirHeatF + warmth.PitHeatF,
            WindAt(sky, Map.WindFactor(m, tile), fires.WallsLevel, shelter.WindLevel),
            falls ? sky.Precipitation : Precipitation.None, warmth.AirHeatF,
            FallingPct: falls ? sky.PrecipitationPct * (1 - Map.OverheadCover(m, tile)) : 0,
            SoakPerMinute: onGround ? Ground.Within(world, tile).LyingWettingRate : 0);
    }

    /// What a cache holds: standing on its tile, the cache's cover added to the tile's shelter, each level 1 at most.
    public static StandingExposure InCache(World world, CacheState c, long minute)
    {
        var tile = Shelters.CoverNow(world, c.Tile, stationary: true);
        var row = Caches.Row(c.Kind);
        var own = row.Cover;
        var standing = Standing(world, c.Tile, minute, null, new ShelterCover(Math.Min(1, tile.InsulationLevel + own.InsulationLevel),
            Math.Min(1, tile.OverheadLevel + own.OverheadLevel), Math.Min(1, tile.WindLevel + own.WindLevel)), row.OnGround);
        return Caches.SnowOverM(world, c) is double depthM ? standing with { AirF = UnderSnowF(standing.ItemAirF, depthM), AirHeatF = 0 } : standing;
    }

    /// A thing buried in snow (item effects spec, "Exposure for things"): the air drawn toward the snow's steady value
    /// by depth, never above freezing. With no snow, the air.
    public static double UnderSnowF(double airF, double snowDepthM)
    {
        if (snowDepthM <= 0) return airF;
        var row = Content.Tables.UnderSnow;
        double heldPct = Math.Min(1, snowDepthM / row.FullDepthM);
        return Math.Min(Ground.FreezingPointF, airF + (row.SteadyF - airF) * heldPct);
    }

    public static double SnowfallWeSince(World world, TileId tile, long minute) =>
        (Tracks.SnowfallWeAt(world, world.Minute) - Tracks.SnowfallWeAt(world, minute)) * (1 - Map.OverheadCover(Map.Of(world), tile));

    /// The air a body feels before shelter and fire: the site's air, the sun and what falls. The defaults are a fully
    /// exposed tile. No wind chill: wind is counted once, in the body's heat loss.
    public static double WeatheredAirF(WeatherSample s, double overheadCoverLevel = 0, double temperatureDeltaF = 0)
    {
        var (sunF, fallingF) = Weathering(s, overheadCoverLevel, temperatureDeltaF);
        return SiteAirF(s, temperatureDeltaF) + sunF + fallingF;
    }

    /// What the sun and rain or snow add to the site's air, under the tile's overhead.
    static (double SunF, double FallingF) Weathering(WeatherSample s, double overheadCoverLevel, double temperatureDeltaF)
    {
        double t = SiteAirF(s, temperatureDeltaF);
        double exposure = 1 - overheadCoverLevel;
        double sunF = s.SunlightLevel * exposure * 15 * Math.Clamp((50 - t) / 30, 0.5, 1); // sun is felt more in the cold
        return (sunF, -s.PrecipitationPct * exposure * 5);
    }

    public static double OpenAirF(World world, TileId tile, WeatherSample s) => Walking(world, tile, s).AirF;

    /// No fire or shelter: a walker keeps still under neither and leaves a fire's warmth at the first step.
    /// What an NPC forecasts a walk by.
    public static (double AirF, double WindLevel) Walking(World world, TileId tile, WeatherSample s)
    {
        var m = Map.Of(world);
        double wind = OpenWindLevel(m, tile, s);
        return (WeatheredAirF(s, Map.OverheadCover(m, tile), Map.TemperatureDeltaF(m, tile)), wind);
    }

    public static double OpenWindLevel(GeneratedMap m, TileId tile, WeatherSample s) => WindAt(s, Map.WindFactor(m, tile), 0, 0);

    /// Holds the air toward a 40 F floor (what body heat keeps a good shelter at) by insulation (capped at 0.9), less up
    /// to 30% each for precipitation reaching the tile and wind at the body. Never cools a warm day. Returns the
    /// insulation left, which also keeps a fire's heat in (Fire.WarmthAgainst).
    public static (double AirF, double InsulationLevel) ShelterStep(double airF, WeatherSample s, double insulationLevel,
        double windLevel, double overheadCoverLevel)
    {
        double ins = Math.Clamp(insulationLevel, 0, 0.9);
        ins *= 1 - s.PrecipitationPct * (1 - overheadCoverLevel) * 0.3;
        ins *= 1 - windLevel * 0.3;
        return (airF + Math.Max(0, 40 - airF) * ins, ins);
    }
}
