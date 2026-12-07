namespace Survival;

/// Runs any agent's plan: the mind ranks its goals and makes the steps, this commits, walks, works, ticks off, fails and flees.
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

    public void ClearPlan()
    {
        Mind.Plan = null;
        Mind.Steps.RemoveAll(s => s.Verb != StepVerb.Flee);
    }

    public void ForgetOldFailures() => Mind.FailedSources.RemoveAll(f => world.Minute - f.Minute >= FailedSourceMinutes);

    public bool Failed(StepVerb verb, TileId at, int index) => Mind.FailedSources.Exists(f => f.Verb == verb && f.At == at && f.Index == index);

    /// Each step due by its walk and work from here, times TimeLimitFactor, plus MinStepMinutes; a flee on the head stays.
    public Move? Commit(List<PlanStep> steps)
    {
        double minutes = 0;
        var from = Here;
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            minutes += (s.At == from ? 0 : ToSite(s.At).MinutesTo(from, MapGen.Manhattan(s.At, from) * GuessTileMinutes)) + s.WorkMinutes;
            steps[i] = s with { DueMinute = world.Minute + (long)(TimeLimitFactor * minutes) + MinStepMinutes };
            from = s.At;
        }
        Mind.Steps.RemoveAll(s => s.Verb != StepVerb.Flee);
        Mind.Steps.AddRange(steps);
        return FollowSteps();
    }

    /// Walking is not deciding: only a threat here, the time limits, and a Critical over a lower plan (criticalOver) stop it.
    public Move? OnTheWay(bool criticalOver)
    {
        if (Mind.Plan is not { } plan || Mind.Steps is not [var head, ..] || head.Verb == StepVerb.Flee || Here == head.At) return null;
        if (view.ThreatTo(Here) != null) return null;
        if (world.Minute - plan.StartedMinute > plan.TimeLimitMinutes || world.Minute > head.DueMinute) return null;
        if (criticalOver) return null;
        return Along(head.At) ?? WalkTo(head.At);
    }

    Move? Along(TileId target)
    {
        if (Mind.Route is not [.., var last] || last != target) return null;
        var next = Mind.Route[Mind.Route.IndexOf(Here) + 1];
        if (MapGen.Manhattan(Here, next) != 1 || Map.Blocked(Map.Of(world), Here, next) != null || view.Avoids(next, Here)) return null;
        return stepper.Cross(Map.DirectionTo(Here, next));
    }

    /// The head step walked to and done as chosen until its done test passes; a failed one ends the plan.
    public Move? FollowSteps()
    {
        while (Mind.Steps is [var head, ..])
        {
            if (head.Verb == StepVerb.Flee) return null;
            if (world.Minute > head.DueMinute) return Fail(head, stepper.IsSource(head));
            if (stepper.HandsBack(head)) return null;
            if (Here != head.At) return WalkTo(head.At) ?? Fail(head, stepper.IsSource(head));
            var work = stepper.Work(head);
            switch (work.Outcome)
            {
                case WorkOutcome.Doing: return work.Doing;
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
        ClearPlan();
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

    RouteMap Routes(TileId? into)
    {
        var avoiding = view.Avoiding(Here);
        return Trip.Routes(world, agent.Id, into: into, until: into is TileId site && view.Threat(site) ? (_, _) => true : null,
            refused: n => !view.InRange(n) || avoiding(n));
    }

    public Move? WalkTo(TileId target)
    {
        var routes = FromHere();
        if (target == Here || !routes.Reaches(target)) return null;
        Mind.Route = [.. routes.RouteTo(target)];
        return stepper.Cross(routes.FirstStep(target)!.Value);
    }

    /// The flee detour: on to the nearest tile out of every threat's reach (ties nearer home) by ways that never come nearer
    /// one; none such, no step. A plan whose next target is in reach ends.
    public Move? Flee(TileId home)
    {
        bool threatened = view.ThreatTo(Here) != null;
        if (Mind.Steps is [{ Verb: StepVerb.Flee } fleeing, ..])
        {
            if (threatened && Here != fleeing.At && !view.Threat(fleeing.At) && WalkTo(fleeing.At) is { } on) return on;
            Mind.Steps.RemoveAt(0);
        }
        if (!threatened) return null;
        var routes = FromHere();
        var safe = routes.Minutes.Keys.Where(t => t != Here && !view.Threat(t))
            .OrderBy(t => routes.Minutes[t]).ThenBy(t => MapGen.Manhattan(t, home)).ThenBy(t => t).Cast<TileId?>().FirstOrDefault();
        if (safe is not TileId to || WalkTo(to) is not { } go) return null;
        if (Mind.Steps is [{ Verb: not StepVerb.Flee } fled, ..] && view.Threat(fled.At)) ClearPlan();
        Mind.Steps.Insert(0, new PlanStep(StepVerb.Flee, to));
        return go;
    }
}
