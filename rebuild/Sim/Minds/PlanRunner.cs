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

    public void Adopt(Plan plan)
    {
        if (Mind.Plan is { } inForce) throw new InvalidOperationException($"{agent.Id} took a {plan.Stat} plan over its {inForce.Stat} plan in force, with no news to end it");
        Mind.Plan = plan;
        KeepOnlyDetours();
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

    /// The plan's stat worse, or eased but still at Need: the plan goes on at its priority now, its steps kept.
    public void Retier(StatPriorities now)
    {
        if (Mind.Plan is { } plan && now[plan.Stat] != plan.Priority && now[plan.Stat] >= Priority.Need) Mind.Plan = plan with { Priority = now[plan.Stat] };
    }

    public static readonly Interruption WorsePriority = new("a worse priority"), PastTimeLimit = new("the time limit"), Done = new("done"),
        StepsDone = new("its steps are done"), StepFailed = new("a step failed"), ThreatAtItsGoal = new("a threat where it was going"),
        CompanyLeaving = new("its company set out"), WalkWithNoGoal = new("a walk of its own");

    /// Why the plan ends here, off the way: a worse priority it has a step for (hasAStepFor), its time limit, its goal met, or the
    /// mind's own news.
    public Interruption? Interrupt(StatPriorities now, Func<Stat, bool> hasAStepFor)
    {
        if (Mind.Plan is not { } plan) return null;
        if (Priorities.Ladder.Any(s => s != plan.Stat && now[s] > plan.Priority && hasAStepFor(s))) return WorsePriority;
        if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes) return PastTimeLimit;
        if (now[plan.Stat] < plan.Priority) return Done;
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
        double minutes = 0;
        var from = Here;
        if (route != null) Mind.Route = [.. route];
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            double walk = s.At == from ? 0 : i == 0 && route is [.., var end] && end == s.At ? routeMinutes
                : ToSite(s.At).MinutesTo(from, MapGen.Manhattan(s.At, from) * GuessTileMinutes);
            minutes += walk + s.WorkMinutes;
            steps[i] = s with { DueMinute = world.Minute + (long)(TimeLimitFactor * minutes) + MinStepMinutes };
            from = s.At;
        }
        KeepOnlyDetours();
        Mind.Steps.AddRange(steps);
        return WorkSteps();
    }

    /// Walking is not deciding: only a threat here, the time limits, a Critical over a lower plan (criticalOver) and the
    /// mind's news read on the way stop it. The detours were read first.
    public Move? GoOn(bool criticalOver)
    {
        if (Mind.Plan is not { } plan || Mind.Steps is not [var head, ..] || IsDetour(head) || Here == head.At) return null;
        if (view.ThreatTo(Here) != null) return null;
        if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes || world.Minute > head.DueMinute) return null;
        if (criticalOver || Own(onTheWay: true) != null) return null;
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
            if (head.Verb == StepVerb.Follow) return null;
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

    /// Into a threatened site, no way at all.
    RouteMap Routes(TileId? into, Func<TileId, int, bool>? until = null)
    {
        var avoiding = view.Avoiding(Here);
        return Trip.Routes(world, agent.Id, into: into, until: into is TileId site && view.Threat(site) ? (_, _) => true : until,
            refused: n => !view.InRange(n) || avoiding(n));
    }

    public Move? WalkTo(TileId target)
    {
        var routes = fromHere ?? Routes(into: null, until: (t, _) => t == target);
        if (target == Here || !routes.Reaches(target)) return null;
        Mind.Route = [.. routes.RouteTo(target)];
        return stepper.Cross(routes.FirstStep(target)!.Value);
    }

    /// The flee detour's step, threatened here: to the nearest tile out of every threat's reach (ties nearer home) by ways that
    /// never come nearer one; none such, none. A plan whose next target is in reach ends.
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
        if (PlanHead() is { } fled && threats.Threat(fled.At)) ClearPlan(ThreatAtItsGoal);
        return new PlanStep(StepVerb.Flee, to);
    }

    public Move? FleeOn(PlanStep fleeing, WorldView threats) =>
        threats.ThreatTo(Here) != null && Here != fleeing.At && !threats.Threat(fleeing.At) ? WalkTo(fleeing.At) : null;

    /// Along a route found elsewhere (a march's way out), kept as its route; a tile it would not step onto, it crosses all the same.
    public Move? WalkRoute(IReadOnlyList<TileId> route)
    {
        if (route.Count == 0) return null;
        Mind.Route = [.. route];
        return Along(route[^1]) ?? stepper.Cross(Map.DirectionTo(Here, route[0]));
    }

    /// The flee detour starts from this tile, a threat to it as long as the mind's view says (FleeOn).
    public static void FleeFrom(Mind mind, TileId from)
    {
        if (mind.Steps is not [{ Verb: StepVerb.Flee }, ..]) mind.Steps.Insert(0, new PlanStep(StepVerb.Flee, from));
    }

    // ---- company ----

    public void StopKeepingWithCompany()
    {
        if (Mind.Steps is [{ Verb: StepVerb.Follow }, ..]) Mind.Steps.RemoveAt(0);
    }

    /// Keeping with company (Company): one it keeps with leaving its tile is followed by a Follow step to where it
    /// is going, by that one's own way where it leaves from here. When the mind says to look: one under way within sight
    /// while none is here is followed too; and alone (alone not null), it waits for one coming onto its tile (alone's move),
    /// else follows the nearest it makes out. Within spread tiles of where they are going it is with them: a herd spreads to graze.
    public Move? KeepWithCompany(bool look, Func<Move>? alone, int spread = 0)
    {
        if (Mind.Steps is [{ Verb: StepVerb.Follow, Follows: AgentId id } step, ..])
        {
            var lead = world.Agents.GetValueOrDefault(id);
            TileId? target = lead != null && Sim.IsAlive(lead) ? Company.Destination(lead) ?? lead.Tile : null;
            if (target is TileId t && MapGen.Chebyshev(Here, t) > spread)
            {
                if (t != step.At) Mind.Steps[0] = step with { At = t };
                if ((Along(t) ?? WalkTo(t)) is { } on) return on;
            }
            Mind.Steps.RemoveAt(0);
        }
        if (Company.Following(world, agent) is var (way, leader))
        {
            var to = Company.Destination(leader) is TileId theirs && theirs != Here ? theirs : Map.Step(Here, way);
            if (MapGen.Chebyshev(Here, to) <= spread) return null;
            ClearPlan(CompanyLeaving);
            if (leader.Mind.Route is [.., var end] && end == to && leader.Mind.Route.Contains(Map.Step(Here, way))) Mind.Route = [.. leader.Mind.Route];
            Mind.Steps.Insert(0, new PlanStep(StepVerb.Follow, to, Follows: leader.Id));
            return Along(to) ?? WalkTo(to) ?? stepper.Cross(way);
        }
        if (!look) return null;
        var near = Company.CompanyNear(world, agent);
        if (near.Count == 0) return null;
        if (!near.Exists(k => k.Tile == Here) && near.Find(k => k.Crossing != null && Company.Destination(k) is TileId at && MapGen.Chebyshev(Here, at) > spread) is { } going
            && FollowTo(going, Company.Destination(going)!.Value) is { } after) return after;
        if (alone == null || Company.CompanyAt(world, agent, Here)) return null;
        if (near.Exists(k => Company.ComingOnto(k, Here))) return alone();
        var nearest = near.MinBy(k => MapGen.Manhattan(k.Tile, Here))!;
        return FollowTo(nearest, nearest.Tile);
    }

    Move? FollowTo(Agent lead, TileId to)
    {
        if (WalkTo(to) is not { } go) return null;
        ClearPlan(CompanyLeaving);
        Mind.Steps.Insert(0, new PlanStep(StepVerb.Follow, to, Follows: lead.Id));
        return go;
    }

    /// A Go step with no plan to the quickest reached of these tiles, ties to the lower: walked on by its route (WorkSteps), not sought again.
    /// Through ground the view avoids only when no other way reaches one.
    public Move? GoToNearest(IReadOnlySet<TileId> goals)
    {
        if (goals.Count == 0 || goals.Contains(Here)) return null;
        TileId? reached = null;
        bool Reached(TileId t, int _)
        {
            if (!goals.Contains(t)) return false;
            reached = t;
            return true;
        }
        var routes = Trip.Routes(world, agent.Id, Planner.MaxRouteMinutes, refused: view.Avoiding(Here), until: Reached);
        if (reached == null) routes = Trip.Routes(world, agent.Id, Planner.MaxRouteMinutes, until: Reached);
        if (reached is not TileId goal) return null;
        ClearPlan(WalkWithNoGoal);
        Mind.Steps.Insert(0, new PlanStep(StepVerb.Go, goal));
        Mind.Route = [.. routes.RouteTo(goal)];
        return stepper.Cross(routes.FirstStep(goal)!.Value);
    }
}
