namespace Survival;

/// A non-player agent's mind turned an activity down this minute; it waits a minute and decides again.
public sealed record PlanRefused(long Minute, AgentId Who, TileId Tile, string Activity, string Reason) : WorldEvent(Minute, Tile);

/// Runs once for each minute the world lives, after the clock moves, whoever's step is living it, so a save and load between steps give the same world.
public static class Scheduler
{
    public static void Minute(World world, AgentId? actor, List<WorldEvent> events)
    {
        // Settled on the clock before anyone lives the minute, so every way of stepping the world agrees.
        Shelters.Melt(world, events);
        int before = events.Count;
        var wentOut = Fire.Minute(world, events);
        var burnedDown = events.Skip(before).OfType<FireBurnedToEmbers>().ToList();
        Stations.Minute(world, wentOut, events);
        ItemEffects.Minute(world);
        Remains.Minute(world);
        Remains.Hour(world);
        Population.Renew(world, events);
        Snares.Minute(world, events);
        Tracks.RecordActivity(world);
        if (world.Minute % Opinion.LookEveryMinutes == 0)
        {
            Opinion.Look(world);
            Travelling.EndWhereBroken(world);
        }
        world.Looks = new();
        foreach (var id in world.Agents.Keys.ToList())
        {
            if (id == actor || !world.Agents.TryGetValue(id, out var agent) || agent.Mind.FromInput) continue;
            if (Sim.LivesTheFullBody(agent.Species) && !Sim.IsAlive(agent)) continue;
            // A fight holds its fighters' activities, not their bodies:
            // they live the minute where they stand. A fled fighter is out of it and lives on its own mind.
            // Dead to the last, off the field of a fight it has not left: Fauna.Tick keeps its dead for
            // that fight's aftermath, whose units name members by index, so until then it plans nothing.
            if (!Sim.LivesTheFullBody(agent.Species) && !Sim.IsAlive(agent) && Combat.EncounterOf(world, id) != null) continue;
            if (Sim.Held(world, id)) { Sim.LiveBodies(world, agent, new Fight(id, CombatAction.Wait), events); continue; }
            if (agent.Doing == null && !Plan(world, agent, events)) continue;
            var doing = agent.Doing!;
            var stop = Sim.Live(world, agent, doing, events);
            bool looked = false, nearer = Sim.IsAlive(agent) && Sim.Looks(agent, doing.Activity) && Memories.Watch(world, agent, events, out looked);
            if (stop == null && nearer) stop = Sim.PredatorInSight;
            if (stop == null && doing.LivedAhead == 0 && Sim.IsAlive(agent) && Minds.Worsened(world, agent)) stop = Sim.WorsePriority;
            if (stop == null && looked && Sim.IsAlive(agent) && Minds.SawSomethingToGoFor(world, agent)) stop = Sim.SomethingToGoFor;
            // Begun before the flames died: what is begun this minute was decided by the embers.
            if (stop == null && doing.Lived > 1 && burnedDown.Any(e => Sim.Witnesses(world, agent, e))) stop = Sim.FireBurnedDown;
            if (stop == null) continue;
            if (world.Agents.ContainsKey(id)) Sim.Stop(world, agent, doing, events);
            if (agent.Doing == doing) agent.Doing = null;
        }
        world.Looks = null;
    }

    /// A whole body dies at once; the members of any other leave the agent as they die, so it is gone when none are left.
    static bool Gone(Agent agent) => Sim.LivesTheFullBody(agent.Species) ? !Sim.IsAlive(agent) : agent.Members.Count == 0;

    static bool Plan(World world, Agent agent, List<WorldEvent> events)
    {
        // A body asleep where it dropped sleeps a minute at a time, its mind not asked, since deciding could
        // start a hunt; once awake, slept out or woken by a blow, the mind decides again.
        var (activity, minutes) = agent.Members is [var body] && Body.IsAsleep(body)
            ? (new Sleep(agent.Id), 1)
            : Minds.Decide(world, agent, events);
        if (!world.Agents.ContainsKey(agent.Id) || Gone(agent)) return false;
        if (activity.Who != agent.Id) throw new InvalidOperationException($"{agent.Id}'s mind chose an activity for {activity.Who}");
        if (Sim.Start(world, activity, minutes, events, out var doing) is { } refused)
        {
            events.Add(new PlanRefused(world.Minute, agent.Id, agent.Tile, activity.GetType().Name, refused.Reason));
            Sim.Start(world, new Wait(agent.Id), 1, events, out doing);
        }
        if (!world.Agents.ContainsKey(agent.Id) || Gone(agent)) return false;
        agent.Doing ??= doing;
        return true;
    }
}
