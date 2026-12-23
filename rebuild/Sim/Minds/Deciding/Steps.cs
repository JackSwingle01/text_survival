using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    void ClearPlan(Interruption why) => Runner.ClearPlan(why);

    static Next? ToNext(Move? move) => move is { } m ? new Next(m.Activity, m.Minutes, m.ForecastMinutes) : null;

    Next Adopt(Plan plan, Next answer)
    {
        answered = (plan.Goal, plan.Priority, answer);
        return ToNext(Runner.Adopt(plan, StepsOf(answer), answer.Route, answer.RouteMinutes)) ?? answer;
    }

    Next Commit(Next answer)
    {
        if (mind.Plan is { } plan) answered = (plan.Goal, plan.Priority, answer);
        return ToNext(Runner.Commit(StepsOf(answer), answer.Route, answer.RouteMinutes)) ?? answer;
    }

    /// Every answer has a step, work in place one Work step here; hands Pack leaving camp, and TopUp homeward with nothing at Need.
    List<PlanStep> StepsOf(Next answer)
    {
        if (answer.Activity is Travel && WorkedHere(answer)) throw new InvalidOperationException($"{Id} was given a walk with nowhere to go");
        var steps = (answer.Steps
            ?? (WorkedHere(answer) ? [new PlanStep(StepVerb.Work, Here, WorkMinutes: WorkHereMinutes(answer))]
            : answer.Trip is [var leaf] && answer.At == leaf.Tile ? [StepOf(leaf, leaf.For.AnyOf)]
            : [new PlanStep(StepVerb.Go, answer.At!.Value)])).ToList();
        // A marcher's camp is wherever it stands (Settle): it never packs to leave it.
        if (Hands && AtCamp && march == null && steps[0].At != Camp) steps.Insert(0, new PlanStep(StepVerb.Pack, Camp));
        if (Hands && steps is [{ Verb: StepVerb.Go } home] && home.At == Camp && ActedOn(PrioritiesNow) < Priority.Need)
            steps.InsertRange(0, FromHere().RouteTo(Camp).Prepend(Here)
                .Where(t => t != Camp && (t == Here ? PileHere != null : memory.Place(world, t)?.Pile is { Count: > 0 }))
                .Select(t => new PlanStep(StepVerb.TopUp, t)));
        return steps;
    }

    /// The plan's planner, asked once a decision: what is committed is its answer, and a Work step does it.
    (Goal Goal, Priority Priority, Pursuit Pursuit)? answered;

    Pursuit Answer(Plan plan)
    {
        if (answered is { } a && a.Goal == plan.Goal && a.Priority == plan.Priority) return a.Pursuit;
        var pursuit = PlanFor(plan.Goal, plan.Priority);
        answered = (plan.Goal, plan.Priority, pursuit);
        return pursuit;
    }

    /// Work where it stands runs as long as a plan on its forecast may: its plan's time limit ends it first.
    static int WorkHereMinutes(Next answer) => (int)(PlanRunner.TimeLimit(answer.ForecastMinutes) / PlanRunner.TimeLimitFactor);

    bool WorkedHere(Next answer) => answer.Steps == null && !(answer.Trip is [var leaf] && answer.At == leaf.Tile)
        && (answer.At is not TileId at || at == Here);

    /// The Work step: its planner's act here, handed back once it answers with a walk or a source; an idle pick's, done once.
    StepWork WorkHere() => mind.Plan is { } plan && Answer(plan).Step is { } answer
        ? !WorkedHere(answer) ? StepWork.HandBack : plan.Priority == Priority.None ? StepWork.Finish(AsMove(answer)) : StepWork.Do(AsMove(answer))
        : StepWork.Done;

    static Leaf LeafOf(PlanStep step)
    {
        var via = step.Verb switch
        {
            StepVerb.PickUp => Via.PickUp,
            StepVerb.Gather => Via.Gather,
            StepVerb.Butcher => Via.Butcher,
            StepVerb.Hunt => Via.Hunt,
            StepVerb.Go or StepVerb.Pack or StepVerb.TopUp or StepVerb.Fire or StepVerb.Explore or StepVerb.Flee or StepVerb.Eat or StepVerb.Drink
                or StepVerb.Rest or StepVerb.Wait or StepVerb.Follow or StepVerb.MakeRoom or StepVerb.Stanch or StepVerb.InHand or StepVerb.Work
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
            Fetches: [.. leaf.For.AnyOf.Distinct().Order()], Keeps: [.. keep.Distinct().Order()]);

    static bool IsSource(PlanStep step) => step.Verb is StepVerb.PickUp or StepVerb.Gather or StepVerb.Butcher or StepVerb.Hunt;

    IReadOnlyList<Leaf> TripLeaves() => [.. mind.Steps.Where(IsSource).Select(LeafOf)];

    double Carried(PlanStep step) => (step.Fetches ?? []).Sum(r => Items.Have(pack, r));

    Next? WorkSteps() => ToNext(Runner.WorkSteps());

    /// It crosses where its body may, the walk read without its forecasts (only hands are told the crossing's minutes).
    Move? IStepper.Cross(Direction dir)
    {
        if (Offered.Walk.Pick(a => a is Travel t && t.Dir == dir) is not { Refused: null } go) return null;
        return new Move(go.Activity, Verbs.UntilDoneMinutes, Hands ? Trip.Time(world, Id, dir).TotalMinutes : 0);
    }

    /// A tile with people a predator would not come at: its view avoids it.
    bool HeldOff(TileId to) => Fauna.IsPredator(agent.Species) && Nearby.At(world, to).Any(a => Fauna.HasHands(a) && Sim.InTheWorld(world, a))
        && !Combat.WouldEnter(world, agent, to);

    bool IStepper.IsSource(PlanStep step) => IsSource(step);

    /// An explore hop is handed back once its tile is a frontier no longer: it need not stand on one to see past it.
    bool IStepper.HandsBack(PlanStep step) => step.Verb == StepVerb.Explore && !Frontier.Is(world, memory, step.At);

    /// The step's verb on arrival: a source's done test is carrying CarryKg of what it fetches; eating where food lies goes on
    /// until the goal is met or the source is gone (marked, unless it is quarry) or thinned past its forecast.
    StepWork IStepper.Work(PlanStep head)
    {
        switch (head.Verb)
        {
            case StepVerb.Fire or StepVerb.Explore: return StepWork.HandBack;
            case StepVerb.Eat: return EatWhereItLies(head);
            // A wait in force (WaitOn) hands back to Choose, which goes on to what else it does.
            case StepVerb.Wait: return StepWork.HandBack;
            case StepVerb.Drink: return Allowed<Drink>() is { } drink ? StepWork.Do(new Move(drink, DrinkMinutes(drink), DrinkMinutes(drink))) : StepWork.Failed(mark: true);
            case StepVerb.Rest: return SleepHere() is { } rest ? StepWork.Do(AsMove(rest)) : StepWork.HandBack;
            case StepVerb.Work: return WorkHere();
            case StepVerb.Pack when (PackKit(TripLeaves()) ?? WaterForTrip()) is { } packing: return StepWork.Do(AsMove(packing));
            case StepVerb.TopUp when TopUp() is { } topUp: return StepWork.Do(AsMove(topUp));
            case StepVerb.PickUp or StepVerb.Gather or StepVerb.Butcher or StepVerb.Hunt:
                if (head.CarryKg == null) Runner.Worked(head = head with { CarryKg = Carried(head) + head.Kg });
                if (Carried(head) >= head.CarryKg - DustKg) break;
                if (head.WorkMinutes > 0) return DoStep(head);
                if (Carried(head) > head.CarryKg - head.Kg + DustKg) break;
                return StepWork.Failed(mark: true);
        }
        return StepWork.Done;
    }

    static Move AsMove(Next next) => new(next.Activity, next.Minutes, next.ForecastMinutes);

    StepWork EatWhereItLies(PlanStep step)
    {
        double rate = Fauna.FoodAt(world, agent, mind, Here)?.PerMinute ?? 0;
        if (rate <= 0) return StepWork.Failed(mark: Fauna.Marks((Fauna.FoodKind)step.Index));
        if (!step.Begun) Runner.Worked(step = step with { Begun = true, PerMinute = rate });
        // Grazed down or crowded, it weighs going on: leaving falls out of the choice (spec "Grazing").
        if (rate * Planner.StayFactor < step.PerMinute) return StepWork.Failed(mark: false);
        return StepWork.Do(AsMove(Meal() ?? new(WaitHere, NibbleMinutes, NibbleMinutes)));
    }

    StepWork DoStep(PlanStep step)
    {
        if (Do(LeafOf(step), step.Keeps ?? []) is not { } next) return StepWork.Failed(mark: true);
        switch (next.Activity)
        {
            case PickUp when step.Verb == StepVerb.PickUp:
            case Butcher:
                return StepWork.Finish(AsMove(next));
            case Gather or HuntSmallGame:
                Runner.Worked(step with { WorkMinutes = Math.Max(0, step.WorkMinutes - next.Minutes) });
                break;
            case var clears when clears == FirstClear(LeafOf(step))?.Activity:
                Runner.Worked(step with { WorkMinutes = Math.Max(MinStintMinutes, step.WorkMinutes - (int)next.ForecastMinutes) });
                break;
        }
        return StepWork.Do(AsMove(next));
    }

    bool Failed(Via via, TileId t, int index) => Runner.Failed(VerbOf(via), t, index);

    IReadOnlyList<(Goal Goal, Priority Priority)> ranked = [];
    List<PassedOver>? dropped;

    bool IsDropped(Goal goal) => dropped?.Exists(d => d.Goal == goal) == true;

    /// Told once: passed over again at the same priority for the same reason as at the last decision is no news.
    void Drop(Goal goal, Priority priority, string reason)
    {
        if (IsDropped(goal)) return;
        var over = new PassedOver(goal, priority, reason);
        (dropped ??= []).Add(over);
        if (mind.PassedOver?.Contains(over) != true)
            events.Add(new NeedDropped(world.Minute, Id, Here, goal, priority, reason));
    }

    /// The step taken, serving this goal (null: none): every goal at Need or Critical ranked above it is passed over for the reason.
    static string HeldTo(Goal goal) => $"held to its {Words(goal)} plan";

    static string MetFirst(Goal goal) => $"{Words(goal)} met first from what is in hand";

    static string Words(Goal goal) => (goal.Asked ? $"asked {goal}" : goal.ToString()).ToLowerInvariant();

    Next Chose(Next next, Goal? serves, string? reason)
    {
        foreach (var (goal, priority) in ranked)
        {
            if (goal == serves) break;
            if (priority >= Priority.Need && !IsDropped(goal))
                Drop(goal, priority, Skips(goal) ? Pursuit.Skip(KnowsNone).Reason! : reason ?? throw new InvalidOperationException($"{Id} passes over {goal} at {priority} with no reason"));
        }
        mind.LastDecision = new Decision(world.Minute, serves, ranked);
        mind.PassedOver = dropped;
        return next;
    }

    /// Its own news, after the runner's rules: off camp on any but a warmth plan, its core Critical by the time it got there; and,
    /// on what it took in at its last look, better food sensed, a packmate setting out, a threat on its way or where it was going.
    static readonly Interruption[] Own =
    [
        new("the way to camp", s => ((Deciding)s).ColdByCamp()),
        new("better food sensed", s => ((Deciding)s).BetterFoodSensed(), OnTheWay: true),
        new("a packmate set out", s => ((Deciding)s).PackmateSetOut(), OnTheWay: true),
        new("a threat on the way", s => ((Deciding)s).ThreatOnItsWay(), OnTheWay: true),
        new("a threat where it was going", s => ((Deciding)s).ThreatWhereItWasGoing(), OnTheWay: true),
    ];

    IReadOnlyList<Interruption> IStepper.Interrupts => Own;

    static readonly Detour[] Detours =
    [
        new("a threat close by", StepVerb.Flee, s => ((Deciding)s).FleeStep(), (s, step) => ((Deciding)s).FleeOn(step), OnTheWay: true),
        new("room made in the pack", StepVerb.MakeRoom, s => ((Deciding)s).RoomStep(), (s, _) => ((Deciding)s).RoomMade()),
        new("a Critical bleed stanched", StepVerb.Stanch, s => ((Deciding)s).StanchStep(), (s, _) => ((Deciding)s).Stanched(), OnTheWay: true),
        new("a Need met from what is in hand", StepVerb.InHand, s => ((Deciding)s).InHandStep(), (s, step) => ((Deciding)s).MetInHand(Goals.Of((Stat)step.Index))),
    ];

    /// A Need beside the plan's met on the spot, a drink or a bite, its plan waiting; the plan's own goal is its planner's.
    PlanStep? InHandStep()
    {
        if (mind.Plan is not { } plan) return null;
        foreach (var (goal, priority) in ranked)
            if (priority >= Priority.Need && goal != plan.Goal && Goals.StatOf(goal) is Stat stat && MetInHand(goal) != null) return new PlanStep(StepVerb.InHand, Here, Index: (int)stat);
        return null;
    }

    Move? MetInHand(Goal goal) => PrioritiesNow[goal] >= Priority.Need && (goal == Goal.Food ? BiteInHand() : InHand(goal)) is { } quick ? AsMove(quick) : null;

    IReadOnlyList<Detour> IStepper.Detours => Detours;

    bool ColdByCamp() => Sim.LivesTheFullBody(agent.Species) && !AtCamp && mind.Plan?.Goal != Goal.Warmth
        && CorePriority(CoreAtCampF(), false) == Priority.Critical;

    /// Whether it has looked about since it last chose (Memories.Watch): its news is read on what it took in only then.
    bool Looked => mind.Choice is Travel && mind.Steps is [var head, ..] && head.At == Here
        || mind.DecidedMinute is not long decided || Memories.LastGlanceMinute(world.Minute - 1) >= decided;

    /// The head step its news is about: where it goes. A Work step goes nowhere, and asks its planner afresh each decision.
    PlanStep? Head(Goal? goal = null) => Looked && mind.Steps is [var head, ..] && !Runner.IsDetour(head) && head.Verb != StepVerb.Work
        && (goal == null || mind.Plan?.Goal == goal) ? head : null;

    bool BetterFoodSensed() => Head(Goal.Food) is { } head && (QuarrySensed(head) || WhereItLies
        && (head.PerMinute < Fauna.FeedKcalPerMinute && Fauna.EatsMeat(agent.Species) && BetterSensed(head.PerMinute)
            || head is { Verb: StepVerb.Eat, Begun: true } && BetterGroundBeside()));

    bool PackmateSetOut() => Head(Goal.Food) is { PerMinute: <= 0 } head && Fauna.ShunsStrangers(agent.Species)
        && PackmatesTrip() is TileId trip && trip != head.At;

    bool ThreatOnItsWay()
    {
        if (Head() == null || mind.Plan!.Priority >= Priority.Critical) return false;
        foreach (var t in mind.Route) if (View.Avoids(t, Here)) return true;
        return false;
    }

    /// Whatever its priority: no plan is made into a threat's reach, so this one cannot be made again.
    bool ThreatWhereItWasGoing() => Head() is { } head && View.Threat(head.At);

    /// A goal that displaces the plan ends it only with a step to go on to, a held job's not just the walk back: else it flips between them.
    bool DropsItsPlanFor(Goal goal)
    {
        var priority = PrioritiesNow[goal];
        var pursuit = PlanFor(goal, priority);
        if (pursuit.Step is not { } step || !JobIsNews && OnlyBackToTheDropOff(goal, step.At)) return false;
        droppedFor = (goal, priority, pursuit);
        return true;
    }

    /// The plan made: the one the last was just dropped for, if this is its goal, else a new one.
    Pursuit Planned(Goal goal, Priority priority) => droppedFor is { } made && made.Goal == goal && made.Priority == priority ? made.Pursuit : PlanFor(goal, priority);

    (Goal Goal, Priority Priority, Pursuit Pursuit)? droppedFor;

    /// Ranked once for the priorities it holds: they are kept until news ends a plan.
    List<(Goal Goal, Priority Priority)> Ranking()
    {
        if (rankedNow == null || rankedFor != PrioritiesNow) (rankedFor, rankedNow) = (PrioritiesNow, Ranked(PrioritiesNow));
        return rankedNow;
    }

    GoalPriorities? rankedFor;
    List<(Goal Goal, Priority Priority)>? rankedNow;

    /// Highest priority first, ties in the ladder's order (a stable insertion: it runs every decision).
    static List<(Goal Goal, Priority Priority)> Ranked(GoalPriorities now)
    {
        var ranked = new List<(Goal Goal, Priority Priority)>(Survival.Priorities.Ladder.Length);
        foreach (var goal in now.Goals)
        {
            var p = now[goal];
            if (p <= Priority.None) continue;
            int at = ranked.Count;
            while (at > 0 && ranked[at - 1].Priority < p) at--;
            ranked.Insert(at, (goal, p));
        }
        return ranked;
    }

    /// With hands, what is met on the spot: a fire's warmth, water here, off the pile or melted, and a remedy. A mouth's water here
    /// is weighed against water elsewhere and drunk on a plan's Drink step (ForWater).
    Next? InHand(Goal goal) => Goals.StatOf(goal) switch
    {
        Stat.Warmth => Hands && AtFireSite && Cold ? LightOrTend(HoursToDaylight()) : null,
        Stat.Water => !Hands ? null
            : DrinkHere() is { } drink ? new(drink, DrinkMinutes(drink), DrinkMinutes(drink))
            : PileHere is { } s && Items.Have(s, Resource.Water) > DustKg && (DrinksStillNow || !Stagnant(s)) ? Take(Resource.Water, Math.Min(KitWaterL, Items.Have(s, Resource.Water)), [])
            : MeltHere(),
        Stat.Health => ActedOn(PrioritiesNow) <= PrioritiesNow[Goal.Health] ? TreatFromPack() : null,
        Stat.Food or Stat.Rest or Stat.Dirty or Stat.Company or null => null,
    };

    /// Whether its planner's answer to no known source is to skip it: only company's, knowing none of its kind.
    bool Skips(Goal goal) => goal == Goal.Company && KnowsNoneOfItsKind;

    /// The worst of the stats it can act on: a Need its planner skips is held with no plan, and shuts no gate "nothing at Need".
    Priority ActedOn(GoalPriorities p)
    {
        var worst = Priority.None;
        foreach (var goal in p.Goals)
            if (Goals.StatOf(goal) != null && p[goal] > worst && !Skips(goal)) worst = p[goal];
        return worst;
    }

    Pursuit PlanFor(Goal goal, Priority priority) => goal.Asked ? ForAsked(goal) : priority == Priority.None ? IdleFor(goal) : goal.Kind switch
    {
        GoalKind.Warmth => ForWarmth(priority),
        GoalKind.Water => ForWater(priority),
        GoalKind.Rest => ForRest(priority),
        GoalKind.Food => ForFood(priority),
        GoalKind.Dirty => ForWash(priority),
        GoalKind.Health => ForHealth(priority),
        GoalKind.Company => ForCompany(priority),
        GoalKind.Store => goal.Store == StoreKind.Fuel ? ForWarmth(Priority.Want) : Hands ? StockCamp(StoreReq(goal with { Amount = TopUpLine(goal) }), goal) : default,
        GoalKind.Upkeep => ForUpkeep(),
        GoalKind.March => ForMarch(),
        GoalKind.Make or GoalKind.Explore or GoalKind.Kit => throw new ArgumentOutOfRangeException(nameof(goal), goal.Kind, "Only asked, or idle"),
    };

    /// A camp's own store's top-up line: water in litres, food in kcal.
    static double TopUpLine(Goal store) => store.Store switch
    {
        StoreKind.Water => WaterStock.Amount,
        StoreKind.Food => FoodStock.Amount,
        StoreKind.Fuel or StoreKind.Materials or null => throw new ArgumentOutOfRangeException(nameof(store), store, "Kept only asked, or as warmth's"),
    };
}
