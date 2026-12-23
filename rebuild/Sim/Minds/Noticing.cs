namespace Survival;

/// Whether a watcher, animal or person, notices an agent (as its herd: one species on one tile), a food source or a sign
/// from where it stands now (GLOSSARY "Noticing"). Its senses are a list, each a reach in metres; any one reaching it
/// notices. A sign is seen at a share of the watcher's sight, by how plain it is. Within reach is certain: nothing rolls yet.
public sealed class Noticing
{
    public const double FleeingAttentionFactor = 1.3, LyingUpAttentionFactor = 0.6, JustRanAttentionFactor = 1.4, OffHoursAttentionFactor = 0.7;

    public const double SearchingAttentionFactor = 2;
    /// A sign on the watcher's own tile is somewhere on it.
    const double UnderfootTiles = 0.5;
    /// A body this heavy or heavier is seen as far as the watcher sees.
    const double PlainestRemainsKg = 500;
    const double BonesFactor = 0.5;
    const double MadeFeatureFactor = 0.3;
    const double PrintsFactorPerDepth = 0.2;
    const double TroddenFactor = 0.3;
    const double UsedGroundFactor = 0.15, UsedGroundHalfMinutes = 2 * 1440;
    /// The fresh snow that hides a sign on the ground, and remains.
    const double GroundSignHiddenM = 0.1, RemainsHiddenM = 0.5;

    static readonly Func<Noticing, Target, bool>[] Senses = [static (n, t) => n.Smells(t), static (n, t) => n.SightReaches(t)];

    /// Piles and caches are found by nose or underfoot, never by eye.
    readonly record struct Target(TileId Tile, double ScentLevel, double Stealth, bool Visible = true);

    readonly World world;
    readonly Agent watcher;
    readonly double attention, nose;
    readonly SightReach sight;
    readonly LightNow light;
    readonly bool sees;
    readonly WindDirection wind;
    /// Where a herd is noticed, every member is.
    Dictionary<(TileId, Species), bool>? herds;

    Noticing(World world, Agent watcher)
    {
        this.world = world;
        this.watcher = watcher;
        attention = Attention(world, watcher);
        var row = SpeciesTable.Of(watcher.Species);
        double vision = Body.Vision(watcher.Body);
        sees = vision > 0 && attention > 0;
        sight = Sight.ReachFrom(world, watcher.Tile, vision, watcher.Species) * (row.PerceptionFactor * attention);
        light = new LightNow(world);
        nose = row.SmellFactor * attention;
        wind = WindNow(world);
    }

    public static Noticing Of(World world, Agent watcher) => new(world, watcher);

    public bool Attends => attention > 0;

    /// Shared by watchers of the same keenness on one tile while the scheduler lives a minute, else this one's own.
    SharedLooks.Look Shared => shared ??= world.Looks?.From(new(watcher.Tile, sees ? sight : default, nose)) ?? new();
    SharedLooks.Look? shared;

    public bool Notices(Agent target)
    {
        var herd = (target.Tile, target.Species);
        if ((herds ??= []).TryGetValue(herd, out bool noticed)) return noticed;
        // By eye first: a herd in sight needs no nose, and its scent is read off every member.
        var seen = new Target(target.Tile, 0, Stealth(target.Species));
        return herds[herd] = Reaches(seen) || Reaches(seen with { ScentLevel = nose > 0 ? Scent.OfHerd(world, target.Tile, target.Species) : 0, Visible = false });
    }

    /// One unhurt animal of this kind there: whether it would know one were still there.
    public bool WouldNotice(TileId tile, Species kind) =>
        Reaches(new Target(tile, Scent.OfBody(SpeciesTable.Of(kind).WeightKg, kind), Stealth(kind)));

    public bool NoticesFoodAt(TileId tile) =>
        Stations.ExposedFood(world, tile) is { } food && Underfoot(tile, Unseen(tile, Scent.OfFoodIn(food)));

    public bool Notices(CacheState cache) => Underfoot(cache.Tile, Unseen(cache.Tile, Scent.OfCache(cache)));

    /// What one can use (Signs.IsMade) is noticed underfoot whatever its look, as a pile's food is.
    public bool Notices(Sign sign)
    {
        var tile = sign.LocationFeature.Tile;
        if (attention <= 0) return false;
        bool underfoot = tile == watcher.Tile;
        if (underfoot && Signs.IsMade(sign.Kind)) return true;
        if (!sees) return false;
        var reach = sight * (ReachFactor(sign) * (underfoot && Work.Searches(world, watcher) ? SearchingAttentionFactor : 1));
        return underfoot ? reach.TilesAt(Weather.SeeingPct(light.LevelAt(tile))) >= UnderfootTiles : Sight.Sees(world, watcher.Tile, tile, reach, light);
    }

    double ReachFactor(Sign sign)
    {
        var t = sign.LocationFeature;
        return sign.Kind switch
        {
            SignKind.Carcass or SignKind.Bones or SignKind.Body =>
                Math.Min(1, Math.Sqrt(RemainsKg(t) / PlainestRemainsKg)) * (sign.Kind == SignKind.Bones ? BonesFactor : 1) * Unburied(sign, RemainsHiddenM),
            SignKind.Pile or SignKind.FirePit or SignKind.Shelter or SignKind.Bedding => MadeFeatureFactor,
            SignKind.Prints => sign.Prints is { } p ? Math.Min(MadeFeatureFactor, PrintsFactorPerDepth * p.Depth)
                : throw new ArgumentException($"{t}: prints without their reading", nameof(sign)),
            SignKind.Trail => TroddenFactor * Tracks.TroddenAt(world, t.Tile, Map.Step(t.Tile, t.TrailDirection!.Value)) * Unburied(sign, GroundSignHiddenM),
            SignKind.Trodden => TroddenFactor * Tracks.TroddenAt(world, t.Tile) * Unburied(sign, GroundSignHiddenM),
            SignKind.WorkedGround or SignKind.Grazed or SignKind.Picked =>
                UsedGroundFactor * UsedGroundHalfMinutes / (UsedGroundHalfMinutes + AgeMinutes(sign)) * Unburied(sign, GroundSignHiddenM),
            SignKind.Felled => UsedGroundFactor,
            SignKind.Grave => MadeFeatureFactor * Unburied(sign, GroundSignHiddenM),
        };
    }

    double RemainsKg(LocationFeature t) => t.Kind == LocationFeatureKind.Carcass
        ? Survival.Carcasses.Find(world, t.Tile, t.Index)!.BodyWeightKg
        : SpeciesTable.Of(world.Agent(new AgentId(t.Index)).Species).WeightKg;

    long AgeMinutes(Sign sign) => world.Minute - (sign.MadeMinute ?? throw new ArgumentException($"{sign.LocationFeature}: {sign.Kind} keeps no clock", nameof(sign)));

    /// Snow fallen since it was made, no deeper than the snow lying there now: a thaw bares it again (as Tracks.Buried).
    double Unburied(Sign sign, double hiddenM)
    {
        if (sign.MadeMinute is not long made) return 1;
        var tile = sign.LocationFeature.Tile;
        double fallenM = Ground.FreshSnowDepthM(Exposure.SnowfallWeSince(world, tile, Math.Max(0, made)));
        return Math.Max(0, 1 - Math.Min(fallenM, Ground.Underfoot(world, tile).SnowDepthM) / hiddenM);
    }

    /// Whether it would see that something on the tile is gone.
    public bool Sees(TileId tile) => SightReaches(new Target(tile, 0, 1));

    /// Whom it notices, in the groups they keep, by tile; the watcher's own is among them.
    public IReadOnlyList<List<Agent>> Groups()
    {
        var look = Shared;
        var stood = Nearby.Standing(world);
        if (look.Groups is { } known && look.GroupsStood == stood) return known;
        var tiles = new List<TileId>();
        foreach (var a in Nearby.InReach(world, watcher.Tile, AgentScanTiles()))
            if (Sim.IsAlive(a) && Notices(a)) tiles.Add(a.Tile);
        tiles.Sort();
        var groups = new List<List<Agent>>();
        for (int i = 0; i < tiles.Count; i++)
        {
            if (i > 0 && tiles[i] == tiles[i - 1]) continue;
            foreach (var g in Company.GroupsAt(world, tiles[i]))
                if (Notices(g[0])) groups.Add(g);
        }
        (look.Groups, look.GroupsStood) = (groups, stood);
        return groups;
    }

    public IReadOnlyList<(TileId Tile, Carcass Carcass)> Carcasses() => Shared.Carcasses ??= [.. CarcassesNoticed()];

    IEnumerable<(TileId Tile, Carcass Carcass)> CarcassesNoticed()
    {
        double reach = Math.Max(sight.MostTiles, FoodScanTiles());
        foreach (var t in Survival.Carcasses.TilesWith(world))
        {
            if (MapGen.StraightLine(t, watcher.Tile) > reach) continue;
            bool? seen = null;
            foreach (var c in world.Tiles[t].Carcasses ?? [])
                if (Smells(new Target(t, Survival.Carcasses.Scent(world, c), 1)) || (seen ??= Sees(t))) yield return (t, c);
        }
    }

    public IReadOnlyList<TileId> FoodTiles() => Shared.FoodTiles ??= [.. FoodTilesNoticed()];

    IEnumerable<TileId> FoodTilesNoticed()
    {
        double reach = FoodScanTiles();
        foreach (var t in Items.PileTilesOf(world).Concat(Stations.FoodTiles(world)))
            if (MapGen.StraightLine(t, watcher.Tile) <= reach && NoticesFoodAt(t)) yield return t;
    }

    public IReadOnlyList<(CacheId Id, CacheState Cache)> Caches() => Shared.Caches ??= [.. CachesNoticed()];

    IEnumerable<(CacheId Id, CacheState Cache)> CachesNoticed()
    {
        double reach = FoodScanTiles();
        foreach (var (id, c) in world.Caches)
            if (MapGen.StraightLine(c.Tile, watcher.Tile) <= reach && Notices(c)) yield return (id, c);
    }

    bool Reaches(Target target)
    {
        foreach (var sense in Senses)
            if (sense(this, target)) return true;
        return false;
    }

    bool Underfoot(TileId tile, Target target) => (attention > 0 && tile == watcher.Tile) || Reaches(target);

    static Target Unseen(TileId tile, double scent) => new(tile, scent, 1, Visible: false);

    bool SightReaches(Target t) =>
        t.Visible && sees && Sight.Sees(world, watcher.Tile, t.Tile, sight / t.Stealth, light);

    bool Smells(Target t) =>
        t.ScentLevel > 0 && nose > 0
        && MapGen.StraightLine(t.Tile, watcher.Tile) * Map.MetresPerTile <= SmellReachM(t.ScentLevel, Scent.WindFactor(wind, t.Tile, watcher.Tile));

    double SmellReachM(double scentLevel, double windFactor) => Scent.ReachTiles(scentLevel, nose, windFactor) * Map.MetresPerTile;

    const double MostWindFactor = 2;

    /// As far as it could see the least stealthy kind, or smell the strongest herd in the world downwind.
    double AgentScanTiles() =>
        Math.Max(sight.MostTiles / LeastStealthFactor, SmellReachM(StrongestHerd(world), MostWindFactor) / Map.MetresPerTile);

    double FoodScanTiles() => SmellReachM(Scent.SpoilingFactor(1), MostWindFactor) / Map.MetresPerTile;

    static double Stealth(Species s) => SpeciesTable.Of(s).StealthFactor;

    static readonly double LeastStealthFactor = Content.Tables.Species.Values.Min(r => r.StealthFactor);

    /// The strongest herd's scent in the world, read once a minute.
    static double StrongestHerd(World world)
    {
        if (world.StrongestScentCache is { } c && c.Minute == world.Minute) return c.Level;
        double strongest = Scent.OfStrongestHerd(world);
        world.StrongestScentCache = (world.Minute, strongest);
        return strongest;
    }

    static WindDirection WindNow(World world) => Weather.At(world, world.Minute).WindDirection;

    /// A person attends while they look and notices nothing asleep; an animal by what it is doing and the hour.
    static double Attention(World world, Agent watcher)
    {
        if (!Sim.KeepsWatchLyingUp(watcher.Species)) return Sim.Looks(watcher, Sim.ActivityOf(watcher)) ? 1 : 0;
        var mind = watcher.Mind;
        bool fleeing = Fauna.Fleeing(mind), lyingUp = !fleeing && Fauna.LyingUp(mind);
        double a = fleeing ? FleeingAttentionFactor : lyingUp ? LyingUpAttentionFactor : 1;
        if (lyingUp && world.Minute - mind.FledMinute < Fauna.JustRanMinutes) a *= JustRanAttentionFactor;
        if (!Fauna.ActiveNow(world, watcher.Species)) a *= OffHoursAttentionFactor;
        return a;
    }
}
