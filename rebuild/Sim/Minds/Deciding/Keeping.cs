namespace Survival;

internal sealed partial class Deciding
{
    /// Below Critical, with no plan at Need held (an agreement holds through a Need until it makes a plan for it; kin let go
    /// at any Need), no threat here, no meal or hunt: it keeps with its company (PlanRunner.Follow). Alone and hungry, it
    /// goes to company first of all; kin are with it within a tile (a herd spreads to graze).
    Next? Follow()
    {
        bool agreed = mind.TravellingWith != null;
        bool hungryAlone = !agreed && PrioritiesNow.Food >= Priority.Need && Survival.Priorities.Top(PrioritiesNow, Priority.Need)?.Stat == Stat.Food
            && !Company.CompanyAt(world, agent, Here);
        bool held = PrioritiesNow.Worst == Priority.Critical
            || !hungryAlone && (mind.Plan is { Priority: >= Priority.Need } || !agreed && PrioritiesNow.Worst >= Priority.Need);
        if (!agreed && Stats.Cohesion <= 0 || march != null || !CanMove || held || AtAMeal(mind) || mind.Choice is Survival.Hunt or HuntSmallGame
            || View.ThreatTo(Here) != null)
        {
            Runner.StopFollowing();
            return null;
        }
        bool look = agreed || hungryAlone || mind.Plan == null;
        Func<Move>? alone = mind.Plan == null && PrioritiesNow.Worst < Priority.Need ? () => AsMove(Idle()) : null;
        return ToNext(Runner.Follow(look, alone, spread: agreed ? 0 : 1));
    }

    static bool AtAMeal(Mind mind) => mind.Choice is Eat { From.Kind: not LocationFeatureKind.Pool };

    Agent? LeavingFar() =>
        Company.SettingOut(world, agent) is { } lead && Company.Headed(lead) is var to && MapGen.Chebyshev(to, Here) > 1
        && !(mind.Steps is [var head, ..] && MapGen.Chebyshev(to, head.At) <= 1) ? lead : null;
}
