namespace Survival;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<StationKind>))]
public enum StationKind { Fire, Rack }

public enum StationDriver { Heat, Drying }

/// GLOSSARY: Transformation. Keeps the very pieces or amount put on, so taking them back returns them as they were.
public sealed class Transformation
{
    public required string Recipe { get; init; }
    public required Resource Input { get; init; }
    /// Only of Input. Its effects step each minute while it is worked, and what it makes keeps them: heat does not undo rot.
    public required Inventory Put { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public double InputKg => Items.Have(Put, Input);
    /// Times the recipe's time, set when it is put on: a frozen piece cooks slower. Null is 1.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? WorkFactor { get; init; }
    public required AgentId SetBy { get; init; }
    public double DonePct { get; set; }
}

/// GLOSSARY: Transformation, one with no input held: each full share of the work takes the tile's snow and adds its result.
public sealed class Ongoing
{
    public required string Recipe { get; init; }
    public required AgentId SetBy { get; init; }
    public double DonePct { get; set; }
}

public sealed class StationState
{
    public List<Transformation> Working { get; init; } = [];
    public List<Ongoing> Ongoing { get; init; } = [];
    public Inventory Ready { get; set; } = new();
    /// The places finished amounts hold: amounts merge in Ready, and each still takes its place. Finished pieces are counted.
    public int ReadyAmounts { get; set; }
}

/// Never wears, never removed.
public sealed class RackState
{
    public required TileId Tile { get; init; }
    public StationState Work { get; init; } = new();
}

public sealed record TransformationFinished(long Minute, TileId Tile, LocationFeature Station, AgentId SetBy, string Recipe, Resource Made, double Kg)
    : WorldEvent(Minute, Tile);

/// Why a station stopped working: the fire went out, or rain or snow began on a rack.
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<TransformationStop>))]
public enum TransformationStop { FireOut, Raining, Snowing }

/// Located by its tile: a fire and a rack both stop on one.
public sealed record TransformationStopped(long Minute, TileId Tile, IReadOnlyList<Resource> Left, TransformationStop Why)
    : WorldEvent(Minute, Tile);

public enum Slowed { FireLow, Embers, FireOut, Snowing, Raining, NoSnow, DampAir }

/// What most speeds drying past the recipe's own time.
public enum Sped { FireBeside, WarmAir, Wind }

/// FinishMinute null: not while things stay as they are. Why null: at the recipe's own time or faster, Faster saying why.
public sealed record StationProgress(long? FinishMinute, Slowed? Why, Sped? Faster = null);

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<StationStage>))]
public enum StationStage { Working, Ready }

public readonly record struct StationContent(StationStage Stage, Resource What, double Kg);

/// What a tile's stations show at a glance: whether something waits or is worked, and what.
public readonly record struct StationMark(StationStage Stage, Resource What);

/// Fires and curing racks. A fire is asked only for its temperature. Every station with work lives each world minute,
/// so a finish's minute does not depend on who watches or how the world steps.
public static class Stations
{
    /// A good fire: the smallest steady fire of the coolest wood is above it.
    public const double ReferenceTempF = 650;
    /// Embers: low but above zero, below the weakest flame.
    public const double EmberRatePct = 0.25;
    /// Drying: the reference air sits where winter's and spring's skies overlap. Each DryingSpanF above it, fire heat
    /// included, adds 1, so a steady fire doubles it there; a gale adds a little.
    public const double DryingReferenceAirF = 14, DryingSpanF = 36, GaleDryingDelta = 0.2, MaxDryingFactor = 2;
    public const int RackRoom = 4;
    public const int HandlingMinutes = 1;
    /// A hair of slack: fifteen fifteenths are not exactly 1 in floating point.
    const double DoneSlack = 1e-9;

    public const string NoFire = "no fire here", NoRack = "no such rack here", NoSnow = "there is no snow here to melt";

    /// Each is one instant act at a station: the station works on by itself, on the clock.
    internal static readonly ActivityDef[] Activities =
    [
        Tended<PutOn>("puton", p => FromSnow(p.Recipe) ? "melt" : "puton", (world, agent, o, v) =>
            Items.PackOf(agent) is { } pack && !FromSnow(o.Recipe)
                ? v with { Variants = Verbs.Ways(world, Verbs.PieceWays(pack, InputOf(Recipes.Get(o.Recipe)), c => o with { Pieces = c }), v.Minutes) }
                : v),
        Tended<TakeFinished>("takefinished", _ => "take"),
        Tended<TakeBack>("takeback", _ => "takeback", (world, agent, back, v) => v with { Progress = Progress(world, agent.Id, back) }),
        Tended<StopWork>("stopwork", _ => "stopwork", (world, agent, stop, v) => v with { Progress = Progress(world, agent.Id, stop) }),
    ];

    static ActivityDef<T> Tended<T>(string save, Func<T, string> page, Func<World, Agent, T, Verb, Verb>? offer = null) where T : Activity => new(save)
    {
        Refuse = Refusal,
        Begin = (world, a, events) => { Act(world, a, events); return default; },
        Holds = Hold.Busy,
        Page = page,
        Offer = offer,
    };

    /// A station-worked recipe's one input: up to its count of pieces, or up to InputCapKg of it, in one place.
    public static Resource InputOf(Recipe r) => r.Materials[0].AnyOf[0];

    public static double InputCapKg(Recipe r) => r.Materials[0].Kg;

    /// Takes nothing held but the tile's snow: set going, it works until its Result.CapKg waits at the station.
    public static bool FromSnow(Recipe r) => r.Materials.Count == 0;
    public static bool FromSnow(string recipe) => FromSnow(Recipes.Get(recipe));

    /// Snow enough to scoop for melting: the depth eating or washing in snow asks.
    public static bool SnowToMelt(World world, TileId tile) => SnowDepthM(world, tile) >= Survival.Work.MinSnowM;

    static double SnowDepthM(World world, TileId tile) => Ground.Within(world, tile).SnowDepthM;
    static string Lower(string recipe) => Recipes.Get(recipe).Name.ToLowerInvariant();
    public static string StopLabel(string recipe) => $"Stop: {Lower(recipe)}";

    public static string Word(StationKind kind) => kind switch { StationKind.Fire => "fire", StationKind.Rack => "rack" };

    public static string Word(LocationFeature station) => Word(KindOf(station));

    static StationKind KindOf(LocationFeature station) =>
        station.Kind == LocationFeatureKind.Fire ? StationKind.Fire : station.Kind == LocationFeatureKind.Rack ? StationKind.Rack
        : throw new ArgumentException($"{station} is not a station", nameof(station));

    public static IEnumerable<Recipe> RecipesOf(StationKind kind) => Recipes.All.Where(r => r.Station == kind);

    public static IEnumerable<Recipe> FireRecipes => RecipesOf(StationKind.Fire);

    public static StationState At(World world, FireId pit) => world.Stations.GetValueOrDefault(pit) ?? new StationState();

    public static int Room(World world, FireId pit) => Fire.Room(world.Fires[pit].Pit);

    /// Finished results take a place too: there is no queue. What a recipe with no input made waits in its own place.
    public static int Used(StationState s) => s.Working.Count + s.Ongoing.Count + s.Ready.Pieces.Sum(p => (int)Math.Ceiling(p.Value.Count / (double)PiecesToAPlace(p.Key))) + s.ReadyAmounts;

    static int PiecesToAPlace(Resource made) => PlacePieces.GetValueOrDefault(made, 1);

    static readonly Dictionary<Resource, int> PlacePieces = Recipes.All.Where(r => r.Station != null && r.Result is { Resource: not null, Count: > 1 })
        .GroupBy(r => r.Result.Resource!.Value).ToDictionary(g => g.Key, g => g.Max(r => r.Result.Count));

    static bool Empty(StationState s) => s.Working.Count == 0 && s.Ongoing.Count == 0 && !Items.HasResources(s.Ready);

    internal static RackId Build(World world, TileId tile)
    {
        var id = new RackId(world.NextRackId++);
        world.Racks[id] = new RackState { Tile = tile };
        return id;
    }

    public static IEnumerable<RackId> RacksAt(World world, TileId tile) => world.Racks.Where(kv => kv.Value.Tile == tile).Select(kv => kv.Key);

    sealed record Site(LocationFeature Feature, StationState State, int Room)
    {
        public StationKind Kind => KindOf(Feature);
        public FireId? Pit => Kind == StationKind.Fire ? new FireId(Feature.Index) : null;
    }

    static RackId? RackOf(Activity a) => a switch { PutOn p => p.Rack, TakeFinished t => t.Rack, TakeBack b => b.Rack, _ => null };

    static Site? SiteOf(World world, TileId tile, RackId? rack)
    {
        if (rack is RackId r)
            return world.Racks.TryGetValue(r, out var rs) && rs.Tile == tile ? new(new(LocationFeatureKind.Rack, tile, r.Value), rs.Work, RackRoom) : null;
        return Fire.PitAt(world, tile) is FireId id ? new(new(LocationFeatureKind.Fire, tile, id.Value), At(world, id), Room(world, id)) : null;
    }

    /// One minute of work at this rate, where 1 takes the recipe's time: whether it is done. The world's minute and the forecast both take it.
    static bool Advance(ref double donePct, double rate, Recipe r)
    {
        donePct += rate / r.Minutes;
        return donePct >= 1 - DoneSlack;
    }

    /// GLOSSARY: Forecast. A piece done this far, by the fire's own forecast of its burn; null if it goes cold first.
    /// The same for everyone. The minute now has already been worked.
    public static long? FinishMinute(World world, FireId pit, Recipe r, double donePct, double workFactor = 1)
    {
        if (r.Station != StationKind.Fire) throw new ArgumentException($"{r.Id} is not worked at a fire", nameof(r));
        long minute = world.Minute;
        foreach (var ahead in Fire.Ahead(world.Fires[pit], Fire.WindLevelAt(world, world.Fires[pit].Tile, world.Fires[pit].Pit)))
        {
            minute++;
            if (Advance(ref donePct, HeatRatePct(ahead) / workFactor, r)) return minute;
        }
        return null;
    }

    /// GLOSSARY: Forecast. On a rack under this front and shelter, beside the pit as its own forecast burns
    /// it down; null if it will not finish. The minute now has already been worked. A piece too wet to work
    /// dries first, by the item step's rule, and cures only after.
    static long? RackFinishMinute(World world, TileId tile, Recipe r, Transformation t)
    {
        double donePct = t.DonePct, workFactor = t.WorkFactor ?? 1;
        var water = Wetness.WaterOf(t.Put, t.Input);
        if (r.Station != StationKind.Rack) throw new ArgumentException($"{r.Id} is not worked on a rack", nameof(r));
        var shelter = Shelters.CoverNow(world, tile, stationary: true);
        FireState? pit = null;
        IEnumerator<FireState>? ahead = null;
        if (Fire.PitAt(world, tile) is FireId id)
        {
            pit = world.Fires[id];
            ahead = Fire.Ahead(pit, Fire.WindLevelAt(world, tile, pit.Pit)).GetEnumerator();
        }
        for (long minute = world.Minute + 1; ; minute++)
        {
            bool burning = ahead?.MoveNext() == true;
            if (burning) pit = ahead!.Current; // the last copy stays: the cold pit the real minute reads
            var here = Exposure.Standing(world, tile, Weather.Ahead(world, minute), pit, shelter);
            double rate = DryingFactor(here);
            if (!burning && rate <= 0) return null;
            // The minute's work reads the wet the last minute's step left; this minute's step then dries it.
            bool tooWet = Conditions.Blocked(water, ItemUse.StationWork);
            water = Wetness.ItemNext(water, here, 1, t.Input, t.InputKg);
            if (!tooWet && Advance(ref donePct, rate / workFactor, r)) return minute;
        }
    }

    static long? Forecast(World world, Site site, Transformation t) => site.Pit is FireId pit
        ? FinishMinute(world, pit, Recipes.Get(t.Recipe), t.DonePct, t.WorkFactor ?? 1)
        : RackFinishMinute(world, site.Feature.Tile, Recipes.Get(t.Recipe), t);

    public static long? Forecast(World world, FireId pit, Transformation t) => FinishMinute(world, pit, Recipes.Get(t.Recipe), t.DonePct, t.WorkFactor ?? 1);

    public static long? Forecast(World world, FireId pit, Ongoing o)
    {
        var r = Recipes.Get(o.Recipe);
        return Items.Have(At(world, pit).Ready, r.Result.Resource!.Value) >= r.Result.CapKg - DoneSlack || !SnowToMelt(world, world.Fires[pit].Tile)
            ? null : FinishMinute(world, pit, r, o.DonePct);
    }

    public static Slowed? SlowedBy(FireState fire) =>
        fire.HasEmbers ? Slowed.Embers : !Fire.IsActive(fire) ? Slowed.FireOut : HeatRatePct(fire) < 1 ? Slowed.FireLow : null;

    /// Work going on at the fire here: when it will be done.
    public static StationProgress? Progress(World world, AgentId who, StopWork a)
    {
        if (Fire.PitAt(world, world.Agent(who).Tile) is not FireId pit || At(world, pit).Ongoing.FirstOrDefault(o => o.Recipe == a.Recipe) is not { } o) return null;
        return new(Forecast(world, pit, o), SnowToMelt(world, world.Fires[pit].Tile) ? SlowedBy(world.Fires[pit]) : Slowed.NoSnow);
    }

    public static StationProgress? Progress(World world, AgentId who, TakeBack a)
    {
        if (SiteOf(world, world.Agent(who).Tile, a.Rack) is not { } site || Piece(site.State, a) is not { } t) return null;
        if (site.Pit is FireId pit) return new(Forecast(world, site, t), SlowedBy(world.Fires[pit]));
        var tile = site.Feature.Tile;
        var now = Exposure.Standing(world, tile, world.Minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true));
        return new(Forecast(world, site, t), SlowedBy(now), SpedBy(now));
    }

    public static Slowed? SlowedBy(StandingExposure e) => e.Falling switch
    {
        Precipitation.None => RackAirFactor(e) < DampAirBelowFactor && DryingFactor(e) < 1 ? Slowed.DampAir : null,
        Precipitation.Rain => Slowed.Raining,
        Precipitation.Snow or Precipitation.Blizzard => Slowed.Snowing,
        _ => throw new ArgumentOutOfRangeException(nameof(e), e.Falling, "no words for it"),
    };

    public static Sped? SpedBy(StandingExposure e)
    {
        if (DryingFactor(e) <= 1) return null;
        var (air, fire, wind) = DryingDeltas(e);
        return fire >= air && fire >= wind ? Sped.FireBeside : air >= wind ? Sped.WarmAir : Sped.Wind;
    }

    /// 1 is the recipe's stated time: a still day of ordinary air, at or below the reference warmth. Rain or snow on it stops it.
    public static double DryingFactor(StandingExposure e)
    {
        if (e.Falling != Precipitation.None) return 0;
        var (air, fire, wind) = DryingDeltas(e);
        return Math.Min(MaxDryingFactor, RackAirFactor(e) + air + wind + fire);
    }

    /// A recipe's hours already run through ordinary nights, so only air damper than they average slows it.
    const double DayAndNightDryingFactor = 0.5, DampAirBelowFactor = 0.8;

    static double RackAirFactor(StandingExposure e) => Math.Min(1, e.AirDryingFactor / DayAndNightDryingFactor);

    static (double Air, double Fire, double Wind) DryingDeltas(StandingExposure e)
    {
        double air = WarmDelta(e.AirF + e.SunF), damp = RackAirFactor(e);
        return (air * damp, WarmDelta(e.AirF + e.SunF + e.FireHeatF) - air, e.WindLevel * GaleDryingDelta * damp);
    }

    static double WarmDelta(double airF) => Math.Max(0, airF - DryingReferenceAirF) / DryingSpanF;

    public static StationMark? MarkAt(World world, TileId tile) =>
        Mark(Fire.PitAt(world, tile) is FireId pit && world.Stations.GetValueOrDefault(pit) is { } fire
            ? RackContentsAt(world, tile).Concat(Contents(fire)) : RackContentsAt(world, tile));

    public static IEnumerable<StationContent> RackContentsAt(World world, TileId tile) =>
        RacksAt(world, tile).SelectMany(id => Contents(world.Racks[id].Work));

    /// Ready before working; then anything before water, which melting snow leaves most nights; then the heaviest.
    public static StationMark? Mark(IEnumerable<StationContent> contents) =>
        contents.GroupBy(c => (c.Stage, c.What)).Select(g => new StationContent(g.Key.Stage, g.Key.What, g.Sum(c => c.Kg)))
            .OrderByDescending(c => c.Stage).ThenBy(c => c.What == Resource.Water).ThenByDescending(c => c.Kg).ThenBy(c => c.What)
            .Select(c => (StationMark?)new StationMark(c.Stage, c.What)).FirstOrDefault();

    /// Snow melting, an Ongoing, holds nothing until it is water.
    public static IEnumerable<StationContent> Contents(StationState s) =>
        s.Ready.Amounts.Keys.Concat(s.Ready.Pieces.Keys).Order()
            .Select(r => new StationContent(StationStage.Ready, r, Items.Have(s.Ready, r)))
            .Where(c => c.Kg > 0)
            .Concat(s.Working.GroupBy(t => t.Input).OrderBy(g => g.Key).Select(g => new StationContent(StationStage.Working, g.Key, g.Sum(t => t.InputKg))));

    public static double HeatRatePct(FireState fire)
    {
        if (fire.HasEmbers) return EmberRatePct;
        if (!Fire.IsActive(fire)) return 0;
        return Math.Min(1, Fire.TemperatureF(fire) / ReferenceTempF);
    }

    public static Refusal? Refusal(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        if (Items.PackOf(agent) is not Inventory pack) return new("carries nothing to put on or take");
        if (activity is PutOn && Crippled.Refusal(world, agent, Faculty.Dexterity) is { } crippled) return crippled;
        var rack = RackOf(activity);
        if (SiteOf(world, agent.Tile, rack) is not { } site)
            return rack == null ? new(NoFire, new MissingState(Lack.BurningFire)) : new(NoRack);
        if (Conditions.Refusal(world, activity.Who, site.Feature) is { } barred) return barred;
        var s = site.State;
        string word = Word(site.Kind);
        switch (activity)
        {
            case PutOn a:
                {
                    var r = Recipes.Get(a.Recipe);
                    if (r.Station != site.Kind) throw new ArgumentException($"{a.Recipe} is not worked at a {word}", nameof(activity));
                    if (FromSnow(r) && !SnowToMelt(world, agent.Tile))
                        return new(NoSnow, new MissingState(Lack.SnowM, Survival.Work.MinSnowM, SnowDepthM(world, agent.Tile)));
                    if (!FromSnow(r) && InputOf(r) is var input
                        && (Items.IsDiscrete(input) ? Items.Count(pack, input) == 0 : Items.Have(pack, input) <= Items.SliverKg))
                        return new($"no {Names.Of(input)} to put on", Items.IsDiscrete(input)
                            ? new MissingResource([input], Items.Resources[input].MinPieceKg, 1) : new MissingResource([input], InputCapKg(r), 0));
                    if (!FromSnow(r) && !Items.Holds(pack, InputOf(r), a.Pieces)) return new($"that {Names.PieceWord(InputOf(r))} is no longer in your pack");
                    if (Used(s) >= site.Room)
                        return new($"the {word} has room for {site.Room}, and all of it is taken", new MissingState(Lack.StationRoom, site.Room + 1, Used(s)));
                    if (s.Ongoing.Any(o => o.Recipe == a.Recipe)) return new($"the {word} is already set to {Lower(a.Recipe)}");
                    return null;
                }
            case TakeFinished:
                if (!Items.HasResources(s.Ready)) return new($"nothing at the {word} is done");
                return Items.KgByResource(s.Ready).Keys.All(Items.InContainers) && Items.WaterIsFull(pack) ? Survival.Work.WaterFull(pack) : null;
            case TakeBack a:
                return Piece(s, a) != null ? null : new("nothing there to take back");
            case StopWork a:
                return s.Ongoing.Any(o => o.Recipe == a.Recipe) ? null : new($"the fire is not set to {Lower(a.Recipe)}");
            default:
                throw new NotSupportedException($"{activity.GetType().Name} is not a station activity");
        }
    }

    internal static void Act(World world, Activity activity, List<WorldEvent> events)
    {
        if (Refusal(world, activity) is { } refused) throw new InvalidOperationException($"Stations.Act on a refused activity: {refused}");
        var agent = world.Agent(activity.Who);
        var pack = Items.Pack(world, activity.Who);
        var site = SiteOf(world, agent.Tile, RackOf(activity))!;
        var s = site.State;
        if (site.Pit is FireId id && !world.Stations.ContainsKey(id)) world.Stations[id] = s;
        switch (activity)
        {
            case PutOn a when FromSnow(a.Recipe):
                s.Ongoing.Add(new Ongoing { Recipe = a.Recipe, SetBy = agent.Id });
                break;
            case PutOn a:
                {
                    var r = Recipes.Get(a.Recipe);
                    var put = TakeInput(pack, r, a.Pieces);
                    s.Working.Add(new Transformation
                    {
                        Recipe = a.Recipe,
                        Input = InputOf(r),
                        Put = put,
                        WorkFactor = WorkFactorOf(r, Items.MixedEffects(put, InputOf(r))),
                        SetBy = agent.Id
                    });
                    break;
                }
            case TakeFinished:
                {
                    var taken = s.Ready;
                    s.Ready = new Inventory();
                    s.ReadyAmounts = 0;
                    // Water the containers can't take stays at the fire; melted snow takes none of its places.
                    double water = Math.Min(Items.Have(taken, Resource.Water), Math.Max(0, Items.WaterRoomKg(pack)));
                    Items.Move(taken, s.Ready, Resource.Water, Items.Have(taken, Resource.Water) - water);
                    Items.ReceiveAndTell(world, agent, taken, events);
                    break;
                }
            case TakeBack a:
                {
                    var t = Piece(s, a)!;
                    s.Working.Remove(t);
                    Items.Receive(world, agent, t.Put, events);
                    break;
                }
            case StopWork a:
                s.Ongoing.RemoveAll(o => o.Recipe == a.Recipe);
                break;
        }
        if (site.Pit is FireId emptied && Empty(s)) world.Stations.Remove(emptied);
    }


    /// What a PutOn takes out of the pack: the chosen piece, else pieces up to the recipe's count, else an amount up to its cap.
    static Inventory TakeInput(Inventory pack, Recipe r, ChosenPieces? chosen)
    {
        var input = InputOf(r);
        var taken = new Inventory();
        if (chosen is { } c) Items.Move(pack, taken, input, c.Pieces[0].Kg, chosen: new([c.Pieces[0]]));
        else if (Items.IsDiscrete(input)) Items.MovePieces(pack, taken, input, r.Materials[0].Count);
        else Items.Move(pack, taken, input, InputCapKg(r));
        return taken;
    }

    /// How much the piece this PutOn would take slows the recipe, before it is on; 1 for the recipe's own time.
    public static double WorkFactorIfPut(Inventory pack, Recipe r, ChosenPieces? chosen = null) =>
        WorkFactorOf(r, Items.MixedEffects(TakeInput(Items.CopyResources(pack), r, chosen), InputOf(r))) ?? 1;

    /// A frozen piece cooks slower by how frozen it is when put on: the fire thaws it first. Null for the recipe's own time.
    static double? WorkFactorOf(Recipe r, HeldEffect[] effects) =>
        r.Driver == StationDriver.Heat && Effects.Severity(effects, EffectKind.Frozen) is > 0 and var frozen
            ? ItemEffects.FrozenSlowing(ItemEffects.Freezing.CookFactor, frozen) : null;

    static Transformation? Piece(StationState s, TakeBack a) => s.Working.FirstOrDefault(t => t.Input == a.Input && t.InputKg == a.Kg);

    static IEnumerable<(LocationFeature Feature, StationState State)> On(World world, TileId tile)
    {
        foreach (var (id, s) in world.Stations)
            if (world.Fires[id].Tile == tile) yield return (new(LocationFeatureKind.Fire, tile, id.Value), s);
        foreach (var (id, rack) in world.Racks)
            if (rack.Tile == tile && !Empty(rack.Work)) yield return (new(LocationFeatureKind.Rack, tile, id.Value), rack.Work);
    }

    /// Water waiting at the stations here that this person may take: drunk from where it stands, with no container.
    public static double WaterHereKg(World world, Agent agent) => WithWater(world, agent).Sum(x => Items.Have(x.State.Ready, Resource.Water));

    public static double LiquidWaterHereKg(World world, Agent agent) => WithWater(world, agent).Sum(x => ItemEffects.LiquidWaterKg(x.State.Ready));

    static IEnumerable<(LocationFeature Feature, StationState State)> WithWater(World world, Agent agent) =>
        On(world, agent.Tile).Where(x => Items.Have(x.State.Ready, Resource.Water) > 0 && Conditions.Refusal(world, agent.Id, x.Feature) == null);

    internal static double DrinkWater(World world, Agent agent, double kg)
    {
        double drunk = 0;
        foreach (var (feature, s) in WithWater(world, agent).OrderBy(x => ItemEffects.FrozenKg(x.State.Ready, Resource.Water)).ToList())
        {
            drunk += ItemEffects.TakeWater(s.Ready, Math.Min(kg - drunk, Items.Have(s.Ready, Resource.Water))).Kg;
            if (feature.Kind == LocationFeatureKind.Fire && Empty(s)) world.Stations.Remove(new FireId(feature.Index));
        }
        return drunk;
    }

    /// GLOSSARY: Exposed. The tile's pile and what sits at its stations, an input as itself. Only read: it may be the pile.
    public static Inventory? ExposedFood(World world, TileId tile)
    {
        var pile = world.Tiles.GetValueOrDefault(tile)?.Pile;
        if (world.Stations.Count == 0 && world.Racks.Count == 0) return pile;
        Inventory? all = null;
        foreach (var (_, s) in On(world, tile))
        {
            if (all == null)
            {
                all = new Inventory();
                if (pile != null) Items.AddAll(all, pile);
            }
            foreach (var t in s.Working) Items.AddAll(all, t.Put);
            Items.AddAll(all, s.Ready);
        }
        return all ?? pile;
    }

    /// Tiles whose stations hold anything, past those Items.PileTilesOf gives.
    public static IEnumerable<TileId> FoodTiles(World world)
    {
        var seen = new HashSet<TileId>();
        foreach (var (id, _) in world.Stations)
            if (world.Fires[id].Tile is var t && world.Tiles.GetValueOrDefault(t)?.Pile == null && seen.Add(t)) yield return t;
        foreach (var rack in world.Racks.Values)
            if (!Empty(rack.Work) && world.Tiles.GetValueOrDefault(rack.Tile)?.Pile == null && seen.Add(rack.Tile)) yield return rack.Tile;
    }

    /// The station an animal reaches its food at, for its access check: the first on the tile holding any of it.
    public static LocationFeature? FeatureWith(World world, TileId tile, IReadOnlyList<Resource> food)
    {
        foreach (var (feature, s) in On(world, tile))
            if (s.Working.Exists(t => food.Contains(t.Input)) || food.Any(r => Items.Have(s.Ready, r) > 0)) return feature;
        return null;
    }

    /// What an animal bites once the pile is gone, torn as a pile's is: a piece being worked keeps working, smaller;
    /// a finished amount eaten away frees its places.
    internal static List<(StationKind At, double Kg)> Eat(World world, TileId tile, Resource r, double kg)
    {
        var took = new List<(StationKind, double)>();
        foreach (var (feature, s) in On(world, tile).ToList())
        {
            if (kg <= Items.SliverKg) break;
            double moved = Items.Bite(s.Ready, new Inventory(), r, kg);
            if (!Items.IsDiscrete(r) && moved > 0 && !HoldsAnAmount(s)) s.ReadyAmounts = 0;
            for (int i = 0; i < s.Working.Count && kg - moved > Items.SliverKg; i++)
            {
                var t = s.Working[i];
                if (t.Input != r) continue;
                moved += Items.Bite(t.Put, new Inventory(), r, kg - moved);
                if (!Items.HasResources(t.Put)) s.Working.RemoveAt(i--);
            }
            if (moved <= 0) continue;
            took.Add((KindOf(feature), moved));
            kg -= moved;
            if (feature.Kind == LocationFeatureKind.Fire && Empty(s)) world.Stations.Remove(new FireId(feature.Index));
        }
        return took;
    }

    /// A finished amount made from an input; a melt's water holds no place.
    static bool HoldsAnAmount(StationState s) =>
        Items.Totals(s.Ready).Any(x => !Items.IsDiscrete(x.Resource) && Recipes.All.Any(rc => !FromSnow(rc) && rc.Result.Resource == x.Resource));

    /// Runs after the fires' minute. wentOut: the pits that lost their heat in it. Cooking pays the setter, if alive.
    internal static void Minute(World world, IReadOnlySet<FireId> wentOut, List<WorldEvent> events)
    {
        foreach (var (id, s) in world.Stations)
        {
            if (s.Working.Count == 0 && s.Ongoing.Count == 0) continue;
            var fire = world.Fires[id];
            double rate = HeatRatePct(fire);
            if (rate <= 0)
            {
                if (wentOut.Contains(id) && s.Working.Count > 0) events.Add(new TransformationStopped(world.Minute, fire.Tile, [.. s.Working.Select(t => t.Input)], TransformationStop.FireOut));
                continue;
            }
            Work(world, s, new LocationFeature(LocationFeatureKind.Fire, fire.Tile, id.Value), rate, events);
        }
        foreach (var (id, rack) in world.Racks)
        {
            if (rack.Work.Working.Count == 0) continue;
            var now = RackExposure(world, rack.Tile);
            double rate = DryingFactor(now);
            if (rate <= 0 && SlowedBy(now) is { } falling && DryingFactor(RackExposure(world, rack.Tile, world.Minute - 1)) > 0)
                events.Add(new TransformationStopped(world.Minute, rack.Tile, [.. rack.Work.Working.Select(t => t.Input)],
                    falling == Slowed.Raining ? TransformationStop.Raining : TransformationStop.Snowing));
            Work(world, rack.Work, new LocationFeature(LocationFeatureKind.Rack, rack.Tile, id.Value), rate, events);
        }
    }

    static StandingExposure RackExposure(World world, TileId tile) => RackExposure(world, tile, world.Minute);

    static StandingExposure RackExposure(World world, TileId tile, long minute) =>
        Exposure.Standing(world, tile, minute, Fire.CurrentPitAt(world, tile), Shelters.CoverNow(world, tile, stationary: true));

    static IEnumerable<Piece> Parts(Inventory put, Resource r) =>
        Items.IsDiscrete(r) ? Items.PiecesOf(put, r) : [new(Items.Have(put, r), Items.AmountEffectsOf(put, r))];

    static void Work(World world, StationState s, LocationFeature at, double rate, List<WorldEvent> events)
    {
        foreach (var t in s.Working.ToList())
        {
            var r = Recipes.Get(t.Recipe);
            // A hide too wet to work dries where it is before it cures.
            if (Conditions.Blocked(Wetness.WaterOf(t.Put, t.Input), ItemUse.StationWork)) continue;
            double done = t.DonePct;
            bool finished = Advance(ref done, rate / (t.WorkFactor ?? 1), r);
            t.DonePct = done;
            if (!finished) continue;
            s.Working.Remove(t);
            var made = r.Result.Resource!.Value;
            double kg = t.InputKg * r.Result.SharePct;
            foreach (var (pieceKg, effects) in Parts(t.Put, t.Input))
                Items.AddUnit(s.Ready, made, pieceKg * r.Result.SharePct, ItemEffects.MadeFrom(effects, made, heated: r.Driver == StationDriver.Heat));
            if (!Items.IsDiscrete(made)) s.ReadyAmounts++;
            events.Add(new TransformationFinished(world.Minute, at.Tile, at, t.SetBy, t.Recipe, made, kg));
            bool cooked = r.Driver == StationDriver.Heat && Items.Resources[made].Category == ResourceCategory.Food;
            if (cooked && world.Agents.TryGetValue(t.SetBy, out var setter) && Sim.IsAlive(setter))
                Skills.Award(world, setter, Skill.Cooking, kg * Skills.CookXpPerKg, events);
        }
        foreach (var o in s.Ongoing)
        {
            var r = Recipes.Get(o.Recipe);
            var made = r.Result.Resource!.Value;
            if (Items.Have(s.Ready, made) >= r.Result.CapKg - DoneSlack) continue; // stopped while its cap waits
            if (!SnowToMelt(world, at.Tile)) continue;
            o.DonePct += rate / r.Minutes;
            if (o.DonePct < 1 - DoneSlack) continue;
            o.DonePct = Math.Max(0, o.DonePct - 1);
            Ground.TakeSnow(world, at.Tile, r.Result.Kg);
            Items.Add(s.Ready, made, r.Result.Kg);
            events.Add(new TransformationFinished(world.Minute, at.Tile, at, o.SetBy, o.Recipe, made, r.Result.Kg));
        }
    }
}
