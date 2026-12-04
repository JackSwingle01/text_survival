namespace Survival;

/// Whether one watcher notices a target from where it stands now, at map scale (GLOSSARY "Noticing"; decision
/// 2026-12-04 "Noticing starts at map scale"): an agent, as its herd (one species on one tile), or a food source an
/// animal senses (a carcass, a pile, a cache). Every watcher, animal or person, goes through here.
///
/// Worked out once each: the watcher (its sight, its nose, its attention), the target (what it gives off, its
/// stealth) and the medium (the wind, the weather's visibility and cover, which the sight rays read). Its senses are
/// a list, each a reach in metres; a target is noticed when any of them reaches it. Within reach is certain: nothing
/// here rolls yet.
public sealed class Noticing
{
    public const double MetresPerTile = 100;

    /// What the watcher is doing scales every reach (Fauna.PreyNotices' vigilance, which keeps its own copy until the
    /// combat rebuild): fleeing it watches harder, lying up less, and lying up just after a flight harder again.
    public const double FleeingAttention = 1.3, LyingUpAttention = 0.6, JustRanAttention = 1.4, OffHoursAttention = 0.7;

    /// Its senses, each answering whether it reaches the target: smell first, as the cheaper.
    static readonly Func<Noticing, Target, bool>[] Senses = [static (n, t) => n.Smells(t), static (n, t) => n.SightReaches(t)];

    /// What a target shows each sense: the scent it gives off, how hard it is to see (stealth divides sight's reach),
    /// and whether it can be seen at all (piles and caches are found by nose or underfoot, never by eye).
    readonly record struct Target(TileId Tile, double ScentLevel, double Stealth, bool Visible = true);

    readonly World world;
    readonly Agent watcher;
    readonly double attention, sightM, nose;
    readonly WindDirection wind;
    /// Where a herd is noticed, every member is: each herd's answer worked out once.
    Dictionary<(TileId, Species), bool>? herds;

    Noticing(World world, Agent watcher)
    {
        this.world = world;
        this.watcher = watcher;
        attention = Attention(world, watcher);
        var row = SpeciesTable.Of(watcher.Species);
        double vision = Body.Vision(watcher.Body);
        sightM = vision > 0 && attention > 0 ? Sight.BudgetTiles(world, watcher.Tile, vision) * row.PerceptionFactor * attention * MetresPerTile : -1;
        nose = row.SmellFactor * attention;
        wind = WindNow(world);
    }

    /// This watcher's noticing from where it stands now.
    public static Noticing Of(World world, Agent watcher) => new(world, watcher);

    /// Whether it notices this agent's herd (the members of its species on its tile), and so the agent.
    public bool Notices(Agent target)
    {
        var herd = (target.Tile, target.Species);
        if ((herds ??= []).TryGetValue(herd, out bool noticed)) return noticed;
        return herds[herd] = Reaches(new Target(target.Tile, Scent.OfHerd(world, target.Tile, target.Species), Stealth(target.Species)));
    }

    /// Whether it would notice one unhurt animal of this kind, at its kind's weight, on that tile: whether it would know
    /// one were still there.
    public bool WouldNotice(TileId tile, Species kind) =>
        Reaches(new Target(tile, Scent.OfBody(SpeciesTable.Of(kind).WeightKg, kind), Stealth(kind)));

    /// The exposed food on a tile (Stations.ExposedFood: a pile, or food set out at a station), smelled or underfoot.
    public bool NoticesFoodAt(TileId tile) =>
        Stations.ExposedFood(world, tile) is { } food && Underfoot(tile, Unseen(tile, Scent.OfFoodIn(food)));

    /// A cache, by the scent through its walls (Scent.OfCache), or underfoot.
    public bool Notices(CacheState cache) => Underfoot(cache.Tile, Unseen(cache.Tile, Scent.OfCache(cache)));

    /// Whether its sight reaches the tile: whether it would see that something is no longer there.
    public bool Sees(TileId tile) => SightReaches(new Target(tile, 0, 1));

    /// The agents it notices, of those `of` keeps (asked first, so it can spare the senses), in id order.
    public IEnumerable<Agent> Agents(Func<Agent, bool> of)
    {
        foreach (var a in Nearby.InReach(world, watcher.Tile, AgentScanTiles()))
            if (of(a) && Notices(a)) yield return a;
    }

    /// The carcasses it notices, tile by tile.
    public IEnumerable<(TileId Tile, Carcass Carcass)> Carcasses()
    {
        double reach = Math.Max(sightM / MetresPerTile, FoodScanTiles());
        foreach (var t in Survival.Carcasses.TilesWith(world))
        {
            if (MapGen.StraightLine(t, watcher.Tile) > reach) continue;
            bool? seen = null;
            foreach (var c in world.Tiles[t].Carcasses ?? [])
                if (Smells(new Target(t, Survival.Carcasses.Scent(world, c), 1)) || (seen ??= Sees(t))) yield return (t, c);
        }
    }

    /// The tiles of exposed food it notices: piles, and food set out at stations.
    public IEnumerable<TileId> FoodTiles()
    {
        double reach = FoodScanTiles();
        foreach (var t in Items.PileTilesOf(world).Concat(Stations.FoodTiles(world)))
            if ((t == watcher.Tile || MapGen.StraightLine(t, watcher.Tile) <= reach) && NoticesFoodAt(t)) yield return t;
    }

    /// The caches it notices.
    public IEnumerable<(CacheId Id, CacheState Cache)> Caches()
    {
        double reach = FoodScanTiles();
        foreach (var (id, c) in world.Caches)
            if ((c.Tile == watcher.Tile || MapGen.StraightLine(c.Tile, watcher.Tile) <= reach) && Notices(c)) yield return (id, c);
    }

    bool Reaches(Target target)
    {
        foreach (var sense in Senses)
            if (sense(this, target)) return true;
        return false;
    }

    /// A food source underfoot is found whatever it gives off, but not asleep.
    bool Underfoot(TileId tile, Target target) => (attention > 0 && tile == watcher.Tile) || Reaches(target);

    static Target Unseen(TileId tile, double scent) => new(tile, scent, 1, Visible: false);

    bool SightReaches(Target t) =>
        t.Visible && sightM >= 0 && Sight.Sees(world, watcher.Tile, t.Tile, sightM / t.Stealth / MetresPerTile);

    bool Smells(Target t) =>
        t.ScentLevel > 0 && nose > 0
        && MapGen.StraightLine(t.Tile, watcher.Tile) * MetresPerTile <= SmellReachM(t.ScentLevel, Scent.WindFactor(wind, t.Tile, watcher.Tile));

    double SmellReachM(double scentLevel, double windFactor) => Scent.ReachTiles(scentLevel, nose, windFactor) * MetresPerTile;

    /// Downwind doubles a scent's reach (Scent.WindFactor's most).
    const double MostWindFactor = 2;

    /// How far its scan for agents must reach: the farthest it could see the least stealthy kind, or smell the
    /// strongest herd in the world downwind.
    double AgentScanTiles() =>
        Math.Max(sightM / LeastStealth / MetresPerTile, SmellReachM(StrongestHerd(world), MostWindFactor) / MetresPerTile);

    /// How far its scan for food sources must reach: the strongest a food can smell, fully spoiled, downwind.
    double FoodScanTiles() => SmellReachM(Scent.SpoilingFactor(1), MostWindFactor) / MetresPerTile;

    static double Stealth(Species s) => SpeciesTable.Of(s).StealthFactor;

    static readonly double LeastStealth = Content.Tables.Species.Values.Min(r => r.StealthFactor);

    /// The strongest herd's scent in the world, read once a minute.
    static double StrongestHerd(World world)
    {
        if (world.StrongestScentCache is { } c && c.Minute == world.Minute) return c.Level;
        var read = new HashSet<(TileId, Species)>();
        double strongest = 0;
        foreach (var a in world.Agents.Values)
            if (read.Add((a.Tile, a.Species))) strongest = Math.Max(strongest, Scent.OfHerd(world, a.Tile, a.Species));
        world.StrongestScentCache = (world.Minute, strongest);
        return strongest;
    }

    /// Which way scent carries now: the wind's heading.
    static WindDirection WindNow(World world) => Weather.At(world, world.Minute).WindDirection;

    /// A person attends while they look (Sim.Looks) and notices nothing asleep; an animal by what it is doing and the hour.
    static double Attention(World world, Agent watcher)
    {
        if (watcher.Mind is not HerdMind mind) return Sim.Looks(watcher, Sim.ActivityOf(watcher)) ? 1 : 0;
        bool fleeing = Fauna.Fleeing(mind), lyingUp = !fleeing && Fauna.LyingUp(mind);
        double a = fleeing ? FleeingAttention : lyingUp ? LyingUpAttention : 1;
        if (lyingUp && world.Minute - mind.FledMinute < Fauna.JustRanMinutes) a *= JustRanAttention;
        if (!Fauna.ActiveNow(world, watcher.Species)) a *= OffHoursAttention;
        return a;
    }
}
