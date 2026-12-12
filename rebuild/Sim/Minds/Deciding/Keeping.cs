namespace Survival;

internal sealed partial class Deciding
{
    /// Below Critical, with no plan at Need held (an agreement holds through a Need until it makes a plan for it; kin let go
    /// at any Need), no threat here, no meal or hunt: it keeps with its company (PlanRunner.Follow). Alone and hungry, it
    /// goes to company first of all; kin are with it within a tile (a herd spreads to graze).
    Next? Follow()
    {
        if (!KeepsUp(out bool agreed, out bool hungryAlone))
        {
            Runner.StopFollowing();
            return null;
        }
        bool look = agreed || hungryAlone || mind.Plan == null;
        Func<Move>? alone = Unplanned ? () => AsMove(Idle()) : null;
        return ToNext(Runner.Follow(look, alone, Company.SpreadTiles(agent)));
    }

    bool KeepsUp(out bool agreed, out bool hungryAlone)
    {
        agreed = mind.TravellingWith != null;
        hungryAlone = !agreed && PrioritiesNow.Food >= Priority.Need && Survival.Priorities.Top(PrioritiesNow, Priority.Need)?.Stat == Stat.Food
            && !Company.CompanyAt(world, agent, Here);
        bool held = PrioritiesNow.Worst == Priority.Critical
            || !hungryAlone && (mind.Plan is { Priority: >= Priority.Need } || !agreed && PrioritiesNow.Worst >= Priority.Need);
        return !(!agreed && Stats.Cohesion <= 0 || march != null || !CanMove || held || AtAMeal(mind) || mind.Choice is Survival.Hunt or HuntSmallGame
            || View.ThreatTo(Here) != null);
    }

    bool Unplanned => mind.Plan == null && PrioritiesNow.Worst < Priority.Need;

    bool LostCompany() => Unplanned && KeepsUp(out _, out _) && !Company.CompanyAt(world, agent, Here) && Company.CompanyNear(world, agent).Count > 0;

    internal static bool KeepsUpWithCompany(World world, Agent agent) => new Deciding(world, agent, []).KeepsUp(out _, out _);

    static bool AtAMeal(Mind mind) => mind.Choice is Eat { From.Kind: not LocationFeatureKind.Pool };

    Agent? LeavingFar() =>
        Company.SettingOut(world, agent) is { } lead && MapGen.Chebyshev(Company.Headed(lead), Here) > 1 ? lead : null;
}
