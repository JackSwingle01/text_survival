namespace Survival;

/// A body without hands eats where food lies, a bite a minute for each of its members: it grazes a forage pool, tears at a
/// carcass, picks at a body, or bites from a pile, a station or a cache; it drinks open water or eats snow (Fauna's feeding).
internal sealed class MouthFeeding : IFeeding
{
    public Refusal? Refusal(World world, Agent agent, Eat eat) => eat.From is not { } from
        ? new("it holds nothing to eat", Never: true)
        : Fauna.FeedRefusal(world, agent, from);

    public Refusal? Refusal(World world, Agent agent, Drink drink) => FindsWater(world, agent) ? null : new("no water here");

    public bool FindsWater(World world, Agent agent) => Fauna.WaterHere(world, agent) != null;

    public bool WhereItLies => true;

    Begun IFeeding.Begin(World world, Agent agent, Activity act, List<WorldEvent> events) => default;

    /// A meal ends once the body is full, or its food is eaten out, taken, shut or kept from it.
    StopReason? IFeeding.Minute(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        if (d.Activity is Eat { From: { } from })
        {
            if (Fauna.FeedRefusal(world, agent, from) is { } gone) return StopReason.Finished(gone.Reason);
            Fauna.FeedMinute(world, agent, from, events);
            return Fauna.RoomKcal(agent) < 1 ? Work.Ate : null;
        }
        if (d.Activity is Drink && Fauna.WaterHere(world, agent) is { } water) Work.DrinkFrom(agent.Body, water);
        return null;
    }

    void IFeeding.End(World world, Agent agent, Doing d, List<WorldEvent> events) { }
}
