using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    void ClearPlan(Interruption why) => Runner.ClearPlan(why);

    static Next? ToNext(Move? move) => move is { } m ? new Next(m.Activity, m.Minutes, m.ForecastMinutes) : null;

    /// Setting out, or given its steps: with hands, Pack first when leaving camp, a TopUp at each pile on the way home with nothing
    /// at Need. Returns the head step's act; the planner's route to the first step is walked as found.
    Next Commit(Next step)
    {
        if (step.Steps == null && step.Activity is not Travel) return step;
        var steps = (step.Steps
            ?? (step.Trip is [var leaf] && step.At == leaf.Tile ? [StepOf(leaf, leaf.For.AnyOf)]
            : step.At is TileId at ? [new PlanStep(StepVerb.Go, at)] : [])).ToList();
        if (steps.Count == 0) return step;
        // A marcher's camp is wherever it stands (Settle): it never packs to leave it.
        if (Hands && AtCamp && march == null && steps[0].At != Camp) steps.Insert(0, new PlanStep(StepVerb.Pack, Camp));
        if (Hands && steps is [{ Verb: StepVerb.Go } home] && home.At == Camp && PrioritiesNow.Worst < Priority.Need)
            steps.InsertRange(0, FromHere().RouteTo(Camp).Prepend(Here)
                .Where(t => t != Camp && (t == Here ? PileHere != null : memory.Place(world, t)?.Pile is { Count: > 0 }))
                .Select(t => new PlanStep(StepVerb.TopUp, t)));
        return ToNext(Runner.Commit(steps, step.Route, step.RouteMinutes)) ?? step;
    }

    static Leaf LeafOf(PlanStep step)
    {
        var via = step.Verb switch
        {
            StepVerb.PickUp => Via.PickUp,
            StepVerb.Gather => Via.Gather,
            StepVerb.Butcher => Via.Butcher,
            StepVerb.Hunt => Via.Hunt,
            StepVerb.Go or StepVerb.Pack or StepVerb.TopUp or StepVerb.Fire or StepVerb.Explore or StepVerb.Flee or StepVerb.Eat or StepVerb.Drink
                or StepVerb.Rest or StepVerb.Wait or StepVerb.Follow or StepVerb.MakeRoom or StepVerb.Stanch or StepVerb.InHand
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

    /// Walking is not deciding: only what PlanRunner.GoOn reads stops it; a pack that would come for someone weighs that first.
    public Move? GoOn()
    {
        if (mind.Plan is not { } plan || WouldComeForSomeone()) return null;
        Runner.Retier(PrioritiesNow);
        plan = mind.Plan;
        bool outranked = plan.Priority < Priority.Critical && PrioritiesNow.Worst == Priority.Critical
            || plan.Stat == Stat.Job && Survival.Priorities.Ladder.Any(s => Displaces(s, PrioritiesNow[s], plan));
        return Runner.GoOn(outranked);
    }

    Next? WorkSteps() => ToNext(Runner.WorkSteps());

    /// It crosses where its body may, the walk read without its forecasts (only hands are told the crossing's minutes);
    /// onto a tile with people a predator would not come at, it waits where it is (HeldOff).
    Move? IStepper.Cross(Direction dir)
    {
        if (!Fauna.Fleeing(mind) && HeldOff(Map.Step(Here, dir))) return new Move(WaitHere, 1, 1);
        if (Offered.Walk.Pick(a => a is Travel t && t.Dir == dir) is not { Refused: null } go) return null;
        return new Move(go.Activity, Verbs.UntilDoneMinutes, Hands ? Trip.Time(world, Id, dir).TotalMinutes : 0);
    }

    bool HeldOff(TileId to) => Fauna.IsPredator(agent.Species) && Nearby.At(world, to).Any(a => Fauna.HasHands(a) && Sim.InTheWorld(world, a))
        && !Combat.WouldEnter(world, agent, to);

    bool IStepper.IsSource(PlanStep step) => IsSource(step);

    /// An explore hop is handed back once its tile is an edge no longer: it need not stand on one to see past it.
    bool IStepper.HandsBack(PlanStep step) => step.Verb == StepVerb.Explore && !IsEdge(step.At);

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
            case StepVerb.Drink: return Allowed<Drink>() is { } drink ? StepWork.Do(new Move(drink, Work.DrinkMinutes, Work.DrinkMinutes)) : StepWork.Failed(mark: true);
            case StepVerb.Rest: return SleepHere() is { } rest ? StepWork.Do(AsMove(rest)) : StepWork.HandBack;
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
        return StepWork.Do(AsMove(Meal() ?? new(WaitHere, 1, 1)));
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
        }
        return StepWork.Do(AsMove(next));
    }

    bool Failed(Via via, TileId t, int index) => Runner.Failed(VerbOf(via), t, index);

    IReadOnlyList<(Stat Stat, Priority Priority)> ranked = [];
    Dictionary<Stat, (Priority Priority, string Reason)>? dropped;

    /// Told once: passed over again at the same priority for the same reason as at the last decision is no news.
    void Drop(Stat stat, Priority priority, string reason)
    {
        if ((dropped ??= []).ContainsKey(stat)) return;
        dropped[stat] = (priority, reason);
        if (mind.LastDecision?.Dropped.GetValueOrDefault(stat) != (priority, reason))
            events.Add(new NeedDropped(world.Minute, Id, Here, stat, priority, reason));
    }

    /// The step taken, serving this stat (null: none): every stat at Need or Critical ranked above it is passed over for the reason.
    static readonly IReadOnlyDictionary<Stat, string> HeldTo = Enum.GetValues<Stat>().ToDictionary(s => s, s => $"held to its {s.ToString().ToLowerInvariant()} plan"),
        MetFirst = Enum.GetValues<Stat>().ToDictionary(s => s, s => $"{s.ToString().ToLowerInvariant()} met first from what is in hand");

    static readonly Dictionary<Stat, (Priority, string)> NoneDropped = [];

    Next Chose(Next next, Stat? serves, string? reason)
    {
        foreach (var (stat, priority) in ranked)
        {
            if (stat == serves) break;
            if (priority >= Priority.Need && dropped?.ContainsKey(stat) != true)
                Drop(stat, priority, reason ?? throw new InvalidOperationException($"{Id} passes over {stat} at {priority} with no reason"));
        }
        mind.LastDecision = new Decision(world.Minute, serves, ranked, dropped ?? NoneDropped);
        return next;
    }

    /// Its own news, after the runner's rules: off camp on any but a warmth plan, its core Critical by the time it got there; and,
    /// on what it took in at its last look, better food sensed, a packmate setting out, a threat on its way.
    static readonly Interruption[] Own =
    [
        new("the way to camp", s => ((Deciding)s).ColdByCamp()),
        new("better food sensed", s => ((Deciding)s).BetterFoodSensed(), OnTheWay: true),
        new("a packmate set out", s => ((Deciding)s).PackmateSetOut(), OnTheWay: true),
        new("a threat on the way", s => ((Deciding)s).ThreatOnItsWay(), OnTheWay: true),
    ];

    IReadOnlyList<Interruption> IStepper.Interrupts => Own;

    static readonly Detour[] Detours =
    [
        new("a threat close by", StepVerb.Flee, s => ((Deciding)s).FleeStep(), (s, step) => ((Deciding)s).FleeOn(step), OnTheWay: true),
        new("room made in the pack", StepVerb.MakeRoom, s => ((Deciding)s).RoomStep(), (s, _) => ((Deciding)s).RoomMade()),
        new("a Critical bleed stanched", StepVerb.Stanch, s => ((Deciding)s).StanchStep(), (s, _) => ((Deciding)s).Stanched(), OnTheWay: true),
        new("a Need met from what is in hand", StepVerb.InHand, s => ((Deciding)s).InHandStep(), (s, step) => ((Deciding)s).MetInHand((Stat)step.Index)),
    ];

    /// A Need beside the plan's met on the spot, a drink or a bite, its plan waiting; the plan's own stat is its planner's.
    PlanStep? InHandStep()
    {
        if (mind.Plan is not { } plan) return null;
        foreach (var (stat, priority) in ranked)
            if (priority >= Priority.Need && stat != plan.Stat && MetInHand(stat) != null) return new PlanStep(StepVerb.InHand, Here, Index: (int)stat);
        return null;
    }

    Move? MetInHand(Stat stat) => PrioritiesNow[stat] >= Priority.Need && (stat == Stat.Food ? BiteInHand() : InHand(stat)) is { } quick ? AsMove(quick) : null;

    IReadOnlyList<Detour> IStepper.Detours => Detours;

    bool ColdByCamp() => Sim.LivesTheFullBody(agent.Species) && !AtCamp && mind.Plan?.Stat != Stat.Warmth
        && CorePriority(CoreAtCampF(), false) == Priority.Critical;

    /// Whether it has looked about since it last chose (Memories.Watch): its news is read on what it took in only then.
    bool Looked => mind.Choice is Travel && mind.Steps is [var head, ..] && head.At == Here
        || mind.DecidedMinute is not long decided || Memories.LastGlanceMinute(world.Minute - 1) >= decided;

    PlanStep? Head(Stat? stat = null) => Looked && mind.Steps is [var head, ..] && !Runner.IsDetour(head)
        && (stat == null || mind.Plan?.Stat == stat) ? head : null;

    bool BetterFoodSensed() => WhereItLies && Head(Stat.Food) is { } head
        && (head.PerMinute < Fauna.FeedKcalPerMinute && Fauna.EatsMeat(agent.Species) && BetterSensed(head.PerMinute)
            || head is { Verb: StepVerb.Eat, Begun: true } && BetterGroundBeside());

    bool PackmateSetOut() => Head(Stat.Food) is { PerMinute: <= 0 } head && Fauna.ShunsStrangers(agent.Species)
        && PackmatesTrip() is TileId trip && trip != head.At;

    bool ThreatOnItsWay() => Head() is { } head && mind.Plan!.Priority < Priority.Critical && ThreatOnTheWay(mind.Route, head.At);

    bool ThreatOnTheWay(List<TileId> route, TileId at)
    {
        foreach (var t in route) if (View.Avoids(t, Here)) return true;
        return View.Threat(at);
    }

    /// A worse stat with no step (nowhere to look, nothing to do) makes no plan, so it ends none: ending it each minute flips between Wants.
    bool HasAStepFor(Stat stat) => PlanFor(stat, PrioritiesNow[stat]).Step != null;

    /// Ranked once for the priorities it holds: they are kept until news ends a plan.
    List<(Stat Stat, Priority Priority)> Ranking()
    {
        if (rankedNow == null || rankedFor != PrioritiesNow) (rankedFor, rankedNow) = (PrioritiesNow, Ranked(PrioritiesNow));
        return rankedNow;
    }

    StatPriorities? rankedFor;
    List<(Stat Stat, Priority Priority)>? rankedNow;

    /// Highest priority first, ties in the ladder's order (a stable insertion: it runs every decision).
    static List<(Stat Stat, Priority Priority)> Ranked(StatPriorities now)
    {
        var ranked = new List<(Stat Stat, Priority Priority)>(Survival.Priorities.Ladder.Length);
        foreach (var stat in Survival.Priorities.Ladder)
        {
            var p = now[stat];
            if (p <= Priority.None) continue;
            int at = ranked.Count;
            while (at > 0 && ranked[at - 1].Priority < p) at--;
            ranked.Insert(at, (stat, p));
        }
        return ranked;
    }

    /// With hands, what is met on the spot: a fire's warmth, water here, off the pile or melted, a remedy, and a day's job ended at
    /// camp. A mouth's water here is weighed against water elsewhere and drunk on a plan's Drink step (ForWater).
    Next? InHand(Stat stat) => stat switch
    {
        Stat.Warmth => Hands && AtFireSite && Cold ? LightOrTend(HoursToDaylight()) : null,
        Stat.Water => !Hands ? null
            : Allowed<Drink>() is { } drink ? new(drink, Work.DrinkMinutes, Work.DrinkMinutes)
            : PileHere is { } s && Items.Have(s, Resource.Water) > DustKg ? Take(Resource.Water, Math.Min(KitWaterL, Items.Have(s, Resource.Water)), [])
            : MeltHere(),
        Stat.Health => PrioritiesNow.Worst <= PrioritiesNow[Stat.Health] ? TreatFromPack() : null,
        Stat.Job => JobInHand(),
        _ => null,
    };

    Pursuit PlanFor(Stat stat, Priority priority) => stat switch
    {
        Stat.Warmth => ForWarmth(priority),
        Stat.Water => ForWater(priority),
        Stat.Rest => ForRest(priority),
        Stat.Food => ForFood(priority),
        Stat.Dirty => ForWash(priority),
        Stat.Health => ForHealth(priority),
        Stat.Company => ForCompany(priority),
        Stat.Job => ForJob(),
        Stat.Kit => ForKit(),
        _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Not a stat a mind pursues"),
    };
}
