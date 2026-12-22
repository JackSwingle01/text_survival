namespace Survival;

/// What a person can do where they stand. Location features leave the person out, in LocationFeatures.At's order.
/// Walk is a crossing each way. Tile is what needs nothing but the place; Pack is what can be done with what is carried.
/// Make lists every recipe, a refused one too so that it says what it lacks, then each begun piece of work to abandon.
/// Fight is the person's moves in the encounter they are in, empty outside one: Move is refused until its cell
/// is chosen, one variant per cell in reach. Each section is worked out when first read, as a mind reads one.
public sealed class Here(AgentId who, TileId at, Func<IReadOnlyList<LocationFeatureVerbs>> locationFeatures, Func<Offers> walk,
    Func<Offers> tile, Func<Offers> pack, Func<Offers> make, Func<Offers> fight)
{
    readonly Lazy<IReadOnlyList<LocationFeatureVerbs>> locationFeatures = new(locationFeatures, LazyThreadSafetyMode.None);
    readonly Lazy<Offers> walk = new(walk, LazyThreadSafetyMode.None), tile = new(tile, LazyThreadSafetyMode.None),
        pack = new(pack, LazyThreadSafetyMode.None), make = new(make, LazyThreadSafetyMode.None), fight = new(fight, LazyThreadSafetyMode.None);

    public AgentId Who => who;
    public TileId At => at;
    public IReadOnlyList<LocationFeatureVerbs> LocationFeatures => locationFeatures.Value;
    public Offers Walk => walk.Value;
    public Offers Tile => tile.Value;
    public Offers Pack => pack.Value;
    public Offers Make => make.Value;
    public Offers Fight => fight.Value;
    public IEnumerable<Verb> All => LocationFeatures.SelectMany(t => t.Verbs).Concat(Walk).Concat(Tile).Concat(Pack).Concat(Make).Concat(Fight);
}
