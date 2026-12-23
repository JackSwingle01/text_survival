namespace Survival;

public readonly record struct Firelight(TileId Tile, double ReachTiles)
{
    internal double LevelAt(GeneratedMap map, TileId tile) =>
        MapGen.StraightLine(Tile, tile) is var tiles && tiles < ReachTiles && Sight.NoWallBetween(map, Tile, tile) ? Weather.FlameLevel(ReachTiles, tiles) : 0;
}
