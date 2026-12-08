namespace Survival;

/// How a body goes about its goals, chosen by what it is built with (hands carry a pack, make fire and use tools; a mouth
/// alone eats, drinks and lies up where it stands), as Feeding.Of chooses how it eats. Minds.Decide asks the stages in order.
internal interface IPursuits
{
    PlanRunner Runner { get; }
    Move? Flee();
    Move? KeepWith();
    Move? OnTheWay();
    Move Pursue();

    static IPursuits Of(World world, Agent agent, List<WorldEvent> events) =>
        Fauna.HasHands(agent) ? Npc.Pursuing(world, agent, events) : Fauna.Pursuing(world, agent);
}
