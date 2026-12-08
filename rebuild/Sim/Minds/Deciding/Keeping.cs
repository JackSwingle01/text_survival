namespace Survival;

internal sealed partial class Deciding
{
    // ---- keeping with its company (Company): those it agreed to travel with, and its kin ----

    const int KinLookEveryMinutes = 10;

    /// Below Critical, with no plan at Need held (kin: nothing at Need) and no threat here, and not held by a meal or a hunt:
    /// it keeps with its company (PlanRunner.Follow). Alone and hungry, it goes to company first of all. It looks for company it cannot see go by on its
    /// look clock (always, with an agreement to travel: it knows where they went), and alone with nothing due it waits for them.
    /// Kin within a tile of where they are going are with them (a herd spreads to graze); those it travels with, on their tile.
    Next? Follow()
    {
        bool agreed = mind.TravellingWith != null;
        bool hungryAlone = !agreed && PrioritiesNow.Food >= Priority.Need && Survival.Priorities.Top(PrioritiesNow, Priority.Need)?.Stat == Stat.Food
            && !Company.CompanyAt(world, agent, Here);
        // An agreement holds through a Need until it makes a plan for it; kin let go at any Need.
        bool held = PrioritiesNow.Worst == Priority.Critical
            || !hungryAlone && (mind.Plan is { Priority: >= Priority.Need } || !agreed && PrioritiesNow.Worst >= Priority.Need);
        if (!agreed && Stats.Cohesion <= 0 || march != null || !CanMove || held || AtAMeal(mind) || mind.Choice is Survival.Hunt or HuntSmallGame
            || View.ThreatTo(Here) != null)
        {
            Runner.StopFollowing();
            return null;
        }
        bool look = agreed || world.Minute % KinLookEveryMinutes == 0 && (hungryAlone || mind.Plan == null);
        Func<Move>? alone = mind.Plan == null && PrioritiesNow.Worst < Priority.Need ? () => AsMove(Idle()) : null;
        return ToNext(Runner.Follow(look, alone, spread: agreed ? 0 : 1));
    }

    /// Eating anything but forage: at a kill, a body or a store, where company does not draw it off.
    static bool AtAMeal(Mind mind) => mind.Choice is Eat { From.Kind: not LocationFeatureKind.Pool };

    /// One it keeps with setting out from its tile for somewhere beyond the tiles around it.
    Agent? LeavingFar() =>
        Company.SettingOut(world, agent) is { } lead && MapGen.Chebyshev(Company.Headed(lead), Here) > 1 ? lead : null;
}
