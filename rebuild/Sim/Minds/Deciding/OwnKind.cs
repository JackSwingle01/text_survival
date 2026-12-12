namespace Survival;

internal sealed partial class Deciding
{
    /// With its company it stays, talking with a person here or waiting on beside them, until the stat is met; else it goes by a
    /// Follow step to one it agreed to travel with, else to the nearest of its kind it makes out, unless that one is coming to it.
    Pursuit ForCompany()
    {
        var companions = Travelling.Companions(world, agent);
        var lead = companions.Count > 0
            ? Company.Leaving(world, agent) is { } leaving && companions.Contains(leaving) ? leaving : companions.MinBy(c => MapGen.Chebyshev(c.Tile, Here))
            : Company.CompanyAt(world, agent, Here) ? null : Company.CompanyNear(world, agent).MinBy(k => MapGen.Chebyshev(k.Tile, Here));
        if (lead == null) return Company.CompanyAt(world, agent, Here) ? Beside() : Pursuit.Cannot("no company in sight");
        var to = Company.Headed(lead);
        if (MapGen.Chebyshev(to, Here) <= (companions.Count > 0 ? 0 : 1) || ComingTo(lead)) return Beside();
        if (!CanMove) return Pursuit.Cannot("cannot walk to its company");
        var routes = FromHere();
        if (!routes.Reaches(to)) return Pursuit.Cannot("no way to its company");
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
