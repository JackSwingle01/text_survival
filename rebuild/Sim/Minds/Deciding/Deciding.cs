using static Survival.Priorities;

namespace Survival;

/// One decide for every agent: ranks its goals off its body, keeps a plan in force on the shared runner, and plans for each goal
/// from the sources its body and memory give it. It reads the world only through verbs, refusals, forecasts and its memory.
internal sealed partial class Deciding(World world, Agent agent, List<WorldEvent> events) : IStepper
{
    /// Each mind's fire forecasts, kept while the mind lives and never saved.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mind, FireForecastCache> FireForecasts = new();

    const int MaxStintMinutes = 60, StintMinutes = 30, MinStintMinutes = 10;
    const double LeadersCampOpinion = 0.5;
    const double NightSlackHours = 0.5;
    const double SharpenAtPct = 0.5;
    const double StrikesPerFire = 1.5, LeastStrikePct = 0.05;
    const int MinStrikes = 2, MaxStrikes = 8;
    const int WakeBeforeOutMinutes = 30, MaxSleepMinutes = 240, MinSleepMinutes = 15;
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

    /// A step, or what it lacks with nowhere to look, or why it is impossible. None of the three is a hole (NeedStuck).
    readonly record struct Pursuit(Next? Step, string? Lacks = null, string? Impossible = null)
    {
        public static implicit operator Pursuit(Next? step) => new(step);
        public static Pursuit Lacking(string what) => new(null, Lacks: what);
        public static Pursuit Cannot(string why) => new(null, Impossible: why);
        public string? Reason => Lacks is { } l ? $"lacks {l}" : Impossible is { } i ? $"impossible: {i}" : null;
    }

    /// An "all of" child: an amount of any of these resources, each kilo worth PerKg units. Counted: what is to hand is in the
    /// amount already. UsedPerHour: what getting it uses up, so a source must bring more than its trip takes. Dry: tinder.
    internal sealed record Req(string Name, IReadOnlyList<Resource> AnyOf, Func<Resource, double> PerKg, double Amount, ForageFocus Focus,
        bool Counted = false, double UsedPerHour = 0, bool Dry = false);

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

    static IEnumerable<Recipe> CookRecipes => Stations.FireRecipes.Where(r => !Stations.FromSnow(r) && Items.Resources[r.Result.Resource!.Value].Category == ResourceCategory.Food);
    static Recipe MeltRecipe => Stations.FireRecipes.Single(r => Stations.FromSnow(r) && r.Result.Resource == Resource.Water);
    static bool Cookable(Resource r) => CookRecipes.Any(c => Stations.InputOf(c) == r);

    static Req NeedReq(FireNeed need, double kg, double usedPerHour) =>
        new(need.Kind.ToString().ToLowerInvariant(), need.AnyOf, _ => 1, kg, ForageFocus.Fuel, Counted: true, usedPerHour, Dry: need.Kind == FireNeedKind.Tinder);
    static Req FoodReq(double kcal) => new("food", FoodResources, r => Items.Resources[r].KcalPerKg, kcal, ForageFocus.Food);

    internal static readonly Req WaterStock = new("water", [Resource.Water], _ => 1, Npc.WaterStockL, ForageFocus.General);
    internal static readonly Req FoodStock = FoodReq(Npc.FoodStockKcal);

    static Req Of(MissingResource m) => new(string.Join("/", m.AnyOf), m.AnyOf, _ => 1, m.Kg,
        Items.Resources[m.AnyOf[0]].Category switch { ResourceCategory.Fuel => ForageFocus.Fuel, ResourceCategory.Food => ForageFocus.Food, _ => ForageFocus.Materials });

    readonly Mind mind = agent.Mind;
    readonly IMemory memory = Memories.Of(agent);
    readonly Inventory pack = agent.Mind.Pack;
    readonly GeneratedMap map = Map.Of(world);
    AgentId Id => agent.Id;
    Species Kind => agent.Species;
    TileId Here => agent.Tile;
    BodyState Body => agent.Body;
    SpeciesStats Stats => SpeciesTable.Of(agent.Species);
    TileId Camp => mind.Camp ?? Here;
    bool AtCamp => Here == Camp;
    double RoomKg => Items.PackRoomKg(pack);
    double RoomFor(Resource r) => Items.RoomKg(pack, r);
    Inventory? PileHere => world.Tiles.GetValueOrDefault(Here)?.Pile;
    FireState? PitHere => Fire.CurrentPitAt(world, Here);
    bool BurningHere => PitHere is { } p && Fire.IsActive(p);
    bool LitHere => BurningHere || PitHere is { HasEmbers: true };
    double? fireHereHours;
    double FireHereHours => fireHereHours ??= BurningHere ? Fire.HoursItWillBurn(PitHere!) : 0;
    bool Cold => CorePriority(Body.CoreTempF, mind.Plan?.Stat == Stat.Warmth) >= Priority.Need;

    PlanRunner? runner;
    Dictionary<(PoolId, ForageFocus, int), IReadOnlyDictionary<Resource, double>>? expected;
    StatPriorities? priorities;
    StatPriorities PrioritiesNow => priorities ??= Priorities();


    public PlanRunner Runner => runner ??= new(world, agent, View, this);

    /// Hands carry a pack, keep a fire and a camp's stock, and fetch what they eat.
    bool Hands => Fauna.HasHands(agent);
    bool WhereItLies => Feeding.WhereItLies(agent);
    bool CanMove => Survival.Body.Speed(Body) > 0;

    /// Before anything else is weighed, its camp moves with the march, or to the leader's camp, never from a job's camp.
    void Settle()
    {
        if (settled) return;
        settled = true;
        if (march != null) mind.Camp = Here;
        else if (mind.Job == null && LeadersCamp() is TileId leadersCamp) mind.Camp = leadersCamp;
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
            StepVerb.Stanch => Chose(next, Stat.Health, by.Why),
            StepVerb.MakeRoom when mind.Plan is { } plan => Chose(next, plan.Stat, HeldTo[plan.Stat]),
            StepVerb.Flee or StepVerb.MakeRoom => Chose(next, null, by.Why),
            StepVerb.Go or StepVerb.Pack or StepVerb.TopUp or StepVerb.Gather or StepVerb.PickUp or StepVerb.Butcher or StepVerb.Hunt
                or StepVerb.Fire or StepVerb.Explore or StepVerb.Eat or StepVerb.Drink or StepVerb.Rest or StepVerb.Wait or StepVerb.Follow
                => throw new ArgumentOutOfRangeException(nameof(by), by.Verb, "Only a detour's verb breaks in"),
        });
    }

    public Move Ladder() => AsMove(Choose());

    /// A stat at Need or Critical passed over is told (NeedDropped); no answer is a hole (NeedStuck), and it explores.
    Next Choose()
    {
        ranked = Ranking();
        Runner.Retier(PrioritiesNow);
        if (Runner.Interrupt(PrioritiesNow, HasAStepFor) is { } ends)
        {
            if (ends.Fires != null && mind.Plan is { } ended) remake = (ended.Stat, ended.Priority);
            ClearPlan(ends);
            (priorities, bodyWants) = (null, null);
            if (ends == CompanyLeaving && LeavingFar() is { } lead) only = Company.Headed(lead);
        }
        ranked = Ranking();
        if (Hands && GoOnSharpening() is { } goOn) return Chose(goOn, null, "a sharpen begun holds the blade");
        foreach (var (stat, priority) in ranked.Where(x => x.Priority >= Priority.Need))
            if (InHand(stat) is { } quick) return Chose(quick, stat, MetFirst[stat]);
        if (AskFirst() is { } ask) return Chose(ask.Next, ask.Stat, null);
        if (Hands && PrioritiesNow.Worst < Priority.Need && BladeToSharpen() is { } edge)
            return Chose(edge, null, "nothing at Need");
        if (MakeCamp() is { } make) return Chose(make, null, "nothing at Need");
        if (March() is { } on)
        {
            ClearPlan(MarchingOn);
            return Chose(on, null, "on toward the pass");
        }
        if (WorkTheJob() is { } job)
        {
            ClearPlan(OnTheJob);
            return Chose(job, null, "on its job");
        }
        if (ComeForPeople() is { } come) return Chose(come.Steps != null ? WalkWithNoGoal(come) : come, Stat.Food, "someone to come for");
        var kept = mind.Plan;
        if (kept != null && WorkSteps() is { } onward) return Chose(onward, kept.Stat, HeldTo[kept.Stat]);
        // A wait in force (WaitOn): what else it does, its plan kept.
        if (kept != null && mind.Steps is [{ Verb: StepVerb.Wait }, ..]) return Chose(NoPlan(), kept.Stat, HeldTo[kept.Stat]);
        if (mind.Plan is { } still && PlanFor(still.Stat, still.Priority).Step is { } step)
            return Chose(Commit(step), still.Stat, HeldTo[still.Stat]);
        if (mind.Plan != null) ClearPlan(PlanRunner.StepsDone);
        if (ranked is [(Stat.Food, >= Priority.Need), ..]) Disperse();
        foreach (var (stat, priority) in remake is { } again ? ranked.Where(r => r.Stat != again.Stat).Prepend(again) : ranked)
        {
            var pursuit = PlanFor(stat, priority);
            if (pursuit.Step is { } next)
            {
                Runner.Adopt(new Plan(stat, priority, world.Minute, TimeLimit(next.ForecastMinutes)));
                // The flee detour is read again before the new plan's first step: a Need that found nothing, a Wait, runs from the
                // threats it held its ground against.
                var first = SetOut(Commit(next), stat, priority);
                return Chose(first, stat, remake?.Stat == stat ? "its plan remade on news of its own" : null);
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
                Runner.Adopt(new Plan(stat, priority, world.Minute, TimeLimit(look.ForecastMinutes)));
                return Chose(SetOut(Commit(look), stat, priority), stat, null);
            }
            Drop(stat, priority, "stuck, with nowhere to explore");
        }
        return Chose(NoPlan(), null, "nothing else to do");
    }

    Next NoPlan() => Carrion() ?? (mind.Plan == null ? WorkSteps() : null) ?? NothingWanted();

    /// Where its company has set out for (CompanyLeaving): the one tile a goal's planner weighs against staying.
    TileId? only;

    (Stat Stat, Priority Priority)? remake;

    static int TimeLimit(double forecastMinutes) => PlanRunner.TimeLimit(forecastMinutes);
}
