namespace Survival;

public readonly record struct Firelight(TileId Tile, double ReachTiles)
{
    internal double LevelAt(GeneratedMap map, TileId tile) =>
        MapGen.StraightLine(Tile, tile) is var tiles && tiles < ReachTiles && Sight.NoWallBetween(map, Tile, tile) ? Weather.FlameLevel(ReachTiles, tiles) : 0;
}

/// The light this minute, for reading many tiles in one look: the flames are gathered once.
public sealed class LightNow
{
    readonly World world;
    readonly GeneratedMap map;
    readonly double dayLevel;
    List<Firelight>? flames;

    public LightNow(World world)
    {
        this.world = world;
        map = Map.Of(world);
        dayLevel = Weather.DaylightLevel(world, world.Minute);
    }

    List<Firelight> Flames => flames ??= Fire.Lights(world);

    public double LevelAt(TileId tile) => Lit(tile, Weather.SkyLightLevel(world, tile, world.Minute));

    /// From another tile, where LevelAt is for whoever stands there: a dark site shows its outside, but a cave's floor has none.
    public double ShownPct(TileId tile)
    {
        double sky = Map.IsDark(map, tile) && map.CaveAt(tile) != Cave.Floor ? dayLevel : Weather.SkyLightLevel(world, tile, world.Minute);
        double pct = Weather.SeeingPct(sky);
        return pct >= 1 ? 1 : Weather.SeeingPct(Lit(tile, sky));
    }

    /// While it is the same, so is ShownPct within these tiles of here.
    internal (double DayLevel, List<Firelight> Flames) Around(TileId here, double tiles) =>
        (dayLevel, Flames.FindAll(f => MapGen.StraightLine(f.Tile, here) <= tiles + f.ReachTiles));

    double Lit(TileId tile, double sky)
    {
        double dark = 1 - sky;
        foreach (var f in Flames) dark *= 1 - f.LevelAt(map, tile);
        return 1 - dark;
    }
}
