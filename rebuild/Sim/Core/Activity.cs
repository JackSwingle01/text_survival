using System.Text.Json.Serialization;

namespace Survival;

/// Saved while an NPC or animal is part-way through one: the save registers each by its declaration's Save name (Activities).
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
public abstract record Activity(AgentId Who);

public sealed record Wait(AgentId Who) : Activity(Who);
public sealed record Rest(AgentId Who) : Activity(Who);
public sealed record Sleep(AgentId Who) : Activity(Who);

public sealed record StartFire(AgentId Who, ToolType Tool, Resource Tinder, double TinderKg, double KindlingKg, PitType Pit = PitType.Open, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record AddFuel(AgentId Who, Resource Fuel, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record LightTorch(AgentId Who) : Activity(Who);
public sealed record GatherCharcoal(AgentId Who) : Activity(Who);

public sealed record Gather(AgentId Who, int Pool, ForageFocus Focus = ForageFocus.General) : Activity(Who);
/// A carcass keeps the mode it was first butchered in.
public sealed record Butcher(AgentId Who, int Carcass, ButcherMode? Mode = null) : Activity(Who);
/// From: the thing on the tile it eats at, null for what it holds; grazing, Food is the first of what it grazes there.
public sealed record Eat(AgentId Who, Resource Food, double Kg, ChosenPieces? Pieces = null, LocationFeature? From = null) : Activity(Who);
/// Injury: its index among the region's injuries, read when the use begins (it takes effect then, as eating does).
public sealed record UseRemedy(AgentId Who, Resource Remedy, string? Region = null, int Injury = -1) : Activity(Who);
public sealed record Drink(AgentId Who, double Liters = Work.MaxDrinkLiters) : Activity(Who);
public sealed record Wash(AgentId Who) : Activity(Who);
public sealed record WalkAbout(AgentId Who) : Activity(Who);
public sealed record PutDown(AgentId Who, Resource Resource, double Kg, CacheId? Into = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record PickUp(AgentId Who, Resource Resource, double Kg, CacheId? From = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record Bury(AgentId Who, Resource Resource, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record RepairCache(AgentId Who, CacheId Cache) : Activity(Who);
public sealed record DigOut(AgentId Who) : Activity(Who);
public sealed record BreakFree(AgentId Who, int Carcass) : Activity(Who);
public sealed record Wear(AgentId Who, string Gear) : Activity(Who);
public sealed record TakeOff(AgentId Who, string Gear) : Activity(Who);
public sealed record PutDownGear(AgentId Who, string Gear) : Activity(Who);
public sealed record PickUpGear(AgentId Who, string Gear) : Activity(Who);

public sealed record HuntSmallGame(AgentId Who) : Activity(Who);
public sealed record SetSnare(AgentId Who, string Gear) : Activity(Who);
public sealed record CheckSnare(AgentId Who, SnareId Snare) : Activity(Who);
public sealed record TakeUpSnare(AgentId Who, SnareId Snare) : Activity(Who);

public sealed record Hunt(AgentId Who, AgentId Prey) : Activity(Who);
public sealed record Fight(AgentId Who, CombatAction Action, int? Target = null, Cell? To = null) : Activity(Who);

/// Repeating it continues a crossing cut short; anything else abandons it.
public sealed record Travel(AgentId Who, Direction Dir) : Activity(Who);

/// A new one takes its materials at the start; work left off takes none when picked up again.
public sealed record ImproveShelter(AgentId Who, ShelterStat Stat, Resource Material) : Activity(Who);
public sealed record PackTent(AgentId Who) : Activity(Who);

/// A new project takes its materials at the start; one in the pack takes none when picked up again. Target: a repair's gear kind.
public sealed record Make(AgentId Who, string Recipe, string? Target = null, IReadOnlyList<Resource>? Prefer = null) : Activity(Who);
public sealed record Abandon(AgentId Who, string Recipe, string? Target = null) : Activity(Who);

/// At a station here: Rack names a rack, null the fire. TakeBack names the very thing put on: its input and kilos; StopWork, a recipe with no input.
public sealed record PutOn(AgentId Who, string Recipe, RackId? Rack = null, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record TakeFinished(AgentId Who, RackId? Rack = null) : Activity(Who);
public sealed record TakeBack(AgentId Who, Resource Input, double Kg, RackId? Rack = null) : Activity(Who);
public sealed record StopWork(AgentId Who, string Recipe) : Activity(Who);

public sealed record Give(AgentId Who, AgentId To, Resource Resource, double Kg, ChosenPieces? Pieces = null) : Activity(Who);
public sealed record AskFor(AgentId Who, AgentId From, Stat For, double Amount) : Activity(Who);
public sealed record ComeWithMe(AgentId Who, AgentId With) : Activity(Who);
public sealed record GoYourOwnWay(AgentId Who, AgentId With) : Activity(Who);

/// How an activity holds the body; ActivityFactor: burn over basal, the Compendium of Physical Activities' METs; Resting: where shock fades faster by a fire.
public readonly record struct Hold(double ActivityFactor, double FireProximityFactor, bool Sleeping, bool Stationary, bool Resting)
{
    public static readonly Hold Asleep = new(0.95, 2.0, true, true, true);
    public static readonly Hold Idle = new(1.3, 2.0, false, true, true);
    public static readonly Hold Busy = new(1.8, 2.0, false, true, false);
    public static readonly Hold Walking = new(3.5, 0.0, false, false, false);
    /// Fighting is basal only: a fight's strikes, dodges and sprints pay their own work as they happen (Body.Burst, Body.Sprint).
    public static readonly Hold Fighting = new(1.0, 0.0, false, true, false);
    public static readonly Hold Labouring = new(3.5, 0.0, false, false, false);
    public static readonly Hold Chopping = new(5.0, 0.0, false, false, false);
}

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
    /// How a watcher reads a person doing it: the same wherever it is done; SeenWhere in ActivityDef<T>, where the place decides it.
    internal SeenActivity? Seen { get; init; }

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
    public abstract SeenActivity SeenAs(World world, Activity a);
    internal abstract bool HasSeen { get; }
}

internal sealed class ActivityDef<T>(string save) : ActivityDef(typeof(T), save) where T : Activity
{
    internal required Func<World, T, Refusal?> Refuse { get; init; }
    internal Func<World, T, List<WorldEvent>, Begun>? Begin { get; init; }
    internal Func<World, Agent, Doing, List<WorldEvent>, StopReason?>? Minute { get; init; }
    internal Action<World, Agent, Doing, List<WorldEvent>>? End { get; init; }
    internal Func<World, TileId, T, Hold>? HoldWhere { get; init; }
    internal Func<T, bool>? AsleepMay { get; init; }
    internal Func<World, T, List<WorldEvent>, string?>? Round { get; init; }
    internal Func<World, Agent, T, Verb, Verb>? Offer { get; init; }
    internal Func<T, string>? Page { get; init; }
    internal Func<World, T, SeenActivity>? SeenWhere { get; init; }

    internal override Refusal? Refuses(World world, Activity a) => Refuse(world, (T)a);
    internal override Begun Begins(World world, Activity a, List<WorldEvent> events) => Begin?.Invoke(world, (T)a, events) ?? default;
    internal override StopReason? LivesMinute(World world, Agent agent, Doing d, List<WorldEvent> events) => Minute?.Invoke(world, agent, d, events);
    internal override void Ends(World world, Agent agent, Doing d, List<WorldEvent> events) => End?.Invoke(world, agent, d, events);
    internal override Hold HoldAt(World world, TileId tile, Activity a) =>
        HoldWhere?.Invoke(world, tile, (T)a) ?? Holds ?? throw new NotSupportedException($"No survival profile for activity {typeof(T).Name}");
    internal override bool HasHold => Holds != null || HoldWhere != null;
    internal override bool HasPageKind => Page != null;
    internal override bool MayAsleep(Activity a) => AsleepMay?.Invoke((T)a) ?? false;
    internal override bool IsRound => Round != null;
    internal override string? StartsRound(World world, Activity a, List<WorldEvent> events) => Round?.Invoke(world, (T)a, events);
    internal override Verb Offers(World world, Agent agent, Verb v) => Offer?.Invoke(world, agent, (T)v.Activity, v) ?? v;
    public override string PageKind(Activity a) => Page?.Invoke((T)a) ?? "other";
    public override SeenActivity SeenAs(World world, Activity a) =>
        SeenWhere?.Invoke(world, (T)a) ?? Seen ?? throw new NotSupportedException($"No word for a person seen doing {typeof(T).Name}");
    internal override bool HasSeen => Seen != null || SeenWhere != null;
}

/// Their order is the order of Activity's kinds in the save's format (Save.Format): a new one goes at the end of its owner's list.
public static class Activities
{
    static readonly ActivityDef[] Idle =
    [
        new ActivityDef<Wait>("wait") { Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Idle, Chunking = Chunking.InChunks, Page = _ => "wait", Seen = SeenActivity.Resting },
        new ActivityDef<Rest>("rest") { Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Idle, Chunking = Chunking.InChunks, Page = _ => "rest", Seen = SeenActivity.Resting },
        new ActivityDef<Sleep>("sleep")
        {
            Refuse = (_, _) => null, AsleepMay = _ => true, Holds = Hold.Asleep, Chunking = Chunking.InChunks, Page = _ => "sleep", Seen = SeenActivity.Sleeping,
            Offer = (_, _, _, v) => v with { Durations = Verbs.SleepDurations },
        },
    ];

    static readonly Lazy<(IReadOnlyList<ActivityDef> All, Dictionary<Type, ActivityDef> ByType)> Registry = new(() =>
    {
        ActivityDef[] all = [.. Idle, .. Fire.Activities, .. Work.Activities, .. Combat.Activities, .. Traversal.Activities,
            .. Fauna.Activities, .. Shelters.Activities, .. Making.Activities, .. Stations.Activities, .. SmallGame.Activities, .. Snares.Activities,
            .. Proposals.Activities];
        var byType = new Dictionary<Type, ActivityDef>();
        foreach (var d in all) byType.TryAdd(d.Type, d);
        return (all, byType);
    });

    public static IReadOnlyList<ActivityDef> All => Registry.Value.All;

    public static ActivityDef Of(Activity a) => Of(a.GetType());

    static ActivityDef Of(Type t) =>
        Registry.Value.ByType.TryGetValue(t, out var d) ? d : throw new NotSupportedException($"No declaration for activity {t.Name}");

    public static Hold HoldOf<T>() where T : Activity =>
        Of(typeof(T)).Holds ?? throw new NotSupportedException($"{typeof(T).Name}'s hold depends on where it is done");
}
