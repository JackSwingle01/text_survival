namespace Survival;

/// The one source of "what can I do here" for everyone, as emergent-world-design §3.5 lays down; reads only. A verb is listed when
/// what it acts on is there; whether it can start now is its Refused.
public static class Verbs
{
    public const int WaitMinutes = 10, SleepMinutes = 8 * 60, ForageMinutes = 30, WorkMinutes = 4 * 60,
        ImproveMinutes = 10;
    public const int UntilDoneMinutes = 24 * 60;
    /// One go at a stock: a press works this long, or less if it runs out first.
    public const int StockMinutes = 30;
    public static readonly IReadOnlyList<int> ForageDurations = [15, 30, 60];
    public static readonly IReadOnlyList<int> SleepDurations = [60, 2 * 60, 4 * 60, 6 * 60, SleepMinutes, 10 * 60];
    public const double FuelKg = 1.0;
    public const double TinderKg = 0.05, KindlingKg = 1.0;
    /// The least an Eat verb offers: a meal. Past what the stomach holds it goes on as fat.
    public const double MealKcal = 500;

    public static Here At(World world, AgentId who)
    {
        var agent = world.Agent(who);
        var pack = Items.PackOf(agent);
        return new Here(who, agent.Tile, Features, Walk, Tile, Carried, Made, () => new Offers(FightMoves(world, who)));

        IReadOnlyList<LocationFeatureVerbs> Features()
        {
            var features = new List<LocationFeatureVerbs>();
            foreach (var t in LocationFeatures.At(world, agent.Tile))
                if (Seen(world, who, t))
                    features.Add(new LocationFeatureVerbs(t, () => NameOf(world, t),
                        // Buried is cleared by digging out, Frozen in by breaking it free.
                        () => [.. Conditions.Of(world, who, t).Select(c => c.Kind switch
                        {
                            ConditionKind.Buried => c with { Clear = Ready(("Dig it out", new DigOut(who), Work.DigMinutes(world, t.Tile))) },
                            ConditionKind.FrozenIn => c with { Clear = Ready(("Break it free", new BreakFree(who, t.Index), Work.BreakFreeMinutes(world, t.Tile, t.Index))) },
                            _ => c,
                        })],
                        () => new Offers(world, agent, Describe(world, agent, t, pack))));
            return features;
        }

        Offers Walk() => new(world, agent, [.. Directions.Select(dir => ($"Walk {Names.Of(dir)}", (Activity)new Travel(who, dir), UntilDoneMinutes))]);

        Offers Tile()
        {
            var tile = new List<(string, Activity, int)>
            {
                ("Wait", new Wait(who), WaitMinutes),
                ("Sleep", new Sleep(who), SleepMinutes),
            };
            // Every agent lies down to rest but the player, who is offered Sleep and Wait instead.
            if (who != AgentId.Player) tile.Add(("Rest", new Rest(who), WaitMinutes));
            if (pack != null)
            {
                if (Fire.PitAt(world, agent.Tile) == null) tile.Add(("Start a fire", Light(world, who, pack, PitType.Open), 1));
                if (Items.Tool(pack, ToolType.Torch) != null) tile.Add(("Light a torch", new LightTorch(who), 1));
            }
            if (Feeding.WaterHere(world, agent)) tile.Add(("Drink", new Drink(who), Work.DrinkMinutesFor(world, agent, new Drink(who))));
            if (pack != null && Work.WashWouldHelp(agent.Body)) tile.Add(("Wash", new Wash(who), Work.WashMinutes));
            if (SmallGame.GroundAt(world, agent.Tile) != null) tile.Add(("Hunt small game", new HuntSmallGame(who), ForageMinutes));
            return new(world, agent, tile);
        }

        Offers Carried()
        {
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
                        carried.Add(($"{(Remedies.IsDrunk(r) ? "Drink" : "Chew")} {Names.Dose(r)}", new UseRemedy(who, r), Work.DraughtMinutesFor(pack, r)));
                foreach (var (r, kg) in Items.Totals(pack))
                    if (kg > 0)
                    {
                        carried.Add(($"Put down {Names.Of(r)}", new PutDown(who, r, kg), 1));
                        if (r == Resource.Water) carried.Add(($"Pour out {Names.Of(r)}", new PourOut(who, kg), 1));
                        foreach (var c in Caches.At(world, agent.Tile))
                            if (!Caches.IsBuried(world.Caches[c].Kind)) carried.Add(($"Put {Names.Of(r)} in the {Names.Of(world.Caches[c].Kind)}", new PutDown(who, r, kg, c), 1));
                        if (Items.Resources[r].Category == ResourceCategory.Food) carried.Add(($"Bury {Names.Of(r)} in the snow", new Bury(who, r, kg), 1));
                    }
                // By kind: Wear, TakeOff and PutDownGear name a kind, so two of one kind are one verb.
                foreach (var kind in pack.Gear.Where(g => Items.Def(g).Slot != null).Select(g => g.Kind).Distinct())
                    carried.Add(($"Wear {Names.GearWords(kind)}", new Wear(who, kind), 1));
                foreach (var kind in pack.Gear.Where(g => Items.Def(g).Snare != null).Select(g => g.Kind).Distinct())
                    carried.Add(($"Set {Names.A(Names.GearWords(kind))}", new SetSnare(who, kind), Snares.SetMinutes));
                foreach (var kind in pack.Gear.Select(g => g.Kind).Distinct())
                {
                    carried.Add(($"Put down {Names.GearWords(kind)}", new PutDownGear(who, kind), 1));
                    foreach (var c in Caches.At(world, agent.Tile))
                        if (!Caches.IsBuried(world.Caches[c].Kind)) carried.Add(($"Put {Names.GearWords(kind)} in the {Names.Of(world.Caches[c].Kind)}", new PutDownGear(who, kind, c), 1));
                }
            }
            foreach (var kind in agent.Body.Worn.Select(g => g.Kind).Distinct()) carried.Add(($"Take off {Names.GearWords(kind)}", new TakeOff(who, kind), 1));
            return new(world, agent, carried);
        }

        Offers Made()
        {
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
            return new(world, agent, make);
        }

        static string MakeLabel(Recipe r, bool begun) => r.Result.Camp ? (begun ? "Go on making camp" : "Make camp") : (r.Result.Placed, r.Requires.Contains(Requirement.Tent), begun) switch
        {
            (true, true, false) => "Pitch the tent",
            (true, true, true) => "Go on pitching the tent",
            (true, false, false) => $"Build a {Names.Lower(r.Name)}",
            (true, false, true) => $"Go on building the {Names.Lower(r.Name)}",
            (false, _, false) => $"Make {Names.Lower(r.Name)}",
            (false, _, true) => $"Go on making {Names.Lower(r.Name)}",
        };

        Verb Ready((string Label, Activity Activity, int Minutes) v) =>
            Activities.Of(v.Activity).Offers(world, agent, new Verb(v.Label, v.Activity, v.Minutes, Sim.Refusal(world, v.Activity)));
    }

    static List<Verb> FightMoves(World world, AgentId who)
    {
        if (Combat.EncounterOf(world, who) is not Encounter enc) return [];
        var me = Combat.UnitOf(enc, who);
        return [.. Combat.Moves(world, enc, me).Select(m =>
        {
            var fight = new Fight(who, m.Action, m.Target);
            string label = m.Action == CombatAction.Turn ? $"Face {Names.Of(world.Agent(enc.Units[m.Target!.Value].Agent).Species)}" : Names.Title(m.Action);
            IReadOnlyList<Variant>? cells = m.Action == CombatAction.Move
                ? [.. Combat.MoveCells(world, enc, me, m.ReachM).Select(c => fight with { To = c })
                    .Select(f => new Variant($"to {f.To!.Value.X},{f.To.Value.Y}", f, Sim.Refusal(world, f), 1))]
                : null;
            return Activities.Of(fight).Offers(world, world.Agent(who), new Verb(label, fight, 1, Sim.Refusal(world, fight), Variants: cells, Seconds: Combat.RoundSeconds));
        })];
    }

    internal static IReadOnlyList<Variant>? Ways(World world, IEnumerable<(string Label, Activity Activity)> ways, int minutes, Func<Activity, int>? minutesOf = null)
    {
        var list = ways.ToList();
        return list.Count > 1 ? [.. list.Select(w => new Variant(w.Label, w.Activity, Sim.Refusal(world, w.Activity), minutesOf?.Invoke(w.Activity) ?? minutes))] : null;
    }

    internal static List<(string, Activity)> AmountWays(Inventory inv, Resource r, Func<double, Activity> kg, Func<ChosenPieces, Activity> pieces) =>
        [.. Portions(inv, r).Select(x => (x.Label, kg(x.Kg))), .. PieceWays(inv, r, pieces)];

    internal static IEnumerable<Resource> ShelterMaterials(IEnumerable<Resource> held) =>
        held.Where(r => Shelters.Materials.TryGetValue(r, out var mat) && mat.Shelter);

    internal static List<(string, Activity)> PieceWays(Inventory inv, Resource r, Func<ChosenPieces, Activity> with) =>
        [.. PieceChoices(inv, r).Select(x => (x.Label, with(x.Pieces)))];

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

    /// Each piece to choose by where their effects differ: most affected first, of many the extremes; alike ones are one.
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

    static double Portion(BodyState body, Resource food, double haveKg) =>
        Math.Min(haveKg, Math.Max(Body.CaloriesCapacityKcal(body) - body.CaloriesKcal, MealKcal) / Items.Resources[food].KcalPerKg);

    static StartFire Light(World world, AgentId who, Inventory pack, PitType pit)
    {
        var tool = Fire.BestStarter(world, world.Agent(who), pack, pack.Gear) is { } starter ? Items.Def(starter).Tool!.Value : ToolType.HandDrill;
        var tinder = Fire.TinderToStrike(pack);
        return new StartFire(who, tool, tinder, Fire.StrikePiece(pack, tinder)?.Kg ?? TinderKg, Items.WouldMoveKg(pack, Resource.Stick, KindlingKg), pit);
    }

    static bool Seen(World world, AgentId who, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Agent or LocationFeatureKind.Body => t.Index != who.Value,
        LocationFeatureKind.Pool => Pools.Knows(world, who, new PoolId(t.Tile, t.Index)) && !Pools.LaysItsOwnFeature(Pools.Def(world, new PoolId(t.Tile, t.Index))),
        LocationFeatureKind.Carcass => Snares.Holding(world, t.Tile, t.Index) == null,
        LocationFeatureKind.Snare => true,
        LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Shelter or LocationFeatureKind.Rack or LocationFeatureKind.Cache or LocationFeatureKind.Bedding => true,
        LocationFeatureKind.Track or LocationFeatureKind.Trodden or LocationFeatureKind.Grave => world.Agent(who).Mind.Memory is Memory p
            && p.Places.GetValueOrDefault(t.Tile)?.Signs?.Any(s => s.LocationFeature == t) == true,
    };

    /// What a thing on a tile is called, the same whoever looks or whether anyone does.
    public static string NameOf(World world, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Agent => Cause.Describe(world, new AgentId(t.Index)),
        LocationFeatureKind.Body => "a body",
        LocationFeatureKind.Pool => Pools.NameOf(world, new PoolId(t.Tile, t.Index)),
        LocationFeatureKind.Carcass => Carcasses.Find(world, t.Tile, t.Index)!.Animal,
        LocationFeatureKind.Pile => "pile",
        LocationFeatureKind.Fire => $"fire ({Names.Of(Fire.Phase(world.Fires[new FireId(t.Index)]))})",
        LocationFeatureKind.Shelter => Shelters.At(world, t.Tile)!.Name,
        LocationFeatureKind.Track => t.TrailDirection is Direction dir ? $"{Names.Of(Tracks.TierOf(world, t.Tile, Map.Step(t.Tile, dir)))} {Names.Of(dir)}"
            : $"{Names.Of((Species)t.Index)} prints",
        LocationFeatureKind.Trodden => "trodden ground",
        LocationFeatureKind.Grave => "grave",
        LocationFeatureKind.Rack => "curing rack",
        LocationFeatureKind.Cache => Names.Of(world.Caches[new CacheId(t.Index)].Kind),
        LocationFeatureKind.Snare => Snares.NameOf(world.Snares[new SnareId(t.Index)]),
        LocationFeatureKind.Bedding => Shelters.Bedding(world, t).Name.ToLowerInvariant(),
    };

    /// Another agent of another kind offers a hunt, a person the proposals; food lying here offers Eat to every body, its
    /// feeding allowing or refusing it, but a person's body or bones none to a person; a person's body offers Bury; location features nobody can act on yet have no verbs.
    static List<(string Label, Activity Activity, int Minutes)> Describe(World world, Agent agent, LocationFeature t, Inventory? pack)
    {
        var who = agent.Id;
        var have = pack != null ? Items.KgByResource(pack) : [];
        List<(string Label, Activity Activity, int Minutes)> menu = t.Kind switch
        {
            LocationFeatureKind.Agent => AgentVerbs(world, agent, new AgentId(t.Index), pack),
            LocationFeatureKind.Body => BodyVerbs(world, agent, t),
            LocationFeatureKind.Track or LocationFeatureKind.Trodden or LocationFeatureKind.Bedding or LocationFeatureKind.Grave => [],
            LocationFeatureKind.Pool => PoolVerbs(world, agent, t),
            LocationFeatureKind.Carcass => Remains.IsPerson(agent) && Remains.IsAPersons(Carcasses.Find(world, t.Tile, t.Index)!) ? []
                : [.. CarcassVerbs(world, who, t), ("Eat", EatAt(agent, t, Resource.RawMeat), 1)],
            LocationFeatureKind.Pile => PileVerbs(who, world.Tiles[t.Tile].Pile!),
            LocationFeatureKind.Fire => FireVerbs(world, who, t, pack, have),
            LocationFeatureKind.Shelter => ShelterVerbs(world, who, t, have),
            LocationFeatureKind.Rack => StationVerbs(world, who, StationKind.Rack, world.Racks[new(t.Index)].Work, new(t.Index), pack),
            LocationFeatureKind.Cache => CacheVerbs(world, who, new CacheId(t.Index)),
            LocationFeatureKind.Snare => SnareVerbs(world, agent, t),
        };
        if (StoreFood(world, agent, t) is Resource food) menu.Add(("Eat", EatAt(agent, t, food), 1));
        // To whoever carries a pack, as all work is.
        if (pack != null && Remains.IsHumanBody(world, t)) menu.Add(("Bury", new BuryBody(who, t), Work.BuryBodyMinutesWith(pack)));
        return menu;
    }

    /// Hands search a body; a person never eats one, an animal's feeding allows or refuses it.
    static List<(string, Activity, int)> BodyVerbs(World world, Agent agent, LocationFeature t)
    {
        var dead = new AgentId(t.Index);
        var menu = new List<(string, Activity, int)>();
        if (Fauna.HasHands(agent) && Remains.Searchable(world, world.Agent(dead))) menu.Add(("Search the body", new SearchBody(agent.Id, dead), Work.SearchBodyMinutes));
        if (!Remains.IsPerson(agent)) menu.Add(("Eat", EatAt(agent, t, Resource.RawMeat), 1));
        return menu;
    }

    static List<(string, Activity, int)> AgentVerbs(World world, Agent agent, AgentId other, Inventory? pack) =>
        world.Agent(other).Species != agent.Species ? [("Hunt", new Hunt(agent.Id, other), 1)]
        : !Fauna.HasHands(world.Agent(other)) ? []
        : [.. Proposals.To(world, agent.Id, other, pack), ("Talk", new Talk(agent.Id, other), Talking.Minutes)];

    /// Its setter checks or takes up a snare; a catch it holds is food to any body, to take.
    static List<(string, Activity, int)> SnareVerbs(World world, Agent agent, LocationFeature t)
    {
        var id = new SnareId(t.Index);
        var snare = world.Snares[id];
        List<(string, Activity, int)> menu = snare.SetBy != agent.Id ? []
            : [("Check the snare", new CheckSnare(agent.Id, id), Snares.CheckMinutes), ("Take up the snare", new TakeUpSnare(agent.Id, id), Snares.TakeUpMinutes)];
        if (snare.Held is int held && !snare.Broken)
            menu.Add(("Eat", EatAt(agent, new LocationFeature(LocationFeatureKind.Carcass, t.Tile, held), Resource.RawMeat), 1));
        return menu;
    }

    static Eat EatAt(Agent agent, LocationFeature t, Resource food) =>
        new(agent.Id, food, Math.Max(Body.CaloriesCapacityKcal(agent.Body) - agent.Body.CaloriesKcal, MealKcal) / Math.Max(1, Items.Resources[food].KcalPerKg), From: t);

    /// The first of its diet's foods on a pile, cache, or a station where no pile is, since a pile and the station beside it are one store; else the first food.
    static Resource? StoreFood(World world, Agent agent, LocationFeature t)
    {
        var eats = Fauna.Eats(agent.Species);
        Inventory? store = t.Kind switch
        {
            LocationFeatureKind.Pile => Stations.ExposedFood(world, t.Tile),
            LocationFeatureKind.Cache => world.Caches[new CacheId(t.Index)].Contents,
            LocationFeatureKind.Fire or LocationFeatureKind.Rack when LocationFeatures.PileAt(world, t.Tile) == null
                && Stations.FeatureWith(world, t.Tile, eats) == t => Stations.ExposedFood(world, t.Tile),
            LocationFeatureKind.Fire or LocationFeatureKind.Rack or LocationFeatureKind.Agent or LocationFeatureKind.Body or LocationFeatureKind.Pool
                or LocationFeatureKind.Carcass or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
                or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => null,
        };
        if (store == null) return null;
        foreach (var r in eats) if (Items.Have(store, r) > 0) return r;
        foreach (var (r, kg) in Items.Totals(store)) if (kg > 0 && Items.Resources[r].Category == ResourceCategory.Food) return r;
        return null;
    }

    static List<(string, Activity, int)> PileVerbs(AgentId who, Inventory pile) =>
    [
        .. Items.Totals(pile).Select(x => ($"Take {Names.Held(pile, x.Resource)}", (Activity)new PickUp(who, x.Resource, x.Kg), 1)),
        .. pile.Gear.Select(g => g.Kind).Distinct().Select(kind => ($"Take {Names.GearWords(kind)}", (Activity)new PickUpGear(who, kind), 1)),
    ];

    /// Take each thing in it; repair it once torn open. Putting in is offered with what is carried.
    static List<(string, Activity, int)> CacheVerbs(World world, AgentId who, CacheId id)
    {
        var c = world.Caches[id];
        List<(string, Activity, int)> menu =
        [
            .. Items.Totals(c.Contents).Select(x => ($"Take {Names.Held(c.Contents, x.Resource)}", (Activity)new PickUp(who, x.Resource, x.Kg, id), 1)),
            .. c.Contents.Gear.Select(g => g.Kind).Distinct().Select(kind => ($"Take {Names.GearWords(kind)}", (Activity)new PickUpGear(who, kind, id), 1)),
        ];
        if (c.TornOpen) menu.Add(("Repair it", new RepairCache(who, id), 1));
        return menu;
    }

    static int StockPressMinutes(World world, AgentId who, int pool) =>
        Work.StockMinutesLeft(world, world.Agent(who), new Gather(who, pool)) is int left and > 0 ? Math.Min(StockMinutes, left) : StockMinutes;

    static List<(string, Activity, int)> PoolVerbs(World world, Agent agent, LocationFeature t)
    {
        var who = agent.Id;
        var def = Pools.Def(world, new PoolId(t.Tile, t.Index));
        if (def is ForagePool forage) return [.. ForageVerbs(world, who, t, forage), ("Graze", EatAt(agent, t, Grazed(agent, forage)), 1)];
        if (def is SmallGameDen) return [.. SmallGameDens.Verbs(who, t.Index)];
        (string, Activity, int)? verb = def switch
        {
            TreePool => ("Chop", new Gather(who, t.Index), WorkMinutes),
            // Emptied for good, it has nothing more to offer: no verb, rather than one refused forever.
            StockPool when Pools.Spent(world, new PoolId(t.Tile, t.Index)) || Pools.IsShut(world, new PoolId(t.Tile, t.Index)) => null,
            StockPool => (Pools.Look(world, new PoolId(t.Tile, t.Index)).Verb, new Gather(who, t.Index), StockPressMinutes(world, who, t.Index)),
            ShelterFind => null, // once found it stands as a shelter, its own location feature
            CarcassFind or PileFind => null,
            SmallGameFind => null, // a place to hunt and set snares, nothing to take from
            _ => throw new NotSupportedException($"No verb for a {def.GetType().Name}"),
        };
        return verb is { } v ? [v] : [];
    }

    /// The first item growing there it grazes, else the first item growing there: only the meal's name, as grazing
    /// takes what the body grazes, a herbivore's pasture or an omnivore's items.
    static Resource Grazed(Agent agent, ForagePool forage)
    {
        var grazes = Fauna.Grazes(agent.Species);
        foreach (var item in forage.Items) if (grazes.Contains(item.Resource)) return item.Resource;
        return forage.Items[0].Resource;
    }

    /// A general search, one per focus that grows here, and Keep Walking.
    static List<(string, Activity, int)> ForageVerbs(World world, AgentId who, LocationFeature t, ForagePool def)
    {
        var place = (world.Agent(who).Mind.Memory as Memory)?.Places.GetValueOrDefault(t.Tile);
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
            if (Fire.MostKg(pit, r) is > 0 and var mostKg) menu.Add(($"Add {Names.Of(r)}", new AddFuel(who, r, Items.WouldMoveKg(pack!, r, Math.Min(FuelKg, mostKg))), 1));
        if (!Fire.IsActive(pit) && pack != null) menu.Add(("Light the fire", Light(world, who, pack, pit.Pit), 1));
        if (Fire.HasCharcoal(pit)) menu.Add(("Gather charcoal", new GatherCharcoal(who), 1));
        menu.AddRange(StationVerbs(world, who, StationKind.Fire, Stations.At(world, new FireId(t.Index)), null, pack));
        return menu;
    }

    /// Put on, for each recipe whose input is carried or, melting, whose tile has snow; Take, for everything finished; Take back, for each thing working.
    static List<(string, Activity, int)> StationVerbs(World world, AgentId who, StationKind kind, StationState station, RackId? rack, Inventory? pack)
    {
        var menu = new List<(string, Activity, int)>();
        var ways = Stations.RecipesOf(kind).ToList();
        foreach (var r in ways)
            if (Stations.FromSnow(r))
            {
                if (Stations.SnowToMelt(world, world.Agent(who).Tile)) menu.Add((r.Name, new PutOn(who, r.Id, rack), Stations.HandlingMinutes));
            }
            else if (pack != null && Items.Have(pack, Stations.InputOf(r)) > Items.SliverKg)
                menu.Add((ways.Count(o => !Stations.FromSnow(o) && Stations.InputOf(o) == Stations.InputOf(r)) > 1 ? r.Name : $"Put on {Names.Of(Stations.InputOf(r))}",
                    new PutOn(who, r.Id, rack), Stations.HandlingMinutes));
        if (Items.HasResources(station.Ready)) menu.Add(($"Take {Items.Describe(station.Ready)}", new TakeFinished(who, rack), Stations.HandlingMinutes));
        foreach (var x in station.Working)
            menu.Add(($"Take back {Names.Amount(x.Input, x.InputKg, Items.Count(x.Put, x.Input))}", new TakeBack(who, x.Input, x.InputKg, rack), Stations.HandlingMinutes));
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

    static readonly Direction[] Directions = [Direction.North, Direction.East, Direction.South, Direction.West];

}
