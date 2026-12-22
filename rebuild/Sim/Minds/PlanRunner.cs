namespace Survival;

/// Runs any agent's plan: the mind ranks its goals and makes the steps, this commits, walks, works, ticks off, fails and detours.
public sealed class PlanRunner(World world, Agent agent, WorldView view, IStepper stepper)
{
    public const double TimeLimitFactor = 2;
    public const int MinTimeLimitMinutes = 60, MinStepMinutes = 30, FailedSourceMinutes = 1440;
    /// A walk beyond the routes' reach: this a tile, as the crow flies.
    const int GuessTileMinutes = 30;

    Mind Mind => agent.Mind;
    TileId Here => agent.Tile;

    RouteMap? fromHere;
    Dictionary<TileId, RouteMap>? toSite;

    public WorldView View => view;

    public static int TimeLimit(double forecastMinutes) =>
        (int)Math.Min(int.MaxValue / 2, Math.Max(MinTimeLimitMinutes, TimeLimitFactor * forecastMinutes));

    /// The news that ended the plan in force: a new plan is taken only after one (Adopt).
    public Interruption? Ended { get; private set; }

    public void ClearPlan(Interruption why)
    {
        if (Mind.Plan != null) Ended = why;
        Mind.Plan = null;
        KeepOnlyDetours();
    }

    /// The plan taken with its steps, never without one, and set out on.
    public Move? Adopt(Plan plan, List<PlanStep> steps, IReadOnlyList<TileId>? route = null, double routeMinutes = 0)
    {
        if (Mind.Plan is { } inForce) throw new InvalidOperationException($"{agent.Id} took a {plan.Goal} plan over its {inForce.Goal} plan in force, with no news to end it");
        if (steps.Count == 0) throw new InvalidOperationException($"{agent.Id} took a {plan.Goal} plan with no step");
        Mind.Plan = plan;
        return Commit(steps, route, routeMinutes);
    }

    public void Worked(PlanStep head)
    {
        if (Mind.Steps is not [var was, ..] || was.Verb != head.Verb || was.At != head.At)
            throw new InvalidOperationException($"{agent.Id}'s head step is {Mind.Steps.FirstOrDefault()}, not {head.Verb} at {head.At}");
        Mind.Steps[0] = head;
    }

    public bool IsDetour(PlanStep step)
    {
        var detours = stepper.Detours;
        for (int i = 0; i < detours.Count; i++)
            if (detours[i].Verb == step.Verb) return true;
        return false;
    }

    void KeepOnlyDetours() => Mind.Steps.RemoveAll(s => !IsDetour(s));

    Detour Of(PlanStep detour) => stepper.Detours.First(d => d.Verb == detour.Verb);

    /// The head of the plan's own steps, under any detour.
    public PlanStep? PlanHead()
    {
        foreach (var step in Mind.Steps)
            if (!IsDetour(step)) return step;
        return null;
    }

    /// Read before the head step is walked or worked: a detour on the head goes on until its work comes to nothing, then is
    /// ticked off; else the first that fires, of all at the step or of those read on the way, pushes its step over the plan's.
    public (Detour By, Move Move)? Detour(bool atTheStep)
    {
        while (Mind.Steps is [var head, ..] && IsDetour(head))
        {
            var on = Of(head);
            if (on.Work(stepper, head) is { } move) return (on, move);
            Mind.Steps.Remove(head);
        }
        var detours = stepper.Detours;
        for (int i = 0; i < detours.Count; i++)
        {
            var detour = detours[i];
            if (!detour.OnTheWay && !atTheStep || detour.Fires(stepper) is not { } step) continue;
            Mind.Steps.Insert(0, step);
            if (detour.Work(stepper, step) is { } move) return (detour, move);
            Mind.Steps.Remove(step);
        }
        return null;
    }

    public void ForgetOldFailures() => Mind.FailedSources.RemoveAll(f => world.Minute - f.Minute >= FailedSourceMinutes);

    public bool Failed(StepVerb verb, TileId at, int index) => Mind.FailedSources.Exists(f => f.Verb == verb && f.At == at && f.Index == index);

    /// The plan's goal worse, or eased but still at Need: the plan goes on at its priority now, its steps kept.
    public void Retier(GoalPriorities now)
    {
        if (Mind.Plan is { } plan && now[plan.Goal] != plan.Priority && now[plan.Goal] >= Priority.Need) Mind.Plan = plan with { Priority = now[plan.Goal] };
    }

    public static readonly Interruption WorsePriority = new("a worse priority"), JobFirst = new("a job before its own Want"), PastTimeLimit = new("the time limit"), Done = new("done"),
        StepsDone = new("its steps are done"), StepFailed = new("a step failed");

    /// Why the plan ends here, off the way: a goal that displaces it and is worth dropping it for (dropsItFor), its time limit, its goal
    /// met, or the mind's own news.
    public Interruption? Interrupt(GoalPriorities now, Func<Goal, bool> dropsItFor)
    {
        if (Mind.Plan is not { } plan) return null;
        foreach (var goal in now.Goals)
            if (Priorities.Displaces(goal, now[goal], plan) && dropsItFor(goal)) return now[goal] > plan.Priority ? WorsePriority : JobFirst;
        if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes) return PastTimeLimit;
        if (now[plan.Goal] < plan.Priority) return Done;
        return Own(onTheWay: false);
    }

    Interruption? Own(bool onTheWay)
    {
        var own = stepper.Interrupts;
        for (int i = 0; i < own.Count; i++)
            if ((own[i].OnTheWay || !onTheWay) && own[i].Fires!(stepper)) return own[i];
        return null;
    }

    /// Each step due by its walk and work from here, times TimeLimitFactor, plus MinStepMinutes; a detour on the head stays.
    /// The planner's route to the first step, with its minutes, is taken as found: no search again.
    public Move? Commit(List<PlanStep> steps, IReadOnlyList<TileId>? route = null, double routeMinutes = 0)
    {
        if (steps.Count == 0) throw new InvalidOperationException($"{agent.Id}'s {Mind.Plan?.Goal} plan was given no step");
        double minutes = 0;
        var from = Here;
        if (route != null) Mind.Route = [.. route];
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            double walk = s.At == from ? 0 : i == 0 && route is [.., var end] && end == s.At ? routeMinutes
                : WalkMinutes(from, s.At, MapGen.Manhattan(s.At, from) * GuessTileMinutes);
            minutes += walk + s.WorkMinutes;
            steps[i] = s with { DueMinute = world.Minute + (long)(TimeLimitFactor * minutes) + MinStepMinutes };
            from = s.At;
        }
        KeepOnlyDetours();
        Mind.Steps.AddRange(steps);
        return WorkSteps();
    }

    /// Walking is not deciding: only a threat here, the time limits, a Critical over a lower plan or a new job over an own Want
    /// (outranked) and the mind's news read on the way stop it. The detours were read first.
    public Move? GoOn(bool outranked)
    {
        if (Mind.Plan is not { } plan || Mind.Steps is not [var head, ..] || IsDetour(head) || Aimed(head) is not { } aimed || Here == aimed.At) return null;
        head = aimed;
        if (view.ThreatTo(Here) != null) return null;
        if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes || world.Minute > head.DueMinute) return null;
        if (outranked || Own(onTheWay: true) != null) return null;
        return Along(head.At) ?? WalkTo(head.At);
    }

    Move? Along(TileId target)
    {
        if (Mind.Route is not [.., var last] || last != target) return null;
        // A route leaves out its start: there (-1), or off it, the next is its first tile, taken only when a step away.
        var next = Mind.Route[Mind.Route.IndexOf(Here) + 1];
        if (MapGen.Manhattan(Here, next) != 1 || Map.Blocked(Map.Of(world), Here, next) != null || view.Avoids(next, Here)) return null;
        return stepper.Cross(Map.DirectionTo(Here, next));
    }

    /// The head step walked to and done as chosen until its done test passes, the detours read first; a failed one ends the plan.
    public Move? WorkSteps()
    {
        while (Mind.Steps.Count > 0)
        {
            if (Detour(atTheStep: PlanHead() is { } next && Here == next.At) is var (_, detour)) return detour;
            if (Mind.Steps is not [var head, ..]) return null;
            if (Aimed(head) is not { } aimed)
            {
                Mind.Steps.RemoveAt(0);
                continue;
            }
            head = aimed;
            if (world.Minute > head.DueMinute) return Fail(head, stepper.IsSource(head));
            if (stepper.HandsBack(head)) return null;
            if (Here != head.At) return Along(head.At) ?? WalkTo(head.At) ?? Fail(head, stepper.IsSource(head));
            var work = stepper.Work(head);
            switch (work.Outcome)
            {
                case WorkOutcome.Doing: return work.Doing;
                case WorkOutcome.Finishing:
                    Mind.Steps.RemoveAt(0);
                    return work.Doing;
                case WorkOutcome.HandBack: return null;
                case WorkOutcome.Failed: return Fail(Mind.Steps[0], work.Mark);
            }
            Mind.Steps.RemoveAt(0);
        }
        return null;
    }

    /// A Follow step aimed afresh at where the one it follows is headed; null once it is with them (on their tile when agreed, else
    /// within one) or they are gone. Any other step as it is.
    PlanStep? Aimed(PlanStep step)
    {
        if (step is not { Verb: StepVerb.Follow, Follows: AgentId id }) return step;
        if (world.Agents.GetValueOrDefault(id) is not { } lead || !Sim.InTheWorld(world, lead)) return null;
        var to = Company.Headed(lead);
        if (MapGen.Chebyshev(Here, to) <= (Travelling.Holds(agent, lead) ? 0 : 1)) return null;
        if (to != step.At) Mind.Steps[0] = step = step with { At = to };
        return step;
    }

    Move? Fail(PlanStep step, bool mark)
    {
        if (mark) Mind.FailedSources.Add(new FailedSource(step.Verb, step.At, step.Index, world.Minute));
        ClearPlan(StepFailed);
        return null;
    }

    public RouteMap FromHere() => fromHere ??= Routes(into: null);

    /// The ways in to a site. Standing on it, the ways out stand for them: a forecast, near enough either way.
    public RouteMap ToSite(TileId site)
    {
        if (site == Here) return FromHere();
        toSite ??= [];
        if (!toSite.TryGetValue(site, out var routes)) toSite[site] = routes = Routes(into: site);
        return routes;
    }

    /// ToSite's minutes from one tile alone, searched no farther than it.
    double WalkMinutes(TileId from, TileId site, double otherwise)
    {
        if ((site == Here ? fromHere : toSite?.GetValueOrDefault(site)) is { } known) return known.MinutesTo(from, otherwise);
        if (!MayReach(from)) return otherwise;
        return Routes(into: site == Here ? null : site, until: (t, _) => t == from).MinutesTo(from, otherwise);
    }

    bool MayReach(TileId tile) => Trip.MayReach(world, agent, tile, view.Avoiding(Here));

    /// Into a threatened site, no way at all.
    RouteMap Routes(TileId? into, Func<TileId, int, bool>? until = null)
    {
        return Trip.Routes(world, agent.Id, into: into, until: into is TileId site && view.Threat(site) ? (_, _) => true : until,
            refused: view.Avoiding(Here));
    }

    public Move? WalkTo(TileId target)
    {
        if (target == Here || !MayReach(target)) return null;
        var routes = fromHere ?? Routes(into: null, until: (t, _) => t == target);
        if (!routes.Reaches(target)) return null;
        Mind.Route = [.. routes.RouteTo(target)];
        return stepper.Cross(routes.FirstStep(target)!.Value);
    }

    /// The flee detour's step, threatened here: to the nearest tile out of every threat's reach (ties nearer home) by ways that
    /// never come nearer one; none such, none. The plan waits under it, kept: news, not the flee, ends a plan.
    public PlanStep? FleeStep(TileId home, WorldView threats)
    {
        if (threats.ThreatTo(Here) == null) return null;
        int? safeMinutes = null;
        var routes = fromHere ?? Routes(into: null, until: (t, m) =>
        {
            if (safeMinutes is int first) return m > first;
            if (t != Here && !threats.Threat(t)) safeMinutes = m;
            return false;
        });
        var safe = routes.Minutes.Keys.Where(t => t != Here && !threats.Threat(t))
            .OrderBy(t => routes.Minutes[t]).ThenBy(t => MapGen.Manhattan(t, home)).ThenBy(t => t).Cast<TileId?>().FirstOrDefault();
        if (safe is not TileId to) return null;
        return new PlanStep(StepVerb.Flee, to);
    }

    public Move? FleeOn(PlanStep fleeing, WorldView threats) =>
        threats.ThreatTo(Here) != null && Here != fleeing.At && !threats.Threat(fleeing.At) ? WalkTo(fleeing.At) : null;

    /// The flee detour starts from this tile, a threat to it as long as the mind's view says (FleeOn).
    public static void FleeFrom(Mind mind, TileId from)
    {
        if (mind.Steps is not [{ Verb: StepVerb.Flee }, ..]) mind.Steps.Insert(0, new PlanStep(StepVerb.Flee, from));
    }
}
