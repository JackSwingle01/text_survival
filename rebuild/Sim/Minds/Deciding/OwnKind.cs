namespace Survival;

internal sealed partial class Deciding
{
    /// Planned as every stat is: a source is a tile beside those it makes out, paying the fill its body ticks with there. It
    /// stays beside them, talking or waiting on, or follows the one there; none: it looks for its kind.
    Pursuit ForCompany(Priority priority)
    {
        var fillers = Company.FillersNear(world, agent).Select(k => (Agent: k, At: Company.Headed(k))).ToList();
        double gap = Math.Max(0.01, Survival.Priorities.CompanyHeldToPct - Body.CompanyPct);
        Source? CompanyAt(TileId t) => fillers.Where(k => MapGen.Chebyshev(k.At, t) <= 1).Select(k => k.Agent).ToList() is { Count: > 0 } there
            ? new Source(Company.Fill(agent, there)) : null;
        var pick = Planner.Choose(world, Id, View, new Asking(Goal.Company, priority, gap, EarnKcalPerMinute, 0, _ => true), CompanyAt, CanMove);
        if (pick.At is not TileId at) return LookFor("its kind", priority);
        double minutes = Math.Max(1, gap / pick.PerMinute);
        if (at == Here) return Beside(minutes);
        var (lead, to) = fillers.MinBy(k => MapGen.Chebyshev(k.At, at));
        return MapGen.Chebyshev(to, Here) <= 1 || ComingTo(lead) ? Beside(minutes) : FollowStep(lead, to);
    }

    Pursuit FollowStep(Agent lead, TileId to)
    {
        if (!CanMove) return Pursuit.Cannot("cannot walk to them");
        var routes = FromHere();
        if (!routes.Reaches(to)) return Pursuit.Cannot("no way to them");
        double minutes = routes.Minutes[to];
        return new Next(WaitHere, 1, minutes, to, Steps: [new PlanStep(StepVerb.Follow, to, Follows: lead.Id)], Route: [.. routes.RouteTo(to)], RouteMinutes: minutes);
    }

    bool ComingTo(Agent lead) => lead.Mind.Steps is [{ Verb: StepVerb.Follow, Follows: var follows }, ..] && follows == Id;

    /// Beside its company: a talk with a person here who will, else waiting on, for the minutes its company takes to fill.
    Next Beside(double minutes)
    {
        if (Hands)
            foreach (var other in Nearby.At(world, Here))
                if (other.Id != Id && Allowed<Talk>(t => t.With == other.Id) is { } talk) return new(talk, Talking.Minutes, Talking.Minutes);
        return LieUpOrWait() with { ForecastMinutes = Math.Max(1, Math.Min(minutes, 24 * 60)) };
    }
}
