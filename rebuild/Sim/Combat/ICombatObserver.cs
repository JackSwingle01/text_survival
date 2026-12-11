namespace Survival;

/// Must only read (no random draws, no writes), so a watched fight is the same fight (CombatObserverTests).
public interface ICombatObserver
{
    void Round(CombatRoundView round);
}

/// Round zero is the placement, before anyone acts.
public sealed record CombatRoundView(int Round, IReadOnlyList<FighterView> Fighters, Cell? Fire, IReadOnlyList<WorldEvent> Events);

/// The body numbers are null once the body is gone (a herd member removed when it died).
public sealed record FighterView(int Index, AgentId Agent, int Member, int Team, Species Species,
    Cell Position, FighterState State, CombatAction? Action, int? Target, double? Resolve,
    double? Boldness, double? Fitness, double? BloodPct, double? SprintReservePct, double? WoundLevel);
