using static Survival.Priorities;

namespace Survival;

/// GLOSSARY: Job. The goal another asked of this person: at Want until met, before any Want of its own by decision
/// record 2026-12-22-a-job-comes-before-chores, its takings to the asker's camp.
internal sealed partial class Deciding
{
    const int HuntStintMinutes = 30;

    /// Less room than this in the pack, and a hunt goes back to camp to put its catch down.
    const double PackFullRoomKg = 1;
    internal const int DuskSlackMinutes = 30;
    /// The ground an explorer looks for: a leg out and back within this, from camp, or the ground near enough is all seen.
    const int DayReachMinutes = 10 * 60;

    /// Want while unmet, so it never outranks a Need of the person's own. Come along is company with the asker, from when they
    /// move off until beside them: one standing still pulls nothing.
    Priority AskedPriority()
    {
        if (!Hands || mind.AskedGoal is not { } goal) return Priority.None;
        if (goal.Kind == GoalKind.Company)
            return Lead(goal) is { } lead && !Beside(lead) && (lead.Crossing != null || mind.Plan?.Goal == goal) ? Priority.Want : Priority.None;
        return AskedMet(goal) ? Priority.None : Priority.Want;
    }

    Agent? Lead(Goal goal) => goal.By is AgentId id && world.Agents.GetValueOrDefault(id) is { } lead && Travelling.Holds(agent, lead)
        && Sim.InTheWorld(world, lead) ? lead : null;

    bool Beside(Agent lead) => lead.Tile == Here && lead.Crossing?.From != Here;

    /// At its satisfied line, as this person knows it.
    bool AskedMet(Goal goal) => goal.Kind switch
    {
        GoalKind.Store when goal.How == How.Hunting => mind.AskedDone >= goal.Amount && Here == (goal.For ?? Camp) && !CarriesCatch(),
        GoalKind.Store => Units(StoreReq(goal), PileAt(goal.For ?? Camp)) >= goal.Amount - 1e-6,
        GoalKind.Make => goal.Recipe == null ? NothingToProcess(goal.For ?? Camp) : mind.AskedDone >= goal.Amount,
        GoalKind.Explore => Explored() - goal.Base >= goal.Amount,
        GoalKind.Company => false,
        GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Upkeep or GoalKind.March or GoalKind.Kit
            => throw new ArgumentOutOfRangeException(nameof(goal), goal.Kind, "Not a goal that is asked"),
    };

    int Explored() => memory.GroundSeenCount;

    IReadOnlyDictionary<Resource, double>? PileAt(TileId t) => t == Here ? (PileHere is { } p ? Items.KgByResource(p) : null) : memory.Place(world, t)?.Pile;

    bool CarriesCatch() => Items.Have(pack, Resource.RawMeat) > DustKg || Items.Have(pack, Resource.RawFish) > DustKg;

    static readonly Resource[] FuelResources = [.. Items.Resources.Keys.Where(Fire.IsFuel).Order()];
    static readonly Resource[] MaterialResources = [.. Items.Resources.Where(x => x.Value.Category == ResourceCategory.Material).Select(x => x.Key).Order()];

    /// What a store counts on the pile, up to its amount: water in litres, food in kcal, fuel and materials in kilos.
    internal static Req StoreReq(Goal goal) => goal.Store switch
    {
        StoreKind.Water => WaterStock with { Amount = goal.Amount },
        StoreKind.Food => FoodStock with { Amount = goal.Amount },
        StoreKind.Fuel => new("fuel", FuelResources, _ => 1, goal.Amount, ForageFocus.Fuel),
        StoreKind.Materials => new("materials", MaterialResources, _ => 1, goal.Amount, ForageFocus.Materials),
        null => throw new ArgumentException($"A {goal.Kind} goal stocks no store", nameof(goal)),
    };

    /// The truth of an asked store's pile, for the dusk report: the mind reads its own memory of it.
    internal static double StoreHeld(World world, Goal goal) => Units(StoreReq(goal), world.Tiles.GetValueOrDefault(goal.For!.Value)?.Pile is { } pile ? Items.KgByResource(pile) : null);

    Pursuit ForAsked(Goal goal)
    {
        if (goal.Kind == GoalKind.Company) return Lead(goal) is { } lead ? FollowStep(lead, Company.Headed(lead)) : Pursuit.Cannot("no one to come along with");
        if (!Hands) return Pursuit.Cannot("no hands to work");
        return AtTheDropOff(goal, () => goal.Kind switch
        {
            GoalKind.Store => goal.How switch
            {
                How.Hunting => Hunt(goal),
                How.Snares => Trap(),
                How.Any => StockCamp(StoreReq(goal), goal),
            },
            GoalKind.Make => goal.Recipe is { } recipe ? Build(recipe) : Process(),
            GoalKind.Explore => ExploreLeg(),
            GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Company or GoalKind.Upkeep
                or GoalKind.March or GoalKind.Kit => throw new ArgumentOutOfRangeException(nameof(goal), goal.Kind, "Not a goal that is asked"),
        });
    }

    /// Nothing to drop a chore for: once there the job may only wait, as it did when the chore was begun.
    bool OnlyBackToTheDropOff(Goal goal, TileId? next) => goal.Asked && next is TileId to && to == goal.For && to != Here;

    /// The asked work reads its drop-off as the camp, so its takings go there; the person's own camp is untouched.
    T AtTheDropOff<T>(Goal goal, Func<T> work)
    {
        if (goal.For is not TileId dropOff || dropOff == mind.Camp) return work();
        (jobsCamp, fireSite) = (dropOff, null);
        try
        {
            return work();
        }
        finally
        {
            (jobsCamp, fireSite) = (null, null);
        }
    }

    TileId? jobsCamp;

    void LetGo(Goal goal)
    {
        mind.AskedGoal = null;
        mind.AskedDone = 0;
        events.Add(new GoalMet(world.Minute, Id, Here, goal));
    }

    /// Out only as far as it can be back from by dusk and before hunger or thirst.
    Pursuit ExploreLeg()
    {
        double minutesLeft = Math.Min(Weather.MinutesUntilDark(world, world.Minute) - DuskSlackMinutes, ProvisionedMinutes());
        if (!Weather.IsDarkOut(world, world.Minute) && Frontier.Next(world, memory, Here, FromHere(), ToSite(Camp), minutesLeft) is TileId leg) return GoFor(leg, "no way there");
        if (!AtCamp) return GoFor(Camp, "no way back to camp");
        if (Frontier.Next(world, memory, Here, FromHere(), ToSite(Camp), Math.Min(DayReachMinutes, FullyProvisionedMinutes())) == null) return Pursuit.NoMore("no new ground within a day's reach");
        return Pursuit.Cannot("waits: no new ground near enough to be back from by dusk, or before hunger or thirst");
    }

    /// Hungry or thirsty far out it would see to that where it stood, past dusk if it took that long. Leaving camp packs down to the kit.
    double ProvisionedMinutes()
    {
        var carried = AtCamp ? KitKg() : StockableKg();
        return FedAndWateredMinutes(Body.CaloriesKcal + carried.Where(x => FoodResources.Contains(x.Key) && !Cookable(x.Key)).Sum(x => x.Value * Items.Resources[x.Key].KcalPerKg),
            Body.HydrationMl + 1000 * carried.GetValueOrDefault(Resource.Water));
    }

    double FullyProvisionedMinutes() =>
        FedAndWateredMinutes(Survival.Body.CaloriesCapacityKcal(Body) + KitFoodKcal, Survival.Body.MaxHydrationMlOf(Body) + 1000 * KitWaterL);

    double FedAndWateredMinutes(double kcal, double waterMl) => Survival.Body.MinutesFedAndWatered(Body, kcal, waterMl, Traversal.KcalPerMinute(world, agent));

    Pursuit GoFor(TileId to, string noWay)
    {
        var routes = FromHere();
        if (!routes.Reaches(to)) return Pursuit.Cannot(noWay);
        double minutes = routes.Minutes[to];
        return new Next(WaitHere, 1, minutes, to, Steps: [new PlanStep(StepVerb.Go, to)], Route: [.. routes.RouteTo(to)], RouteMinutes: minutes);
    }

    const int GroundStintMinutes = 120, GroundWalkMinutes = 120;

    TileId? HuntingGround(Func<TileId, bool>? worthIt = null)
    {
        TileId? best = null;
        double bestRate = 0;
        foreach (var (t, minutes) in FromHere().Minutes.Where(x => x.Value <= GroundWalkMinutes && !View.RefusesSource(x.Key, Here) && worthIt?.Invoke(x.Key) != false).OrderBy(x => x.Key))
        {
            double rate = SmallGame.HuntForecastAt(world, agent, t, GroundStintMinutes, (int)minutes).Kcal / (2 * minutes + GroundStintMinutes);
            if (rate > bestRate) (best, bestRate) = (t, rate);
        }
        return best;
    }

    Pursuit Hunt(Goal goal)
    {
        if (Allowed<Butcher>(b => b.Mode == ButcherMode.QuickStrip) is { } butcher) return new Next(butcher, Verbs.UntilDoneMinutes, Verbs.UntilDoneMinutes);
        if (mind.AskedDone >= goal.Amount || RoomKg < PackFullRoomKg) return HomeWithTheCatch();
        if (Weather.IsDarkOut(world, world.Minute)) return AtCamp ? Pursuit.Cannot("waits for light to hunt by") : GoFor(Camp, "no way back to camp");
        if (HuntingGround() is not TileId ground) return Pursuit.Cannot("no ground known for small game");
        if (Here != ground) return GoFor(ground, "no way there");
        return Do<HuntSmallGame>(_ => true, HuntStintMinutes);
    }

    Pursuit HomeWithTheCatch()
    {
        if (!AtCamp) return GoFor(Camp, "no way back to camp");
        return (Unload(FoodStock) is { } down ? down : PutDownSpare(new HashSet<Resource>())) is { } put ? put : Pursuit.Cannot("a full pack and nothing to put down");
    }

    static bool IsSnare(Gear g) => Items.Def(g).Tool == ToolType.Snare;

    Next? SnareToTake() =>
        Allowed<PickUpGear>(p => p.From == null && Items.GearKinds[p.Gear].Tool == ToolType.Snare) is { } take ? new(take, 1, 1)
        : Allowed<Make>(m => m.Target == null && m.Prefer == null && Recipes.Get(m.Recipe).Result.Gear is string kind && Items.GearKinds[kind].Tool == ToolType.Snare) is { } make
            ? new(make, Verbs.UntilDoneMinutes, Recipes.Get(make.Recipe).Minutes) : null;

    /// A snare of its own there not looked at today, or, with one to set, none standing there.
    bool SnareWork(TileId ground, bool oneToSet) => StandingSnare(ground) is { } snare ? snare.Minute < world.Minute - Weather.MinuteOfDay(world.Minute) : oneToSet;

    SnareSeen? StandingSnare(TileId ground) => memory.Place(world, ground)?.Snare is { Found: not SnareFound.Broken } snare ? snare : null;

    /// A snare taken or made at camp and set on the best ground with none; each checked once a day, the catch carried home.
    Pursuit Trap()
    {
        if (!Able(Snares.Needs)) return Pursuit.Cannot("no hands fit to work a snare");
        if (CarriesCatch()) return HomeWithTheCatch();
        if (Weather.IsDarkOut(world, world.Minute)) return Pursuit.Cannot("waits for light to see to the snares by");
        bool carriesOne = pack.Gear.Any(IsSnare);
        var toTake = AtCamp && !carriesOne ? SnareToTake() : null;
        if (HuntingGround(t => SnareWork(t, oneToSet: carriesOne || toTake != null)) is not TileId ground) return Pursuit.Cannot("waits: no ground known with a snare to look at or room to set one");
        if (toTake is { } take && StandingSnare(ground) == null) return take;
        if (Here != ground) return GoFor(ground, "no way there");
        return Allowed<CheckSnare>() is { } check ? new Next(check, Snares.CheckMinutes, Snares.CheckMinutes) : Do<SetSnare>(_ => true, Snares.SetMinutes);
    }

    /// The recipe worked at the drop-off until it stands, what it lacks fetched first, by daylight.
    Pursuit Build(string recipe)
    {
        if (Here != Camp && BuildFetch(recipe, Camp) is { } fetching) return fetching;
        if (Here != Camp) return GoFor(Camp, "no way there");
        if (Pick<Make>(m => m.Recipe == recipe && m.Target == null && m.Prefer == null) is not { } offered) return Pursuit.Cannot("nothing to build there");
        if (offered.Refused is not { } refused) return new Next(offered.Act, Verbs.UntilDoneMinutes, Recipes.Get(recipe).Minutes);
        if (WaitsOut(refused)) return Waits(refused);
        if (refused.Missing is MissingResource m)
        {
            if (Weather.IsDarkOut(world, world.Minute)) return Pursuit.Cannot("waits for light to fetch by");
            if (Build(Here, [Of(m) with { Counted = m.Count > 0 }]) is { Missing.Count: 0 } fetch && NextLeaf(fetch) is { } leaf) return leaf;
        }
        return Pursuit.Cannot(refused.Reason);
    }

    /// Away from the site by daylight: the recipe's materials gathered on the way there, a piece counted at its middling weight.
    /// Nothing left to gather, or nothing known to gather it from, is the walk there, where the recipe says what is still short.
    Next? BuildFetch(string recipe, TileId site)
    {
        if (Weather.IsDarkOut(world, world.Minute)) return null;
        var reqs = Recipes.Get(recipe).Materials.Select(m => m.Count > 0
            ? Of(new MissingResource(m.AnyOf, m.Kg)) with { PerKg = r => 2 / (Items.Resources[r].MinPieceKg + Items.Resources[r].MaxPieceKg), Amount = m.Count }
            : Of(new MissingResource(m.AnyOf, m.Kg))).ToList();
        return reqs.Count > 0 && Build(site, reqs) is { Missing.Count: 0 } fetch && fetch.Leaves.Any(l => l.Tile != site) ? NextLeaf(fetch) : null;
    }

    static List<Recipe> ProcessWays => [.. Recipes.All.Where(r => r.Station != null && !Stations.FromSnow(r) && r.Result.Resource != null)
        .OrderBy(r => Items.Resources[r.Result.Resource!.Value].SpoilingRateFactor).ThenBy(r => r.Minutes).ThenBy(r => r.Id)];

    static readonly List<Resource> ProcessInputs = [.. ProcessWays.Select(Stations.InputOf).Distinct()];

    bool NothingToProcess(TileId at) => !ProcessInputs.Any(r => Items.Have(pack, r) > Items.SliverKg || PileAt(at)?.GetValueOrDefault(r) > Items.SliverKg);

    /// At the drop-off's fire and racks: what is finished taken off, then raw goods off the pile put on, each the way its result
    /// keeps longest and, of those, the quickest; a way refused or full is passed over for the next.
    Pursuit Process()
    {
        if (Here != Camp) return GoFor(Camp, "no way there");
        if (Allowed<TakeFinished>() is { } take) return new Next(take, Stations.HandlingMinutes, Stations.HandlingMinutes);
        var ways = ProcessWays;
        bool full = false;
        foreach (var input in ProcessInputs.Where(i => Items.Have(pack, i) > Items.SliverKg))
            foreach (var r in ways.Where(r => Stations.InputOf(r) == input))
                if (Pick<PutOn>(p => p.Recipe == r.Id) is { } put)
                {
                    if (put.Refused == null) return new Next(put.Act, Stations.HandlingMinutes, Stations.HandlingMinutes);
                    if (put.Refused.Missing is MissingState { Lack: Lack.StationRoom }) full = true;
                }
        if (full) return Pursuit.Cannot("waits: the racks and fire are full");
        foreach (var input in ProcessInputs)
            if (Items.Have(pack, input) <= Items.SliverKg && PileHere is { } pile && Items.Have(pile, input) is var kg and > Items.SliverKg
                && Allowed<PickUp>(p => p.Resource == input && p.From == null, p => p with { Kg = Math.Min(kg, RoomKg) }) is { } pick)
                return new Next(pick, 1, 1);
        return Pursuit.Cannot("nothing it can put on");
    }

    Pursuit Do<T>(Func<T, bool> match, int minutes, string unoffered = "nothing to do there") where T : Activity
    {
        if (Pick(match) is not { } offered) return Pursuit.Cannot(unoffered);
        if (offered.Refused is not { } refused) return new Next(offered.Act, minutes, minutes);
        return WaitsOut(refused) ? Waits(refused) : Pursuit.Cannot(refused.Reason);
    }

    /// Dark, a fire out or cold: the day may bring them round, and the rest of the mind may see to them.
    static bool WaitsOut(Refusal refused) => refused.Missing is MissingState { Lack: Lack.Light or Lack.BurningFire or Lack.FireHeatF };

    static Pursuit Waits(Refusal refused) => Pursuit.Cannot($"waits: {refused.Reason}");
}
