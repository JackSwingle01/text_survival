using System.Text.Json.Serialization;
using static Survival.Priorities;

namespace Survival;

/// Beyond the pack and memory every person has.
public sealed partial record NpcMind
{
    public NpcPlan? Plan { get; set; }
    /// Head first; a detour (a flee) goes on the head.
    public List<PlanStep> Steps { get; set; } = [];
    /// Sources a step failed at, with the minute: the planner passes each over for FailedSourceMinutes.
    public List<FailedSource> FailedSources { get; set; } = [];
    /// The tile it last looked about from (Memories.Watch): a new tile underfoot is an arrival.
    public TileId? LookedFrom { get; set; }
    /// The way to the head step as found when it set out: walked on while each next tile is still open.
    public List<TileId> Route { get; set; } = [];
    /// The fat this body is used to (Npc.AdaptTargetFat): falling short of it makes food a Need.
    public double TargetFatKg { get; set; }
    [JsonIgnore] public NpcDecision? LastDecision { get; internal set; }
    internal readonly FireForecastCache FireForecasts = new();
}

/// The decision in force (not saved): its minute, the stat its activity serves (null: none), and the stats as ranked then.
public sealed record NpcDecision(long Minute, Stat? Serves, IReadOnlyList<(Stat Stat, Priority Priority)> Ranked);

/// Its goal: the stat, at the priority it was taken at.
public sealed record NpcPlan(
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority,
    long StartedMinute, int TimeLimitMinutes);

/// Pack: the trip kit and its water, leaving camp. TopUp: a pile on the way home. Fire: where the warmth plan lights and tends it.
public enum StepVerb { Go, Pack, TopUp, Gather, PickUp, Butcher, Hunt, Fire, Explore, Flee }

/// Walk to At, then do the verb there. Index: a source's pool, carcass or resource. Done carrying CarryKg of what it
/// Fetches; DueMinute: its time limit. From: an explore hop's start, so the next goes on ahead.
public sealed record PlanStep(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At,
    long DueMinute = long.MaxValue,
    int Index = 0,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ForageFocus>))] ForageFocus Focus = ForageFocus.General,
    double Kg = 0,
    int WorkMinutes = 0,
    double? CarryKg = null,
    IReadOnlyList<Resource>? Fetches = null,
    IReadOnlyList<Resource>? Keep = null,
    TileId? From = null);

public sealed record FailedSource(
    [property: JsonConverter(typeof(JsonStringEnumConverter<StepVerb>))] StepVerb Verb,
    TileId At, int Index, long Minute);

/// Worst priority first; within a priority, health, warmth, water, rest, food, dirty. The top stat becomes a committed plan: water, food
/// and rest from the shared planner over its memory (MemoryView), a fire's makings from a requirement tree built fresh
/// every decision ("all of", each child a "one of" its sources). The survival forecast filters both. It reads the world
/// only through verbs, refusals, forecasts and its own memory.
public static class Npc
{

    // A source is planned for MaxStintMinutes at a time, worked StintMinutes between decisions.
    const int SearchTiles = 10;
    const int MaxStintMinutes = 60, StintMinutes = 30, MinStintMinutes = 10;
    const double TimeLimitFactor = 2;
    const int MinTimeLimitMinutes = 60, MinStepMinutes = 30;
    const int GuessTileMinutes = 30;
    const int FailedSourceMinutes = 1440;
    const double CompanionOpinion = 0.8, KeepCampOpinion = 0.5;
    /// Half an hour short of the night is a night: the fire forecast is rough.
    const double NightSlackHours = 0.5;
    const double SharpenAtPct = 0.5;
    /// Tinder for StrikesPerFire expected fires at the strike's odds.
    const double StrikesPerFire = 1.5, LeastStrikePct = 0.05;
    const int MinStrikes = 2, MaxStrikes = 8;
    const int WakeBeforeOutMinutes = 30, MaxSleepMinutes = 240, MinSleepMinutes = 15;
    /// A sleeper with no fire wakes this far above the Critical line, with hands still good enough to strike with.
    const double ColdSleepBufferF = 0.9;
    /// A core forecast at or below this on the walk home: the body cannot make it back warm.
    const double ColdLineF = HypothermiaCoreF + ColdSleepBufferF;
    const int ThreatMemoryMinutes = 60, ThreatTiles = 2;
    const double DustKg = 0.01;
    /// Closer than the walk to camp plus this to the collapse onset, it sleeps where it is.
    const double WalkReserveMinutes = 30;
    const double MeltFireHours = 1, PickUpFuelKg = 3;
    /// The trip kit, out of camp: the rest stays on the camp pile, and fuel is gathered where the fire is made.
    const double KitWaterL = 1.5, KitFoodKcal = 500;
    const int KitStrikes = 5;
    public const double TargetFatHalfLifeDays = 3;
    /// What a Want keeps at camp, on the pile or carried: about two days for one person.
    public const double WaterStockL = 6, FoodStockKcal = 4000;

    // ---- spawning ----

    /// The one who made it through the crossing with the player: a person at the player's camp, living from its fire and pile.
    public static AgentId Companion(World world)
    {
        var camp = Map.Of(world).Camp;
        var id = Spawn(world, camp, camp);
        Opinion.Set(world.Agent(id), world.Agent(AgentId.Player), CompanionOpinion);
        return id;
    }

    public static AgentId Spawn(World world, TileId tile, TileId? camp = null)
    {
        var id = new AgentId(world.NextAgentId++);
        if (world.Agents.ContainsKey(id)) throw new InvalidOperationException($"Agent id {id} is already taken");
        var pack = Items.StartingPack();
        pack.Gear.Add(Items.Make("ground_stone_axe"));
        pack.Gear.Add(Items.Make("flint_knife"));
        var mind = new NpcMind { Pack = pack, Camp = camp ?? tile };
        var body = SpeciesTable.NewBody(Species.Human, world.Birth("person", id));
        world.Agents[id] = new Agent { Id = id, Tile = tile, Mind = mind, Members = [body] };
        mind.TargetFatKg = Math.Clamp(body.FatKg, FatFloorKg(body), Body.BaselineFatPct * body.WeightKg);
        return id;
    }

    /// An average of the body's fat over TargetFatHalfLifeDays, between the floor and the baseline: one minute's step.
    public static void AdaptTargetFat(NpcMind mind, BodyState body)
    {
        double keep = Math.Pow(0.5, 1 / (TargetFatHalfLifeDays * 1440));
        mind.TargetFatKg = Math.Clamp(body.FatKg + (mind.TargetFatKg - body.FatKg) * keep, FatFloorKg(body), Body.BaselineFatPct * body.WeightKg);
    }

    /// The interrupt (Sim.CompanySettingOut): one it travels with set out from its tile, and it is not under way itself, on a plan
    /// at Need or worse, nor asleep where it dropped. It stops what it does, a sleep too, and decides (Follow).
    public static bool StopsForCompany(World world, Agent agent, Activity doing) =>
        agent.Mind is NpcMind { TravellingWith: not null } mind && doing is not Travel && mind.Plan is not { Priority: >= Priority.Need }
        && !Body.IsAsleep(agent.Body) && Fauna.SettingOut(world, agent) != null;

    /// What it hands over when asked for water (litres) or food (kcal): what its pack holds beyond its camp stock, counted as its
    /// mind counts that stock; of food the least dense first, as its kit keeps the densest. A piece larger than was asked goes
    /// when it is within what it can spare.
    public static List<(Resource Resource, double Kg)> Spares(World world, Agent agent, Stat stat, double amount)
    {
        var mind = agent.Mind as NpcMind ?? throw new ArgumentException($"{agent.Id} has no NPC mind", nameof(agent));
        var stock = stat switch
        {
            Stat.Water => WaterStock,
            Stat.Food => FoodStock,
            Stat.Warmth or Stat.Rest or Stat.Dirty or Stat.Health => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Only water and food are asked for"),
        };
        double spare = -new Mind(world, agent, mind, []).StockShort(stock), asked = Math.Min(amount, spare);
        var spares = new List<(Resource, double)>();
        foreach (var r in stock.AnyOf.Where(r => stock.PerKg(r) > 0).OrderBy(stock.PerKg).ThenBy(r => r))
        {
            if (asked <= 0) break;
            double perKg = stock.PerKg(r);
            double kg = Items.IsDiscrete(r) ? WholePiecesKg(mind.Pack, r, asked / perKg, spare / perKg) : Math.Min(Items.Have(mind.Pack, r), asked / perKg);
            if (kg <= 0) continue;
            spares.Add((r, kg));
            asked -= kg * perKg;
            spare -= kg * perKg;
        }
        return spares;
    }

    /// Lightest first, as Items.Move takes them: up to kg, or one piece up to mostKg.
    static double WholePiecesKg(Inventory pack, Resource r, double kg, double mostKg)
    {
        double load = 0;
        foreach (var piece in Items.PiecesOf(pack, r))
        {
            if (load + piece.Kg > (load == 0 ? mostKg : kg)) break;
            load += piece.Kg;
        }
        return load;
    }

    public static (Activity Activity, int Minutes) Decide(World world, Agent agent, List<WorldEvent> events)
    {
        var mind = agent.Mind as NpcMind ?? throw new ArgumentException($"{agent.Id} has no NPC mind", nameof(agent));
        if (!Sim.IsAlive(agent)) throw new InvalidOperationException($"{agent.Id} is dead and cannot decide");
        Memories.BeforeDeciding(world, agent);
        var next = new Mind(world, agent, mind, events).Decide();
        return (next.Activity, next.Minutes);
    }

    // ---- the tree ----

    /// Steps: the plan's steps from here (Commit); null, one step to At, or the trip's one source.
    readonly record struct Next(Activity Activity, int Minutes, double ForecastMinutes, TileId? At = null, IReadOnlyList<Leaf>? Trip = null,
        IReadOnlyList<PlanStep>? Steps = null);

    /// A step, or what it lacks with nowhere to look, or why it is impossible. None of the three is a hole (NeedStuck).
    readonly record struct Pursuit(Next? Step, string? Lacks = null, string? Impossible = null)
    {
        public static implicit operator Pursuit(Next? step) => new(step);
        public static Pursuit Lacking(string what) => new(null, Lacks: what);
        public static Pursuit Cannot(string why) => new(null, Impossible: why);
        public string? Reason => Lacks is { } l ? $"lacks {l}" : Impossible is { } i ? $"impossible: {i}" : null;
    }

    /// An "all of" child: an amount of any of these resources, each kilo worth PerKg units of it. Counted: what is
    /// to hand is already in the amount, so only sources away fill it. UsedPerHour: what the time spent getting it
    /// uses up of it, so a source must bring more than its trip takes. Dry: only what is dry enough to take a spark (tinder).
    sealed record Req(string Name, IReadOnlyList<Resource> AnyOf, Func<Resource, double> PerKg, double Amount, ForageFocus Focus,
        bool Counted = false, double UsedPerHour = 0, bool Dry = false);

    enum Via { PickUp, Gather, Butcher, Hunt }

    /// PieceKg: the lightest piece it brings, so the least room it can use.
    sealed record Leaf(Via Via, TileId Tile, int Index, Req For, double Units, double Kg, int WorkMinutes, double PieceKg);

    sealed class Tree(TileId site)
    {
        public TileId Site { get; } = site;
        public List<Leaf> Leaves { get; } = [];
        public List<string> Lacking { get; } = [];
        public List<string> NoRoom { get; } = [];
        /// Every requirement's resources and every fuel carried: what making room in the field keeps.
        public HashSet<Resource> Wants { get; } = [];
        public double FreeKg { get; set; }
        public IReadOnlyList<string> Missing => [.. Lacking, .. NoRoom];
        /// Why no fire can be had at all: in Lacking too, for every other reader.
        public string? Impossible { get; set; }
        public double ForecastMinutes { get; set; }
    }

    static readonly Resource[] FoodResources = [.. Items.Resources.Where(x => x.Value.Category == ResourceCategory.Food).Select(x => x.Key).Order()];

    /// The fire's recipes as its verbs offer them: those that cook food from a piece put on, and the one that melts snow.
    static IEnumerable<Recipe> CookRecipes => Stations.FireRecipes.Where(r => !Stations.FromSnow(r) && Items.Resources[r.Result.Resource!.Value].Category == ResourceCategory.Food);
    static Recipe MeltRecipe => Stations.FireRecipes.Single(r => Stations.FromSnow(r) && r.Result.Resource == Resource.Water);
    static bool Cookable(Resource r) => CookRecipes.Any(c => Stations.InputOf(c) == r);

    /// What the fire forecast says is missing, to fetch: any of its fuels, by weight. Counted: the pack and pile are in the forecast.
    static Req NeedReq(FireNeed need, double kg, double usedPerHour) =>
        new(need.Kind.ToString().ToLowerInvariant(), need.AnyOf, _ => 1, kg, ForageFocus.Fuel, Counted: true, usedPerHour, Dry: need.Kind == FireNeedKind.Tinder);
    static Req FoodReq(double kcal) => new("food", FoodResources, r => Items.Resources[r].KcalPerKg, kcal, ForageFocus.Food);

    static readonly Req WaterStock = new("water", [Resource.Water], _ => 1, WaterStockL, ForageFocus.General);
    static readonly Req FoodStock = FoodReq(FoodStockKcal);

    static Req Of(MissingResource m) => new(string.Join("/", m.AnyOf), m.AnyOf, _ => 1, m.Kg,
        Items.Resources[m.AnyOf[0]].Category switch { ResourceCategory.Fuel => ForageFocus.Fuel, ResourceCategory.Food => ForageFocus.Food, _ => ForageFocus.Materials });

    sealed class Mind(World world, Agent agent, NpcMind mind, List<WorldEvent> events)
    {
        readonly Memory memory = Memories.Of(agent);
        readonly Inventory pack = mind.Pack;
        readonly GeneratedMap map = Map.Of(world);
        AgentId Id => agent.Id;
        TileId Here => agent.Tile;
        BodyState Body => agent.Body;
        SpeciesStats Stats => SpeciesTable.Of(agent.Species);
        TileId Camp => mind.Camp ?? Here;
        bool AtCamp => Here == Camp;
        double RoomKg => Items.PackRoomKg(pack);
        Inventory? PileHere => world.Tiles.GetValueOrDefault(Here)?.Pile;
        FireState? PitHere => Fire.CurrentPitAt(world, Here);
        bool BurningHere => PitHere is { } p && Fire.IsActive(p);
        bool LitHere => BurningHere || PitHere is { HasEmbers: true };
        double? fireHereHours;
        double FireHereHours => fireHereHours ??= BurningHere ? Fire.HoursItWillBurn(PitHere!) : 0;
        bool Cold => CorePriority(Body.CoreTempF, mind.Plan?.Stat == Stat.Warmth) >= Priority.Need;

        RouteMap? fromHere;
        readonly Dictionary<TileId, RouteMap> toSite = [];
        readonly Dictionary<(PoolId, ForageFocus, int), IReadOnlyDictionary<Resource, double>> expected = [];
        StatPriorities? priorities;
        StatPriorities PrioritiesNow => priorities ??= Priorities();

        // ---- the decision ----

        /// A stat at Need or Critical passed over is told (NeedDropped); no answer is a hole (NeedStuck), and it explores.
        public Next Decide()
        {
            if (march != null) mind.Camp = Here;
            else if (KeptCamp() is TileId keptCamp) mind.Camp = keptCamp;
            mind.FailedSources.RemoveAll(f => world.Minute - f.Minute >= FailedSourceMinutes);
            if (Follow() is { } keepUp)
            {
                ranked = [.. Ranked()];
                return Chose(keepUp, null, "keeping with those it travels with");
            }
            if (OnTheWay() is { } along) return along;
            ranked = [.. Ranked()];
            if (Flee() is { } flee) return Chose(flee, null, "a predator close by");
            if (PrioritiesNow[Stat.Health] == Priority.Critical && DressFromPack() is { } stanch) return Chose(stanch, Stat.Health, null);
            // The goal's stat worse, or eased but still at Need: the plan goes on at its priority now, its steps kept.
            if (mind.Plan is { } moved && PrioritiesNow[moved.Stat] != moved.Priority && PrioritiesNow[moved.Stat] >= Priority.Need)
                mind.Plan = moved with { Priority = PrioritiesNow[moved.Stat] };
            if (mind.Plan is { } held && Interrupt(held) != null)
            {
                ClearPlan();
                (priorities, bodyWants) = (null, null);
            }
            ranked = [.. Ranked()];
            // A sharpen begun holds the blade: it goes on before anything else needs the blade.
            if (GoOnSharpening() is { } goOn) return Chose(goOn, null, "a sharpen begun holds the blade");
            // A Need met from what is in hand costs minutes, not a trip: it is met on the spot, before the plan goes on.
            foreach (var (stat, priority) in ranked.Where(x => x.Priority >= Priority.Need))
                if (InHand(stat) is { } quick) return Chose(quick, stat, $"{stat.ToString().ToLowerInvariant()} met first from what is in hand");
            // With nothing at Need, a blade at half its uses or less is sharpened on the spot, even with a Want plan held.
            if (PrioritiesNow.Worst < Priority.Need && BladeToSharpen() is { } edge)
                return Chose(edge, null, "nothing at Need");
            if (MakeCamp() is { } make) return Chose(make, null, "nothing at Need");
            if (March() is { } on)
            {
                ClearPlan();
                return Chose(on, null, "on toward the pass");
            }
            var kept = mind.Plan;
            string heldTo = $"held to its {kept?.Stat.ToString().ToLowerInvariant()} plan";
            if (kept != null && FollowSteps() is { } onward) return Chose(onward, kept.Stat, heldTo);
            // Out of steps, the goal not met: the next trip's steps, same plan.
            if (mind.Plan is { } still && Pursue(still.Stat, still.Priority).Step is { } step)
                return Chose(Commit(step), still.Stat, heldTo);
            ClearPlan();
            foreach (var (stat, priority) in ranked)
            {
                var pursuit = Pursue(stat, priority);
                if (pursuit.Step is { } next)
                {
                    mind.Plan = new NpcPlan(stat, priority, world.Minute, TimeLimit(next.ForecastMinutes));
                    return Chose(Commit(next), stat, null);
                }
                if (priority < Priority.Need) continue;
                if (pursuit.Reason is { } why)
                {
                    Drop(stat, priority, why);
                    continue;
                }
                events.Add(new NeedStuck(world.Minute, Id, Here, stat, priority, kept));
                if (Explore() is { } look)
                {
                    mind.Plan = new NpcPlan(stat, priority, world.Minute, TimeLimit(look.ForecastMinutes));
                    return Chose(Commit(look), stat, null);
                }
                Drop(stat, priority, "stuck, with nowhere to explore");
            }
            return Chose(Keep(), null, "nothing else to do");
        }

        static int TimeLimit(double forecastMinutes) => (int)Math.Min(int.MaxValue / 2, Math.Max(MinTimeLimitMinutes, TimeLimitFactor * forecastMinutes));

        // ---- the plan's steps: made when it sets out, walked to and done as chosen, never chosen again on the way ----

        void ClearPlan()
        {
            mind.Plan = null;
            mind.Steps.RemoveAll(s => s.Verb != StepVerb.Flee);
        }

        /// Setting out: Pack first when leaving camp, a TopUp at each pile on the way home with nothing at Need. Returns the head step's act.
        Next Commit(Next step)
        {
            if (step.Activity is not Travel) return step;
            var steps = (step.Steps
                ?? (step.Trip is [var leaf] && step.At == leaf.Tile ? [StepOf(leaf, leaf.For.AnyOf)]
                : step.At is TileId at ? [new PlanStep(StepVerb.Go, at)] : [])).ToList();
            if (steps.Count == 0) return step;
            if (AtCamp && steps[0].At != Camp) steps.Insert(0, new PlanStep(StepVerb.Pack, Camp));
            if (steps is [{ Verb: StepVerb.Go } home] && home.At == Camp && PrioritiesNow.Worst < Priority.Need)
                steps.InsertRange(0, FromHere().RouteTo(Camp).Prepend(Here)
                    .Where(t => t != Camp && (t == Here ? PileHere != null : memory.Places.GetValueOrDefault(t)?.Pile is { Count: > 0 }))
                    .Select(t => new PlanStep(StepVerb.TopUp, t)));
            double minutes = 0;
            var from = Here;
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                minutes += (s.At == from ? 0 : ToSite(s.At).MinutesTo(from, MapGen.Manhattan(s.At, from) * GuessTileMinutes)) + s.WorkMinutes;
                steps[i] = s with { DueMinute = world.Minute + (long)(TimeLimitFactor * minutes) + MinStepMinutes };
                from = s.At;
            }
            mind.Steps.RemoveAll(s => s.Verb != StepVerb.Flee);
            mind.Steps.AddRange(steps);
            return FollowSteps() ?? step;
        }

        static Leaf LeafOf(PlanStep step)
        {
            var via = step.Verb switch
            {
                StepVerb.PickUp => Via.PickUp,
                StepVerb.Gather => Via.Gather,
                StepVerb.Butcher => Via.Butcher,
                StepVerb.Hunt => Via.Hunt,
                StepVerb.Go or StepVerb.Pack or StepVerb.TopUp or StepVerb.Fire or StepVerb.Explore or StepVerb.Flee
                    => throw new ArgumentOutOfRangeException(nameof(step), step.Verb, "Only a source's step is a leaf")
            };
            return new Leaf(via, step.At, step.Index, new Req("step", step.Fetches ?? [], _ => 1, step.Kg, step.Focus), step.Kg, step.Kg, step.WorkMinutes, 0);
        }

        static StepVerb VerbOf(Via via) => via switch
        {
            Via.PickUp => StepVerb.PickUp,
            Via.Gather => StepVerb.Gather,
            Via.Butcher => StepVerb.Butcher,
            Via.Hunt => StepVerb.Hunt,
        };

        static PlanStep StepOf(Leaf leaf, IEnumerable<Resource> keep) =>
            new(VerbOf(leaf.Via), leaf.Tile, Index: leaf.Index, Focus: leaf.For.Focus, Kg: leaf.Kg, WorkMinutes: leaf.WorkMinutes,
                Fetches: [.. leaf.For.AnyOf.Distinct().Order()], Keep: [.. keep.Distinct().Order()]);

        static bool IsSource(PlanStep step) => step.Verb is StepVerb.PickUp or StepVerb.Gather or StepVerb.Butcher or StepVerb.Hunt;

        IReadOnlyList<Leaf> TripLeaves() => [.. mind.Steps.Where(IsSource).Select(LeafOf)];

        double Carried(PlanStep step) => (step.Fetches ?? []).Sum(r => Items.Have(pack, r));

        /// Walking is not deciding: on the way to the head step, only danger, the time limit, and a Critical stat over a plan below Critical.
        Next? OnTheWay()
        {
            if (mind.Plan is not { } plan || mind.Steps is not [var head, ..] || head.Verb == StepVerb.Flee || Here == head.At) return null;
            if (march != null || View.ThreatTo(Here) != null) return null;
            if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes || world.Minute > head.DueMinute) return null;
            if (plan.Priority < Priority.Critical && (Ladder.Any(s => BodyWants[s] == Priority.Critical) || CorePriority(Body.CoreTempF, plan.Stat == Stat.Warmth) == Priority.Critical)) return null;
            return Along(head.At) ?? (WalkTo(head.At) is { } go ? go with { At = head.At } : null);
        }

        Next? Along(TileId target)
        {
            if (mind.Route is not [.., var last] || last != target) return null;
            var next = mind.Route[mind.Route.IndexOf(Here) + 1];
            if (MapGen.Manhattan(Here, next) != 1 || Map.Blocked(map, Here, next) != null || View.Avoids(next, Here)) return null;
            return StepTo(Enum.GetValues<Direction>().First(d => Map.Step(Here, d) == next)) is { } go ? go with { At = target } : null;
        }

        /// The head step walked to and done as chosen until its done test passes; a failed one ends the plan.
        Next? FollowSteps()
        {
            while (mind.Steps is [var head, ..])
            {
                if (head.Verb == StepVerb.Flee) return null;
                if (world.Minute > head.DueMinute) return Fail(head);
                if (head.Verb == StepVerb.Explore && !IsEdge(head.At)) return null;
                if (Here != head.At) return WalkTo(head.At) is { } go ? go with { At = head.At, Trip = TripLeaves() } : Fail(head);
                switch (head.Verb)
                {
                    case StepVerb.Fire or StepVerb.Explore: return null;
                    case StepVerb.Pack when (PackKit(TripLeaves()) ?? WaterForTrip()) is { } packing: return packing;
                    case StepVerb.TopUp when TopUp() is { } topUp: return topUp;
                    case StepVerb.PickUp or StepVerb.Gather or StepVerb.Butcher or StepVerb.Hunt:
                        if (head.CarryKg == null) mind.Steps[0] = head = head with { CarryKg = Carried(head) + head.Kg };
                        if (Carried(head) >= head.CarryKg - DustKg) break;
                        if (head.WorkMinutes > 0) return DoStep(head) ?? Fail(head);
                        if (Carried(head) > head.CarryKg - head.Kg + DustKg) break;
                        return Fail(head);
                }
                mind.Steps.RemoveAt(0);
            }
            return null;
        }

        Next? DoStep(PlanStep step)
        {
            if (Do(LeafOf(step), step.Keep ?? []) is not { } next) return null;
            switch (next.Activity)
            {
                case PickUp when step.Verb == StepVerb.PickUp:
                case Butcher:
                    mind.Steps.RemoveAt(0);
                    break;
                case Gather or HuntSmallGame:
                    mind.Steps[0] = step with { WorkMinutes = Math.Max(0, step.WorkMinutes - next.Minutes) };
                    break;
            }
            return next;
        }

        Next? Fail(PlanStep step)
        {
            if (IsSource(step)) mind.FailedSources.Add(new FailedSource(step.Verb, step.At, step.Index, world.Minute));
            ClearPlan();
            return null;
        }

        bool Failed(Via via, TileId t, int index) => mind.FailedSources.Exists(f => f.Verb == VerbOf(via) && f.At == t && f.Index == index);

        List<(Stat Stat, Priority Priority)> ranked = [];
        readonly HashSet<Stat> dropped = [];

        void Drop(Stat stat, Priority priority, string reason)
        {
            if (dropped.Add(stat)) events.Add(new NeedDropped(world.Minute, Id, Here, stat, priority, reason));
        }

        /// The step taken, serving this stat (null: none): every stat at Need or Critical ranked above it is passed over for the reason.
        Next Chose(Next next, Stat? serves, string? reason)
        {
            foreach (var (stat, priority) in ranked.TakeWhile(x => x.Stat != serves).Where(x => x.Priority >= Priority.Need && !dropped.Contains(x.Stat)))
                Drop(stat, priority, reason ?? throw new InvalidOperationException($"{Id} passes over {stat} at {priority} with no reason"));
            mind.LastDecision = new NpcDecision(world.Minute, serves, ranked);
            return next;
        }

        public string? Interrupt(NpcPlan plan)
        {
            if (Ladder.Any(s => s != plan.Stat && PrioritiesNow[s] > plan.Priority && ActsOn(s))) return "a worse priority";
            if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes) return "the time limit";
            if (!AtCamp && plan.Stat != Stat.Warmth && CorePriority(CoreAtCampF(), false) == Priority.Critical) return "the way to camp";
            return PrioritiesNow[plan.Stat] < plan.Priority ? "done" : null;
        }

        /// A worse stat with no step (nowhere to look, nothing to do) makes no plan, so it ends none: ending it each minute flips between Wants.
        bool ActsOn(Stat stat) => Pursue(stat, PrioritiesNow[stat]).Step != null;

        IEnumerable<(Stat Stat, Priority Priority)> Ranked() =>
            Ladder.Select(s => (Stat: s, Priority: PrioritiesNow[s])).Where(x => x.Priority > Priority.None).OrderByDescending(x => x.Priority).ThenBy(x => Array.IndexOf(Ladder, x.Stat));

        Next? InHand(Stat stat) => stat switch
        {
            Stat.Warmth => AtFireSite && Cold ? LightOrTend(HoursToDaylight()) : null,
            Stat.Water => Allowed<Drink>() is { } drink ? new(drink, Work.DrinkMinutes, Work.DrinkMinutes)
                : PileHere is { } s && Items.Have(s, Resource.Water) > DustKg ? Take(Resource.Water, Math.Min(KitWaterL, Items.Have(s, Resource.Water)), [])
                : MeltHere(),
            Stat.Food => EatToHand(),
            Stat.Health => PrioritiesNow.Worst <= PrioritiesNow[Stat.Health] ? TreatFromPack() : null,
            _ => null,
        };

        Pursuit Pursue(Stat stat, Priority priority) => stat switch
        {
            Stat.Warmth => ForWarmth(priority),
            Stat.Water => ForWater(priority),
            Stat.Rest => ForRest(priority),
            Stat.Food => ForFood(priority),
            Stat.Dirty => ForWash(priority),
            Stat.Health => ForHealth(priority),
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Not a stat the NPC pursues"),
        };

        // ---- travelling together (Travelling): the animals' cohesion rules, its own needs first ----

        /// Below Critical, with no plan at Need held: one it travels with setting out from here, or under way within sight
        /// while none of them is here, is followed to where it is going. Alone (none within a tile) with nothing at Need and no plan: it waits for one under
        /// way onto its tile, else walks to the nearest it makes out.
        Next? Follow()
        {
            if (mind.TravellingWith == null || march != null || mind.Plan is { Priority: >= Priority.Need } || PrioritiesNow.Worst == Priority.Critical
                || View.ThreatTo(Here) != null) return null;
            if (Fauna.Following(world, agent) is var (way, lead))
            {
                ClearPlan();
                return (Fauna.Destination(lead) is TileId theirs && theirs != Here ? WalkTo(theirs) : null) ?? StepTo(way);
            }
            var near = Fauna.CompanyNear(world, agent);
            if (near.Count == 0) return null;
            if (!near.Exists(k => k.Tile == Here) && near.Find(k => k.Crossing != null && Fauna.Destination(k) is TileId at && at != Here) is { } going
                && WalkTo(Fauna.Destination(going)!.Value) is { } after)
            {
                ClearPlan();
                return after;
            }
            if (mind.Plan != null || PrioritiesNow.Worst >= Priority.Need || Fauna.KinAt(world, agent, Here)) return null;
            if (near.Exists(k => Fauna.ComingOnto(k, Here))) return RestHere() with { Minutes = MinStintMinutes, ForecastMinutes = MinStintMinutes };
            return WalkTo(near.MinBy(k => MapGen.Manhattan(k.Tile, Here))!.Tile);
        }

        // ---- the march (SettlingPass): by day toward the crossing, its camp wherever it stops ----

        readonly SettlingPass? march = SettlingPass.MarchOf(world, agent.Id);
        const double MarchCampHours = 3, PassWaterSlackPct = 0.2;
        const int KinSenseTiles = 16;

        bool OnTheMarch => march != null && Weather.MinutesUntilDark(world, world.Minute) > MarchCampHours * 60 && !Weather.IsDarkOut(world, world.Minute);

        /// Hunger is marched through; kin ahead on the way pull it on past the dusk halt and all but Critical (GLOSSARY, "Settling pass").
        Next? March()
        {
            if (march == null) return null;
            var routes = march.ToExit(Id);
            bool committed = map.OnPass(Here);
            if (!committed)
            {
                if (Weather.IsDarkOut(world, world.Minute)) return null;
                bool pulled = KinNear().Exists(k => routes.MinutesTo(k.Tile) < routes.MinutesTo(Here));
                if (!OnTheMarch && !pulled) return null;
                bool holds(Stat s) => pulled ? PrioritiesNow[s] == Priority.Critical
                    : PrioritiesNow[s] >= Priority.Need && !(s == Stat.Food && PrioritiesNow[s] == Priority.Need);
                if (Ladder.Any(holds)) return null;
            }
            if (!routes.Reaches(Here) || routes.RouteBack(Here) is not [var to, ..]) return null;
            if (!committed && map.OnPass(to) && (!march.MayEnterThePass || Body.CoreTempF < WarmAgainCoreF || Body.HydrationPct < WaterAgainPct - PassWaterSlackPct))
                return null;
            return StepTo(Map.Directions.First(d => Map.Step(Here, d) == to));
        }

        List<Agent>? kinNear;

        List<Agent> KinNear() => kinNear ??= march == null ? []
            : [.. Nearby.People(world).Where(k => MapGen.Manhattan(k.Tile, Here) <= KinSenseTiles && Fauna.IsCompany(agent, k))];

        // ---- the ladder ----

        StatPriorities? bodyWants;

        /// The body's own ladder; food is seen to (its hysteresis) only by a plan at Need: at Want it stocks camp, and eats there.
        StatPriorities BodyWants => bodyWants ??= Survival.Priorities.OfBody(Body, Stats, mind.TargetFatKg, world,
            s => mind.Plan is { } p && p.Stat == s && (s is not (Stat.Water or Stat.Food) || p.Priority >= Priority.Need));

        StatPriorities Priorities() => BodyWants with
        {
            Warmth = OnTheMarch ? BodyWants.Warmth : WarmthNow(),
            Water = OnTheMarch || BodyWants.Water > Priority.None || !StockWanted(WaterStock) ? BodyWants.Water : Priority.Want,
        };

        /// The core and the fire at the fire site; short of tonight's fire, a Need only when gathering the shortfall takes the light left.
        Priority WarmthNow()
        {
            var site = FireSite;
            bool seeingTo = mind.Plan?.Stat == Stat.Warmth, needHeld = seeingTo && mind.Plan!.Priority >= Priority.Need;
            double fireHours = RememberedLeftAt(site) + ForecastAt(site, 0).Hours, tonightHours = TonightHours() - NightSlackHours;
            int lightLeftMinutes = Weather.MinutesUntilDark(world, world.Minute);
            double gatheringMinutes = fireHours < tonightHours && lightLeftMinutes > 0 && !needHeld ? GatheringMinutes(site) : 0;
            return WarmthPriority(site == Here ? Body.CoreTempF : CoreAtCampF(), seeingTo, fireHours, tonightHours, lightLeftMinutes, gatheringMinutes, needHeld);
        }

        double GatheringMinutes(TileId site)
        {
            var plan = FirePlan(site, TonightHours());
            if (plan.Impossible == null && plan.Lacking.Count > 0) return double.PositiveInfinity;
            return plan.ForecastMinutes + ToSite(site).MinutesTo(Here, double.PositiveInfinity);
        }

        bool StockWanted(Req stock) => StockShort(stock) > 1e-6 && !Weather.IsDarkOut(world, world.Minute);

        IReadOnlyDictionary<Resource, double>? CampPile => AtCamp ? (PileHere is { } p ? Items.KgByResource(p) : null) : memory.Places.GetValueOrDefault(Camp)?.Pile;

        static double Units(Req req, IReadOnlyDictionary<Resource, double>? kg) => kg == null ? 0 : req.AnyOf.Sum(r => kg.GetValueOrDefault(r) * req.PerKg(r));

        internal double StockShort(Req stock) => stock.Amount - Units(stock, CampPile) - Units(stock, Items.KgByResource(pack));

        /// Hours until the sky is next light enough to see by, through the coming night if it is still day.
        double HoursToDaylight() => (Weather.MinutesUntilDark(world, world.Minute) + TonightMinutes()) / 60.0;

        double TonightHours() => TonightMinutes() / 60.0;

        int TonightMinutes()
        {
            long dusk = world.Minute + Weather.MinutesUntilDark(world, world.Minute);
            return Weather.MinutesUntilDaylight(world, dusk);
        }

        readonly Dictionary<(TileId, double), (FireForecast Forecast, bool Lit)> forecasts = [];

        FireForecast ForecastAt(TileId site, double hoursWanted) => SiteForecast(site, hoursWanted).Forecast;

        /// From away, a new pit and the pile as remembered, for the hours the fire remembered there leaves wanting; lit if it outlasts the walk back.
        (FireForecast Forecast, bool Lit) SiteForecast(TileId site, double hoursWanted)
        {
            hoursWanted = Math.Max(0, hoursWanted - RememberedLeftAt(site));
            if (forecasts.TryGetValue((site, hoursWanted), out var known)) return known;
            FireState? pit;
            Inventory fuel;
            if (site == Here) (pit, fuel) = (PitHere, PackWith(PileHere));
            else (pit, fuel) = (null, PackWithRemembered(memory.Places.GetValueOrDefault(site)));
            bool lit = pit != null ? Fire.IsActive(pit) || pit.HasEmbers : OutlastsTheWalk(site);
            var ask = new FireAsk(pit, PitType.Open, fuel, Starter ?? (lit && pit == null ? Fire.Starters[0] : null), hoursWanted);
            // Fuel goes on a fire still lit: the strike's tinder the forecast asks of a new pit is never lacked.
            if (lit && pit == null && mind.FireForecasts.Of(ask with { HoursWanted = 1 }).Missing.FirstOrDefault(n => n.Kind == FireNeedKind.Tinder) is { } tinder)
                Items.AddKg(fuel, tinder.AnyOf[0], tinder.Kg);
            return forecasts[(site, hoursWanted)] = (mind.FireForecasts.Of(ask), lit);
        }

        ToolType? starter;
        bool starterRead;
        ToolType? Starter
        {
            get
            {
                if (!starterRead) (starter, starterRead) = (Fire.BestStarter(world, agent, pack, pack.Gear) is { } g ? Items.Def(g).Tool : null, true);
                return starter;
            }
        }

        Inventory PackWith(Inventory? pile)
        {
            var all = Items.CopyResources(pack);
            if (pile != null) Items.AddAll(all, Items.CopyResources(pile));
            return all;
        }

        /// The pack with a pile as remembered, its weights in the pieces they would be fetched in.
        Inventory PackWithRemembered(TileMemory? seen)
        {
            var all = Items.CopyResources(pack);
            foreach (var (r, kg) in seen?.Pile ?? new SortedDictionary<Resource, double>())
                Items.AddKg(all, r, kg, seen!.PileWet?.GetValueOrDefault(r) is double wet and > 0 ? [new HeldEffect(EffectKind.Wet, wet, false)] : null);
            return all;
        }

        double CoreAtCampF() => AtCamp ? Body.CoreTempF : CoreAfterF(WalkLegs(Here, Camp));

        double CoreAfterF(IEnumerable<(Hold, TileId, int)> legs) => Sim.CoreAfterF(world, Id, legs.ToList());

        /// A leg on each tile it leaves: from here by the routes out, from elsewhere by the routes in to where it goes.
        IEnumerable<(Hold, TileId, int)> WalkLegs(TileId from, TileId to)
        {
            if (from == to) yield break;
            var routes = from == Here ? FromHere() : ToSite(to);
            var end = from == Here ? to : from;
            if (!routes.Reaches(end)) yield break;
            var path = from == Here ? routes.RouteTo(end) : routes.RouteBack(end);
            var at = from;
            foreach (var next in path)
            {
                yield return (Activities.HoldOf<Travel>(), at, Trip.StepMinutes(world, Id, at, next));
                at = next;
            }
        }

        // ---- warmth: a fire at the site that lasts the night, and a core warmed beside it; at a new site with all at hand, it waits for the dark ----

        Pursuit ForWarmth(Priority priority)
        {
            var plan = FirePlan(FireSite, HoursWanted(priority));
            var step = AtFire(plan, priority) ?? NextLeaf(plan, end: StepVerb.Fire);
            if (step == null && priority >= Priority.Need && plan.Impossible is { } impossible) return Pursuit.Cannot($"a fire, without {impossible}");
            step ??= plan.Missing.Count > 0 ? Explore() : null;
            if (step is { } s) return s with { ForecastMinutes = plan.ForecastMinutes };
            return plan.Missing.Count > 0 ? Pursuit.Lacking($"{string.Join(", ", plan.Missing)}, with nowhere to look") : NoStep();
        }

        TileId? fireSite;

        /// The warmth plan's Fire step. Making the plan: camp, or here when the body cannot make it back warm (Critical, no
        /// way there, the walk's core forecast at or below ColdLineF). A fire lit here never makes this camp.
        TileId FireSite => fireSite ??= mind.Plan?.Stat == Stat.Warmth && mind.Steps.LastOrDefault(s => s.Verb == StepVerb.Fire) is { } fire ? fire.At
            : !AtCamp && (CorePriority(Body.CoreTempF, false) == Priority.Critical || !ToSite(Camp).Reaches(Here) || CoreAtCampF() <= ColdLineF) ? Here : Camp;

        bool AtFireSite => Here == FireSite;

        double HoursWanted(Priority priority) => TonightHours() + (priority == Priority.Want ? SpareFireHours : 0);

        /// The all of a fire: what the fire forecast names missing (tinder for StrikesPerFire strikes), and a refused strike's lack.
        Tree FirePlan(TileId site, double hoursWanted)
        {
            // A site it cannot walk to has no fire for it: a lame body makes its fire where it lies.
            if (!ToSite(site).Reaches(Here)) return Impossible(site, "a way to the site");
            var (forecast, lit) = SiteForecast(site, hoursWanted);
            // A fire burning while it fetches by night: an hour out must bring more than an hour of fire.
            double shortHours = Math.Max(hoursWanted - RememberedLeftAt(site) - forecast.Hours, 1.0 / 60);
            bool burnsMeanwhile = lit && Weather.IsDarkOut(world, world.Minute);
            var reqs = new List<Req>();
            foreach (var need in forecast.Missing)
                switch (need.Kind)
                {
                    case FireNeedKind.Starter or FireNeedKind.Tinder when lit: break;
                    case FireNeedKind.Starter: return Impossible(site, "a fire starter");
                    case FireNeedKind.Tinder:
                        double odds = Math.Max(LeastStrikePct, Starter is ToolType tool ? Fire.StartOdds(world, agent, tool, Fire.TinderToStrike(pack, need.Kg)).TotalPct : 0);
                        reqs.Add(NeedReq(need, need.Kg * Math.Clamp(StrikesPerFire / odds, MinStrikes, MaxStrikes), 0));
                        break;
                    default:
                        reqs.Add(NeedReq(need, need.Kg, burnsMeanwhile ? need.Kg / shortHours : 0));
                        break;
                }
            if (!lit && forecast.Strike != null && Here == site && StrikeHere(forecast) is { Refused: { } refused })
            {
                bool onPile = PileHere is { } pile && Items.Have(pile, forecast.Strike.Tinder) > DustKg;
                if (!(refused.Missing is MissingResource || onPile && TinderTooWet(refused))) return Impossible(site, "a strike it may make");
                if (!onPile && refused.Missing is MissingResource m) reqs.Add(Of(m));
            }
            if (!lit && forecast.Strike == null && forecast.Missing.Count == 0) return Impossible(site, "room to strike a fire");
            return Build(site, reqs);
        }

        (StartFire Act, Refusal? Refused)? StrikeHere(FireForecast forecast) =>
            Starter is ToolType tool && forecast.Strike is { } s ? Pick<StartFire>(f => f.Tool == tool, f => Fire.StrikeFromPack(f, pack, s)) : null;

        /// The camp of the person it thinks best of (above KeepCampOpinion) with a lower id than its own (the player's is lowest), kept as its own: a chain of them ends.
        TileId? KeptCamp()
        {
            if (mind.LearnedOpinions is not { } learned) return null;
            var best = learned.Keys.Where(k => k.CompareTo(Id) < 0).Select(world.Agents.GetValueOrDefault).OfType<Agent>().Where(a => a.Mind is PersonMind && Sim.IsAlive(a))
                .Select(a => (Who: a, Opinion: Opinion.Of(agent, a))).Where(x => x.Opinion > KeepCampOpinion)
                .OrderByDescending(x => x.Opinion).ThenBy(x => x.Who.Id).FirstOrDefault();
            return best.Who is { } kept ? Memories.CampOf(world, kept) : null;
        }

        /// Only on purpose: with no camp, or its camp out of reach before a cold night (by day, no way home it knows, or the
        /// walk home ends after dark with its core forecast at or below ColdLineF). Not while it keeps a kept camp, nor on the march.
        Next? MakeCamp()
        {
            if (march != null || PrioritiesNow.Worst >= Priority.Need || mind.Camp != null && !CampOutOfReachTonight()) return null;
            return Allowed<Make>(m => MakesIt(m, Recipes.MakeCamp.Id)) is { } make ? new(make, Verbs.UntilDoneMinutes, Recipes.MakeCamp.Minutes) : null;
        }

        bool CampOutOfReachTonight()
        {
            if (AtCamp || KeptCamp() != null) return false;
            int lightLeftMinutes = Weather.MinutesUntilDark(world, world.Minute);
            return lightLeftMinutes > 0 && (!ToSite(Camp).Reaches(Here) || ToSite(Camp).MinutesTo(Here, double.PositiveInfinity) > lightLeftMinutes && CoreAtCampF() <= ColdLineF);
        }

        Next? AtFire(Tree plan, Priority priority)
        {
            if (Here != plan.Site) return null;
            bool wanted = Cold || Weather.IsDarkOut(world, world.Minute);
            if (wanted && Light(HoursWanted(priority)) is { } light) return light;
            if (wanted && Tend(HoursWanted(priority)) is { } tend) return tend;
            if (BurningHere && Cold) return RestHere();
            return plan.Leaves.FirstOrDefault(l => l.Tile == Here && l.Via == Via.PickUp) is { } makings ? Do(makings, plan.Wants) : null;
        }

        /// No fire lit at the fire site: struck when the forecast lacks nothing, or, cold, gives any hours; tinder on the pile taken first.
        Next? Light(double hoursWanted)
        {
            if (!AtFireSite || LitHere) return null;
            var forecast = ForecastAt(Here, hoursWanted);
            if (!(forecast.Missing.Count == 0 || Cold && forecast.Hours > 0) || StrikeHere(forecast) is not var (strike, refused)) return null;
            if (refused == null) return new(strike, 1, 1);
            var tinder = forecast.Strike!.Tinder;
            return (refused.Missing is MissingResource || TinderTooWet(refused)) && PileHere is { } pile && Items.Have(pile, tinder) > DustKg ? Take(tinder, Items.Have(pile, tinder), []) : null;
        }

        /// The forecast judged the tinder mixed with the pile's, and the pile's taken into the pack wets or dries it by weight.
        static bool TinderTooWet(Refusal refused) => refused.Missing is MissingState { Lack: Lack.DryMaterial };

        /// A lit fire here short of the hours wanted: the fire forecast's Next goes on, from the pack or picked up off the pile.
        Next? Tend(double hoursWanted)
        {
            if (!LitHere || FireHereHours >= hoursWanted || ForecastAt(Here, 0).Next is not { } next) return null;
            if (Items.Have(pack, next.Fuel) > DustKg
                && Allowed<AddFuel>(f => f.Fuel == next.Fuel, f => f with { Kg = Math.Min(next.Kg, Items.Have(pack, next.Fuel)) }) is { } add)
                return new(add, 1, 1);
            if (PileHere is not { } pile || Items.Have(pile, next.Fuel) <= DustKg) return null;
            return Take(next.Fuel, Math.Min(Items.Have(pile, next.Fuel), Math.Max(next.Kg, Math.Min(RoomKg, PickUpFuelKg))), []);
        }

        double RememberedLitHours(TileId site) => memory.Places.GetValueOrDefault(site)?.LitHoursLeftAt(world.Minute) ?? 0;

        bool OutlastsTheWalk(TileId site) => RememberedLitHours(site) * 60 > ToSite(site).MinutesTo(Here, double.PositiveInfinity);

        double RememberedLeftAt(TileId site) => site != Here && OutlastsTheWalk(site) ? RememberedLitHours(site) : 0;

        Next? LightOrTend(double hoursWanted) => Light(hoursWanted) ?? Tend(hoursWanted);

        // ---- the trip kit ----

        /// Setting out from camp: what lies above the kit goes on the camp pile, heaviest first, then the gear outside it;
        /// a kit piece the pack lacks is taken off the pile. Gear that carries (a bag, a waterskin) stays and is never taken.
        Next? PackKit(IReadOnlyList<Leaf> trip)
        {
            if (PutDownSpare(new HashSet<Resource>()) is { } spare) return spare;
            var kit = KitGear(trip);
            bool InKit(Gear g) => kit.Any(k => ReferenceEquals(k, g));
            foreach (var g in pack.Gear.Where(g => !InKit(g) && !Carries(g)).OrderBy(g => g.Kind))
                if (Allowed<PutDownGear>(p => p.Gear == g.Kind) is { } down) return new(down, 1, 1);
            foreach (var g in kit.Where(g => !pack.Gear.Contains(g)))
                if (Allowed<PickUpGear>(u => u.Gear == g.Kind) is { } take) return new(take, 1, 1);
            return null;
        }

        static bool Carries(Gear g) => Items.Def(g).CapacityBonusKg > 0 || Items.Def(g).Capabilities.Contains(Capability.WaterContainer);

        /// The best weapon, the surest starter, the tools the trip's leaves need and one cutting tool: each from the pack,
        /// or, at camp with none in the pack, off the camp pile.
        List<Gear> KitGear(IReadOnlyList<Leaf> trip)
        {
            var piled = AtCamp ? PileHere?.Gear ?? [] : [];
            var kit = new List<Gear>();
            void Fill(Func<IEnumerable<Gear>, Gear?> best)
            {
                if ((best(pack.Gear) ?? best(piled)) is { } g && !kit.Any(k => ReferenceEquals(k, g))) kit.Add(g);
            }
            Fill(Combat.BestWeapon);
            Fill(gear => Fire.BestStarter(world, agent, pack, gear));
            foreach (var tool in ToolsFor(trip))
                Fill(gear => gear.Where(g => Items.Def(g).Tool == tool && Items.Works(g)).OrderByDescending(Items.ChopFactor).FirstOrDefault());
            if (!kit.Any(Cuts)) Fill(gear => gear.Where(Cuts).OrderBy(Items.WeightKg).FirstOrDefault());
            return kit;
        }

        static bool Cuts(Gear g) => Items.Works(g) && Items.Def(g).Capabilities.Contains(Capability.Cutting);

        /// A tree is felled with an axe; a stock item that needs a tool is worked with it. Butchering's blade is the kit's cutting tool.
        IEnumerable<ToolType> ToolsFor(IEnumerable<Leaf> trip) => trip.Where(l => l.Via == Via.Gather)
            .SelectMany(l => Pools.Def(world, new PoolId(l.Tile, l.Index)) switch
            {
                TreePool => [ToolType.Axe],
                StockPool stock => stock.Items.Where(x => l.For.AnyOf.Contains(x.Resource) && x.RequiresTool != null).Select(x => x.RequiresTool!.Value),
                _ => [],
            }).Distinct();

        IReadOnlyDictionary<Resource, double>? kitKg;

        /// Water, food densest first, the dressings it keeps, tinder for KitStrikes strikes surest first; nothing else.
        IReadOnlyDictionary<Resource, double> KitKg()
        {
            if (kitKg != null) return kitKg;
            var kg = new Dictionary<Resource, double> { [Resource.Water] = KitWaterL };
            double kcal = KitFoodKcal;
            foreach (var food in FoodResources.Where(r => Items.Resources[r].KcalPerKg > 0).OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r))
            {
                kg[food] = Math.Min(Items.Have(pack, food), kcal / Items.Resources[food].KcalPerKg);
                kcal -= kg[food] * Items.Resources[food].KcalPerKg;
            }
            int dressings = DressingsKept;
            foreach (var remedy in DressingsInPack())
            {
                double have = Items.Have(pack, remedy);
                bool discrete = Items.IsDiscrete(remedy);
                double unitKg = discrete ? have / Items.Count(pack, remedy) : Remedies.DoseKg(remedy)!.Value;
                int units = Math.Min(dressings, discrete ? Items.Count(pack, remedy) : (int)((have + Items.SliverKg) / unitKg));
                kg[remedy] = Math.Min(have, units * unitKg);
                dressings -= units;
            }
            double tinderKg = KitStrikes * Verbs.TinderKg;
            foreach (var tinder in Items.KgByResource(pack).Keys.Where(Fire.IsTinder)
                .OrderByDescending(r => Starter is ToolType t ? Fire.StartOdds(world, agent, t, r).TotalPct : 0).ThenBy(r => r))
            {
                kg[tinder] = Math.Min(Items.Have(pack, tinder), tinderKg);
                tinderKg -= kg[tinder];
            }
            return kitKg = kg;
        }

        double SpareKg(Resource r) => Math.Max(0, Items.Have(pack, r) - KitKg().GetValueOrDefault(r));

        Next? PutDownSpare(ISet<Resource> keep)
        {
            var (r, kg) = Items.KgByResource(pack).Keys.Where(r => !keep.Contains(r) && SpareKg(r) > DustKg)
                .Select(r => (r, Kg: Items.WouldMoveKg(pack, r, SpareKg(r)))).OrderByDescending(x => x.Kg).ThenBy(x => x.r).FirstOrDefault();
            return kg > DustKg && Allowed<PutDown>(p => p.Resource == r && p.Into == null, p => p with { Kg = kg }) is { } put ? new(put, 1, 1) : null;
        }

        // ---- water: drink to the satisfied line, or carry a day's water ----

        Pursuit ForWater(Priority priority)
        {
            if (priority == Priority.Want && BodyWants.Water == Priority.None) return StockCamp(WaterStock, Stat.Water);
            if (InHand(Stat.Water) is { } quick) return quick;
            // One of: snow melted on a fire at camp, or, to drink now, a walk to water it remembers (the planner's choice).
            var fire = FirePlan(Camp, MeltFireHours);
            double meltMinutes = MeltTripMinutes(fire);
            var water = priority == Priority.Want ? null : WaterSource(priority);
            double pileMinutes = priority > Priority.Want && !AtCamp && memory.Places.GetValueOrDefault(Camp)?.Pile?.GetValueOrDefault(Resource.Water) > DustKg
                ? FromHere().MinutesTo(Camp, double.PositiveInfinity) : double.PositiveInfinity;
            if (water is TileId w && RoundTripMinutes(w) < Math.Min(meltMinutes, pileMinutes)) return WalkTo(w) is { } go ? go with { ForecastMinutes = RoundTripMinutes(w), At = w } : null;
            if (pileMinutes < meltMinutes) return WalkTo(Camp) is { } back ? back with { ForecastMinutes = pileMinutes, At = Camp } : null;
            if (meltMinutes < double.PositiveInfinity) return (Light(MeltFireHours) ?? NextLeaf(fire)) is { } step ? step with { ForecastMinutes = meltMinutes } : NoStep();
            return LookFor("water", priority);
        }

        double MeltTripMinutes(Tree fire) => fire.Missing.Count > 0 || !SnowAt(Camp) ? double.PositiveInfinity
            : FromHere().MinutesTo(Camp, double.PositiveInfinity) + fire.ForecastMinutes + MeltMinutes();

        /// What is carried goes on the camp pile, the shortfall is fetched (water melted at camp too), and what it carries goes home.
        Pursuit StockCamp(Req stock, Stat stat)
        {
            if (AtCamp && Unload(stock) is { } put) return put;
            Next? home = Units(stock, Items.KgByResource(pack)) > 1e-6 ? Home() : null;
            double shortUnits = StockShort(stock);
            if (shortUnits <= 1e-6 || Weather.IsDarkOut(world, world.Minute)) return home;
            var fire = stat == Stat.Water ? FirePlan(Camp, MeltFireHours) : null;
            double meltMinutes = fire != null ? MeltTripMinutes(fire) : double.PositiveInfinity;
            if (GatherSite(stock with { Amount = shortUnits }, stat, Priority.Want, site: Camp) is var (tile, leaf)
                && RoundTripMinutes(tile) + leaf.WorkMinutes is var tripMinutes && tripMinutes < meltMinutes)
            {
                if (Fits(leaf, RoomKg)) return (tile == Here ? Do(leaf) : WalkTo(tile)) is { } s ? s with { ForecastMinutes = tripMinutes, At = tile, Trip = [leaf] } : home;
                if (!AtCamp) return home;
                return MakeRoom(stock.AnyOf.ToHashSet()) is { } room ? room : NoStep();
            }
            if (fire != null && meltMinutes < double.PositiveInfinity)
                return ((AtCamp ? MeltHere() : null) ?? Light(MeltFireHours) ?? NextLeaf(fire)) is { } m ? m with { ForecastMinutes = meltMinutes } : NoStep();
            return home ?? LookFor(stock.Name, Priority.Want);
        }

        double RoundTripMinutes(TileId t) => FromHere().Minutes[t] + ToSite(Camp).MinutesTo(t, FromHere().Minutes[t]);

        Next? Unload(Req stock) => Items.KgByResource(pack).Where(x => x.Value > DustKg && stock.AnyOf.Contains(x.Key))
            .Select(x => Allowed<PutDown>(p => p.Resource == x.Key && p.Into == null)).FirstOrDefault(p => p != null) is { } down ? new(down, 1, 1) : null;

        Next? Home() => GoTo(Camp);

        Next? GoTo(TileId site, StepVerb verb = StepVerb.Go) => Here != site && WalkTo(site) is { } go
            ? go with { At = site, ForecastMinutes = ToSite(site).MinutesTo(Here, double.PositiveInfinity), Steps = [new PlanStep(verb, site)] } : null;

        /// The camp's shortfalls in ladder order (warmth's fuel while warmth wants it, water, food); CampShort leaves out what is carried.
        IEnumerable<(Stat Stat, Req Req, double ShortUnits, double CampShortUnits)> CampShortfalls()
        {
            var carried = Items.KgByResource(pack);
            var fuel = PrioritiesNow[Stat.Warmth] > Priority.None ? ForecastAt(Camp, HoursWanted(Priority.Want)).Missing : [];
            foreach (var need in fuel.Where(n => n.Kind != FireNeedKind.Starter))
            {
                var req = NeedReq(need, need.Kg, 0);
                yield return (Stat.Warmth, req, need.Kg, need.Kg + Units(req, carried));
            }
            yield return (Stat.Water, WaterStock, StockShort(WaterStock), WaterStock.Amount - Units(WaterStock, CampPile));
            yield return (Stat.Food, FoodStock, StockShort(FoodStock), FoodStock.Amount - Units(FoodStock, CampPile));
        }

        /// Walking home with nothing at Need: the room left filled from the pile underfoot, the camp's shortfalls in ladder
        /// order; something carried goes down only for what ranks a whole rung above it (strike makings and the trip kit never), so nothing swaps back.
        Next? TopUp()
        {
            if (PileHere is not { } pile) return null;
            var shortfalls = CampShortfalls().ToList();
            int RungOf(Resource r) => shortfalls.Where(x => x.CampShortUnits > 1e-6 && x.Req.AnyOf.Contains(r)).Select(x => Array.IndexOf(Ladder, x.Stat)).DefaultIfEmpty(int.MaxValue).Min();
            foreach (var (stat, req, shortUnits, _) in shortfalls.Where(x => x.ShortUnits > 1e-6))
                foreach (var r in req.AnyOf.Where(r => Items.Have(pile, r) > DustKg).OrderByDescending(req.PerKg).ThenBy(r => r))
                {
                    double kg = Math.Min(Items.Have(pile, r), shortUnits / req.PerKg(r));
                    if (Pick<PickUp>(p => p.Resource == r && p.From == null, p => p with { Kg = kg }) is not var (take, refused)) continue;
                    if (refused == null && RoomKg > DustKg) return new(take, 1, 1);
                    if (refused != null && refused.Missing is not MissingState { Lack: Lack.PackRoomKg }) continue;
                    int rung = Array.IndexOf(Ladder, stat);
                    var lower = Items.KgByResource(pack).Where(x => SpareKg(x.Key) > DustKg && !Fire.IsStrikeMaking(x.Key) && RungOf(x.Key) > rung)
                        .OrderByDescending(x => RungOf(x.Key)).ThenByDescending(x => x.Value).ThenBy(x => x.Key).Select(x => x.Key).Cast<Resource?>().FirstOrDefault();
                    if (lower is not Resource down) continue;
                    double spareKg = SpareKg(down), freeKg = Math.Min(spareKg, kg - RoomKg);
                    if (freeKg <= 0 || Items.WouldMoveKg(pack, down, freeKg) <= 0) freeKg = spareKg;
                    if (Allowed<PutDown>(p => p.Resource == down && p.Into == null, p => p with { Kg = freeKg }) is { } put) return new(put, 1, 1);
                }
            return null;
        }

        /// Water as remembered (Work.WaterAt), not snow, which a person melts at camp: the planner's choice.
        TileId? WaterSource(Priority priority)
        {
            var here = FromHere();
            Source? At(TileId t) => here.Reaches(t) && Work.WaterAt(View, t, Body) is { KcalPerUnit: 0 } s ? s : null;
            bool Passes(TileId t) => Survives(t, Work.DrinkMinutes, Activities.HoldOf<Drink>(), Camp);
            ToSite(Camp);
            var ask = Ask(Stat.Water, priority, (WaterAgainPct - Body.HydrationPct) * Survival.Body.MaxHydrationMlOf(Body));
            var plan = Planner.Choose(world, Id, View, ask, At, accept: Passes);
            return plan.At is TileId t && t != Here ? t : null;
        }

        /// For a plan away from water: its time limit's water, at least a draught, from camp or a fire already burning.
        Next? WaterForTrip()
        {
            if (mind.Plan is not { } plan || plan.Stat == Stat.Water || mind.Steps.Skip(1).FirstOrDefault() is { } to && memory.Places.GetValueOrDefault(to.At)?.Water == true) return null;
            double shortL = TripWaterL(plan) - Items.Have(pack, Resource.Water);
            if (shortL <= DustKg) return null;
            if (PileHere is { } s && Items.Have(s, Resource.Water) > DustKg) return Take(Resource.Water, Math.Min(shortL, Items.Have(s, Resource.Water)), []);
            if (StationHere is { } st && TakeWater(st) is { } take) return take;
            return BurningHere && PrioritiesNow.Worst < Priority.Critical ? MeltHere() : null;
        }

        double TripWaterL(NpcPlan plan) => Math.Min(KitWaterL, Math.Max(Work.MaxDrinkLiters, Survival.Body.WaterLossMlPerMinute(Body, sleeping: false) * plan.TimeLimitMinutes / 1000));

        /// Minutes alone (no kcal earning rate), no herd, no noise (its memory is its own). Build FromHere and ToSite(Camp) first:
        /// a route search inside the planner's callbacks would take a fresh scratch.
        Asking Ask(Stat stat, Priority priority, double amount)
        {
            if (march == null && Travelling.Companions(world, agent).Count > 0)
                return new(stat, priority, Math.Max(1, amount), double.PositiveInfinity, Travelling.Cohesion, KinAt: t => Fauna.KinAt(world, agent, t), Noise: 0);
            var kin = KinNear();
            return new(stat, priority, Math.Max(1, amount), double.PositiveInfinity, Cohesion: kin.Count > 0 ? Travelling.Cohesion : 0,
                KinAt: t => kin.Count == 0 || kin.Exists(k => MapGen.Manhattan(k.Tile, t) <= 1), Noise: 0);
        }

        // ---- rest: sleep at camp, by its fire where there is one ----

        Pursuit ForRest(Priority priority)
        {
            if (priority == Priority.Want && !Weather.IsDarkOut(world, world.Minute)) return default;
            if (!AtFireSite)
            {
                double walk = ToSite(Camp).MinutesTo(Here, double.PositiveInfinity);
                bool canWalk = priority < Priority.Critical && Body.SleepDebtMinutes + walk + WalkReserveMinutes < SleepDebt.CollapseOnsetMinutes(Stats);
                FromHere();
                var rest = new Source(SleepDebt.RepayPerMinute(Stats, Body.SleepDebtMinutes) * Survival.Body.CoughSleepPct(Body));
                var ask = Ask(Stat.Rest, priority, Body.SleepDebtMinutes);
                var plan = Planner.Choose(world, Id, View, ask, t => t == Camp || t == Here && !canWalk ? rest : null, only: Camp);
                if (plan.At == Camp && WalkTo(Camp) is { } home) return home with { ForecastMinutes = walk, At = Camp };
                return SleepHere() is { } there ? there : Pursuit.Cannot("sleep here, too cold with no fire");
            }
            if (LightOrTend(HoursToDaylight()) is { } fire) return fire;
            return SleepHere() is { } sleep ? sleep : Pursuit.Cannot("sleep, too cold with no fire");
        }

        /// As long as the fire allows, or with no fire, as the cold allows.
        Next? SleepHere()
        {
            if (Allowed<Sleep>() is not { } sleep) return null;
            if (BurningHere)
            {
                int minutes = Math.Clamp((int)(FireHereHours * 60) - WakeBeforeOutMinutes, MinSleepMinutes, MaxSleepMinutes);
                return new(sleep, minutes, minutes);
            }
            for (int minutes = MaxSleepMinutes; minutes >= MinSleepMinutes; minutes /= 2)
                if (CoreAfterF([(Activities.HoldOf<Sleep>(), Here, minutes)]) > HypothermiaCoreF + ColdSleepBufferF) return new(sleep, minutes, minutes);
            return null;
        }

        // ---- health: dress a bleed or cleanse a festering wound from the pack, mend asleep by the fire, keep dressings made ----

        const int DressingsKept = 2;

        /// Bleeding out with no dressing: asleep by the fire at camp, or home to it while it bleeds, unless another stat is
        /// Critical too. At camp, a dressing made for an undressed wound, then DressingsKept in the pack while any harm is left.
        /// At Need (a festering wound, a bleed, a fever): a remedy made from what it carries, else the medicine foraged.
        Pursuit ForHealth(Priority priority)
        {
            if (TreatFromPack() is { } treat) return treat;
            if (priority == Priority.Critical)
            {
                if (Ladder.Any(s => s != Stat.Health && PrioritiesNow[s] == Priority.Critical)) return Pursuit.Lacking("a dressing, with another stat Critical");
                if (AtCamp) return BurningHere && SleepHere() is { } mend ? mend : Pursuit.Lacking("a dressing, or a fire to mend asleep by");
                if (Bleeding.IsBleeding(Body) && WalkTo(Camp) is { } home) return home with { ForecastMinutes = FromHere().MinutesTo(Camp, double.PositiveInfinity), At = Camp };
                return Pursuit.Lacking("a dressing, away from camp");
            }
            if (Infection.Festers(Body) && MakeRemedy(CleanserRecipes) is { } cleanser) return cleanser;
            bool dressingWanted = AtCamp ? UndressedWounds().Any() || DressingsCarried() < DressingsKept : priority >= Priority.Need && UndressedBleeds().Any();
            if (dressingWanted && MakeRemedy(DressingRecipes) is { } make) return make;
            if (priority < Priority.Need) return default;
            var raw = RawRemediesWanted().ToList();
            if (raw.Count == 0) return Pursuit.Lacking(Effects.Has(Body, EffectKind.Fever) ? "anything but time against a fever" : "a dressing or its makings");
            return ForageMedicine(raw, priority);
        }

        IEnumerable<Injury> UndressedWounds() => Body.Regions.SelectMany(r => r.Injuries).Where(i => i.IsOpen && i.Dressed == null);
        IEnumerable<Injury> UndressedBleeds() => UndressedWounds().Where(i => i.BleedingLevel > 0);

        static double Stanch(Resource remedy) => Remedies.DressingOf(remedy)!.StanchLevel;
        static double Cleanse(Resource remedy) => Remedies.DressingOf(remedy)!.CleanseLevel;

        /// Carried dressings that stanch and leave a wound dressed, strongest first.
        IEnumerable<Resource> DressingsInPack() => Items.KgByResource(pack).Keys
            .Where(r => Remedies.LeavesDressed(r) && Stanch(r) > 0 && Remedies.HasADose(pack, r))
            .OrderByDescending(Stanch).ThenBy(r => r);

        Next? TreatFromPack() => CleanseFromPack() ?? DressFromPack();

        /// The strongest carried dressing on the worst wound undressed, or on a bleed dressed with a weaker stancher; never over a cleanser.
        Next? DressFromPack()
        {
            foreach (var remedy in DressingsInPack())
                foreach (var (region, index) in Remedies.Targets(Body, remedy).Where(t => t.Region.Injuries[t.Index] is var i
                    && (i.Dressed is not { } on || i.BleedingLevel > 0 && Stanch(on.Remedy) < Stanch(remedy) && Cleanse(on.Remedy) <= 0)))
                    if (Use(remedy, region, index) is { } use) return use;
            return null;
        }

        /// The strongest carried cleanser on the worst festering wound; first a stronger one made, when the makings are carried
        /// (raw usnea is a weak cleanser, and the makings of a poultice).
        Next? CleanseFromPack()
        {
            if (!Infection.Festers(Body)) return null;
            var carried = Items.KgByResource(pack).Keys.Where(r => Remedies.DressingOf(r) is { CleanseLevel: > 0 } && Remedies.HasADose(pack, r))
                .OrderByDescending(Cleanse).ThenBy(r => r).ToList();
            double best = carried.Count > 0 ? Cleanse(carried[0]) : 0;
            foreach (var r in CleanserRecipes.Where(r => Cleanse(r.Result.Resource!.Value) > best))
                if (Allowed<Make>(m => MakesIt(m, r.Id)) is { } make) return new(make, Verbs.UntilDoneMinutes, r.Minutes);
            foreach (var remedy in carried)
                foreach (var (region, index) in Remedies.Targets(Body, remedy).Where(t => t.Region.Injuries[t.Index].Festers))
                    if (Use(remedy, region, index) is { } use) return use;
            return null;
        }

        Next? Use(Resource remedy, Region region, int index)
        {
            return Allowed<UseRemedy>(u => u.Remedy == remedy && u.Region == region.Name && u.Injury == index) is { } use ? new(use, Work.DressMinutes, Work.DressMinutes) : null;
        }

        int DressingsCarried() => DressingRecipes.Sum(r => Items.Count(pack, r.Result.Resource!.Value));

        static readonly Recipe[] DressingRecipes = [.. Recipes.ByHand
            .Where(r => r.Result.Resource is Resource res && Remedies.LeavesDressed(res) && Stanch(res) > 0)
            .OrderByDescending(r => Stanch(r.Result.Resource!.Value)).ThenBy(r => r.Id, StringComparer.Ordinal)];

        static readonly Recipe[] CleanserRecipes = [.. Recipes.ByHand
            .Where(r => r.Result.Resource is Resource res && Remedies.DressingOf(res) is { CleanseLevel: > 0 })
            .OrderByDescending(r => Cleanse(r.Result.Resource!.Value)).ThenBy(r => r.Id, StringComparer.Ordinal)];

        /// The raw medicines that would answer what is wrong now: cleansers for a festering wound, stanchers for an undressed bleed.
        IEnumerable<Resource> RawRemediesWanted()
        {
            bool festers = Infection.Festers(Body), bleeds = UndressedBleeds().Any();
            return Items.Resources.Where(x => x.Value.Dressing is { DoseKg: > 0 } d && (festers && d.CleanseLevel > 0 || bleeds && d.StanchLevel > 0))
                .Select(x => x.Key).Order();
        }

        Pursuit ForageMedicine(IReadOnlyList<Resource> raw, Priority priority)
        {
            var req = new Req("medicine", raw, _ => 1, raw.Max(r => Remedies.DressingOf(r)!.DoseKg!.Value), ForageFocus.Medicine);
            if (GatherSite(req, Stat.Health, priority) is not var (tile, leaf)) return LookFor("medicine", priority);
            var step = tile == Here ? Do(leaf) : WalkTo(tile);
            double trip = FromHere().Minutes[tile] + leaf.WorkMinutes;
            return step is { } s ? s with { ForecastMinutes = trip, At = tile, Trip = [leaf] } : NoStep();
        }

        Next? MakeRemedy(Recipe[] recipes)
        {
            foreach (var r in recipes)
                if (Pick<Make>(m => MakesIt(m, r.Id)) is (var make, null)) return new(make, Verbs.UntilDoneMinutes, r.Minutes);
            return null;
        }

        // ---- dirty: wash here, or where the view says there is water or snow to wash in ----

        Next? WashHere() => Allowed<Wash>() is { } wash ? new(wash, Work.WashMinutes, Work.WashMinutes) : null;

        /// Refused for want of water only, a trip to where it forecasts washing water (Work.WashingWaterAt).
        Next? ForWash(Priority priority)
        {
            if (Pick<Wash>() is not var (wash, refused)) return null;
            if (refused == null) return new(wash, Work.WashMinutes, Work.WashMinutes);
            if (refused.Missing is not MissingResource) return null;
            var here = FromHere();
            ToSite(Camp);
            Source? At(TileId t) => t != Here && here.Reaches(t) && Work.WashingWaterAt(View, t) ? new Source(1) : null;
            bool Passes(TileId t) => Survives(t, Work.WashMinutes, Activities.HoldOf<Wash>(), Camp);
            TileId? to = Planner.Choose(world, Id, View, Ask(Stat.Dirty, priority, Work.WashMinutes), At, accept: Passes).At;
            if (to is not TileId t || t == Here) return null;
            double trip = here.Minutes[t] + ToSite(Camp).MinutesTo(t, here.Minutes[t]) + Work.WashMinutes;
            return WalkTo(t) is { } go ? go with { ForecastMinutes = trip, At = t } : null;
        }

        Next? WashBeforeIdling() => Effects.Severity(Body, EffectKind.Dirty) > 0 ? WashHere() : null;

        // ---- food: eat what is in hand, or go and get it ----

        /// At Want, a meal at camp when the body has room for one, else the camp's stock: food gathered away is brought home.
        Pursuit ForFood(Priority priority)
        {
            if (priority == Priority.Want)
                return AtCamp && MealRoomKcal() >= Verbs.MealKcal && EatToHand() is { } meal ? meal : StockCamp(FoodStock, Stat.Food);
            if (EatToHand() is { } eat) return eat;
            if (GatherSite(FoodReq(MealKcal()), Stat.Food, priority) is not var (tile, leaf))
                return LookFor("food", priority);
            var step = tile == Here ? Do(leaf) : WalkTo(tile);
            double trip = FromHere().Minutes[tile] + (ToSite(Camp).Reaches(tile) ? ToSite(Camp).Minutes[tile] : 0) + leaf.WorkMinutes + CookMinutes(leaf);
            return step is { } s ? s with { ForecastMinutes = trip, At = tile, Trip = [leaf] } : NoStep();
        }

        /// Each tile's quickest leaf (Offers) pays its units over its work: the planner's choice.
        (TileId Tile, Leaf Leaf)? GatherSite(Req req, Stat stat, Priority priority, TileId? site = null)
        {
            var here = FromHere();
            ToSite(Camp);
            var leaves = new Dictionary<TileId, Leaf?>();
            Leaf? LeafAt(TileId t)
            {
                if (leaves.TryGetValue(t, out var known)) return known;
                Leaf? found = null;
                if (here.Reaches(t))
                {
                    foreach (var leaf in Offers(t, req, req.Amount, here.Minutes[t], site))
                        if (found == null || Rate(leaf) > Rate(found)) found = leaf;
                    if (Hunt(t, req, (int)here.Minutes[t]) is { } hunt && (found == null || Rate(hunt) > Rate(found))) found = hunt;
                }
                return leaves[t] = found;
            }
            static double Rate(Leaf l) => l.Units / Math.Max(1, l.WorkMinutes);
            bool Passes(TileId t) => Survives(t, LeafAt(t)!.WorkMinutes, HoldFor(LeafAt(t)!), Camp);
            var plan = Planner.Choose(world, Id, View, Ask(stat, priority, req.Amount), t => LeafAt(t) is { } l ? new Source(Rate(l)) : null,
                accept: Passes);
            return plan.At is TileId at ? (at, LeafAt(at)!) : null;
        }

        /// Not in Build: a stint brings one catch at most. Away, the stock as it is, as nothing yet remembers ground hunted out.
        Leaf? Hunt(TileId t, Req req, int startIn)
        {
            if (!req.AnyOf.Contains(Resource.RawMeat) || !Butchers || !(hunts ??= Able(SmallGame.HuntNeeds)) || Failed(Via.Hunt, t, 0)) return null;
            var f = t == Here ? SmallGame.HuntForecast(world, agent, MaxStintMinutes)
                : SmallGame.HuntForecastAt(world, agent, t, MaxStintMinutes, startIn);
            if (f.Kcal <= 1e-6) return null;
            double units = Math.Min(req.Amount, f.Kcal);
            return new Leaf(Via.Hunt, t, 0, req, units, units / req.PerKg(Resource.RawMeat), MaxStintMinutes + (int)Math.Ceiling(f.ButcherMinutes), LightestPieceKg(Resource.RawMeat));
        }

        double MealKcal() => Math.Max(Verbs.MealKcal, MealRoomKcal());

        double MealRoomKcal() => Survival.Body.CaloriesCapacityKcal(Body) - Body.CaloriesKcal
            + Math.Clamp((mind.TargetFatKg - Body.FatKg) * Survival.Body.KcalPerKgFat, 0, Survival.Body.MaxCaloriesKcal);

        /// Raw food goes on a fire here that will finish it; while it cooks it eats what else it has, then waits. Raw is eaten only with nothing cooking.
        Next? EatToHand()
        {
            if (Nausea.TooSickToEat(Body)) return WaitFor(world.Minute + Nausea.MinutesUntilCanEat(Body));
            if (FireIdHere is FireId id && StationHere is { } st)
            {
                if (Items.KgByResource(st.Ready).Any(x => FoodResources.Contains(x.Key)) && TakeFinished() is { } take) return take;
                if (BurningHere)
                    foreach (var r in CookRecipes.Where(r => Items.Count(pack, Stations.InputOf(r)) > 0 && Stations.FinishMinute(world, id, r, 0, Stations.WorkFactorIfPut(pack, r)) != null))
                    {
                        if (PutOnFire(r) is not var (put, refused)) continue;
                        if (refused == null) return AtTheFire(put);
                        if (IsFull(refused) && PrioritiesNow[Stat.Water] < Priority.Need && MeltSet(st) && StopWork(MeltRecipe) is { } stop) return stop;
                    }
            }
            if (ReadyFood(pack, cookable: false) is Resource food) return Eat(food);
            if (PileHere is { } s && ReadyFood(s, cookable: BurningHere) is Resource piled)
                return Take(piled, Math.Min(Items.Have(s, piled), MealKcal() / Items.Resources[piled].KcalPerKg), []);
            if (FireIdHere is FireId pit && StationHere is { } here && here.Working.Where(t => CookRecipes.Any(r => r.Id == t.Recipe)).ToList() is { Count: > 0 } cooking)
            {
                if (WaitFor(EarliestFinish(pit, cooking)) is { } wait) return wait;
                double cookHours = CookRecipes.First(r => r.Id == cooking[0].Recipe).Minutes / 60.0;
                if ((Tend(cookHours) ?? (AtCamp ? NextLeaf(FirePlan(Camp, cookHours), toSite: false) : null)) is { } fire) return fire;
                if (Allowed<TakeBack>(t => t.Input == cooking[0].Input && t.Kg == cooking[0].InputKg && t.Rack == null) is { } back) return AtTheFire(back);
            }
            return ReadyFood(pack, cookable: true) is Resource rawFood ? Eat(rawFood) : null;
        }

        Next? Eat(Resource food)
        {
            if (Offer<Eat>(e => e.Food == food)?.Activity is not Eat offered) return null;
            var eat = offered with { Kg = Math.Min(Items.Have(pack, food), MealKcal() / Items.Resources[food].KcalPerKg) };
            int minutes = Work.EatMinutesFor(pack, eat);
            return new(eat, minutes, minutes);
        }

        Resource? ReadyFood(Inventory inv, bool cookable) => Items.KgByResource(inv).Where(x => x.Value > DustKg && FoodResources.Contains(x.Key) && (cookable || !Cookable(x.Key)))
            .Select(x => x.Key).OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r).Cast<Resource?>().FirstOrDefault();

        // ---- the fire's work ----

        FireId? FireIdHere => Fire.PitAt(world, Here);
        StationState? StationHere => FireIdHere is FireId id ? Stations.At(world, id) : null;
        static bool MeltSet(StationState st) => st.Ongoing.Any(o => o.Recipe == MeltRecipe.Id);
        static bool IsFull(Refusal refused) => refused.Missing is MissingState { Lack: Lack.StationRoom };
        long? EarliestFinish(FireId id, IEnumerable<Transformation> pieces) => pieces.Select(t => Stations.Forecast(world, id, t)).Min();

        Next AtTheFire(Activity act) => new(act, Stations.HandlingMinutes, Stations.HandlingMinutes);
        Next? TakeFinished() => Allowed<TakeFinished>(t => t.Rack == null) is { } take ? AtTheFire(take) : null;
        Next? StopWork(Recipe r) => Allowed<StopWork>(s => s.Recipe == r.Id) is { } stop ? AtTheFire(stop) : null;
        (PutOn Act, Refusal? Refused)? PutOnFire(Recipe r) => Pick<PutOn>(p => p.Recipe == r.Id && p.Rack == null);
        Next? TakeWater(StationState st) => Items.Have(st.Ready, Resource.Water) > DustKg ? TakeFinished() : null;

        Next? WaitFor(long? finish)
        {
            if (finish is not long f) return null;
            int minutes = (int)Math.Clamp(f - world.Minute, 1, StintMinutes);
            return new(WaitHere, minutes, minutes);
        }

        /// Water waiting is taken, a melt under way waited for (or its fire fed), a fire with room set melting, a full one emptied or waited on.
        Next? MeltHere()
        {
            if (FireIdHere is not FireId id || StationHere is not { } st) return null;
            if (TakeWater(st) is { } take) return take;
            var melt = MeltRecipe;
            if (st.Ongoing.FirstOrDefault(o => o.Recipe == melt.Id) is { } under)
                return !SnowAt(Here) ? StopWork(melt) : WaitFor(Stations.Forecast(world, id, under)) ?? Tend(MeltFireHours);
            if (!SnowAt(Here)) return null;
            if (!BurningHere) return Tend(MeltFireHours);
            if (Stations.FinishMinute(world, id, melt, 0) == null) return Tend(double.PositiveInfinity);
            if (PutOnFire(melt) is not var (put, refused)) return null;
            if (refused == null) return AtTheFire(put);
            return IsFull(refused) ? TakeFinished() ?? WaitFor(EarliestFinish(id, st.Working)) : null;
        }

        bool SnowAt(TileId t) => t == Here ? Stations.SnowToMelt(world, t) : View.Ground(t).SnowDepthM >= Work.MinSnowM;

        /// Minutes to the next litre: what waits or is under way at the fire here, else as a fresh melt would (StationMinutes).
        double MeltMinutes()
        {
            if (AtCamp && FireIdHere is FireId id && StationHere is { } st)
            {
                if (Items.Have(st.Ready, Resource.Water) > DustKg) return 0;
                if (st.Ongoing.FirstOrDefault(o => o.Recipe == MeltRecipe.Id) is { } under && (BurningHere || PitHere!.HasEmbers) && Stations.Forecast(world, id, under) is long f)
                    return f - world.Minute;
            }
            return StationMinutes(MeltRecipe);
        }

        /// The station's forecast at the camp fire here; elsewhere, or a fire that dies first, the recipe's time at full rate.
        double StationMinutes(Recipe r) =>
            AtCamp && FireIdHere is FireId id && (BurningHere || PitHere!.HasEmbers) && Stations.FinishMinute(world, id, r, 0) is long f ? f - world.Minute : r.Minutes;

        double CookMinutes(Leaf leaf)
        {
            Resource? raw = leaf.Via switch { Via.PickUp => (Resource)leaf.Index, Via.Butcher or Via.Hunt => Resource.RawMeat, _ => null };
            return CookRecipes.FirstOrDefault(c => Stations.InputOf(c) == raw) is { } r ? StationMinutes(r) : 0;
        }

        /// Water no longer wanted: what the melt made is taken, then it is stopped, so it holds no place on the fire.
        Next? StopMelting()
        {
            if (PrioritiesNow[Stat.Water] > Priority.None || StationHere is not { } st || !MeltSet(st)) return null;
            return TakeWater(st) ?? StopWork(MeltRecipe);
        }

        // ---- building the tree ----

        static Tree Impossible(TileId site, string what)
        {
            var plan = new Tree(site) { Impossible = what };
            plan.Lacking.Add(what);
            return plan;
        }

        /// Each requirement from the pack, then the site's pile, then the quickest sources, as much as one trip carries.
        Tree Build(TileId site, IReadOnlyList<Req> reqs)
        {
            var plan = new Tree(site);
            var packLeft = new Dictionary<Resource, double>(Items.KgByResource(pack));
            var pileLeft = new Dictionary<Resource, double>((Here == site ? (PileHere is { } p0 ? Items.KgByResource(p0) : null) : memory.Places.GetValueOrDefault(site)?.Pile) ?? new SortedDictionary<Resource, double>());
            // The forecast counts every fuel carried, so making room keeps them all.
            plan.Wants.UnionWith(reqs.SelectMany(r => r.AnyOf).Concat(Items.KgByResource(pack).Keys.Where(Fire.IsFuel)));
            // What lies above the kit is room: put down at the site before a trip, but for what the plan takes from the pack;
            // away from it, made room for, but for what the plan wants (the forecast counts carried fuel as at the site).
            var kept = Here == site ? reqs.Where(r => !r.Counted).SelectMany(r => r.AnyOf).ToHashSet() : plan.Wants;
            double freeKg = plan.FreeKg = RoomKg + Items.KgByResource(pack).Keys.Where(r => !kept.Contains(r)).Sum(SpareKg);
            if (!double.IsFinite(freeKg)) throw new InvalidOperationException($"{Id}: the pack's free room is {freeKg} kg");
            double tripMinutes = 0, awayWanted = 0, awayPlanned = 0;
            foreach (var req in reqs)
            {
                double left = req.Amount;
                if (!req.Counted)
                    foreach (var (source, piled) in new[] { (packLeft, false), (pileLeft, true) })
                        foreach (var r in req.AnyOf.OrderByDescending(req.PerKg).ThenBy(r => r))
                        {
                            double kg = Math.Min(source.GetValueOrDefault(r), left / req.PerKg(r));
                            if (left <= 1e-6 || kg <= 0) continue;
                            source[r] -= kg;
                            left -= kg * req.PerKg(r);
                            if (piled) plan.Leaves.Add(new Leaf(Via.PickUp, site, (int)r, req, kg * req.PerKg(r), kg, 1, PileLightestKg(site, r) ?? LightestPieceKg(r)));
                        }
                awayWanted += Math.Max(0, left);
                while (left > 1e-6)
                {
                    double roomKg = freeKg - plan.Leaves.Where(l => l.Tile != site).Sum(l => l.Kg);
                    if (Quickest(req, left, site, plan, roomKg, out bool skippedForRoom) is not { } found)
                    {
                        (skippedForRoom ? plan.NoRoom : plan.Lacking).Add(skippedForRoom ? $"room in the pack for {req.Name}" : req.Name);
                        break;
                    }
                    var (leaf, travel) = found;
                    var taken = Fitted(leaf, roomKg);
                    int same = plan.Leaves.FindIndex(l => l.Tile == taken.Tile && l.Via == taken.Via && l.Index == taken.Index);
                    if (same >= 0) plan.Leaves[same] = plan.Leaves[same] with { Units = plan.Leaves[same].Units + taken.Units, Kg = plan.Leaves[same].Kg + taken.Kg };
                    else
                    {
                        plan.Leaves.Add(taken);
                        tripMinutes += travel;
                    }
                    left -= taken.Units;
                    awayPlanned += taken.Units;
                    if (taken.Kg < leaf.Kg) break;
                }
            }
            // This trip, as many times over as it takes to bring what is wanted: later trips look alike.
            double trips = awayPlanned > 1e-6 ? Math.Max(1, awayWanted / awayPlanned) : 1;
            plan.ForecastMinutes = (plan.Leaves.Sum(l => l.WorkMinutes) + tripMinutes) * trips;
            return plan;
        }

        /// The one of: fewest minutes a unit that fits, walks and work counted, among sources the survival forecast passes.
        (Leaf Leaf, double Travel)? Quickest(Req req, double want, TileId site, Tree plan, double roomKg, out bool skippedForRoom)
        {
            skippedForRoom = false;
            var here = FromHere();
            var back = ToSite(site);
            if (!back.Reaches(Here)) return null;
            double legHome = back.Minutes[Here], best = double.PositiveInfinity;
            var offers = new List<(Leaf Leaf, double Travel, double PerUnit)>();
            foreach (var (t, outMinutes) in here.Minutes.OrderBy(x => x.Value).ThenBy(x => x.Key))
            {
                if ((outMinutes - legHome) / want >= best) break;
                double travel = t == site || plan.Leaves.Any(l => l.Tile == t) ? 0 : outMinutes + back.MinutesTo(t, outMinutes) - legHome;
                foreach (var leaf in Offers(t, req, want, (int)outMinutes, site))
                {
                    if (!Fits(leaf, roomKg))
                    {
                        skippedForRoom = true;
                        continue;
                    }
                    var fitted = Fitted(leaf, roomKg);
                    double net = fitted.Units - req.UsedPerHour * (travel + fitted.WorkMinutes) / 60;
                    if (net <= 1e-6) continue;
                    double perUnit = (travel + fitted.WorkMinutes) / net;
                    offers.Add((leaf, travel, perUnit));
                    best = Math.Min(best, perUnit);
                }
            }
            foreach (var o in offers.OrderBy(o => o.PerUnit).ThenBy(o => o.Leaf.Tile))
                if (Survives(o.Leaf.Tile, o.Leaf.WorkMinutes, HoldFor(o.Leaf), site)) return (o.Leaf, o.Travel);
            return null;
        }

        static bool Fits(Leaf leaf, double roomKg) => leaf.PieceKg <= roomKg + 1e-9;

        double? PileLightestKg(TileId t, Resource r) =>
            t == Here ? (PileHere is { } pile ? Items.LightestKg(pile, r) : null) : memory.Places.GetValueOrDefault(t)?.PileLightestKg?.GetValueOrDefault(r) is double kg and > 0 ? kg : null;

        static double LightestPieceKg(Resource r) => Items.IsDiscrete(r) ? Items.Resources[r].MinPieceKg : DustKg;

        /// The part of the leaf that fits in the room; a stint is cut to it, a tree comes down whole.
        Leaf Fitted(Leaf leaf, double roomKg)
        {
            if (leaf.Kg <= roomKg) return leaf;
            double part = roomKg / leaf.Kg;
            bool stint = leaf.Via == Via.Gather && Pools.Def(world, new PoolId(leaf.Tile, leaf.Index)) is not TreePool;
            return leaf with { Units = leaf.Units * part, Kg = roomKg, WorkMinutes = stint ? CutStint(leaf.WorkMinutes, part) : leaf.WorkMinutes };
        }

        static int CutStint(int minutes, double part) => (int)Math.Max(MinStintMinutes, Math.Ceiling(minutes * part));

        // What the body refuses here it refuses on any tile: no leaf it would walk to and be refused.
        bool? forages, gathers, butchers, hunts;
        bool Able(Faculty[] needs) => Crippled.Refusal(world, world.Agent(Id), needs) == null;
        bool Gathers(PoolDef pool) => pool is ForagePool ? forages ??= Able(Work.GatherNeeds(pool)) : gathers ??= Able(Work.GatherNeeds(pool));
        bool Butchers => butchers ??= Able(Work.ButcherNeeds);

        /// Who stands at a place it is not at is for its threat memory, not its plan.
        bool Barred(LocationFeature f) => f.Tile == Here ? Conditions.Blocked(world, Id, f) : Conditions.BlockedFromAfar(world, Id, f);

        IEnumerable<Leaf> Offers(TileId t, Req req, double want, int startIn, TileId? site)
        {
            var seen = memory.Places.GetValueOrDefault(t);
            double unsure = t == Here ? 0 : Memories.PilePrecisionKg / 2;
            var pile = t == Here ? (PileHere is { } p1 ? Items.KgByResource(p1) : null) : seen?.Pile;
            bool Soaked(Resource r) => req.Dry && Wetness.TooWetToLight(t == Here ? Wetness.Of(PileHere!, r) : seen?.PileWet?.GetValueOrDefault(r) ?? 0);
            if (t != site && pile != null && !(LocationFeatures.PileAt(world, t) is { } heap && Barred(heap)))
                foreach (var r in req.AnyOf.Where(r => pile.GetValueOrDefault(r) - unsure > DustKg && !Soaked(r) && !Failed(Via.PickUp, t, (int)r)))
                {
                    double kg = Math.Min(pile[r] - unsure, want / req.PerKg(r));
                    yield return new Leaf(Via.PickUp, t, (int)r, req, kg * req.PerKg(r), kg, 1, PileLightestKg(t, r) ?? LightestPieceKg(r));
                }
            var pools = Pools.At(world, t);
            for (int i = 0; i < pools.Count; i++)
            {
                if (!Gathers(pools[i]) || Failed(Via.Gather, t, i)) continue;
                var id = new PoolId(t, i);
                if (!Pools.Knows(world, Id, id)) continue;
                // Buried under the snow: no plan here digs it out yet.
                if (Barred(new LocationFeature(LocationFeatureKind.Pool, t, i))) continue;
                int minutes = pools[i] switch
                {
                    ForagePool => MaxStintMinutes,
                    TreePool tree when (t == Here ? Pools.HasTrees(world, id) : seen?.Trees == true) => (int)Math.Ceiling(tree.MinutesToFell * (1 - Pools.ChopProgressPct(world, id)) / Items.ChopFactor(Items.Axe(pack))
                        * Work.GatherTimeFactor(world, agent, id)) + 1,
                    StockPool s when (t != Here || Pools.HasStock(world, id, pack)) && s.Items.Any(x => req.AnyOf.Contains(x.Resource) && Pools.CanWork(x, pack)) => MaxStintMinutes,
                    _ => 0,
                };
                if (minutes <= 0) continue;
                var kg = Expected(id, req.Focus, minutes, startIn, seen);
                double units = req.AnyOf.Sum(r => kg.GetValueOrDefault(r) * req.PerKg(r)), wantedKg = req.AnyOf.Sum(r => kg.GetValueOrDefault(r));
                if (units <= 1e-6) continue;
                // A tree comes down whole: what it brings past the want is still brought.
                if (pools[i] is not TreePool && units > want)
                {
                    double part = want / units;
                    (minutes, units, wantedKg) = (CutStint(minutes, part), want, wantedKg * part);
                }
                double pieceKg = req.AnyOf.Where(r => kg.GetValueOrDefault(r) > 0).Min(LightestPieceKg);
                yield return new Leaf(Via.Gather, t, i, req, units, wantedKg, minutes, pieceKg);
            }
            if (req.AnyOf.Contains(Resource.RawMeat) && Butchers)
                foreach (var seenCarcass in seen?.Carcasses ?? [])
                    if (!Failed(Via.Butcher, t, seenCarcass.Id) && Carcasses.Find(world, t, seenCarcass.Id) is { } c && !Carcasses.IsButchered(c) && Carcasses.MeatKg(c) > 0
                        && FrozenInCost(new LocationFeature(LocationFeatureKind.Carcass, t, c.Id), c) is int freeing)
                        yield return new Leaf(Via.Butcher, t, c.Id, req, Math.Min(want, Carcasses.MeatKg(c) * req.PerKg(Resource.RawMeat)),
                            Math.Min(Carcasses.MeatKg(c), want / req.PerKg(Resource.RawMeat)),
                            freeing + (int)Math.Ceiling(Carcasses.RemainingMinutes(c, ButcherMode.QuickStrip, Items.HasCuttingTool(pack))
                                * Work.ButcherTimeFactor(agent) * Carcasses.FrozenTimeFactor(c)), LightestPieceKg(Resource.RawMeat));
        }

        /// Null: something in the way it cannot clear.
        int? FrozenInCost(LocationFeature carcass, Carcass c)
        {
            var blocking = Conditions.Of(world, Id, carcass).Where(x => x.Blocking && (carcass.Tile == Here || x.Kind != ConditionKind.Occupied)).ToList();
            if (blocking.Count == 0) return 0;
            return blocking.All(x => x.Kind == ConditionKind.FrozenIn && x.Missing == null) ? Work.BreakFreeMinutes(c) : null;
        }

        IReadOnlyDictionary<Resource, double> Expected(PoolId id, ForageFocus focus, int minutes, int startIn, TileMemory? seen)
        {
            if (expected.TryGetValue((id, focus, minutes), out var kept)) return kept;
            double? density = Pools.Def(world, id) is ForagePool def ? seen?.ForageDensity ?? def.Density : null;
            return expected[(id, focus, minutes)] = id.Tile == Here
                ? Work.ExpectedGather(world, agent, id, focus, minutes)
                : Work.ExpectedGatherAt(world, agent, id, focus, minutes, startIn, density);
        }

        /// How the leaf's work holds the body where it is; a pick-up is a moment's work, forecast as a wait.
        Hold HoldFor(Leaf leaf) => leaf.Via switch
        {
            Via.Gather => Work.GatherHold(world, new PoolId(leaf.Tile, leaf.Index)),
            Via.Butcher => Activities.HoldOf<Butcher>(),
            Via.Hunt => Activities.HoldOf<HuntSmallGame>(),
            _ => Activities.HoldOf<Wait>(),
        };

        /// The survival filter: the trip ends above the Critical line, or no colder than staying here as long would.
        bool Survives(TileId t, int workMinutes, Hold work, TileId site)
        {
            var legs = WalkLegs(Here, t).Append((work, t, workMinutes)).Concat(WalkLegs(t, site)).ToList();
            double tripF = CoreAfterF(legs);
            return tripF > HypothermiaCoreF || tripF >= CoreAfterF([(Activities.HoldOf<Rest>(), Here, legs.Sum(l => l.Item3))]);
        }

        // ---- doing the plan ----

        /// The leaves away whose pieces fit in the pack, nearest first and each next nearest the last, then the site (end:
        /// the fire's own step for a warmth plan): the steps of one trip. With none that fit, back to the site.
        Next? NextLeaf(Tree plan, bool toSite = true, StepVerb end = StepVerb.Go)
        {
            var away = plan.Leaves.Where(l => l.Tile != plan.Site).ToList();
            var fitting = away.Where(l => Fits(l, plan.FreeKg)).ToList();
            if (away.Count > 0 && Here != plan.Site && fitting.Count == 0) return GoTo(plan.Site, end);
            if (fitting.Count > 0)
            {
                var here = FromHere();
                var next = fitting.OrderBy(l => here.MinutesTo(l.Tile, double.PositiveInfinity)).ThenBy(l => l.Tile).First();
                if (next.Tile == Here) return Do(next, plan.Wants) is { } work ? work with { At = next.Tile, Trip = away } : null;
                var chain = new List<Leaf> { next };
                var rest = fitting.Where(l => !ReferenceEquals(l, next)).ToList();
                while (rest.Count > 0)
                {
                    var last = chain[^1].Tile;
                    var nearest = rest.OrderBy(l => MapGen.Manhattan(l.Tile, last)).ThenBy(l => l.Tile).First();
                    chain.Add(nearest);
                    rest.Remove(nearest);
                }
                var steps = chain.Select(l => StepOf(l, plan.Wants)).Append(new PlanStep(end, plan.Site)).ToList();
                return WalkTo(next.Tile) is { } step ? step with { At = next.Tile, Trip = away, Steps = steps } : null;
            }
            if (plan.Leaves.FirstOrDefault(l => l.Tile == Here) is { } atHand) return Do(atHand, plan.Wants);
            return toSite && (plan.Leaves.Count > 0 || plan.Lacking.Count == 0) ? GoTo(plan.Site, end) : null;
        }

        /// A full pack (room for less than dust) makes room first, by MakeRoom's rule.
        Next? Take(Resource r, double kg, IEnumerable<Resource> wanted)
        {
            if (Pick<PickUp>(p => p.Resource == r && p.From == null, p => p with { Kg = kg }) is not var (take, refused)) return null;
            if (refused?.Missing is MissingState { Lack: Lack.PackRoomKg } || RoomKg <= DustKg) return MakeRoom(wanted.Append(r).ToHashSet());
            return refused == null ? new(take, 1, 1) : null;
        }

        Next? MakeRoom(ISet<Resource> keep)
        {
            if (PutDownSpare(keep) is { } down) return down;
            packFull = true;
            return null;
        }

        bool packFull;

        /// No source it remembers: a Want is passed over; at Need or Critical it explores, or lacks it with nowhere to look.
        Pursuit LookFor(string what, Priority priority) =>
            priority < Priority.Need ? default : Explore() is { } look ? look : Pursuit.Lacking($"{what}, with nowhere to look");

        Pursuit NoStep() => packFull ? Pursuit.Cannot("room in the pack, full of what it keeps") : default;

        Next? Do(Leaf leaf, IEnumerable<Resource>? keep = null)
        {
            keep ??= leaf.For.AnyOf;
            if (leaf.Via == Via.PickUp)
                return PileHere is { } s && Items.Have(s, (Resource)leaf.Index) > DustKg ? Take((Resource)leaf.Index, Math.Min(leaf.Kg, Items.Have(s, (Resource)leaf.Index)), keep) : null;
            if (OfferFor(leaf) is not { } offer) return null;
            if (offer.Activity is Butcher b && !offer.Allowed && Offer<BreakFree>(f => f.Carcass == b.Carcass) is { Allowed: true } free)
                return new(free.Activity, Verbs.UntilDoneMinutes, free.Minutes);
            if (offer.Refused is { } refused) return refused.Missing is MissingState { Lack: Lack.PackRoomKg } ? MakeRoom(keep.ToHashSet()) : null;
            int minutes = offer.Activity is Butcher ? Verbs.UntilDoneMinutes : Math.Clamp(leaf.WorkMinutes, 1, StintMinutes);
            return new(offer.Activity, minutes, minutes);
        }

        /// Foci offers only what grows, and focus counts only in forage: else the pool's own gather. A begun carcass keeps its mode.
        Verb? OfferFor(Leaf leaf) => leaf.Via switch
        {
            Via.Gather => Offer<Gather>(g => g.Pool == leaf.Index && g.Focus == leaf.For.Focus) ?? Offer<Gather>(g => g.Pool == leaf.Index && g.Focus == ForageFocus.General),
            Via.Butcher => Offer<Butcher>(b => b.Carcass == leaf.Index && b.Mode == ButcherMode.QuickStrip) ?? Offer<Butcher>(b => b.Carcass == leaf.Index),
            Via.Hunt => Offer<HuntSmallGame>(),
            _ => throw new ArgumentOutOfRangeException(nameof(leaf), leaf.Via, "A pick-up is taken off the pile (Take)"),
        };

        static Recipe Sharpening => Recipes.Get("sharpen");

        Next? GoOnSharpening() => (pack.Projects ?? []).FirstOrDefault(p => p.Recipe == Sharpening.Id) is { Target: { } kind }
            ? SharpenNext(kind) : null;

        Next? BladeToSharpen()
        {
            var kinds = Sharpening.Result.Repair!.Kinds;
            return Making.Held(agent, pack).Where(g => kinds.Contains(g.Kind) && Items.ConditionPct(g) <= SharpenAtPct)
                .OrderBy(Items.ConditionPct).Select(g => g.Kind).Distinct().Select(k => SharpenNext(k)).FirstOrDefault(n => n != null);
        }

        Next? SharpenNext(string kind)
        {
            return Allowed<Make>(m => MakesIt(m, Sharpening.Id, kind)) is { } make ? new(make, Verbs.UntilDoneMinutes, Sharpening.Minutes) : null;
        }

        /// What it does when nothing is wanted: keep the camp going through the night, washing before it sleeps or rests.
        Next Keep()
        {
            if (!AtFireSite) return (AtCamp ? null : TopUp()) ?? Home() ?? WashBeforeIdling() ?? RestHere();
            if (AtCamp && StopMelting() is { } stop) return stop;
            if (AtCamp && (Unload(WaterStock) ?? Unload(FoodStock)) is { } unload) return unload;
            if (Weather.IsDarkOut(world, world.Minute))
            {
                if (LightOrTend(HoursToDaylight()) is { } fire) return fire;
                if (WashBeforeIdling() is { } nightWash) return nightWash;
                if (SleepHere() is { } sleep) return sleep;
            }
            return WashBeforeIdling() ?? RestHere();
        }

        // ---- the verbs offered here, asked once a decision (deciding changes nothing): every act here is one ----

        Here? offered;
        Here Offered => offered ??= Verbs.At(world, Id);

        Verb? Offer<T>(Func<T, bool>? match = null) where T : Activity =>
            Offered.All.FirstOrDefault(v => v.Activity is T a && (match == null || match(a)));

        /// The offered act and its refusal; given an amount (its own choice, as a verb's ways choose one), refused at that amount.
        (T Act, Refusal? Refused)? Pick<T>(Func<T, bool>? match = null, Func<T, T>? amount = null) where T : Activity
        {
            if (Offer(match) is not { } v) return null;
            if (amount == null) return ((T)v.Activity, v.Refused);
            var act = amount((T)v.Activity);
            return (act, Sim.Refusal(world, act));
        }

        T? Allowed<T>(Func<T, bool>? match = null, Func<T, T>? amount = null) where T : Activity =>
            Pick(match, amount) is { Refused: null } p ? p.Act : null;

        static bool MakesIt(Make m, string recipe, string? target = null) => m.Recipe == recipe && m.Target == target && m.Prefer == null;

        Activity WaitHere => Offer<Wait>()?.Activity ?? throw new InvalidOperationException($"{Id} is offered no Wait at {Here}");

        Next RestHere() => new(Offer<Rest>()?.Activity ?? throw new InvalidOperationException($"{Id} is offered no Rest at {Here}"), StintMinutes, StintMinutes);

        // ---- moving ----

        RouteMap FromHere() => fromHere ??= Routes(into: null);

        /// The ways in to a site. Standing on it, the ways out stand for them: a forecast, near enough either way.
        RouteMap ToSite(TileId site)
        {
            if (site == Here) return FromHere();
            if (!toSite.TryGetValue(site, out var routes)) toSite[site] = routes = Routes(into: site);
            return routes;
        }

        /// Into a threatened site, no way at all.
        RouteMap Routes(TileId? into)
        {
            var avoiding = View.Avoiding(Here);
            return Trip.Routes(world, Id, into: into, until: into is TileId site && View.Threat(site) ? (_, _) => true : null,
                refused: n => !View.InRange(n) || avoiding(n));
        }

        Next? WalkTo(TileId target)
        {
            var routes = FromHere();
            if (target == Here || !routes.Reaches(target)) return null;
            mind.Route = [.. routes.RouteTo(target)];
            return StepTo(routes.FirstStep(target)!.Value);
        }

        Next? StepTo(Direction dir)
        {
            var go = Offered.Walk.FirstOrDefault(v => v.Allowed && v.Activity is Travel t && t.Dir == dir);
            return go != null ? new(go.Activity, Verbs.UntilDoneMinutes, go.Trip!.TotalMinutes) : null;
        }

        /// Toward a far edge of explored ground: the most unseen ground near it (within UnseenTiles) for the walk there and
        /// back, back before dark where any edge allows, on the last hop's heading where any edge is, and not back onto the
        /// tile it just left while any other way leads to one. Done on arrival, or
        /// once the tile is an edge no longer: it need not stand on an edge to see past it, and one at a dead end means stepping back.
        Next? Explore()
        {
            int lightLeft = Weather.MinutesUntilDark(world, world.Minute);
            if (Weather.IsDarkOut(world, world.Minute)) return null;
            var routes = FromHere();
            var home = ToSite(Camp);
            var edges = routes.Minutes.Where(x => x.Key != Here && IsEdge(x.Key))
                .Select(x => (Tile: x.Key, Minutes: x.Value + home.MinutesTo(x.Key, x.Value), Unseen: Unseen(x.Key))).ToList();
            if (edges.Exists(e => e.Minutes <= lightLeft)) edges.RemoveAll(e => e.Minutes > lightLeft);
            if (mind.Steps is [{ Verb: StepVerb.Explore, From: TileId from } hop, ..])
            {
                bool Ahead(TileId t) => (t.X - Here.X) * (hop.At.X - from.X) + (t.Y - Here.Y) * (hop.At.Y - from.Y) > 0;
                if (edges.Exists(e => Ahead(e.Tile))) edges.RemoveAll(e => !Ahead(e.Tile));
            }
            bool Back(TileId t) => routes.FirstStep(t) is Direction d && Map.Step(Here, d) == JustLeft();
            if (edges.Exists(e => !Back(e.Tile))) edges.RemoveAll(e => Back(e.Tile));
            var edge = edges.OrderByDescending(e => e.Unseen / Math.Max(1, e.Minutes)).ThenBy(e => e.Tile)
                .Select(e => e.Tile).Where(t => Survives(t, 0, Activities.HoldOf<Wait>(), Camp)).Cast<TileId?>().FirstOrDefault();
            if (edge is not TileId e || WalkTo(e) is not { } go) return null;
            return go with { At = e, ForecastMinutes = routes.Minutes[e] + home.MinutesTo(e, routes.Minutes[e]), Steps = [new PlanStep(StepVerb.Explore, e, From: Here)] };
        }

        const int UnseenTiles = 3;

        /// The tile it stepped off to stand here, as its memory has it: the neighbour visited last, within a turnaround's minutes.
        TileId? JustLeft() => justLeft ??= MapGen.Neighbors(Here).Where(n => memory.Places.GetValueOrDefault(n)?.VisitedMinute is long v && world.Minute - v <= TurnaroundMinutes)
            .OrderByDescending(n => memory.Places[n].VisitedMinute).ThenBy(n => n).Cast<TileId?>().FirstOrDefault();

        const int TurnaroundMinutes = 30;
        TileId? justLeft;

        /// A tile never stood on with a neighbour unknown and open to it: one stood on shows nothing more from there.
        bool IsEdge(TileId t) => memory.Places.GetValueOrDefault(t)?.Visited != true
            && MapGen.Neighbors(t).Any(n => map.InBounds(n) && !(memory.Explored?.Contains(n) ?? false) && Map.Blocked(map, t, n) == null);

        int Unseen(TileId t)
        {
            int unseen = 0;
            for (int dx = -UnseenTiles; dx <= UnseenTiles; dx++)
                for (int dy = Math.Abs(dx) - UnseenTiles; dy <= UnseenTiles - Math.Abs(dx); dy++)
                    if (new TileId(t.X + dx, t.Y + dy) is var n && map.InBounds(n) && !(memory.Explored?.Contains(n) ?? false)) unseen++;
            return unseen;
        }

        // ---- what it knows ----

        MemoryView? view;
        MemoryView View => view ??= new(this, world);

        /// Memory as the planner and its routes read it, near here or camp; here, as it is. A fire burning here holds threats off it.
        sealed class MemoryView(Mind m, World world) : WorldView
        {
            List<TileId>? threats;
            protected override int ThreatReachTiles => ThreatTiles;
            protected override IReadOnlyList<TileId> Threats => threats ??= [.. m.memory.Sightings.Values
                .Where(s => world.Minute - s.Minute <= ThreatMemoryMinutes && Fauna.IsPredator(s.Species)).Select(s => s.Tile)];
            protected override bool Deterred(TileId tile) => tile == m.Here && m.BurningHere;
            public override bool OpenWater(TileId tile) => tile == m.Here ? Work.CanDrinkHere(world, tile) : m.memory.Places.GetValueOrDefault(tile)?.Water == true;
            public override GroundSeen Ground(TileId tile)
            {
                if (tile == m.Here) return default;
                return m.memory.Explored?.At(tile) is { Surface: var s } ? new GroundSeen(s.SnowDepthM, s.Iced ? 0 : s.WaterDepthM) : default;
            }
            public override bool InRange(TileId tile) => MapGen.Manhattan(tile, m.Here) <= SearchTiles || MapGen.Manhattan(tile, m.Camp) <= SearchTiles;
        }

        // ---- danger ----

        /// In reach of a predator: on to the nearest tile out of every remembered predator's reach, put on the head of the plan,
        /// by ways that never come nearer one (Routes). Out of reach, the flee is done. With no such tile, no step: a step that
        /// gains nothing is not taken, and it sees to itself where it stands. A plan whose next target is in reach ends: no plan chooses one.
        Next? Flee()
        {
            bool threatened = View.ThreatTo(Here) != null;
            if (mind.Steps is [{ Verb: StepVerb.Flee } fleeing, ..])
            {
                if (threatened && Here != fleeing.At && !View.Threat(fleeing.At) && WalkTo(fleeing.At) is { } on) return on with { At = fleeing.At };
                mind.Steps.RemoveAt(0);
            }
            if (!threatened) return null;
            var routes = FromHere();
            var safe = routes.Minutes.Keys.Where(t => t != Here && !View.Threat(t))
                .OrderBy(t => routes.Minutes[t]).ThenBy(t => MapGen.Manhattan(t, Camp)).ThenBy(t => t).Cast<TileId?>().FirstOrDefault();
            if (safe is not TileId to || WalkTo(to) is not { } go) return null;
            if (mind.Steps is [{ Verb: not StepVerb.Flee } fled, ..] && View.Threat(fled.At)) ClearPlan();
            mind.Steps.Insert(0, new PlanStep(StepVerb.Flee, to));
            return go with { At = to };
        }
    }
}
