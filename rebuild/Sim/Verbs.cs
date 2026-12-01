namespace Survival;

/// GLOSSARY: Refusal. Missing is what getting would help, as data a planner reads; null where nothing fetched would.
public sealed record Refusal(string Reason, Missing? Missing = null)
{
    public override string ToString() => Reason;
}

public abstract record Missing;

/// Kg is what gathering would have to make up; Count, for a discrete shortfall, the pieces short.
public sealed record MissingResource(IReadOnlyList<Resource> AnyOf, double Kg, int Count = 0) : Missing
{
    public MissingResource(Resource resource, double kg) : this([resource], kg) { }
}

public sealed record MissingTool(ToolType Tool) : Missing;

public sealed record MissingCapability(Capability AnyOf) : Missing;

public sealed record MissingGear(IReadOnlyList<string> AnyOf) : Missing
{
    public MissingGear(string kind) : this([kind]) { }
}

/// Need is the line and Have where it stands, in the unit the Lack names; both null for a state that is there or not.
public sealed record MissingState(Lack Lack, double? Need = null, double? Have = null) : Missing;

public enum Lack { Light, BurningFire, FireHeatF, FireRoomKg, PackRoomKg, FrostF, Shelter, Dry, StationRoom, MoundPit, Trees, DryMaterial }

/// A faculty at zero (GLOSSARY: Crippled), and why: what would have to mend or be put down.
public sealed record MissingFaculty(Faculty Faculty, IReadOnlyList<CrippledBy> Because) : Missing;

/// One thing a person can do now, ready to run (Sim.Step(world, Activity, Minutes)). An activity that
/// stops itself (a crossing, a butchering) gets a budget it never reaches. A refused verb is still listed, so the player sees why.
/// Trip is the one number dock and preview show; Risk the injury odds the crossing rolls. Durations, where how long
/// is the person's choice (a forage), include Minutes. Progress, on a Take back, is the piece's forecast finish and why.
/// Remedy, on a remedy's use, is what it would do (Remedies.Would). Resource and Gear: what it uses or acts on.
/// Variants: the ways to do it where there is a choice (Variant).
public sealed record Verb(string Label, Activity Activity, int Minutes, Refusal? Refused, Odds? Odds = null, TripTime? Trip = null,
    MakeOdds? Outcomes = null, Odds? Risk = null, IReadOnlyList<int>? Durations = null, StationProgress? Progress = null,
    RemedyEffect? Remedy = null, Resource? Resource = null, string? Gear = null, IReadOnlyList<Variant>? Variants = null)
{
    public bool Allowed => Refused == null;
}

/// One way to do a verb, chosen at act time: how much to move, which material, which ingredient (Make.Prefer).
/// The verb's own Activity is what is done when none is chosen.
public sealed record Variant(string Label, Activity Activity, Refusal? Refused);

/// A fact read off a location feature's effects and place, never stored (GLOSSARY: Condition). A blocking one
/// stands in front of the location feature's verbs; Clear is the verb that ends it (none exists yet).
public sealed record Condition(string Name, bool Blocking, Verb? Clear = null);

/// Conditions are outermost first. Action is the one shown (emergent-world-design §3.5): the outermost
/// blocking condition's clearing verb; otherwise the only verb; otherwise null, which is
/// Interact when there are several (open Menu) and nothing to do when there are none.
public sealed record LocationFeatureVerbs(LocationFeature LocationFeature, string Name, IReadOnlyList<Condition> Conditions, IReadOnlyList<Verb> Menu)
{
    public Verb? Action => Conditions.FirstOrDefault(c => c.Blocking && c.Clear != null)?.Clear ?? (Menu.Count == 1 ? Menu[0] : null);
    public bool Interact => Action == null && Menu.Count > 1;
}

/// What a person can do where they stand (Verbs.At). Location features leave the person out, in LocationFeatures.At's order.
/// Walk adds a careful crossing only where quick risk is worth weighing (Trip.PaceMatters). Tile is what needs
/// nothing but the place (wait, sleep, fire, drink); Pack is what can be done with what is carried.
/// Make lists every recipe, hidden none (a refused one says what it lacks), then structures (Shelters, until Make takes building over).
public sealed record Here(AgentId Who, TileId At, IReadOnlyList<LocationFeatureVerbs> LocationFeatures, IReadOnlyList<Verb> Walk, IReadOnlyList<Verb> Tile,
    IReadOnlyList<Verb> Pack, IReadOnlyList<Verb> Make)
{
    public IEnumerable<Verb> All => LocationFeatures.SelectMany(t => t.Menu).Concat(Walk).Concat(Tile).Concat(Pack).Concat(Make);
}

/// The one source of "what can I do here" (emergent-world-design §3.5), for player, NPCs, CLI, UI and
/// tests. A verb is listed when what it acts on is there; whether it can start now is its Refused.
/// Reads only.
public static class Verbs
{
    public const int WaitMinutes = 10, SleepMinutes = 8 * 60, ForageMinutes = 30, WorkMinutes = 4 * 60,
        ImproveMinutes = 10;
    public const int UntilDoneMinutes = 24 * 60;
    /// One go at a stock (harvest, salvage, examine): a press works this long, or less if it is picked clean first.
    public const int StockMinutes = 30;
    public static readonly IReadOnlyList<int> ForageDurations = [15, 30, 60];
    public static readonly IReadOnlyList<int> SleepDurations = [60, 2 * 60, 4 * 60, 6 * 60, SleepMinutes, 10 * 60];
    public const double FuelKg = 1.0;
    public const double TinderKg = 0.05, KindlingKg = 1.0;
    /// The least an Eat verb offers: a meal. Past what the stomach holds it goes on as fat (Body.Eat).
    public const double MealKcal = 500;

    public static Here At(World world, AgentId who)
    {
        var agent = world.Agent(who);
        var m = Map.Of(world);
        var pack = Items.PackOf(agent);
        var features = new List<LocationFeatureVerbs>();
        foreach (var t in LocationFeatures.At(world, agent.Tile))
            if (Seen(world, who, t))
            {
                var (name, menu) = Describe(world, who, t, pack);
                features.Add(new LocationFeatureVerbs(t, name, Conditions(world, who, t), [.. menu.Select(Ready)]));
            }

        var walk = new List<Verb>();
        foreach (var dir in Directions) walk.Add(Ready(($"Walk {Names.Of(dir)}", new Travel(who, dir), UntilDoneMinutes)));
        foreach (var dir in Directions)
            if (m.InBounds(Map.Step(agent.Tile, dir)) && Trip.PaceMatters(world, who, dir))
                walk.Add(Ready(($"Walk {Names.Of(dir)} carefully", new Travel(who, dir, Pace.Careful), UntilDoneMinutes)));

        var tile = new List<(string, Activity, int)>
        {
            ("Wait", new Wait(who), WaitMinutes),
            ("Sleep", new Sleep(who), SleepMinutes),
        };
        if (pack != null)
        {
            if (Fire.PitAt(world, agent.Tile) == null) tile.Add(("Start a fire", Light(who, pack, PitType.Open), 1));
            if (Items.Tool(pack, ToolType.Torch) != null) tile.Add(("Light a torch", new LightTorch(who), 1));
            if (Items.Have(pack, Resource.Water) > 0 || Work.CanDrinkHere(world, agent.Tile)) tile.Add(("Drink", new Drink(who), Work.DrinkMinutes));
            if (Work.WashWouldHelp(agent.Body)) tile.Add(("Wash", new Wash(who), Work.WashMinutes));
        }
        var carried = new List<(string, Activity, int)>();
        if (pack != null)
        {
            foreach (var (r, kg) in Items.Totals(pack))
                if (kg > 0 && Items.Resources[r].Category == ResourceCategory.Food)
                {
                    var eat = new Eat(who, r, Items.WouldMoveKg(pack, r, Portion(agent.Body, r, kg)));
                    carried.Add(($"Eat {Names.Of(r)}", eat, Work.EatMinutesFor(pack, eat)));
                }
            // By remedy, then by injury, the worst it acts on first: only what would help.
            foreach (var (r, kg) in Items.Totals(pack))
                if (Remedies.HasADose(pack, r))
                    foreach (var (region, i) in Remedies.Targets(agent.Body, r))
                        carried.Add(($"Put {Names.Dose(r)} on {Names.Wound(region, region.Injuries[i])}", new UseRemedy(who, r, region.Name, i), Work.DressMinutes));
            foreach (var (r, kg) in Items.Totals(pack))
                if (Remedies.HasADose(pack, r) && Remedies.Helps(agent.Body, r))
                    carried.Add(($"{(Remedies.IsDrunk(r) ? "Drink" : "Chew")} {Names.Dose(r)}", new UseRemedy(who, r), Work.DraughtMinutes));
            foreach (var (r, kg) in Items.Totals(pack))
                if (kg > 0)
                {
                    carried.Add(($"Put down {Names.Of(r)}", new PutDown(who, r, kg), 1));
                    foreach (var c in Caches.At(world, agent.Tile))
                        if (!Caches.IsBuried(world.Caches[c].Kind)) carried.Add(($"Put {Names.Of(r)} in the {Names.Of(world.Caches[c].Kind)}", new PutDown(who, r, kg, c), 1));
                    if (Items.Resources[r].Category == ResourceCategory.Food) carried.Add(($"Bury {Names.Of(r)} in the snow", new Bury(who, r, kg), 1));
                }
            // By kind: Wear and TakeOff name a kind, so two of one kind are one verb.
            foreach (var kind in pack.Gear.Where(g => Items.Def(g).Slot != null).Select(g => g.Kind).Distinct())
                carried.Add(($"Wear {Names.GearWords(kind)}", new Wear(who, kind), 1));
        }
        foreach (var kind in agent.Body.Worn.Select(g => g.Kind).Distinct()) carried.Add(($"Take off {Names.GearWords(kind)}", new TakeOff(who, kind), 1));

        var make = new List<(string, Activity, int)>();
        if (pack != null)
        {
            foreach (var r in Recipes.ByHand)
                if (r.Result.Repair is { } repair)
                {
                    // One per held kind it takes with condition to restore, and per piece already under the work.
                    var begun = (pack.Projects ?? []).Where(p => p.Recipe == r.Id).Select(p => p.Target!).ToList();
                    foreach (var kind in begun)
                        make.Add(($"Go on {Making.Doing(r)} {Names.GearWords(kind)}", new Make(who, r.Id, kind), UntilDoneMinutes));
                    foreach (var kind in Making.Held(agent, pack).Select(g => g.Kind).Distinct()
                        .Where(k => repair.Kinds.Contains(k) && !begun.Contains(k) && Making.RepairTarget(agent, pack, k) != null))
                        make.Add((Making.Label(r, kind), new Make(who, r.Id, kind), UntilDoneMinutes));
                }
                else make.Add((MakeLabel(r, Making.MinutesDone(world, agent, r) != null), new Make(who, r.Id), UntilDoneMinutes));
            foreach (var p in pack.Projects ?? [])
                make.Add((p.Target is { } kind ? $"Abandon {Making.Doing(Recipes.Get(p.Recipe))} {Names.GearWords(kind)}"
                    : $"Abandon the unfinished {Names.Lower(Recipes.Get(p.Recipe).Name)}", new Abandon(who, p.Recipe, p.Target), 1));
        }
        return new Here(who, agent.Tile, features, walk, [.. tile.Select(Ready)], [.. carried.Select(Ready)], [.. make.Select(Ready)]);

        static string MakeLabel(Recipe r, bool begun) => (r.Result.Placed, r.Requires.Contains(Requirement.Tent), begun) switch
        {
            (true, true, false) => "Pitch the tent",
            (true, true, true) => "Go on pitching the tent",
            (true, false, false) => $"Build a {Names.Lower(r.Name)}",
            (true, false, true) => $"Go on building the {Names.Lower(r.Name)}",
            (false, _, false) => $"Make {Names.Lower(r.Name)}",
            (false, _, true) => $"Go on making {Names.Lower(r.Name)}",
        };

        Verb Ready((string Label, Activity Activity, int Minutes) v)
        {
            var refused = Sim.Refusal(world, v.Activity);
            return new(v.Label, v.Activity, v.Minutes, refused, v.Activity is StartFire s ? StartOdds(world, agent, s) : null,
                v.Activity is Travel go && refused == null ? Trip.Time(world, who, go.Dir, go.Pace) : null,
                v.Activity is Make m ? Making.Odds(world, agent, Recipes.Get(m.Recipe)) : null,
                v.Activity is Travel walk && refused == null ? Trip.Risk(world, who, walk.Dir, walk.Pace) : null,
                v.Activity is Gather g && Pools.Def(world, new PoolId(agent.Tile, g.Pool)) is ForagePool ? ForageDurations : v.Activity is Sleep ? SleepDurations : null,
                v.Activity is TakeBack back ? Stations.Progress(world, who, back) : v.Activity is StopWork stop ? Stations.Progress(world, who, stop) : null,
                v.Activity is UseRemedy use ? Remedies.Would(agent.Body, use) : null,
                ResourceOf(v.Activity), GearOf(v.Activity), VariantsOf(world, agent, v.Activity));
        }
    }

    static IEnumerable<Resource> ShelterMaterials(IEnumerable<Resource> held) =>
        held.Where(r => Shelters.Materials.TryGetValue(r, out var mat) && mat.Shelter);

    static Resource? ResourceOf(Activity a) => a switch
    {
        Eat e => e.Food,
        UseRemedy u => u.Remedy,
        PutDown p => p.Resource,
        PickUp p => p.Resource,
        Bury b => b.Resource,
        ImproveShelter i => i.Material,
        AddFuel f => f.Fuel,
        _ => null,
    };

    static string? GearOf(Activity a) => a switch { Wear w => w.Gear, TakeOff t => t.Gear, _ => null };

    /// Null where there is one way.
    static IReadOnlyList<Variant>? VariantsOf(World world, Agent agent, Activity a)
    {
        var pack = Items.PackOf(agent);
        var from = a is PickUp { From: var f } ? f is CacheId c ? world.Caches[c].Contents : Items.PileAt(world, agent.Tile) : pack;
        List<(string, Activity)>? ways = a switch
        {
            Eat e => Each(PieceChoices(pack!, e.Food), c => e with { Kg = c.SumKg(), Pieces = c }),
            PutDown p => [.. Portions(pack!, p.Resource).Select(x => (x.Label, (Activity)(p with { Kg = x.Kg }))),
                .. Each(PieceChoices(pack!, p.Resource), c => p with { Kg = c.SumKg(), Pieces = c })],
            Bury b => [.. Portions(pack!, b.Resource).Select(x => (x.Label, (Activity)(b with { Kg = x.Kg }))),
                .. Each(PieceChoices(pack!, b.Resource), c => b with { Kg = c.SumKg(), Pieces = c })],
            PickUp u => [.. Portions(from!, u.Resource).Select(x => (x.Label, (Activity)(u with { Kg = x.Kg }))),
                .. Each(PieceChoices(from!, u.Resource), c => u with { Kg = c.SumKg(), Pieces = c })],
            PutOn o when pack != null && !Stations.FromNothing(o.Recipe) =>
                Each(PieceChoices(pack, Stations.InputOf(Recipes.Get(o.Recipe))), c => o with { Pieces = c }),
            ImproveShelter i => ShelterMaterials(Items.Totals(pack!).Select(x => x.Resource))
                .Select(r => ($"with {Names.Of(r)}", (Activity)(i with { Material = r }))).ToList(),
            Make m when pack != null => Making.Alternatives(pack, Recipes.Get(m.Recipe))
                .Select(r => ($"with {Names.Of(r)}", (Activity)(m with { Prefer = r }))).ToList(),
            _ => null,
        };
        return ways is { Count: > 1 } ? [.. ways.Select(w => new Variant(w.Item1, w.Item2, Sim.Refusal(world, w.Item2)))] : null;
    }

    static readonly int[] PieceCounts = [1, 2, 5, 10];
    static readonly double[] AmountShares = [0.25, 0.5];

    static IEnumerable<(string Label, double Kg)> Portions(Inventory inv, Resource r)
    {
        if (Items.IsDiscrete(r))
        {
            var pieces = inv.Pieces.GetValueOrDefault(r) ?? [];
            foreach (int n in PieceCounts.Append(pieces.Count).Where(n => n <= pieces.Count).Distinct())
                yield return (n == pieces.Count && n > 1 ? $"all {Names.Amount(r, pieces.Sum(), n)}" : Names.Amount(r, pieces.Take(n).Sum(), n), pieces.Take(n).Sum());
            yield break;
        }
        double kg = Items.Have(inv, r);
        foreach (var share in AmountShares) yield return (Names.Amount(r, kg * share, 0), kg * share);
        yield return ($"all {Names.Amount(r, kg, 0)}", kg);
    }

    const int MostPieceChoices = 8;

    /// Each piece, to choose it by (#436), when what a person can see of the pieces differs (their effects): the most
    /// affected first, and of more than MostPieceChoices, the most and the least affected. Pieces that read the same are one.
    static IEnumerable<(string Label, ChosenPieces Pieces)> PieceChoices(Inventory inv, Resource r)
    {
        if (!Items.IsDiscrete(r)) return [];
        var pieces = Items.PiecesOf(inv, r).ToList();
        if (pieces.All(p => p.Effects.Length == 0)) return [];
        var shown = pieces.OrderByDescending(p => p.Effects.Select(e => e.Severity).DefaultIfEmpty(0).Max()).ThenBy(p => p.Kg)
            .Select(p => (Label: Names.OnePiece(r, p), Pieces: new ChosenPieces([p]))).DistinctBy(x => x.Label).ToList();
        if (shown.Count < 2) return [];
        return shown.Count > MostPieceChoices ? [.. shown.Take(MostPieceChoices / 2), .. shown.TakeLast(MostPieceChoices / 2)] : shown;
    }

    static List<(string, Activity)> Each(IEnumerable<(string Label, ChosenPieces Pieces)> choices, Func<ChosenPieces, Activity> with) =>
        [.. choices.Select(x => (x.Label, with(x.Pieces)))];

    static double Portion(BodyState body, Resource food, double haveKg) =>
        Math.Min(haveKg, Math.Max(Body.CaloriesCapacityKcal(body) - body.CaloriesKcal, MealKcal) / Items.Resources[food].KcalPerKg);

    static Odds? StartOdds(World world, Agent agent, StartFire s) =>
        Items.PackOf(agent) is { } pack && Items.Tool(pack, s.Tool) != null ? Fire.StartOdds(world, agent, s.Tool, s.Tinder) : null;

    static StartFire Light(AgentId who, Inventory pack, PitType pit)
    {
        var tool = Fire.Starters.FirstOrDefault(t => Items.Tool(pack, t) != null, ToolType.HandDrill);
        var tinder = Fire.TinderToStrike(pack, TinderKg);
        return new StartFire(who, tool, tinder, TinderKg, Items.WouldMoveKg(pack, Resource.Stick, KindlingKg), pit);
    }

    static bool Seen(World world, AgentId who, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Agent or LocationFeatureKind.Body => t.Index != who.Value,
        LocationFeatureKind.Pool => Pools.Knows(world, who, new PoolId(t.Tile, t.Index)) && !Pools.LaysItsOwnFeature(Pools.Def(world, new PoolId(t.Tile, t.Index))),
        LocationFeatureKind.Carcass or LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Sign or LocationFeatureKind.Item or LocationFeatureKind.Trodden or LocationFeatureKind.Rack or LocationFeatureKind.Cache => true,
    };

    /// What a thing on a tile is called, the same whoever looks (and with no one there to look).
    public static string NameOf(World world, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Agent => Cause.Describe(world, new AgentId(t.Index)),
        LocationFeatureKind.Body => "a body",
        LocationFeatureKind.Pool => Pools.Def(world, new PoolId(t.Tile, t.Index)).Name,
        LocationFeatureKind.Carcass => Carcasses.Find(world, t.Tile, t.Index)!.Animal,
        LocationFeatureKind.Pile => "pile",
        LocationFeatureKind.Fire => $"fire ({Names.Of(Fire.Phase(world.Fires[new FireId(t.Index)]))})",
        LocationFeatureKind.Shelter => Shelters.At(world, t.Tile)!.Name,
        LocationFeatureKind.Track => t.TrailDirection is Direction dir ? $"{Names.Of(Tracks.TierOf(world, t.Tile, Map.Step(t.Tile, dir)))} {Names.Of(dir)}"
            : $"{Names.Of((Species)t.Index)} prints",
        LocationFeatureKind.Trodden => "trodden ground",
        LocationFeatureKind.Rack => "curing rack",
        LocationFeatureKind.Cache => Names.Of(world.Caches[new CacheId(t.Index)].Kind),
        LocationFeatureKind.Sign => throw new InvalidOperationException("LocationFeatures.At listed a sign, which has no ids yet"),
        LocationFeatureKind.Item => throw new InvalidOperationException("LocationFeatures.At listed an item, which has no ids yet"),
    };

    /// A herd offers a hunt (of its weakest, Fauna.PersonHunt); location features nobody can act on yet (a person, a body, prints) are listed with no verbs.
    static (string Name, List<(string Label, Activity Activity, int Minutes)> Menu) Describe(World world, AgentId who, LocationFeature t, Inventory? pack)
    {
        var have = pack != null ? Items.KgByResource(pack) : [];
        return (NameOf(world, t), t.Kind switch
        {
            LocationFeatureKind.Agent => world.Agent(new AgentId(t.Index)).Mind is HerdMind ? [("Hunt", new Hunt(who, new AgentId(t.Index)), 1)] : [],
            LocationFeatureKind.Body or LocationFeatureKind.Track or LocationFeatureKind.Trodden => [],
            LocationFeatureKind.Pool => PoolVerbs(world, who, t),
            LocationFeatureKind.Carcass => CarcassVerbs(world, who, t),
            LocationFeatureKind.Pile => [.. Items.Totals(world.Tiles[t.Tile].Pile!).Select(x => ($"Take {Names.Held(world.Tiles[t.Tile].Pile!, x.Resource)}", (Activity)new PickUp(who, x.Resource, x.Kg), 1))],
            LocationFeatureKind.Fire => FireVerbs(world, who, t, pack, have),
            LocationFeatureKind.Shelter => ShelterVerbs(world, who, t, have),
            LocationFeatureKind.Rack => StationVerbs(world, who, StationKind.Rack, world.Racks[new(t.Index)].Work, new(t.Index), pack),
            LocationFeatureKind.Cache => CacheVerbs(world, who, new CacheId(t.Index)),
            LocationFeatureKind.Sign or LocationFeatureKind.Item => throw new InvalidOperationException($"LocationFeatures.At listed a {t.Kind}, which has no ids yet"),
        });
    }

    /// Take each thing in it; repair it once torn open. Putting in is offered with what is carried.
    static List<(string, Activity, int)> CacheVerbs(World world, AgentId who, CacheId id)
    {
        var c = world.Caches[id];
        List<(string, Activity, int)> menu = [.. Items.Totals(c.Contents).Select(x => ($"Take {Names.Held(c.Contents, x.Resource)}", (Activity)new PickUp(who, x.Resource, x.Kg, id), 1))];
        if (c.TornOpen) menu.Add(("Repair it", new RepairCache(who, id), 1));
        return menu;
    }

    static int StockPressMinutes(World world, AgentId who, int pool) =>
        Work.StockMinutesLeft(world, world.Agent(who), new Gather(who, pool)) is int left and > 0 ? Math.Min(StockMinutes, left) : StockMinutes;

    static List<(string, Activity, int)> PoolVerbs(World world, AgentId who, LocationFeature t)
    {
        var def = Pools.Def(world, new PoolId(t.Tile, t.Index));
        if (def is ForagePool forage) return ForageVerbs(world, who, t, forage);
        (string, Activity, int)? verb = def switch
        {
            TreePool => ("Chop", new Gather(who, t.Index), WorkMinutes),
            StockPool s => (s.Kind switch { StockKind.Harvest => "Harvest", StockKind.Salvage => "Salvage", StockKind.Detail => "Examine" },
                new Gather(who, t.Index), StockPressMinutes(world, who, t.Index)),
            ShelterFind => null, // once found it stands as a shelter, its own location feature
            CarcassFind or PileFind => null,
            _ => throw new NotSupportedException($"No verb for a {def.GetType().Name}"),
        };
        return verb is { } v ? [v] : [];
    }

    /// A general search (worded by the ground once foraged here), one per focus that grows here, and Keep Walking.
    static List<(string, Activity, int)> ForageVerbs(World world, AgentId who, LocationFeature t, ForagePool def)
    {
        var place = (world.Agent(who).Mind as PersonMind)?.Memory.Places.GetValueOrDefault(t.Tile);
        string general = place?.Foraged == true ? $"Forage ({Pools.QualityWord(Pools.ForageDensity(world, new PoolId(t.Tile, t.Index)))})" : "Forage";
        var menu = new List<(string, Activity, int)>();
        foreach (var (focus, _) in Pools.Foci(def))
            menu.Add((focus == ForageFocus.General ? general : $"Forage for {Names.Of(focus)}", new Gather(who, t.Index, focus), ForageMinutes));
        menu.Add(("Keep walking", new WalkAbout(who), Work.WalkAboutMinutes));
        return menu;
    }

    static List<(string, Activity, int)> CarcassVerbs(World world, AgentId who, LocationFeature t)
    {
        var c = Carcasses.Find(world, t.Tile, t.Index)!;
        var modes = c.Mode is ButcherMode begun ? [begun] : Enum.GetValues<ButcherMode>();
        return [.. modes.Select(mode => ($"Butcher ({Names.Of(mode)})", (Activity)new Butcher(who, c.Id, mode), UntilDoneMinutes))];
    }

    static List<(string, Activity, int)> FireVerbs(World world, AgentId who, LocationFeature t, Inventory? pack, IReadOnlyDictionary<Resource, double> have)
    {
        var pit = world.Fires[new FireId(t.Index)];
        var menu = new List<(string, Activity, int)>();
        foreach (var (r, kg) in have)
            if (Fire.IsFuel(r)) menu.Add(($"Add {Names.Of(r)}", new AddFuel(who, r, Items.WouldMoveKg(pack!, r, FuelKg)), 1));
        if (!Fire.IsActive(pit) && pack != null) menu.Add(("Light the fire", Light(who, pack, pit.Pit), 1));
        if (pit.CharcoalKg > 0) menu.Add(("Gather charcoal", new GatherCharcoal(who), 1));
        menu.AddRange(StationVerbs(world, who, StationKind.Fire, Stations.At(world, new FireId(t.Index)), null, pack));
        return menu;
    }

    /// Put on, for each recipe the station works whose input is carried; Take, for everything finished; Take back, for each thing working.
    static List<(string, Activity, int)> StationVerbs(World world, AgentId who, StationKind kind, StationState station, RackId? rack, Inventory? pack)
    {
        var menu = new List<(string, Activity, int)>();
        foreach (var r in Stations.RecipesOf(kind))
            if (Stations.FromNothing(r)) menu.Add((r.Name, new PutOn(who, r.Id, rack), Stations.HandlingMinutes));
            else if (pack != null && Items.Have(pack, Stations.InputOf(r)) > Items.SliverKg)
                menu.Add(($"Put on {Names.Of(Stations.InputOf(r))}", new PutOn(who, r.Id, rack), Stations.HandlingMinutes));
        if (Items.HasResources(station.Ready)) menu.Add(($"Take {Items.Describe(station.Ready)}", new TakeFinished(who, rack), Stations.HandlingMinutes));
        foreach (var x in station.Working)
            menu.Add(($"Take back {Names.Amount(x.Input, x.InputKg, 1)}", new TakeBack(who, x.Input, x.InputKg, rack), Stations.HandlingMinutes));
        foreach (var o in station.Ongoing)
            menu.Add((Stations.StopLabel(o.Recipe), new StopWork(who, o.Recipe), Stations.HandlingMinutes));
        return menu;
    }

    static List<(string, Activity, int)> ShelterVerbs(World world, AgentId who, LocationFeature t, IReadOnlyDictionary<Resource, double> have)
    {
        var s = Shelters.At(world, t.Tile)!;
        var menu = new List<(string, Activity, int)>();
        var materials = ShelterMaterials(have.Keys).ToList();
        if (materials.Count > 0)
            foreach (var stat in Enum.GetValues<ShelterStat>())
                menu.Add(($"Improve {Names.Of(stat)}", new ImproveShelter(who, stat, materials[0]), ImproveMinutes));
        if (s.Tent != null) menu.Add(("Pack the tent", new PackTent(who), 1));
        return menu;
    }

    /// The access gate in force (Access.Blocker), then what a carcass's effects say of it ("40% spoiled").
    static List<Condition> Conditions(World world, AgentId who, LocationFeature t)
    {
        var conditions = new List<Condition>();
        if (Access.Blocker(world, who, t) is { Gate: not Access.Gate.None } b) conditions.Add(new Condition(ConditionName(b.Gate), Blocking: true));
        if (t.Kind == LocationFeatureKind.Carcass && Carcasses.Find(world, t.Tile, t.Index) is { } c && Carcasses.HasSoftTissue(c))
            conditions.AddRange(Names.EffectsOf(c.Effects).Select(name => new Condition(name, Blocking: false)));
        return conditions;
    }

    static string ConditionName(Access.Gate gate) => gate switch
    {
        Access.Gate.Buried => "buried",
        Access.Gate.Occupied => "occupied",
        Access.Gate.FrozenIn => "frozen in",
        Access.Gate.AcrossWater => "across water",
        _ => throw new ArgumentOutOfRangeException(nameof(gate), gate, "Not one condition"),
    };

    static readonly Direction[] Directions = [Direction.North, Direction.East, Direction.South, Direction.West];

}
