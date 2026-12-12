namespace Survival;

internal sealed partial class Deciding
{
    /// Hunger past which a pack comes for a person here, goes after one it senses, and stalks; out of hours only past StalksHunger.
    const double ComesForPeopleHunger = 0.4, StalksHunger = 0.6;

    /// A pack comes for a person here; hungrier, it walks after one it senses. Weighed before any food plan: people are its food then.
    Next? ComeForPeople()
    {
        if (!ComesForPeople) return null;
        if (!Fauna.SideFoughtThisMinute(world, agent) && PersonHere() is Agent person && HuntOf(person.Id) is { } hunt) return hunt;
        double hunger = Fauna.Hunger(agent);
        if (hunger <= StalksHunger || !CanMove) return null;
        if (HeadedForPeople) return WorkSteps();
        return GoToNearest(PeopleSensed());
    }

    /// What its last look turned up that Choose would set out for: someone to come for, carrion, or company as KeepWithCompany walks to it.
    internal bool SawSomethingToGoFor() => CanMove && (ComesForPeople && !HeadedForPeople && (PersonHere() != null || Fauna.Hunger(agent) > StalksHunger && PeopleSensed().Count > 0)
        || (mind.Plan == null && mind.Steps.Count == 0 || mind.Steps is [{ Verb: StepVerb.Wait }, ..]) && Scavenges && Fauna.Attractor(world, agent) is TileId t && t != Here
        || mind.Plan == null && mind.TravellingWith == null && Stats.Cohesion > 0 && !Company.CompanyAt(world, agent, Here)
            && Company.CompanyNear(world, agent).Count > 0 && PrioritiesNow.Worst < Priority.Need);

    bool HeadedForPeople => mind.Plan == null && mind.Steps is [{ Verb: StepVerb.Go } head, ..] && PeopleSensed().Contains(head.At);

    bool ComesForPeople => Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Pack && mind.Fear <= Fauna.AfraidLevel
        && Fauna.Hunger(agent) is var hunger && hunger > ComesForPeopleHunger && (Fauna.ActiveNow(world, agent.Species) || hunger > StalksHunger);

    /// Someone it would come for in sight: walking on is weighed again (Choose), as a hunt here or a stalk.
    bool WouldComeForSomeone() => ComesForPeople && PeopleSensed().Count > 0;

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
        var routes = Trip.Routes(world, Id, Planner.MaxRouteMinutes, refused: View.Avoiding(Here), until: Reached);
        if (reached == null) routes = Trip.Routes(world, Id, Planner.MaxRouteMinutes, until: Reached);
        if (reached is not TileId goal) return null;
        double minutes = routes.Minutes[goal];
        return new(WaitHere, 1, minutes, goal, Steps: [new PlanStep(StepVerb.Go, goal)], Route: [.. routes.RouteTo(goal)], RouteMinutes: minutes);
    }

    /// A walk with no goal: no plan, its steps followed until done or a plan replaces them.
    Next WalkWithNoGoal(Next walk)
    {
        ClearPlan(PlanRunner.WalkWithNoGoal);
        return ToNext(Runner.Commit([.. walk.Steps!], walk.Route, walk.RouteMinutes)) ?? walk;
    }
}
