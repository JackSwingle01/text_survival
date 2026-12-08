namespace Survival;

internal sealed partial class Deciding
{
    // ---- a pack's other quarry: people it would come for (Combat.ResolveToward) ----

    /// Hunger past which a pack comes for a person on its tile, goes after one it senses (on its stalking clock), and stalks
    /// every few minutes; out of its hours it comes only past StalksHunger.
    const double ComesForPeopleHunger = 0.4, StalksHunger = 0.6, StarvingHunger = 0.8;
    const int StalkEveryMinutes = 30, StarvingStalkEveryMinutes = 5;

    /// A pack comes for a person it would come for on its tile; hungrier, it goes after one it senses, on its stalking clock,
    /// on a walk of its own. Weighed before any food plan in force: people are the pack's food then.
    Next? ComeForPeople()
    {
        if (!ComesForPeople) return null;
        if (!Fauna.SideFoughtThisMinute(world, agent) && PersonHere() is Agent person && HuntOf(person.Id) is { } hunt) return hunt;
        double hunger = Fauna.Hunger(agent);
        if (hunger <= StalksHunger || !CanMove || world.Minute % (hunger > StarvingHunger ? StarvingStalkEveryMinutes : StalkEveryMinutes) != 0) return null;
        return GoToNearest(PeopleSensed());
    }

    bool ComesForPeople => Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Pack && mind.Fear <= Fauna.AfraidLevel
        && Fauna.Hunger(agent) is var hunger && hunger > ComesForPeopleHunger && (Fauna.ActiveNow(world, agent.Species) || hunger > StalksHunger);

    /// Someone it would come for in sight: walking on is weighed again (Decide), as a hunt here or a stalk.
    bool WouldComeForSomeone() => ComesForPeople && PeopleSensed().Count > 0;

    /// The person here it has the most resolve toward and would come for, the first in id order on a tie.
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

    /// The tiles of the people it notices (Noticing) and would come for now.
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

    /// A walk of its own: no plan, its steps followed until done or a plan replaces them.
    Next WalkOfItsOwn(Next walk)
    {
        ClearPlan(PlanRunner.WalkOfItsOwn);
        return ToNext(Runner.Commit([.. walk.Steps!], walk.Route, walk.RouteMinutes)) ?? walk;
    }
}
