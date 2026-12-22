namespace Survival;

internal sealed partial class Deciding
{
    /// Hunger past which a pack comes for a person here, goes after one it senses, and stalks; out of hours only past StalksHunger.
    const double ComesForPeopleHunger = 0.4, StalksHunger = 0.6;

    /// The food planner's first source for a hungry pack: a person here is hunted; hungrier, one it senses is walked after.
    Next? PeopleAsQuarry()
    {
        if (!ComesForPeople) return null;
        if (HuntHere() is { } hunt) return hunt;
        return Fauna.Hunger(agent) > StalksHunger && CanMove ? GoToNearest(PeopleSensed()) : null;
    }

    Next? HuntHere() => !Fauna.SideFoughtThisMinute(world, agent) && PersonHere() is Agent person ? HuntOf(person.Id) : null;

    /// On a food plan, someone to come for here, or sensed off the step it is walking to: the plan is made again.
    bool QuarrySensed(PlanStep head) => ComesForPeople
        && (HuntHere() != null || Fauna.Hunger(agent) > StalksHunger && CanMove && PeopleSensed() is { Count: > 0 } people && !people.Contains(head.At));

    /// What its last look turned up that its planners would set out for: someone to come for, or carrion while it idles or waits.
    internal bool SawSomethingToGoFor() => CanMove && (ComesForPeople && !HeadedForPeople && (PersonHere() != null || Fauna.Hunger(agent) > StalksHunger && PeopleSensed().Count > 0)
        || (mind.Plan == null && mind.Steps.Count == 0 || mind.Plan is { Priority: Priority.None } || mind.Steps is [{ Verb: StepVerb.Wait }, ..]) && Scavenges && Fauna.Attractor(world, agent) is TileId t && t != Here);

    bool HeadedForPeople => mind.Plan?.Goal == Goal.Food && mind.Steps is [{ Verb: StepVerb.Go } head, ..] && PeopleSensed().Contains(head.At);

    bool ComesForPeople => Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Pack && mind.Fear <= Fauna.AfraidLevel
        && Fauna.Hunger(agent) is var hunger && hunger > ComesForPeopleHunger && (Fauna.ActiveNow(world, agent.Species) || hunger > StalksHunger);

    /// The person here it has the most resolve toward and would come for, first in id order.
    Agent? PersonHere()
    {
        Agent? best = null;
        double bestResolve = double.NegativeInfinity;
        foreach (var a in Nearby.At(world, Here))
        {
            if (a.Id == Id || Combat.EncounterOf(world, a.Id) != null || WouldComeFor(a) is not double resolve) continue;
            if (resolve > bestResolve) (best, bestResolve) = (a, resolve);
        }
        return best;
    }

    double? WouldComeFor(Agent a)
    {
        if (!Fauna.HasHands(a) || !Sim.InTheWorld(world, a)) return null;
        double resolve = Combat.ResolveToward(world, agent, a);
        return resolve >= Combat.PressingEnterResolve ? resolve : null;
    }

    HashSet<TileId>? peopleSensed;

    HashSet<TileId> PeopleSensed()
    {
        if (peopleSensed != null) return peopleSensed;
        var found = new HashSet<TileId>();
        var noticing = Noticing.Of(world, agent);
        foreach (var h in Nearby.People(world))
            if (!found.Contains(h.Tile) && Combat.EncounterOf(world, h.Id) == null && noticing.Notices(h) && WouldComeFor(h) != null)
                found.Add(h.Tile);
        return peopleSensed = found;
    }

    /// A walk to the nearest of the goals, round the threats it remembers if it can: its step and route, committed by the caller.
    Next? GoToNearest(IReadOnlySet<TileId> goals)
    {
        if (goals.Count == 0 || goals.Contains(Here)) return null;
        TileId? reached = null;
        bool Reached(TileId t, int _)
        {
            if (!goals.Contains(t)) return false;
            reached = t;
            return true;
        }
        var known = goals.Where(t => Trip.MayReach(world, agent, t)).ToList();
        if (known.Count == 0) return null;
        // A goal its view refuses is on no way round: only the straight search can reach it.
        var routes = known.Exists(t => !View.Avoids(t, Here)) ? Trip.Routes(world, Id, Planner.MaxRouteMinutes, refused: View.Avoiding(Here), until: Reached) : null;
        if (reached == null) routes = Trip.Routes(world, Id, Planner.MaxRouteMinutes, until: Reached);
        if (reached is not TileId goal) return null;
        double minutes = routes!.Minutes[goal];
        return new(WaitHere, 1, minutes, goal, Steps: [new PlanStep(StepVerb.Go, goal)], Route: [.. routes.RouteTo(goal)], RouteMinutes: minutes);
    }
}
