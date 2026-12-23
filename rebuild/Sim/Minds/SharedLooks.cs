namespace Survival;

/// What was noticed from a tile this minute, by senses as keen: a herd looks about on the same minute, and each of it notices what
/// the first did. Kept only while the scheduler lives a minute, so nothing acting between minutes reads an old look; what others
/// do to a pile or a body within the minute is seen at the next look.
internal sealed class SharedLooks
{
    internal readonly record struct Eyes(TileId Tile, SightReach Sight, double Nose);

    internal sealed class Look
    {
        internal List<List<Agent>>? Groups;
        internal List<(TileId Tile, Carcass Carcass)>? Carcasses;
        internal List<TileId>? FoodTiles;
        internal List<(CacheId Id, CacheState Cache)>? Caches;
        internal (object Index, int Moves) GroupsStood;
    }

    readonly Dictionary<Eyes, Look> looks = [];

    internal Look From(Eyes eyes) => looks.TryGetValue(eyes, out var look) ? look : looks[eyes] = new();
}
