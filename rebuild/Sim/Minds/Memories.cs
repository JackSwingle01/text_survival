namespace Survival;

/// How every agent takes the world in, written through its IMemory. The player looks every minute awake (Witness), anyone
/// else on arriving on a tile and every GlanceMinutes (Watch); asleep the player only hears (Hear).
public static class Memories
{
    public const int GlanceMinutes = 15;
    public const double PilePrecisionKg = 0.1;

    public static IMemory Of(Agent agent) => agent.Mind.Memory;

    /// The camp a person reports back to: where allies tell everything they did.
    public static TileId? CampOf(World world, Agent agent) =>
        agent.Mind.Camp;

    /// The player's minute of looking: a look around when due or when new ground shows, events filed, the tile underfoot taken in. Coming back to a tile with something to tell adds a Noticed event.
    public static bool Witness(World world, Agent agent, List<WorldEvent> events, ref int filed)
    {
        var mem = Of(agent).Place(world, agent.Tile);
        bool back = mem?.VisitedMinute != world.Minute - 1;
        bool knew = mem?.VisitedMinute != null;
        bool nearer = (back || world.Minute % GlanceMinutes == 0 || SeesNewGround(world, agent)) && Glance(world, agent, events);
        var seen = events.Skip(filed).Where(e => e.Minute == world.Minute && Sim.Witnesses(world, agent, e) && Onlooked(e)).ToList();
        Journal.File(world, events, ref filed); // what this minute told is in the journal before the receipt reads it
        var receipt = Receipt(world, agent, agent.Tile);
        if (back && knew && !receipt.IsEmpty) events.Add(new Noticed(world.Minute, agent.Id, agent.Tile, receipt));
        if (seen.Count > 0) events.Add(new Witnessed(world.Minute, agent.Id, agent.Tile, seen));
        return nearer;
    }

    /// Ground comes into view without a step when the light grows: a fire lit, or the dawn.
    static bool SeesNewGround(World world, Agent agent) => Sight.InView(world, agent).Any(t => !Of(agent).KnowsGround(t));

    public static bool Onlooked(WorldEvent e) => e switch
    {
        FireLit x => Other(x.By),
        FuelAdded x => Other(x.By),
        Gathered x => Other(x.Who) && x.What.Length > 0,
        PutOnPile x => Other(x.Who),
        PickedUp x => Other(x.Who),
        Ate x => Other(x.Who),
        Drank x => Other(x.Who),
        Washed x => Other(x.Who),
        PouredOut x => Other(x.Who),
        UsedRemedy x => Other(x.Who),
        Butchered x => Other(x.Who) && x.Finished,
        Built x => Other(x.Who),
        Made x => Other(x.Who),
        ProjectAbandoned x => Other(x.Who),
        TreeFelled x => Other(x.Who),
        Asked x => Other(x.Who) && Other(x.Of),
        GoesFor x => Other(x.Who),
        _ => false,
    };

    static bool Other(AgentId who) => who != AgentId.Player;

    public static bool Audible(WorldEvent e) =>
        e is FireBurnedToEmbers or FireDied or ShelterCollapsed or TransformationFinished or TransformationStopped or Died or WoundedEscaped;

    /// The player's minute asleep: what they hear where they lie is taken in, so waking does not tell it again.
    public static void Hear(World world, Agent agent, List<WorldEvent> events, int from)
    {
        var memory = Of(agent);
        for (int i = from; i < events.Count; i++)
            if (events[i].Tile == agent.Tile && Audible(events[i])) memory.Heard(world, agent.Tile, events[i]);
    }

    /// On arriving at a tile, a glance and the tile underfoot taken in; else a glance every GlanceMinutes.
    public static bool Watch(World world, Agent agent, List<WorldEvent> events) => Watch(world, agent, events, out _);

    /// looked: it looked about this minute, on arriving or at its glance.
    public static bool Watch(World world, Agent agent, List<WorldEvent> events, out bool looked)
    {
        var memory = Of(agent);
        bool arrived = memory.LookedFrom != agent.Tile;
        looked = arrived || world.Minute % GlanceMinutes == 0;
        if (!looked) return false;
        memory.LookedFrom = agent.Tile;
        bool nearer = Glance(world, agent, events);
        if (arrived) Receipt(world, agent, agent.Tile);
        return nearer;
    }

    /// The last minute at or before this one on which everyone not arriving glanced about.
    public static long LastGlanceMinute(long minute) => minute - (minute % GlanceMinutes + GlanceMinutes) % GlanceMinutes;

    /// Before a mind decides: the tile underfoot as it is now, unless taken in this minute or the last; a look about if it has not looked from here (its first decision).
    public static void BeforeDeciding(World world, Agent agent, List<WorldEvent> events)
    {
        var memory = Of(agent);
        if (memory.LookedFrom != agent.Tile)
        {
            memory.LookedFrom = agent.Tile;
            Glance(world, agent, events);
        }
        if (memory.Place(world, agent.Tile)?.VisitedMinute is not long v || v < world.Minute - 1) Receipt(world, agent, agent.Tile);
    }

    public static long? LastSeenMinute(Agent person, AgentId other) =>
        Of(person).Sightings.Where(s => Holds(s, other)).Select(s => (long?)s.Value.Minute).FirstOrDefault();

    /// The herds and people this person knows of: those in view as they are now, the rest as last seen. Memory looks only every
    /// GlanceMinutes, so drawn from memory alone, someone in plain sight would read as seen minutes ago.
    public static List<KeyValuePair<AgentId, Sighting>> Seen(World world, Agent person)
    {
        var now = Noticed(world, person, Noticing.Of(world, person)).Select(g => KeyValuePair.Create(g[0].Id, SightingOf(world, g))).ToList();
        var inView = now.SelectMany(s => s.Value.Others is { } others ? others.Prepend(s.Key) : [s.Key]).ToHashSet();
        return [.. Of(person).Sightings.Where(s => s.Key != person.Id && !inView.Any(id => Holds(s, id))).Concat(now).OrderBy(s => s.Key)];
    }

    public static Sighting SightingOf(World world, Agent a) => SightingOf(world, [a]);

    static Sighting SightingOf(World world, List<Agent> group)
    {
        var first = group[0];
        var (goal, step, activity, walking) = DoingOf(world, group);
        return new(first.Tile, first.Species, group.Count, world.Minute)
        {
            Goal = goal,
            Step = step,
            Activity = activity,
            Toward = walking ? Company.Destination(first) : null,
            Others = group.Count > 1 ? [.. group.Skip(1).Select(a => a.Id)] : null,
        };
    }

    /// By its first, or fighting while any of it is held: a held mind keeps its last choice. Never the step's target, only
    /// what it visibly does; a walk to a step reads as the walk, unless the step is itself a way of moving; work in place, as its act.
    static (GoalKind? Goal, StepVerb? Step, string? Activity, bool Walking) DoingOf(World world, List<Agent> group)
    {
        if (group.Any(a => Sim.Held(world, a.Id))) return (null, null, Activities.Save<Fight>(), false);
        var agent = group[0];
        var activity = Sim.ActivityOf(agent) ?? agent.Mind.Choice;
        if (!Sim.Looks(agent, activity)) return (null, null, Activities.Save<Sleep>(), false);
        var goal = agent.Mind.Plan?.Goal.Kind;
        bool walking = activity is Travel || activity == null && Company.Destination(agent) != null;
        if (agent.Mind.Steps is [var step, ..])
        {
            if (walking && step.At != agent.Tile) return (goal, step.Verb is StepVerb.Flee or StepVerb.Follow or StepVerb.Hunt ? step.Verb : StepVerb.Go, null, true);
            if (step.Verb == StepVerb.Wait ? activity is null or Wait or Rest : step.Verb != StepVerb.Work && step.At == agent.Tile && !walking) return (goal, step.Verb, null, false);
        }
        return activity != null ? (null, null, Activities.Of(activity).Save, walking) : (null, null, null, false);
    }

    /// What it ran from, as it was when it ran: a threat to it, whatever it made of them before.
    internal static void Ran(World world, Agent agent, IReadOnlyList<Agent> from)
    {
        foreach (var group in from.GroupBy(a => (a.Tile, a.Species)))
        {
            var seen = group.ToList();
            Of(agent).Sighted([.. seen.Select(a => a.Id)], SightingOf(world, seen) with { Threat = true }, matters: true);
        }
    }

    /// The group holds the one it just ran from: whatever its kind, that one is a threat while the flight is fresh.
    static bool RanFrom(World world, Mind mind, List<Agent> group) =>
        mind.FledFrom is AgentId from && world.Minute - mind.FledMinute <= Fauna.JustRanMinutes && group.Exists(a => a.Id == from);

    public static bool Holds(KeyValuePair<AgentId, Sighting> sighting, AgentId id) => sighting.Key == id || sighting.Value.Others?.Contains(id) == true;

    /// True when a threat (Fauna.Threatens) came into sight, or nearer than last seen. Events: a body found.
    public static bool Glance(World world, Agent agent, List<WorldEvent>? events = null)
    {
        var memory = Of(agent);
        var noticing = Noticing.Of(world, agent);
        memory.SawLand(world, agent, noticing);
        SawFood(world, agent, memory, noticing);
        return SawAgents(world, agent, memory, noticing, events);
    }

    static void SawFood(World world, Agent agent, IMemory memory, Noticing noticing)
    {
        foreach (var (t, c) in noticing.Carcasses())
            if (t != agent.Tile) memory.SawCarcass(world, t, c);
        foreach (var t in noticing.FoodTiles())
            if (Fauna.EatsFrom(Stations.ExposedFood(world, t), agent)) memory.SawPile(t, world.Minute);
        foreach (var (id, c) in noticing.Caches())
            if (Fauna.EatsFrom(c.Contents, agent) && !Conditions.Blocked(world, agent.Id, new LocationFeature(LocationFeatureKind.Cache, c.Tile, id.Value)))
                memory.SawCache(id, c.Tile, world.Minute);
    }

    static bool SawAgents(World world, Agent agent, IMemory memory, Noticing noticing, List<WorldEvent>? events)
    {
        bool nearer = false;
        var herds = new HashSet<(TileId, Species)>();
        foreach (var group in Noticed(world, agent, noticing))
        {
            var first = group[0];
            herds.Add((first.Tile, first.Species));
            foreach (var a in group)
                if (Company.FillsMe(agent, a)) (memory.LastSeen ??= [])[a.Id] = new SeenLast(a.Tile, a.Species, world.Minute);
            bool threat = Fauna.Threatens(world, agent, first) || RanFrom(world, agent.Mind, group);
            var was = memory.Sighted([.. group.Select(a => a.Id)], SightingOf(world, group) with { Threat = threat },
                threat || Fauna.Hunts(agent, first));
            // Both measured from where it stands now: walking up to a pack is not the pack coming on.
            if (threat && (was.Count == 0 || MapGen.Manhattan(first.Tile, agent.Tile) < was.Min(s => MapGen.Manhattan(s.Tile, agent.Tile))))
                nearer = true;
        }
        memory.SawGone(world, agent, noticing, herds);
        SawKin(world, agent, memory, noticing, events);
        return nearer;
    }

    /// One of its kind not seen this look: their remains noticed end what it thought of them; seen gone from where last seen,
    /// company is marked gone and any other forgotten. A death tells no one: only its remains, found, do.
    static void SawKin(World world, Agent agent, IMemory memory, Noticing noticing, List<WorldEvent>? events)
    {
        List<(AgentId Id, Sign Remains)>? found = null;
        List<AgentId>? forgotten = null, gone = null;
        if (agent.Mind.LearnedOpinions is { } learned)
            foreach (var id in learned.Keys)
                if (memory.LastSeen?.ContainsKey(id) != true && RemainsNoticed(world, noticing, id) is { } remains) (found ??= []).Add((id, remains));
        if (memory.LastSeen is { } seen)
            foreach (var (id, s) in seen)
            {
                if (s.Minute == world.Minute) continue;
                if (RemainsNoticed(world, noticing, id) is { } remains) (found ??= []).Add((id, remains));
                else if (!s.Gone && !SeenGoneFrom(noticing, s.Tile, s.Species, seenThere: false)) continue;
                else if (!HeldAsCompany(agent, id, s)) (forgotten ??= []).Add(id);
                else if (!s.Gone) (gone ??= []).Add(id);
            }
        foreach (var (id, remains) in found ?? [])
        {
            if (Opinion.Holds(agent, id)) events?.Add(new FoundRemains(world.Minute, agent.Id, id, remains.LocationFeature.Tile, remains.Kind));
            Opinion.FoundDead(agent, id);
            memory.LastSeen?.Remove(id);
        }
        foreach (var id in forgotten ?? []) memory.LastSeen!.Remove(id);
        foreach (var id in gone ?? []) memory.LastSeen![id] = memory.LastSeen[id] with { Gone = true };
        if (memory.LastSeen?.Count == 0) memory.LastSeen = null;
    }

    internal static void SawHerdsGone(SortedDictionary<AgentId, Sighting> sightings, Noticing noticing, IReadOnlyCollection<(TileId Tile, Species Species)> herds)
    {
        foreach (var (id, s) in sightings.ToList())
            if (SeenGoneFrom(noticing, s.Tile, s.Species, herds.Contains((s.Tile, s.Species)))) sightings.Remove(id);
    }

    static bool SeenGoneFrom(Noticing noticing, TileId tile, Species species, bool seenThere) =>
        !seenThere && noticing.WouldNotice(tile, species);

    static Sign? RemainsNoticed(World world, Noticing noticing, AgentId id) =>
        Remains.SignOf(world, id) is { } remains && noticing.Notices(remains) ? remains : null;

    /// Learned and at its company line or above, until the fade apart takes it under.
    static bool HeldAsCompany(Agent agent, AgentId id, SeenLast s) =>
        Opinion.Holds(agent, id) && Opinion.Of(agent, id, s.Species) >= SpeciesTable.Of(agent.Species).CompanyLine;

    public static Receipt Receipt(World world, Agent agent, TileId tile)
    {
        if (tile != agent.Tile) throw new ArgumentException($"{agent.Id} stands on {agent.Tile}, not {tile}: a receipt is for where you stand", nameof(tile));
        return Of(agent).Visit(world, agent, Noticing.Of(world, agent));
    }

    /// By tile, each tile's groups as Company.GroupsAt gives them. Loops, not a query: every person asks it every look.
    static IEnumerable<List<Agent>> Noticed(World world, Agent person, Noticing noticing)
    {
        var tiles = new List<TileId>();
        foreach (var a in noticing.Agents(a => a.Id != person.Id && Sim.IsAlive(a))) tiles.Add(a.Tile);
        tiles.Sort();
        for (int i = 0; i < tiles.Count; i++)
        {
            if (i > 0 && tiles[i] == tiles[i - 1]) continue;
            foreach (var g in Company.GroupsAt(world, tiles[i]))
                if (g[0].Id != person.Id && Sim.IsAlive(g[0]) && noticing.Notices(g[0])) yield return g;
        }
    }

    /// A look at a tile's signs: each noticed now is held as read now; a held one not made out from here stays unless its trace is gone.
    internal static List<SeenSign>? Look(World world, Noticing noticing, TileId tile, List<SeenSign>? held)
    {
        if (!noticing.Attends) return held;
        var there = Signs.At(world, tile);
        var signs = there.Where(noticing.Notices).Select(SeenSign.Of).ToList();
        foreach (var h in held ?? [])
            if (!signs.Any(s => s.IsOf(h.LocationFeature, h.Kind)) && there.Any(s => h.IsOf(s.LocationFeature, s.Kind))) signs.Add(h);
        signs.Sort((a, b) => a.LocationFeature.CompareTo(b.LocationFeature) is int c and not 0 ? c : a.Kind.CompareTo(b.Kind));
        return signs.Count > 0 ? signs : null;
    }

    public static Glimpsed Glimpse(World world, TileId t, bool knowsPit) => Glimpse(world, t, Fire.PitAt(world, t), Dens(world), knowsPit);

    /// A pit gone cold is seen from afar only by someone who knew of it (knowsPit).
    internal static Glimpsed Glimpse(World world, TileId t, FireId? pit, HashSet<TileId> dens, bool knowsPit) =>
        new(Pools.HasStandingTrees(world, t), Map.Of(world).TerrainAt(t).IsPassable() && Work.HasOpenWater(world, t),
            pit is FireId p && Fire.Phase(world.Fires[p]) is var phase && (phase != FirePhase.Cold || knowsPit) ? phase : null,
            Shelters.At(world, t)?.Name, dens.Contains(t));

    internal static HashSet<TileId> Dens(World world) =>
        world.Agents.Values.Where(a => a.Mind.Camp != null && Fauna.IsPredator(a.Species))
            .Select(a => a.Mind.Camp!.Value).ToHashSet();
}
