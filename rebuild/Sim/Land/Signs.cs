namespace Survival;

/// Trodden: ground a herd lies on.
public enum SignKind { Body, Carcass, Pile, FirePit, Shelter, Prints, Trail, WorkedGround, Grazed, Felled, Picked, Bones, Trodden, Bedding, Grave }

/// One piece of evidence on a tile (emergent-world-design §3.2). MadeMinute is null where the location feature keeps
/// no clock of its making (pile, fire pit, shelter, bedding, body, stumps): adding one would be a new saved field.
/// For prints and desire paths it is the last passage, which is what their fading counts from.
/// Name: the carcass's animal, the shelter's or bedding's name. Level: 0-1 of used ground (worked, grazed, felled, picked).
public sealed record Sign(LocationFeature LocationFeature, SignKind Kind, long? MadeMinute, Cause? Cause)
{
    public TrackSign? Prints { get; init; }
    public TrailTier? Tier { get; init; }
    public int? Stumps { get; init; }
    public string? Name { get; init; }
    public double? Level { get; init; }
}

/// Signs are a projection over state that already exists; none is stored. Age and fading come from the location features' own clocks.
public static class Signs
{
    public const int StumpsToClearAnUncountedStand = 10;

    public static bool IsMade(SignKind kind) => kind is SignKind.Pile or SignKind.FirePit or SignKind.Shelter or SignKind.Bedding;

    public static List<Sign> At(World world, TileId tile)
    {
        var signs = new List<Sign>();
        var state = world.Tiles.GetValueOrDefault(tile);
        IReadOnlyList<TrackSign>? prints = null;
        foreach (var t in LocationFeatures.At(world, tile))
        {
            if (t.Kind == LocationFeatureKind.Pool)
            {
                signs.AddRange(OfPool(world, t));
                continue;
            }
            Sign? sign = t.Kind switch
            {
                LocationFeatureKind.Agent => null, // the living are noticed, not read as signs
                LocationFeatureKind.Body => OfBody(world.Agent(new AgentId(t.Index)).Body, t),
                // A snare's catch is learned by checking the snare.
                LocationFeatureKind.Carcass => Snares.Holding(world, tile, t.Index) == null ? Of(world, t, Carcasses.Find(world, tile, t.Index)!) : null,
                LocationFeatureKind.Pool => null,
                LocationFeatureKind.Pile => new Sign(t, SignKind.Pile, null, state!.PileCause),
                LocationFeatureKind.Fire => new Sign(t, SignKind.FirePit, null, world.Fires[new FireId(t.Index)].Cause),
                LocationFeatureKind.Shelter => new Sign(t, SignKind.Shelter, null, Shelters.At(world, tile)!.Cause) { Name = Shelters.At(world, tile)!.Name },
                LocationFeatureKind.Bedding => new Sign(t, SignKind.Bedding, null, world.Beddings[tile].Cause) { Name = Shelters.Bedding(world, t).Name },
                LocationFeatureKind.Track => OfTrack(world, t, prints ??= Tracks.Read(world, tile)),
                LocationFeatureKind.Rack => null,
                LocationFeatureKind.Cache => null,
                LocationFeatureKind.Snare => null,
                LocationFeatureKind.Trodden => new Sign(t, SignKind.Trodden, state!.Trodden!.Minute, null),
                LocationFeatureKind.Grave => GraveOf(new AgentId(t.Index), world.Graves[new AgentId(t.Index)]),
            };
            if (sign != null) signs.Add(sign);
        }
        return signs;
    }

    /// Every tile a sign may lie on: what a look over the whole map asks before it reads one.
    public static IReadOnlySet<TileId> TilesWith(World world)
    {
        var tiles = new HashSet<TileId>();
        foreach (var (t, s) in world.Tiles)
            if (MayHold(s)) tiles.Add(t);
        foreach (var f in world.Fires.Values)
            if (f.CarriedBy == null) tiles.Add(f.Tile);
        tiles.UnionWith(world.Shelters.Keys);
        tiles.UnionWith(world.Beddings.Keys);
        foreach (var g in world.Graves.Values) tiles.Add(g.Tile);
        foreach (var edge in world.Trails.Keys)
        {
            tiles.Add(edge.A);
            tiles.Add(edge.B);
        }
        foreach (var a in world.Agents.Values)
            if (!Sim.IsAlive(a)) tiles.Add(a.Tile);
        return tiles;
    }

    /// Whether a sign may lie on this one tile, fire pits aside: TilesWith's rule asked of a tile, for a look over a few
    /// tiles, which would pay more to gather the whole world's. A look finds the pits in view from World.Fires itself.
    public static bool MayLieOn(World world, TileId tile)
    {
        if (world.Tiles.TryGetValue(tile, out var s) && MayHold(s) || world.Shelters.ContainsKey(tile) || world.Beddings.ContainsKey(tile))
            return true;
        foreach (var (dx, dy) in MapGen.NeighborSteps)
            if (world.Trails.ContainsKey(new EdgeId(tile, new TileId(tile.X + dx, tile.Y + dy)))) return true;
        foreach (var g in world.Graves.Values)
            if (g.Tile == tile) return true;
        foreach (var a in Nearby.At(world, tile))
            if (!Sim.IsAlive(a)) return true;
        return false;
    }

    static bool MayHold(TileState s) => s.Tracks != null || s.Pools != null || s.Pile != null || s.Carcasses != null || s.Trodden != null;

    internal static Sign Of(World world, LocationFeature t, Carcass c) =>
        new(t, Remains.StageOf(world, t.Tile, c) == RemainsStage.Flesh ? SignKind.Carcass : SignKind.Bones, c.DiedMinute, c.Cause) { Name = c.Animal };

    public static Sign BodyOf(Agent dead) => OfBody(dead.Body, new(LocationFeatureKind.Body, dead.Tile, dead.Id.Value));

    public static Sign GraveOf(AgentId person, Grave g) => new(new(LocationFeatureKind.Grave, g.Tile, person.Value), SignKind.Grave, g.DugMinute, g.Cause);

    static Sign OfBody(BodyState body, LocationFeature t) => new(t, SignKind.Body, body.DiedMinute, body.DeathCause);

    static Sign OfTrack(World world, LocationFeature t, IReadOnlyList<TrackSign> read)
    {
        if (t.TrailDirection is Direction dir)
        {
            var to = Map.Step(t.Tile, dir);
            return new Sign(t, SignKind.Trail, world.Trails[new EdgeId(t.Tile, to)].Minute, null) { Tier = Tracks.TierOf(world, t.Tile, to) };
        }
        var prints = read.First(s => (int)s.Maker == t.Index);
        return new Sign(t, SignKind.Prints, world.Minute - prints.AgeMinutes, null) { Prints = prints };
    }

    /// Nobody is recorded for worked ground, so these signs carry no cause.
    static IEnumerable<Sign> OfPool(World world, LocationFeature t)
    {
        var id = new PoolId(t.Tile, t.Index);
        var def = Pools.Def(world, id);
        var state = Pools.StateOf(world, id);
        switch (def, state)
        {
            case (ForagePool f, ForageState s):
                double density = Pools.ForageDensity(world, id);
                if (s.HoursForaged > 0 && density < f.Density)
                    yield return new Sign(t, SignKind.WorkedGround, s.LastForagedMinute, null) { Level = 1 - density / f.Density };
                var grazed = s.Grazed.Select(g => (g.Value.Minute, Level: Pools.GrazedLevel(world, id, g.Key))).Where(g => g.Level > 0).ToList();
                if (grazed.Count > 0)
                    yield return new Sign(t, SignKind.Grazed, grazed.Max(g => g.Minute), null) { Level = grazed.Max(g => g.Level) };
                break;
            case (TreePool tp, TreeState { Felled: > 0 } trees):
                yield return new Sign(t, SignKind.Felled, null, null)
                { Stumps = trees.Felled, Level = Math.Min(1, (double)trees.Felled / (tp.Trees ?? StumpsToClearAnUncountedStand)) };
                break;
            case (StockPool p, StockState s):
                var units = Pools.UnitsNow(world, id);
                if (units.Where((u, i) => u < p.Items[i].Units).Any())
                    yield return new Sign(t, SignKind.Picked, s.LastTakenMinute.Max(), null) { Level = 1 - (double)units.Sum() / p.Items.Sum(i => i.Units) };
                break;
        }
    }
}
