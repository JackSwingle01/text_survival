namespace Survival;

internal sealed partial class Deciding
{
    // ---- carrion: ravens and foxes (Opportunist) and hyenas (Scavenger) ----

    const int CarrionLookEveryMinutes = 10;

    bool Scavenges => Fauna.BehaviorOf(agent.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger;

    /// An opportunist's carrion here; on the look clock, to an attractor, a hyena waiting a tile off one it shadows.
    Next? Carrion()
    {
        if (!Scavenges) return null;
        bool opportunist = Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Opportunist;
        if (opportunist && FeedHere(stores: false) is { } feed) return feed;
        if (world.Minute % CarrionLookEveryMinutes != 0 || Fauna.Attractor(world, agent) is not TileId goal) return null;
        if (goal == Here) return opportunist ? new(WaitHere, 1, 1) : null;
        if (!CanMove) return null;
        if (!opportunist && Fauna.PredatorAt(world, goal, agent.Species))
            return Fauna.BesideShadowed(world, agent, goal) is { } beside ? GoToNearest(beside) is { } go ? WalkOfItsOwn(go) : null : new(WaitHere, 1, 1);
        return GoToNearest(new HashSet<TileId> { goal }) is { } walk ? WalkOfItsOwn(walk) : null;
    }

    /// A scavenger at a kill a predator holds keeps off it unless starving or passing on to somewhere else: a flyer waits
    /// where it is, a walker runs from it.
    Next? KeepOff()
    {
        if (!Fauna.HeldKill(world, agent) || PrioritiesNow.Food == Priority.Critical
            || (Company.Destination(agent) ?? (mind.Plan != null && mind.Steps is [var head, ..] ? head.At : null)) is TileId goal && goal != Here)
            return null;
        if (Fauna.Flies(agent.Species) || !CanMove) return new(WaitHere, 1, 1);
        Fauna.StartFleeing(world, mind, Here);
        return ToNext(Runner.Flee(Camp, FlightView)) ?? new(WaitHere, 1, 1);
    }
}
