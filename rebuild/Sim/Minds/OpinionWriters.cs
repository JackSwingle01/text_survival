namespace Survival;

public enum OpinionCause { TimeTogether, Attacked, FoughtTogether, FedTheFire, GaveToThePile, TookFromThePile, GaveWhatINeeded, GaveMe }

public readonly record struct OpinionCauseSeen(OpinionCause What, long Minute);

/// The one table of what moves one agent's opinion of another: the rows, then in RowOf whose opinion of whom each event moves.
/// An event moves those who witnessed it (Sim.Witnesses) as Journal.File reads it, a pair at most once a minute a row. The camp's rows move those
/// who live from its fire and pile, which a denning animal does not. Time together (Opinion.Look) and an attack (Combat.Aftermath) are written where they happen.
public static class OpinionWriters
{
    public static readonly OpinionRow TimeTogether = new(OpinionCause.TimeTogether, Ceiling: 0.5, Share: 0.002, Floor: 0, Kept: false);
    public static readonly OpinionRow Attacked = new(OpinionCause.Attacked, Drop: 0.5, Cap: 0);
    public static readonly OpinionRow FoughtTogether = new(OpinionCause.FoughtTogether, Ceiling: 0.9, Share: 1 / 5.0);
    public static readonly OpinionRow FedTheFire = new(OpinionCause.FedTheFire, Ceiling: 0.7, Share: 1 / 20.0);
    public static readonly OpinionRow GaveToThePile = new(OpinionCause.GaveToThePile, Ceiling: 0.7, Share: 1 / 20.0);
    public static readonly OpinionRow TookFromThePile = new(OpinionCause.TookFromThePile, Drop: 0.1);
    public static readonly OpinionRow GaveWhatINeeded = new(OpinionCause.GaveWhatINeeded, Ceiling: 0.8, Share: 1 / 10.0);
    public static readonly OpinionRow GaveMe = new(OpinionCause.GaveMe, Ceiling: 0.3, Share: 1 / 20.0);

    static (OpinionRow Row, AgentId Of, Func<Agent, bool> Moves)? RowOf(WorldEvent e) => e switch
    {
        EncounterEnded x => (FoughtTogether, x.Agent, a => x.Allies.Contains(a.Id)),
        FuelAdded { Kg: > 0 } x => (FedTheFire, x.By, a => CampIs(a, x.Tile)),
        PutOnPile { Kg: > 0 } x => (GaveToThePile, x.Who, a => CampIs(a, x.Tile)),
        PickedUp { Taken: true } x => (TookFromThePile, x.Who, a => CampIs(a, x.Tile)),
        Gave { Kg: > 0 } x => (x.Needed ? GaveWhatINeeded : GaveMe, x.Who, a => a.Id == x.To),
        _ => null,
    };

    static bool CampIs(Agent a, TileId tile) => a.Mind.Camp == tile && Items.PackOf(a) != null;

    internal static void Witnessed(World world, WorldEvent e)
    {
        if (RowOf(e) is not { } read || !world.Agents.TryGetValue(read.Of, out var doer)) return;
        foreach (var a in Nearby.At(world, e.Tile))
            if (a.Id != read.Of && read.Moves(a) && Sim.Witnesses(world, a, e)) Opinion.Write(a, doer, read.Row, e.Minute);
    }
}
