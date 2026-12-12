namespace Survival;

internal sealed partial class Deciding
{
    /// Where its company fills it, it stays, talking with a person here or waiting on beside them, until the stat is met; else it goes
    /// by a Follow step to the nearest of its company it makes out, unless that one is coming to it; with none in sight, it looks for its kind.
    Pursuit ForCompany(Priority priority)
    {
        if (Company.FillsAt(world, agent, Here) > 0) return Beside();
        if (Company.CompanyNear(world, agent).MinBy(k => MapGen.Chebyshev(k.Tile, Here)) is not { } lead) return LookFor("its kind", priority);
        var to = Company.Headed(lead);
        return MapGen.Chebyshev(to, Here) <= 1 || ComingTo(lead) ? Beside() : FollowStep(lead, to);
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
    Next Beside()
    {
        if (Hands)
            foreach (var other in Nearby.At(world, Here))
                if (other.Id != Id && Allowed<Talk>(t => t.With == other.Id) is { } talk) return new(talk, Talking.Minutes, Talking.Minutes);
        return LieUpOrWait() with { ForecastMinutes = Math.Max(1, (Survival.Priorities.CompanyHeldToPct - Body.CompanyPct) * 60) };
    }
}
