using static Survival.Priorities;

namespace Survival;

/// One decide for every agent: ranks its goals off its body, keeps a plan in force on the shared runner, and plans for each goal
/// from the sources its body and memory give it. It reads the world only through verbs, refusals, forecasts and its memory.
internal sealed partial class Deciding(World world, Agent agent, List<WorldEvent> events) : IStepper
{
    /// Each mind's fire forecasts, kept while the mind lives and never saved.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mind, FireForecastCache> FireForecasts = new();

    const int MaxStintMinutes = 60, StintMinutes = 30, MinStintMinutes = 10, NibbleMinutes = 5;
    const double LeadersCampOpinion = 0.5;
    const double NightSlackHours = 0.5;
    const double StrikesPerFire = 1.5, LeastStrikePct = 0.05;
    const int MinStrikes = 2, MaxStrikes = 8;
    const int WakeBeforeOutMinutes = 30, MaxSleepMinutes = 240, MinSleepMinutes = 15, LyingUpMinutes = 60;
    /// A sleeper with no fire wakes this far above the Critical line, with hands still good enough to strike with.
    const double ColdSleepBufferF = 0.9;
    const double ColdLineF = HypothermiaCoreF + ColdSleepBufferF;
    const double DustKg = 0.01;
    /// Closer than the walk to camp plus this to the collapse onset, it sleeps where it is.
    const double WalkReserveMinutes = 30;
    const double MeltFireHours = 1, PickUpFuelKg = 3;
    /// The trip kit, out of camp: the rest stays on the camp pile, and fuel is gathered where the fire is made.
    const double KitWaterL = 1.5, KitFoodKcal = 500;
    const int KitStrikes = 5;

    /// Steps: the plan's steps from here (Commit), else one step to At or the trip's one source; Route: the planner's way there.
    readonly record struct Next(Activity Activity, int Minutes, double ForecastMinutes, TileId? At = null, IReadOnlyList<Leaf>? Trip = null,
        IReadOnlyList<PlanStep>? Steps = null, IReadOnlyList<TileId>? Route = null, double RouteMinutes = 0);

    /// A step, or what it lacks with nowhere to look, why it is impossible, or why its planner skips it. None is a hole, a NeedStuck.
    readonly record struct Pursuit(Next? Step, string? Lacks = null, string? Impossible = null, string? Skipped = null, bool JobOver = false)
    {
        public static implicit operator Pursuit(Next? step) => new(step);
        public static Pursuit Lacking(string what) => new(null, Lacks: what);
        public static Pursuit Cannot(string why) => new(null, Impossible: why);
        public static Pursuit Skip(string why) => new(null, Skipped: why);
        public static Pursuit NoMore(string why) => new(null, Impossible: why, JobOver: true);
        public string? Reason => Lacks is { } l ? $"lacks {l}" : Impossible is { } i ? $"impossible: {i}" : Skipped is { } s ? $"skips: {s}" : null;
    }

    /// An "all of" child: an amount of any of these resources, each kilo worth PerKg units. Counted: what is to hand is in the
    /// amount already. UsedPerHour: what getting it uses up, so a source must bring more than its trip takes. Dry: tinder. Cooks: raw food is cooked first.
    internal sealed record Req(string Name, IReadOnlyList<Resource> AnyOf, Func<Resource, double> PerKg, double Amount, ForageFocus Focus,
        bool Counted = false, double UsedPerHour = 0, bool Dry = false, bool Cooks = false);

    enum Via { PickUp, Gather, Butcher, Hunt }

    sealed record Leaf(Via Via, TileId Tile, int Index, Req For, double Units, double Kg, int WorkMinutes, double LightestPieceKg);

    sealed class Tree(TileId site)
    {
        public TileId Site { get; } = site;
        public List<Leaf> Leaves { get; } = [];
        public List<string> Lacking { get; } = [];
        public List<string> NoRoom { get; } = [];
        public HashSet<Resource> Wants { get; } = [];
        public double FreeKg { get; set; }
        public IReadOnlyList<string> Missing => [.. Lacking, .. NoRoom];
        /// Why no fire can be had at all: in Lacking too, for every other reader.
        public string? Impossible { get; set; }
        public double ForecastMinutes { get; set; }
    }

    static readonly Resource[] FoodResources = [.. Items.Resources.Where(x => x.Value.Category == ResourceCategory.Food).Select(x => x.Key).Order()];

    static readonly Recipe[] CookRecipes = [.. Stations.FireRecipes.Where(r => !Stations.FromSnow(r) && Items.Resources[r.Result.Resource!.Value].Category == ResourceCategory.Food)];
    static readonly Dictionary<Resource, Recipe> QuickestCook = CookRecipes.GroupBy(r => Stations.InputOf(r)).ToDictionary(g => g.Key, g => g.MinBy(r => r.Minutes)!);
    static Recipe MeltRecipe => Stations.FireRecipes.Single(r => Stations.FromSnow(r) && r.Result.Resource == Resource.Water);
    static bool Cookable(Resource r) => QuickestCook.ContainsKey(r);

    static Recipe? CookFor(Resource raw) => QuickestCook.GetValueOrDefault(raw);

    static Req NeedReq(FireNeed need, double kg, double usedPerHour) =>
        new(need.Kind.ToString().ToLowerInvariant(), need.AnyOf, _ => 1, kg, ForageFocus.Fuel, Counted: true, usedPerHour, Dry: need.Kind == FireNeedKind.Tinder);
    static Req FoodReq(double kcal) => new("food", FoodResources, r => Items.Resources[r].KcalPerKg, kcal, ForageFocus.Food);

    static double KcalCookedPerKg(Resource r) => CookFor(r) is { } cook
        ? cook.Result.SharePct * Items.Resources[cook.Result.Resource!.Value].KcalPerKg : Items.Resources[r].KcalPerKg;

    internal static readonly Req WaterStock = new("water", [Resource.Water], _ => 1, Npc.WaterStockL, ForageFocus.General);
    internal static readonly Req FoodStock = FoodReq(Npc.FoodStockKcal);

    static Req Of(MissingResource m) => new(string.Join("/", m.AnyOf), m.AnyOf, _ => 1, m.Kg,
        Items.Resources[m.AnyOf[0]].Category switch { ResourceCategory.Fuel => ForageFocus.Fuel, ResourceCategory.Food => ForageFocus.Food, ResourceCategory.Water or ResourceCategory.Medicine or ResourceCategory.Material => ForageFocus.Materials });

    readonly Mind mind = agent.Mind;
    readonly IMemory memory = Memories.Of(agent);
    readonly Inventory pack = agent.Mind.Pack;
    readonly GeneratedMap map = Map.Of(world);
    AgentId Id => agent.Id;
    Species Kind => agent.Species;
    TileId Here => agent.Tile;
    BodyState Body => agent.Body;
    SpeciesStats Stats => SpeciesTable.Of(agent.Species);
    TileId Camp => jobsCamp ?? mind.Camp ?? Here;
    bool AtCamp => Here == Camp;
    double RoomKg => Items.PackRoomKg(pack);
    double RoomFor(Resource r) => Items.RoomKg(pack, r);
    Inventory? PileHere => world.Tiles.GetValueOrDefault(Here)?.Pile;
    FireState? PitHere => Fire.CurrentPitAt(world, Here);
    bool BurningHere => PitHere is { } p && Fire.IsActive(p);
    bool LitHere => BurningHere || PitHere is { HasEmbers: true };
    double? fireHereHours;
    double FireHereHours => fireHereHours ??= BurningHere ? Fire.HoursItWillBurn(world, PitHere!) : 0;
    bool Cold => CorePriority(Body.CoreTempF, mind.Plan?.Goal == Goal.Warmth) >= Priority.Need;

    PlanRunner? runner;
    Dictionary<(PoolId, ForageFocus, int), IReadOnlyDictionary<Resource, double>>? expected;
    GoalPriorities? priorities;
    GoalPriorities PrioritiesNow => priorities ??= Priorities();


    public PlanRunner Runner => runner ??= new(world, agent, View, this);

    /// Hands carry a pack, keep a fire and a camp's stock, and fetch what they eat.
    bool Hands => Fauna.HasHands(agent);
    bool WhereItLies => Feeding.WhereItLies(agent);
    bool CanMove => Survival.Body.Speed(Body) > 0;

    /// Before anything else is weighed: its camp moves with the march, or to the leader's camp, never while it works for another.
    void Settle()
    {
        if (settled) return;
        settled = true;
        if (march != null) mind.Camp = Here;
        else if (mind.AskedGoal == null && LeadersCamp() is TileId leadersCamp) mind.Camp = leadersCamp;
        if (mind.AskedGoal is { Kind: not GoalKind.Company } asked && Hands && AskedMet(asked)) LetGo(asked);
    }

    bool settled;

    /// Read before everything: a detour on the head goes on, else one that fires on the way breaks in.
    public Move? Detour()
    {
        Settle();
        ranked = Ranking();
        decidedAt = PrioritiesNow;
        if (Runner.Detour(atTheStep: false) is not var (by, move)) return null;
        var next = new Next(move.Activity, move.Minutes, move.ForecastMinutes);
        return AsMove(by.Verb switch
        {
            StepVerb.Stanch => Chose(next, Goal.Health, by.Why),
            StepVerb.InHand => Chose(next, Goals.Of((Stat)mind.Steps[0].Index), MetFirst(Goals.Of((Stat)mind.Steps[0].Index))),
            StepVerb.MakeRoom when mind.Plan is { } plan => Chose(next, plan.Goal, HeldTo(plan.Goal)),
            StepVerb.Flee or StepVerb.MakeRoom => Chose(next, null, by.Why),
            StepVerb.Go or StepVerb.Pack or StepVerb.TopUp or StepVerb.Gather or StepVerb.PickUp or StepVerb.Butcher or StepVerb.Hunt
                or StepVerb.Fire or StepVerb.Explore or StepVerb.Eat or StepVerb.Drink or StepVerb.Rest or StepVerb.Wait or StepVerb.Follow or StepVerb.Work
                => throw new ArgumentOutOfRangeException(nameof(by), by.Verb, "Only a detour's verb breaks in"),
        });
    }

    /// Walked on PlanRunner.GoOn's quick checks alone; at its step, or once a check speaks, the interrupts are read, then its step
    /// worked, its wait left to what else it does, or its next trip planned.
    public Move? InForce()
    {
        if (mind.Plan == null) return null;
        Runner.Retier(PrioritiesNow);
        if (Runner.GoOn(Outranked(mind.Plan)) is { } walk) return walk;
        ranked = Ranking();
        if (Runner.Interrupt(PrioritiesNow, DropsItsPlanFor) is { } ends)
        {
            if (ends.Fires != null && mind.Plan is { } ended) remake = (ended.Goal, ended.Priority);
            ClearPlan(ends);
            (priorities, bodyWants) = (null, null);
            return null;
        }
        heldAtItsStep = mind.Plan;
        var plan = heldAtItsStep!;
        var next = WorkSteps() is { } onward ? onward
            : mind.Plan != null && mind.Steps is [{ Verb: StepVerb.Wait }, ..] ? EatenHere() ?? Waiting()
            : mind.Plan != null && plan.Priority > Priority.None && Answer(plan).Step is { } step ? Commit(step)
            : (Next?)null;
        if (next is not { } move)
        {
            if (mind.Plan != null) ClearPlan(PlanRunner.StepsDone);
            return null;
        }
        Chose(move, plan.Goal, HeldTo(plan.Goal));
        return AsMove(move);
    }

    bool Outranked(Plan plan) => plan.Priority < Priority.Critical && PrioritiesNow.Worst == Priority.Critical
        || JobIsNews && Displaces(PrioritiesNow.Asked!.Value, PrioritiesNow.AskedPriority, plan);

    bool JobIsNews => PrioritiesNow.JobRisenSince(mind.DecidedPriorities);

    Plan? heldAtItsStep;

    public Move Ladder() => AsMove(Choose());

    /// With no plan in force: a goal at Need or worse passed over is a NeedDropped, one with no answer a NeedStuck, and it explores.
    /// Critical and Need go by the ladder; at the first Want, the Want pick chooses among every Want left.
    Next Choose()
    {
        ranked = Ranking();
        var order = (remake is { } again ? ranked.Where(r => r.Goal != again.Goal).Prepend(again) : ranked).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            var (goal, priority) = order[i];
            if (priority == Priority.Want && (remake == null || i > 0)) return WantPick(order.Skip(i).Select(o => o.Goal));
            var pursuit = Planned(goal, priority);
            if (pursuit.Step is { } next) return Adopted(goal, priority, next);
            if (priority < Priority.Need) continue;
            if (pursuit.Reason is { } why)
            {
                Drop(goal, priority, why);
                continue;
            }
            events.Add(new NeedStuck(world.Minute, Id, Here, goal, priority, heldAtItsStep));
            if (Explore() is { } look) return Chose(SetOut(Adopt(new Plan(goal, priority, world.Minute, TimeLimit(look.ForecastMinutes)), look), goal, priority), goal, null);
            Drop(goal, priority, "stuck, with nowhere to explore");
        }
        return NoPlan();
    }

    /// GLOSSARY: Want pick. The job asked comes first; else one Want is drawn on the agent's own stream, as likely as its goal's
    /// weight, Priorities.WantWeight, is of those left together, and planned; with no step it drops out and the pick is made again.
    Next WantPick(IEnumerable<Goal> wants)
    {
        var left = wants.ToList();
        while (left.Count > 0)
        {
            var goal = left.Find(g => g.Asked) is { Asked: true } job ? job : left.Count == 1 ? left[0] : Drawn(left);
            var pursuit = Planned(goal, Priority.Want);
            if (pursuit.Step is { } step) return Adopted(goal, Priority.Want, step);
            if (pursuit.JobOver) LetGo(goal);
            left.Remove(goal);
        }
        return NoPlan();
    }

    Goal Drawn(List<Goal> wants)
    {
        double roll = world.Rng("want", Id).NextDouble() * wants.Sum(WantWeight);
        foreach (var goal in wants)
            if ((roll -= WantWeight(goal)) < 0) return goal;
        return wants[^1];
    }

    Next Adopted(Goal goal, Priority priority, Next next)
    {
        // The flee detour is read again: a Need that found nothing, a Wait, runs from threats it held its ground against.
        var first = SetOut(Adopt(new Plan(goal, priority, world.Minute, TimeLimit(next.ForecastMinutes)), next), goal, priority);
        return Chose(first, goal, remake?.Goal == goal ? "its plan remade on news of its own" : null);
    }

    Next NoPlan() => (mind.Plan == null ? WorkSteps() : null) is { } onward ? Chose(onward, null, "nothing else to do") : Idle();

    (Goal Goal, Priority Priority)? remake;

    static int TimeLimit(double forecastMinutes) => PlanRunner.TimeLimit(forecastMinutes);
}
