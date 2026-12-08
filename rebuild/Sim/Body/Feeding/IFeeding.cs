namespace Survival;

/// How a body takes in food and water, past what every body shares (Feeding): one implementation per kind of body,
/// chosen by what it is built with (Feeding.Of), never by who decides for it.
internal interface IFeeding
{
    /// Why it would not eat this way, its mouth and gut already allowed.
    Refusal? Refusal(World world, Agent agent, Eat eat);
    Refusal? Refusal(World world, Agent agent, Drink drink);
    bool FindsWater(World world, Agent agent);
    /// It eats and drinks where food and water lie (grazing, a carcass, snow as it lies), rather than what it holds.
    bool WhereItLies { get; }
    Begun Begin(World world, Agent agent, Activity act, List<WorldEvent> events);
    StopReason? Minute(World world, Agent agent, Doing d, List<WorldEvent> events);
    void End(World world, Agent agent, Doing d, List<WorldEvent> events);
}
