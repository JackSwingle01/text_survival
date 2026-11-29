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
    double? Boldness, double? Vitality, double? BloodPct, double? SprintReservePct, double? WoundLevel);

public static partial class Combat
{
    public static void Watch(World world, Encounter enc, ICombatObserver observer)
    {
        enc.Observer = observer;
        enc.ObservedSpecies = enc.Units.Select(u => u.Agent).Distinct().ToDictionary(a => a, a => world.Agent(a).Species);
        Report(world, enc, []);
    }

    static void Record(Encounter enc, CombatUnit u, CombatAction action, CombatUnit? target)
    {
        if (enc.Observer == null) return;
        u.RoundAction = action;
        u.RoundTarget = target == null ? null : enc.Units.IndexOf(target);
    }

    static void Report(World world, Encounter enc, IReadOnlyList<WorldEvent> events)
    {
        if (enc.Observer is not ICombatObserver observer) return;
        var fighters = enc.Units.Select((u, i) =>
        {
            var agent = world.Agents.GetValueOrDefault(u.Agent);
            var body = agent != null && u.Member < agent.Members.Count ? agent.Members[u.Member] : null;
            bool reads = body != null && Body.IsAlive(body) && u.InField && !u.Released;
            var target = reads ? TargetOf(enc, u) : null;
            bool targetReads = target != null && world.Agents.TryGetValue(target.Agent, out var t) && target.Member < t.Members.Count;
            var species = agent?.Species ?? enc.ObservedSpecies![u.Agent];
            return new FighterView(i, u.Agent, u.Member, u.Team, species, u.Position,
                body == null ? FighterState.Down : StateOf(world, u), u.RoundAction, u.RoundTarget,
                targetReads ? Resolve(world, enc, u, target!) : null, reads ? UnitBoldness(world, enc, u) : null,
                body == null ? null : Body.Vitality(body, species), body?.BloodPct, body == null ? null : Body.SprintReservePct(body),
                body == null ? null : WoundLevel(body));
        }).ToList();
        foreach (var u in enc.Units) (u.RoundAction, u.RoundTarget) = (null, null);
        observer.Round(new CombatRoundView(enc.Rounds, fighters, Fire.FlamesOn(world, enc.Tile).Any(f => f.Holder == null) ? enc.FireCell : null, events));
    }
}
