namespace Survival;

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
}
