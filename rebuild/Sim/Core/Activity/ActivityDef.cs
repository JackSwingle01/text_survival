namespace Survival;

/// What beginning did: the work session opened, why its instant act stops it after a minute, or how long it lasts instead.
internal readonly record struct Begun(WorkSession? Work = null, StopReason? Acted = null, int? Minutes = null);

public enum Chunking { Whole, InChunks, HeldInChunks }

/// One activity's every facet, declared once by its owning system: Sim.Step, Verbs and the page read it and never ask which activity it is.
public abstract class ActivityDef
{
    private protected ActivityDef(Type type, string save) => (Type, Save) = (type, save);

    public Type Type { get; }
    public string Save { get; }
    public Chunking Chunking { get; init; }
    internal bool Crosses { get; init; }
    internal Hold? Holds { get; init; }

    internal abstract Refusal? Refuses(World world, Activity a);
    internal abstract Begun Begins(World world, Activity a, List<WorldEvent> events);
    internal abstract StopReason? LivesMinute(World world, Agent agent, Doing d, List<WorldEvent> events);
    internal abstract void Ends(World world, Agent agent, Doing d, List<WorldEvent> events);
    internal abstract Hold HoldAt(World world, TileId tile, Activity a);
    internal abstract bool HasHold { get; }
    internal abstract bool MayAsleep(Activity a);
    /// A fight round: allowed while held in a fight, not stopped by a predator in sight, kept through dropping asleep, its minute run even by the dead.
    internal abstract bool IsRound { get; }
    internal abstract string? StartsRound(World world, Activity a, List<WorldEvent> events);
    internal abstract Verb Offers(World world, Agent agent, Verb v);
    public abstract string PageKind(Activity a);
    internal abstract bool HasPageKind { get; }
}
