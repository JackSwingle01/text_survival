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

    /// A scavenger keeps off a kill a predator holds unless starving or passing on: a flyer waits, a walker runs.
    Next? ShunHeldKill()
    {
        if (!Fauna.HeldKill(world, agent) || PrioritiesNow.Food == Priority.Critical
            || (Company.Destination(agent) ?? (mind.Plan != null && mind.Steps is [var head, ..] ? head.At : null)) is TileId goal && goal != Here)
            return null;
        if (Fauna.Flies(agent.Species) || !CanMove) return new(WaitHere, 1, 1);
        Fauna.StartFleeing(world, agent, Fauna.PredatorsAt(world, Here, agent.Species));
        return ToNext(Runner.Flee(Camp, ThreatsToRunFrom)) ?? new(WaitHere, 1, 1);
    }
}
