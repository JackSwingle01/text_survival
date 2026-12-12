namespace Survival;

internal sealed partial class Deciding
{
    bool Scavenges => Fauna.BehaviorOf(agent.Species) is SpeciesBehavior.Opportunist or SpeciesBehavior.Scavenger;

    bool Opportunist => Fauna.BehaviorOf(agent.Species) == SpeciesBehavior.Opportunist;

    /// An opportunist's carrion here; to an attractor, a hyena waiting a tile off one it shadows.
    Next? Carrion()
    {
        if (!Scavenges) return null;
        if (Opportunist && FeedHere(stores: false) is { } feed) return feed;
        if (Fauna.Attractor(world, agent) is not TileId goal) return null;
        if (goal == Here) return Opportunist ? new(WaitHere, 1, 1) : null;
        if (!CanMove) return null;
        if (Shadows(goal) && Fauna.BesideShadowed(world, agent, goal) == null) return new(WaitHere, 1, 1);
        return GoToNearest(CarrionGoals(goal)) is { } go ? WalkOfItsOwn(go) : null;
    }

    bool Shadows(TileId goal) => !Opportunist && Fauna.PredatorAt(world, goal, agent.Species);

    IReadOnlySet<TileId> CarrionGoals(TileId goal) => Shadows(goal) ? Fauna.BesideShadowed(world, agent, goal) ?? [] : new HashSet<TileId> { goal };

    /// With no plan, carrion it would walk to, or meat here an opportunist is not eating yet.
    bool SeesCarrion()
    {
        if (!Scavenges || mind.Plan != null || Fauna.Attractor(world, agent) is not TileId goal) return false;
        if (goal == Here) return Opportunist && mind.Choice is not Survival.Eat && Fauna.MeatAt(world, agent, mind, Here) > 0;
        return CanMove && CarrionGoals(goal) is { Count: > 0 } goals && !goals.Contains(Here);
    }

    /// A scavenger keeps off a kill a predator holds unless starving or passing on: a flyer waits, a walker runs.
    Next? KeepOff()
    {
        if (!Fauna.HeldKill(world, agent) || PrioritiesNow.Food == Priority.Critical
            || (Company.Destination(agent) ?? (mind.Plan != null && mind.Steps is [var head, ..] ? head.At : null)) is TileId goal && goal != Here)
            return null;
        if (Fauna.Flies(agent.Species) || !CanMove) return new(WaitHere, 1, 1);
        Fauna.StartFleeing(world, agent, Fauna.PredatorsAt(world, Here, agent.Species));
        return ToNext(Runner.Flee(Camp, FlightView)) ?? new(WaitHere, 1, 1);
    }
}
