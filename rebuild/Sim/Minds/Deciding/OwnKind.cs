namespace Survival;

internal sealed partial class Deciding
{
    /// Planned as every stat is: a source is a tile beside those it makes out, paying the fill its body ticks with there. It
    /// stays beside them, talking or waiting on, or follows the one there; none: its own answer to no source, NoneMadeOut.
    Pursuit ForCompany(Priority priority)
    {
        var fillers = Fillers;
        double gap = Math.Max(0.01, Survival.Priorities.CompanyHeldToPct - Body.CompanyPct);
        Source? CompanyAt(TileId t) => fillers.Where(k => MapGen.Chebyshev(k.At, t) <= 1).Select(k => k.Agent).ToList() is { Count: > 0 } there
            ? new Source(Company.Fill(agent, there)) : null;
        var pick = Planner.Choose(world, Id, View, new Asking(Goal.Company, priority, gap, EarnKcalPerMinute, 0, _ => true), CompanyAt, CanMove,
            payingTiles: fillers.SelectMany(k => MapGen.WithinOne(k.At)));
        if (pick.At is not TileId at) return NoneMadeOut(priority);
        double minutes = Math.Max(1, gap / pick.PerMinute);
        if (at == Here) return Beside(minutes);
        var (lead, to) = fillers.MinBy(k => MapGen.Chebyshev(k.At, at));
        return MapGen.Chebyshev(to, Here) <= 1 || ComingTo(lead) ? Beside(minutes) : FollowStep(lead, to);
    }

    List<(Agent Agent, TileId At)> Fillers => fillers ??= Company.FillersNear(world, agent).Select(k => (Agent: k, At: Company.Headed(k))).ToList();
    List<(Agent Agent, TileId At)>? fillers;

    /// Company's answer to no known source, from memory alone: to where it last saw the latest of its kind it thinks well of, then
    /// outward from there as any Need explores once it finds them gone; remembering none, it skips.
    Pursuit NoneMadeOut(Priority priority)
    {
        if (priority < Priority.Need) return default;
        if (KnowsNoneOfItsKind) return Pursuit.Skip(KnowsNone);
        var routes = FromHere();
        if (LastSeenOfItsKind() is TileId at && at != Here && routes.Reaches(at) && Survives(at, 0, Activities.HoldOf<Wait>(), Camp) && WalkTo(at) is { } go)
            return go with { At = at, ForecastMinutes = routes.Minutes[at], Steps = [new PlanStep(StepVerb.Go, at)] };
        return LookFor("its kind", priority);
    }

    bool KnowsNoneOfItsKind => Fillers.Count == 0 && !RemembersItsKind();

    const string KnowsNone = "knows none of its kind";

    bool RemembersItsKind()
    {
        if (memory.LastSeen is { } lastSeen)
            foreach (var (id, seen) in lastSeen)
                if (Opinion.Of(agent, id, seen.Species) > 0) return true;
        return false;
    }

    /// The latest it saw of its kind it thinks well of and has not found gone from there; the better thought of, then the lower id, first.
    TileId? LastSeenOfItsKind() => (memory.LastSeen ?? []).Where(s => !s.Value.Gone && Opinion.Of(agent, s.Key, s.Value.Species) > 0)
        .OrderByDescending(s => s.Value.Minute).ThenByDescending(s => Opinion.Of(agent, s.Key, s.Value.Species)).ThenBy(s => s.Key)
        .Select(s => (TileId?)s.Value.Tile).FirstOrDefault();

    Pursuit FollowStep(Agent lead, TileId to)
    {
        if (!CanMove) return Pursuit.Cannot("cannot walk to them");
        var routes = FromHere();
        if (!routes.Reaches(to)) return Pursuit.Cannot("no way to them");
        double minutes = routes.Minutes[to];
        return new Next(WaitHere, 1, minutes, to, Steps: [new PlanStep(StepVerb.Follow, to, Follows: lead.Id)], Route: [.. routes.RouteTo(to)], RouteMinutes: minutes);
    }

    Next? TalkHere()
    {
        if (!Hands) return null;
        foreach (var other in Nearby.At(world, Here))
            if (other.Id != Id && Allowed<Talk>(t => t.With == other.Id) is { } talk) return new(talk, Talking.Minutes, Talking.Minutes);
        return null;
    }

    bool ComingTo(Agent lead) => lead.Mind.Steps is [{ Verb: StepVerb.Follow, Follows: var follows }, ..] && follows == Id;

    /// Beside its company: a talk with a person here who will, else waiting on, for the minutes its company takes to fill.
    Next Beside(double minutes) => TalkHere() ?? Waiting() with { ForecastMinutes = Math.Max(1, Math.Min(minutes, 24 * 60)) };
}
