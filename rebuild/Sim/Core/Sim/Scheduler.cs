namespace Survival;

/// A non-player agent's mind turned an activity down this minute: the activity was refused. It
/// waits a minute and decides again.
public sealed record PlanRefused(long Minute, AgentId Who, TileId Tile, string Activity, string Reason) : WorldEvent(Minute, Tile);

/// Moves every agent that has a mind of its own through the world's minutes. Runs once
/// for each minute the world lives, after the clock moves, whoever's step is living it, so one long
/// player step and many short ones, or a save and load between them, give the same world.
/// Each agent runs its current activity through the same Start/Live/Stop the player's step uses.
// Every agent steps every minute. Distant ones could step hourly if a populated month gets slow, at
// hour-aligned world minutes and never by when the player looked.
public static class Scheduler
{
    /// One minute for every scheduled agent but the one whose step is living it, in id order.
    /// An agent made this minute starts on the next one.
    public static void Minute(World world, AgentId? actor, List<WorldEvent> events)
    {
        // What lies dead goes on rotting, snow shelters melt, fires burn, and herds renew toward what their land
        // carries: settled on the clock, before anyone lives the minute, so every way of stepping the world agrees.
        Shelters.Melt(world, events);
        var wentOut = Fire.Minute(world, events);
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
        foreach (var id in world.Agents.Keys.ToList())
        {
            if (id == actor || !world.Agents.TryGetValue(id, out var agent) || agent.Mind.FromInput) continue;
            // An animal's dead leave it as they fall: no body to examine.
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
            // It looks as it goes, whether or not the activity ended this minute: arriving on a tile is a look about.
            bool looked = false, nearer = Sim.IsAlive(agent) && Sim.Looks(agent, doing.Activity) && Memories.Watch(world, agent, events, out looked);
            if (stop == null && nearer) stop = Sim.PredatorInSight;
            if (stop == null && Sim.IsAlive(agent) && Minds.Worsened(world, agent)) stop = Sim.WorsePriority;
            if (stop == null && looked && Sim.IsAlive(agent) && Minds.SawSomethingToGoFor(world, agent)) stop = Sim.SomethingToGoFor;
            if (stop == null) continue;
            if (world.Agents.ContainsKey(id)) Sim.Stop(world, agent, doing, events);
            // A fight's aftermath may already have given it something new to do.
            if (agent.Doing == doing) agent.Doing = null;
        }
    }

    /// A whole body dies at once; the members of any other leave the agent as they die, so it is gone when none are left.
    static bool Gone(Agent agent) => Sim.LivesTheFullBody(agent.Species) ? !Sim.IsAlive(agent) : agent.Members.Count == 0;

    /// The mind's next activity, started now. An agent whose choice is refused is told, waits out this
    /// minute and chooses again.
    static bool Plan(World world, Agent agent, List<WorldEvent> events)
    {
        // A body asleep where it dropped sleeps a minute at a time, its mind not asked, since deciding could
        // start a hunt; once awake, slept out or woken by a blow, the mind decides again.
        var (activity, minutes) = agent.Members is [var body] && Body.IsAsleep(body)
            ? (new Sleep(agent.Id), 1)
            : Minds.Decide(world, agent, events);
        // Deciding may have started a fight: the agent may not have survived it.
        if (!world.Agents.ContainsKey(agent.Id) || Gone(agent)) return false;
        if (activity.Who != agent.Id) throw new InvalidOperationException($"{agent.Id}'s mind chose an activity for {activity.Who}");
        if (Sim.Start(world, activity, minutes, events, out var doing) is { } refused)
        {
            events.Add(new PlanRefused(world.Minute, agent.Id, agent.Tile, activity.GetType().Name, refused.Reason));
            Sim.Start(world, new Wait(agent.Id), 1, events, out doing);
        }
        // Starting may have ended it: a hunt that killed every hunter.
        if (!world.Agents.ContainsKey(agent.Id) || Gone(agent)) return false;
        agent.Doing ??= doing;
        return true;
    }
}
