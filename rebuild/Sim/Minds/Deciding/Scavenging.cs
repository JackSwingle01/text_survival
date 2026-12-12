namespace Survival;

internal sealed partial class Deciding
{
    bool Scavenges => Fauna.BehaviorOf(agent.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger;

    /// An opportunist's carrion here; else, on what its last look took in, to an attractor, a hyena waiting a tile off one it shadows.
    Next? Carrion()
    {
        if (!Scavenges) return null;
        bool opportunist = Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Opportunist;
        if (opportunist && FeedHere(stores: false) is { } feed) return feed;
        if (!Looked || Fauna.Attractor(world, agent) is not TileId goal) return null;
        if (goal == Here) return opportunist ? new(WaitHere, 1, 1) : null;
        if (!CanMove) return null;
        if (!opportunist && Fauna.PredatorAt(world, goal, agent.Species))
            return Fauna.BesideShadowed(world, agent, goal) is { } beside ? GoToNearest(beside) is { } go ? WalkWithNoGoal(go) : null : new(WaitHere, 1, 1);
        return GoToNearest(new HashSet<TileId> { goal }) is { } walk ? WalkWithNoGoal(walk) : null;
    }

    /// A walking scavenger keeps off a kill a predator holds unless starving or passing on: the holder is a threat it runs from.
    /// A flyer keeps off by eating none of it, as Fauna.HeldKill rules.
    bool KeepsOffAHeldKill() => !Fauna.Flies(agent.Species) && Fauna.HeldKill(world, agent) && PrioritiesNow.Food != Priority.Critical
        && !((Company.Destination(agent) ?? (mind.Plan != null ? PlanHead?.At : null)) is TileId goal && goal != Here);
}
