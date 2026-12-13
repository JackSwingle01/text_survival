using System.Text.Json.Serialization;

namespace Survival;

/// How a step ended. Finished: the activity ran its course, its minutes run out or its aim met.
/// Refused: it could not start, or a fight round's action the fight had moved past, and no time
/// passed. Interrupted: something stopped it short.
public enum StepOutcome { Finished, Refused, Interrupted }

/// What one Sim.Step did. Reason is the stop in the system's own words, for display, whatever the
/// outcome: null only for a step that finished by running the minutes it was given.
/// Work: the step's work session, ended or held, for a screen that shows what it turned up.
/// Stop: why the activity stopped, when it ran; a refusal has none.
public sealed record StepResult(List<WorldEvent> Events, int MinutesElapsed, StepOutcome Outcome, string? Reason, WorkSession? Work = null, StopReason? Stop = null);

/// An activity under way: what an NPC or animal is doing between its mind's decisions. Saved on the
/// agent, so a load resumes it mid-way. The player's lives inside one Sim.Step, or across the steps of one
/// activity when its work is held between them.
public sealed class Doing
{
    /// The activity, when it is not work: a work session carries its own, and one record held in
    /// two places would load as two.
    public Activity? Plain { get; init; }
    public WorkSession? Work { get; init; }
    [JsonIgnore] public Activity Activity => Work?.Activity ?? Plain!;
    public required int MinutesLeft { get; set; }
    /// Why a fire activity's act stops the agent after its first minute, if it does.
    public StopReason? Acted { get; init; }
    /// Work left between two steps of one activity: the next step of the same activity carries it on.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Held { get; set; }
    /// The activity's declaration, looked up once: Live reads it every minute.
    [JsonIgnore] internal ActivityDef Def => _def ??= Activities.Of(Activity);
    ActivityDef? _def;
}

/// A non-player agent's mind turned an activity down this minute: the activity was refused. It
/// waits a minute and decides again.
public sealed record PlanRefused(long Minute, AgentId Who, TileId Tile, string Activity, string Reason) : WorldEvent(Minute, Tile);

/// An NPC's mind passed over a goal at Need or Critical, and why: what it lacks and cannot look for, what makes it
/// impossible, or what it chose first. Not filed in tile journals, so never saved.
public sealed record NeedDropped(long Minute, AgentId Who, TileId Tile,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Goal>))] Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority, string Reason) : WorldEvent(Minute, Tile);

/// An NPC's pursuit of a goal at Need or Critical gave no step, named nothing it lacks, and gave no reason it is
/// impossible: a hole in the mind. It explores instead. Plan is the plan it held. Not filed, so never saved.
public sealed record NeedStuck(long Minute, AgentId Who, TileId Tile,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Goal>))] Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority, Plan? Plan) : WorldEvent(Minute, Tile);

/// A person turned from its job to a stat at Need or Critical of its own. Not filed, so never saved.
public sealed record JobHeld(long Minute, AgentId Who, TileId Tile,
    [property: JsonConverter(typeof(JsonStringEnumConverter<JobKind>))] JobKind Kind,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Stat>))] Stat Stat,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority) : WorldEvent(Minute, Tile);

/// A person's job is over for the day, and why: its work done, back at camp at dusk, or what stopped it. Not filed.
public sealed record JobClosed(long Minute, AgentId Who, TileId Tile,
    [property: JsonConverter(typeof(JsonStringEnumConverter<JobKind>))] JobKind Kind, string Reason) : WorldEvent(Minute, Tile);

public static class Sim
{
    /// Runs an activity minute by minute until done or interrupted. A refused activity returns at
    /// once: no time passes. Every minute it lives, every other agent with a mind of its own lives
    /// that minute too, so the world moves with the clock however the caller chunks its steps.
    /// more: the caller will step this same activity again, so work is held at the end of the minutes rather than
    /// ended: one search, one luck roll and one tally however many steps the activity is cut into. Finish ends it.
    public static StepResult Step(World world, Activity activity, int minutes, bool more = false)
    {
        if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Step needs at least one minute");
        var agent = world.Agent(activity.Who);
        if (!IsAlive(agent)) throw new InvalidOperationException($"{agent.Id} is dead and cannot act");
        var events = new List<WorldEvent>();
        int filed = 0; // how far into events the tile journals have read
        WorkSession? work = null;
        StepResult Result(int elapsed, StepOutcome outcome, string? reason)
        {
            Journal.File(world, events, ref filed);
            return new StepResult(events, elapsed, outcome, reason, work);
        }
        StepResult Stopped(int elapsed, StopReason stop)
        {
            Journal.File(world, events, ref filed);
            return new StepResult(events, elapsed, OutcomeOf(stop), stop.Kind == StopKind.Done ? null : stop.Words, work, stop);
        }
        if (agent.Id == AgentId.Player && Crossed(world)) return new StepResult(events, 0, StepOutcome.Refused, RunOver);
        var def = Activities.Of(activity);
        // A fight holds every agent with a member still in it: no walking off without fleeing.
        if (!def.IsRound && Held(world, agent.Id))
            return new StepResult(events, 0, StepOutcome.Refused, InAnEncounter);
        Doing doing;
        // The same work held from this activity's last step, with nothing refusing it now, is carried on, not begun again.
        if (agent.Doing is { Held: true } held && held.Activity == activity && ActivityRefusal(world, activity) == null)
        {
            (doing, held.Held, held.MinutesLeft, agent.Doing) = (held, false, minutes, null); // the same work, carried on
        }
        else
        {
            if (agent.Doing != null) // told to do something else: what it was doing ends here
            {
                Stop(world, agent, agent.Doing, events);
                agent.Doing = null;
            }
            if (Start(world, activity, minutes, events, out doing) is { } refused) return Result(0, StepOutcome.Refused, refused.Reason);
        }
        work = doing.Work;
        bool fighting = Held(world, agent.Id); // a round, or a hunt it has just started
        agent.Stepping = activity;
        try
        {
            for (int elapsed = 1; elapsed <= minutes; elapsed++)
            {
                // A round: the action at the start of its minute, refused once the fight moved on, the rest after.
                if (def.IsRound && def.StartsRound(world, activity, events) is string stale)
                {
                    Stop(world, agent, doing, events);
                    return Result(elapsed - 1, StepOutcome.Refused, stale);
                }
                world.Minute++;
                Scheduler.Minute(world, activity.Who, events);
                // Set upon this minute: the body lives it held, and nothing of the activity runs.
                var interrupt = !fighting && Held(world, agent.Id)
                    ? LiveBodies(world, agent, new Fight(agent.Id, CombatAction.Wait), events) ?? SetUpon
                    : Live(world, agent, doing, events);
                // A predator seen on an activity's last minute stops it too: time running out is no reason to miss it.
                if (EndMinute(world, agent, activity, events, ref filed) && interrupt is null or { Kind: StopKind.Done } && !def.IsRound)
                    interrupt = PredatorInSight;
                if (interrupt is { Kind: StopKind.Done } && more && doing.Work != null && agent.Mind.FromInput)
                {
                    (doing.Held, agent.Doing) = (true, doing);
                    return Stopped(elapsed, interrupt);
                }
                if (interrupt != null)
                {
                    Stop(world, agent, doing, events); // death too: what was gathered is reported
                    return Stopped(elapsed, interrupt);
                }
            }
            throw new InvalidOperationException("An activity outlived the minutes it was given");
        }
        finally { agent.Stepping = null; }
    }

    /// Ends work held between steps: what it gathered is reported, as if its last step had ended it.
    public static List<WorldEvent> Finish(World world, AgentId who)
    {
        var events = new List<WorldEvent>();
        var agent = world.Agent(who);
        if (agent.Doing is not { Held: true } held) return events;
        Stop(world, agent, held, events);
        agent.Doing = null;
        int filed = 0;
        Journal.File(world, events, ref filed);
        return events;
    }

    /// The work under way for this person, held between steps, or null: what the forage screen reads its finds from.
    public static WorkSession? WorkUnderWay(World world, AgentId who) => world.Agent(who).Doing is { Held: true, Work: { } w } ? w : null;

    /// The close of every minute the world lives: the person stepping looks about if awake, or if asleep
    /// hears what happens where they lie, and the minute's events go into the tile journals. True when they saw a predator come into sight or nearer.
    static bool EndMinute(World world, Agent? person, Activity activity, List<WorldEvent> events, ref int filed)
    {
        bool nearer = false;
        if (person != null && world.Agents.ContainsKey(person.Id))
        {
            if (Looks(person, activity))
                nearer = person.Mind.FromInput ? Memories.Witness(world, person, events, ref filed) : Memories.Watch(world, person, events);
            else if (person.Mind.FromInput && IsAlive(person)) Memories.Hear(world, person, events, filed);
        }
        Journal.File(world, events, ref filed);
        return nearer;
    }

    /// A person looks while awake; an animal keeps watch lying up too, its attention by what it does.
    public static bool Looks(Agent agent, Activity? activity) => KeepsWatchLyingUp(agent.Species) || Awake(agent, activity);

    /// A wild animal lies up with an eye open; a person asleep sees nothing.
    public static bool KeepsWatchLyingUp(Species species) => SpeciesTable.Of(species).IsAnimal;

    /// The full survival model runs on a human body; any other lives by Fauna.Tick.
    public static bool LivesTheFullBody(Species species) => SpeciesTable.Of(species).Body == BodyKind.Human;

    static bool SleepsBy(Activity activity) => Activities.Of(activity).Holds is { Sleeping: true };

    /// Not sleeping, by its activity or its body: an agent is awake while any of its living is.
    static bool Awake(Agent agent, Activity? activity) =>
        (activity == null || Activities.Of(activity).Holds is not { Sleeping: true }) && agent.Members.Any(b => Body.IsAlive(b) && !Body.IsAsleep(b));

    /// The one test of who saw what happened, for the player's Witnessed event and every agent's opinion:
    /// on its tile and awake, as the minute closes.
    public static bool Witnesses(World world, Agent agent, WorldEvent e) =>
        e.Tile == agent.Tile && InTheWorld(world, agent) && Awake(agent, ActivityOf(agent));

    public static Activity? ActivityOf(Agent agent) => agent.Doing?.Activity ?? agent.Stepping;

    public static bool InTheWorld(World world, Agent agent) => IsAlive(agent) && !(agent.Id == AgentId.Player && Crossed(world));

    /// The long-action rule: a predator seen coming into sight or nearer stops anything but a fight round.
    public static readonly StopReason PredatorInSight = StopReason.Stopped("a predator in sight");
    /// A goal gone worse than when the mind chose.
    public static readonly StopReason WorsePriority = StopReason.Stopped("a worse priority");
    /// Its look turned up something it would set out for.
    public static readonly StopReason SomethingToGoFor = StopReason.Stopped("something to go for in sight");
    /// A fight took hold of the person this minute.
    public static readonly StopReason SetUpon = StopReason.Stopped("set upon");

    /// Ends what a person was doing, wherever they stood: what accrued is settled and a crossing under way is dropped.
    internal static void EndDoing(World world, Agent agent, List<WorldEvent> events)
    {
        if (agent.Doing is Doing d) Stop(world, agent, d, events);
        agent.Doing = null;
        agent.Crossing = null;
    }

    /// A step's outcome follows from how its activity stopped: done or finished is finished, the rest interrupted.
    static StepOutcome OutcomeOf(StopReason stop) => stop.Kind switch
    {
        StopKind.Done or StopKind.Finished => StepOutcome.Finished,
        StopKind.Stopped or StopKind.Died => StepOutcome.Interrupted,
    };

    /// Why a player who has crossed the pass can do nothing more.
    public const string RunOver = "the run is over: you crossed the pass";

    /// The player has stood on the far side: the run is won and over. From then on the
    /// player is out of the world: Step refuses them and Advance runs the valley without them, so
    /// nothing can walk them back or let them die after the win.
    static bool Crossed(World world) => Map.Outcome(world) == RunOutcome.Crossed;

    /// Lets the world's clock run with nobody acting for the player: NPCs and animals live these
    /// minutes on their own minds, and a living player lives them waiting where they stand. The world
    /// lives either way. A player in a fight waits it out round by round: the fight goes on around them. A fight
    /// whose player died outside a round ends here, before the minute. A player who has crossed the
    /// pass lives no more minutes here: the valley goes on without them.
    public static List<WorldEvent> Advance(World world, int minutes)
    {
        if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Advance needs at least one minute");
        var events = new List<WorldEvent>();
        int filed = 0;
        // Time the player spends on nothing ends any work held between the steps of an activity: it is not carried on later.
        if (world.Agents.TryGetValue(AgentId.Player, out var holder) && holder.Doing is { Held: true }) EndDoing(world, holder, events);
        for (int i = 0; i < minutes; i++)
        {
            world.Agents.TryGetValue(AgentId.Player, out var player);
            if (player != null && Crossed(world)) player = null;
            if (player != null && Combat.EncounterOf(world, player.Id) is Encounter fight)
            {
                if (!IsAlive(player)) Combat.Finish(world, fight, events);
                else
                {
                    Journal.File(world, events, ref filed);
                    var round = Step(world, new Fight(player.Id, CombatAction.Wait), 1); // files its own
                    events.AddRange(round.Events);
                    filed = events.Count;
                    if (round.MinutesElapsed != 1) throw new InvalidOperationException($"A waiting round was refused: {round.Reason}");
                    continue;
                }
            }
            world.Minute++;
            Scheduler.Minute(world, null, events);
            bool living = player != null && IsAlive(player);
            if (living) LiveBodies(world, player!, new Wait(player!.Id), events);
            EndMinute(world, living ? player : null, new Wait(AgentId.Player), events, ref filed);
        }
        Journal.File(world, events, ref filed);
        return events;
    }

    /// Whether a fight holds this agent: it has a member still in the field. A fled member is out.
    /// Asked of every animal every minute, nearly always with no fight on: loops, so that costs no object.
    public static bool Held(World world, AgentId id)
    {
        foreach (var fight in world.Encounters)
            foreach (var unit in fight.Units)
                if (unit.Agent == id && unit.InField) return true;
        return false;
    }

    public static bool IsAlive(Agent agent)
    {
        foreach (var b in agent.Members) if (Body.IsAlive(b)) return true;
        return false;
    }

    // ---- one activity, whoever does it: start, a minute lived, stop ----

    /// Checks and begins an activity at this instant; refusal or null. Instant parts happen here,
    /// before the first minute is lived.
    internal static Refusal? Start(World world, Activity activity, int minutes, List<WorldEvent> events, out Doing doing)
    {
        var agent = world.Agent(activity.Who);
        doing = null!;
        if (ActivityRefusal(world, activity) is { } refused) return refused;
        var def = Activities.Of(activity);
        var begun = def.Begins(world, activity, events);
        if (!def.Crosses) agent.Crossing = null; // turned back: it never left its tile
        doing = new Doing { Plain = begun.Work == null ? activity : null, Work = begun.Work, MinutesLeft = begun.Minutes ?? minutes, Acted = begun.Acted };
        return null;
    }

    /// Why this activity cannot start now, or null: the refusal Step would give, without a minute
    /// passing or anything changing.
    public static Refusal? Refusal(World world, Activity activity)
    {
        var agent = world.Agent(activity.Who);
        if (!IsAlive(agent)) return new("dead");
        if (agent.Id == AgentId.Player && Crossed(world)) return new(RunOver);
        if (!Activities.Of(activity).IsRound && Held(world, agent.Id)) return new(InAnEncounter);
        return ActivityRefusal(world, activity);
    }

    public const string InAnEncounter = "You are in a fight.";

    public const string Asleep = "You are asleep.";

    /// The owning system's refusal for this activity, after the one every activity shares: a
    /// person asleep does only what may be done asleep.
    static Refusal? ActivityRefusal(World world, Activity activity)
    {
        var def = Activities.Of(activity);
        if (!def.MayAsleep(activity) && world.Agent(activity.Who) is { Members: [var body] } && Body.IsAsleep(body)) return new(Asleep);
        return def.Refuses(world, activity);
    }

    /// One minute lived by the agent doing this, after world.Minute moved on. Returns why to stop:
    /// an interruption, or Done when the minutes given ran out.
    internal static StopReason? Live(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        var activity = d.Activity;
        StopReason? interrupt;
        if (!LivesTheFullBody(agent.Species))
        {
            // Animals live outside the human survival model: Fauna ticks their wounds and hunger.
            interrupt = LiveBodies(world, agent, activity, events);
            // Its last member fell in a fight whose aftermath has not taken the dead yet: nobody walks or eats.
            if (interrupt == null && !IsAlive(agent)) interrupt = StopReason.Died;
            if (interrupt == null) interrupt = d.Def.LivesMinute(world, agent, d, events);
        }
        else
        {
            int feltBefore = Deprivations.Felt(agent.Body);
            interrupt = LivePersonsMinute(world, agent, d, events, out bool droppedAsleep);
            TellDeprivations(world, agent, feltBefore, events);
            if (droppedAsleep) return interrupt;
        }
        interrupt ??= d.Acted;
        if (interrupt == null && --d.MinutesLeft <= 0) interrupt = StopReason.Done;
        return interrupt;
    }

    /// droppedAsleep: asleep where they stood, so none of the minute's work runs and the activity is not counted down.
    static StopReason? LivePersonsMinute(World world, Agent agent, Doing d, List<WorldEvent> events, out bool droppedAsleep)
    {
        droppedAsleep = false;
        var activity = d.Activity;
        var def = d.Def;
        var interrupt = LivePersonsBody(world, agent, activity, events);
        // Before any of the minute runs: a fight may have held a waking activity through the drop.
        if (interrupt is not { Kind: StopKind.Died } && !def.MayAsleep(activity) && !def.IsRound && Body.IsAsleep(agent.Body))
        {
            droppedAsleep = true;
            return Body.FellAsleep;
        }
        // A round's minute ends also when the minute killed you: the fight ends.
        if (def.IsRound || interrupt is not { Kind: StopKind.Died }) interrupt = def.LivesMinute(world, agent, d, events) ?? interrupt;
        return interrupt;
    }

    /// Across the whole minute, so a meal or a drink that meets a need is told the minute it does,
    /// or across the body's minute alone. Endings first, as effects are.
    static void TellDeprivations(World world, Agent agent, int feltBefore, List<WorldEvent> events)
    {
        if (!Body.IsAlive(agent.Body)) return;
        int felt = Deprivations.Felt(agent.Body);
        if (felt == feltBefore) return;
        foreach (var k in Deprivations.All)
            if (Deprivations.In(feltBefore, k) && !Deprivations.In(felt, k)) events.Add(new DeprivationEnded(world.Minute, agent.Id, agent.Tile, k));
        foreach (var k in Deprivations.All)
            if (!Deprivations.In(feltBefore, k) && Deprivations.In(felt, k)) events.Add(new DeprivationStarted(world.Minute, agent.Id, agent.Tile, k));
    }

    /// The agent's bodies live this minute, and nothing else: hunger, cold, wounds. Every body lives
    /// every minute exactly once, through here or a headless fight's rounds.
    /// A fight holds its fighters' activities, never their bodies.
    internal static StopReason? LiveBodies(World world, Agent agent, Activity activity, List<WorldEvent> events)
    {
        agent.Mind.Fear = Math.Max(0, agent.Mind.Fear - Fauna.FearDecayPerMinute);
        if (!LivesTheFullBody(agent.Species)) return Fauna.Tick(world, agent, events, activity) ?? Company.Live(world, agent, SleepsBy(activity), events);
        int feltBefore = Deprivations.Felt(agent.Body);
        var interrupt = LivePersonsBody(world, agent, activity, events);
        TellDeprivations(world, agent, feltBefore, events);
        return interrupt;
    }

    static StopReason? LivePersonsBody(World world, Agent agent, Activity activity, List<WorldEvent> events)
    {
        var body = agent.Body;
        var interrupt = Body.Tick(world, agent, Surroundings(world, agent, activity), events);
        if (Body.IsAlive(body)) interrupt ??= Company.Live(world, agent, SleepsBy(activity) && !Body.IsAsleep(body), events);
        body.WoundsLivedThroughMinute = Math.Max(body.WoundsLivedThroughMinute, world.Minute);
        if (agent.Mind.TargetFatKg > 0 && Body.IsAlive(body)) Npc.AdaptTargetFat(agent.Mind, body);
        return interrupt;
    }

    internal static void Stop(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        d.Def.Ends(world, agent, d, events);
    }

    /// The metabolic factor an activity holds the body at.
    internal static double ActivityFactor(World world, TileId tile, Activity activity) => HoldOf(world, tile, activity).ActivityFactor;

    static Hold HoldOf(World world, TileId tile, Activity activity) => Activities.Of(activity).HoldAt(world, tile, activity);

    /// The radiant heat the activity takes from fires: the pit's by how close it keeps you, plus the
    /// heat a shelter holds, which rides with it so the body withholds it as you warm to a sweat.
    static double FireBonusF(Fire.Warmth warmth, Hold hold) => warmth.PitHeatF * hold.FireProximityFactor + warmth.ShelterHeatF;

    static double BeddingF(BeddingProps? bedding, Hold hold) => hold.Sleeping ? bedding?.WarmthBonusF ?? 0 : 0;

    /// A body asleep where it dropped lives the minute as sleep, whatever it was doing.
    static Activity AsLived(Agent agent, Activity activity) => Body.IsAsleep(agent.Body) ? new Sleep(agent.Id) : activity;

    /// What the world and this activity do to the agent's body this minute.
    internal static SurvivalContext Surroundings(World world, Agent agent, Activity activity)
    {
        activity = AsLived(agent, activity);
        var tile = ExposedTile(world, agent, activity);
        var hold = HoldOf(world, tile, activity);
        var cover = Shelters.CoverNow(world, tile, hold.Stationary);
        var bedding = Shelters.BeddingOn(world, tile);
        var exposure = Exposure.At(world, tile, Cover.In(cover, agent.Id), Effects.Severity(agent.Body, EffectKind.Wet));
        var warmth = exposure.Warmth;
        return new SurvivalContext
        {
            AirTempF = exposure.AirF + BeddingF(bedding, hold),
            WindLevel = exposure.WindLevel,
            FireDryingWindLevel = exposure.FireDryingWindLevel,
            Precipitation = exposure.Precipitation,
            PrecipitationPct = exposure.PrecipitationPct,
            OverheadCoverLevel = exposure.OverheadCoverLevel,
            // The shelter's held fire heat rides with the radiant heat, so it is withheld as you warm to a sweat; in the
            // air, it would sweat a sheltered sleeper by a big fire dry.
            FireBonusF = FireBonusF(warmth, hold),
            TorchHeatF = warmth.TorchHeatF,
            ClothingClo = agent.Body.ClothingClo,
            HandsClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Hands),
            FeetClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Feet),
            ClothingWeightKg = agent.Body.ClothingWeightKg,
            ActivityFactor = hold.ActivityFactor,
            IsSleeping = hold.Sleeping,
            IsRestingByFire = hold.Resting && Fire.PitAt(world, tile) is FireId pit && Fire.IsActive(world.Fires[pit]),
            GroundWettingPctPerMinute = exposure.GroundWettingPctPerMinute,
            // Bedding keeps the ground off only while slept on, as its warmth warms only a sleeper.
            GroundProtectionLevel = hold.Sleeping ? Shelters.GroundProtectionLevel(bedding) : 0,
            BeddingQualityPct = bedding?.QualityPct ?? SurvivalContext.NoBeddingQualityPct,
        };
    }

    /// The tile whose ground, air and shelter the body lives this minute in: the tile it stands on, but for a crossing
    /// being walked past its exit share, the tile it is walking into. The agent stays on the tile left until it
    /// arrives; one stopped mid-crossing, or asleep or set upon there, lives on that tile.
    internal static TileId ExposedTile(World world, Agent agent, Activity activity) =>
        Activities.Of(activity).Crosses && agent.Crossing is { } c && c.From == agent.Tile
            && Traversal.CoveredPct(c) >= Trip.ExitShare(world, agent, c.From, Map.Step(c.From, c.Dir))
            ? Map.Step(c.From, c.Dir) : agent.Tile;

    /// What the person feels doing this here, now: the air their body lives by this minute, as still air,
    /// split into its shares. The wind's share is this body's: its clothes and skin, not an index. Each
    /// is an exact difference: shares that change nothing are left out and the rest add up to FeltF.
    /// Reads only: the shelter is looked at, not caught up. Fires around the person must be caught up,
    /// as they are after any step.
    public static Feeling Feels(World world, AgentId who, Activity activity)
    {
        var agent = world.Agent(who);
        activity = AsLived(agent, activity);
        var hold = HoldOf(world, agent.Tile, activity);
        var cover = Shelters.CoverNow(world, agent.Tile, hold.Stationary);
        // No body on the ground: how wet the ground makes you is not felt air, and reading it would catch up
        // and store the tile's ground.
        var e = Exposure.At(world, agent.Tile, Cover.In(cover, who));
        double openBeforeFireF = e.SurfaceAirF + e.SunF + e.FallingF;
        var all = new (string Factor, double DeltaF)[]
        {
            ("Air", e.Sky.TemperatureF),
            ("Place", e.PlaceF),
            ("Wind", Body.WindFeltF(agent.Body, Forecast(world, agent, hold, agent.Tile))),
            ("Sun", e.SunF),
            (FallingName(e.Sky), e.FallingF),
            ("Shelter", e.AirBeforeFireF - openBeforeFireF),
            ("Fire", e.Warmth.AirHeatF + Body.FireBonusTakenF(agent.Body, FireBonusF(e.Warmth, hold))),
            ("Torch", e.Warmth.TorchHeatF),
            ("Bedding", BeddingF(Shelters.BeddingOn(world, agent.Tile), hold)),
        };
        double felt = all.Sum(t => t.DeltaF);
        return new Feeling(felt, [.. all.Where((t, i) => i == 0 || t.DeltaF != 0)], e);
    }

    /// What falls, by its phase; a damp sky that is neither rain nor snow by the air.
    static string FallingName(WeatherSample sky) => sky.Precipitation switch
    {
        Precipitation.Rain => "Rain",
        Precipitation.Snow or Precipitation.Blizzard => "Snow",
        _ => sky.TemperatureC > Weather.RainAboveC ? "Rain" : "Snow",
    };

    /// A forecast: the core after living these legs in turn, each held as an activity holds the body on
    /// a tile for some minutes, if the sky, the fires and how wet the person is stay as they are now. Reads only, as Feels
    /// does; the ground's wetting is left out, since reading it would observe the ground.
    public static double CoreAfterF(World world, AgentId who, IEnumerable<(Hold Hold, TileId Tile, int Minutes)> legs)
    {
        var agent = world.Agent(who);
        var body = agent.Body;
        double startCoreF = body.CoreTempF, startBufferPct = body.ClothingHeatBufferPct;
        try
        {
            foreach (var (hold, tile, minutes) in legs)
            {
                if (minutes <= 0) continue;
                var d = Body.ProcessTemperature(body, Forecast(world, agent, hold, tile), minutes);
                body.CoreTempF += d.CoreTempDeltaF;
                body.ClothingHeatBufferPct += d.ClothingHeatBufferDeltaPct;
            }
            return body.CoreTempF;
        }
        finally
        {
            body.CoreTempF = startCoreF;
            body.ClothingHeatBufferPct = startBufferPct;
        }
    }

    /// Surroundings for a forecast on any tile: the shelter looked at, not caught up, and no body on the ground.
    static SurvivalContext Forecast(World world, Agent agent, Hold hold, TileId tile)
    {
        var cover = Shelters.CoverNow(world, tile, hold.Stationary);
        var bedding = Shelters.BeddingOn(world, tile);
        var e = Exposure.At(world, tile, Cover.In(cover, agent.Id));
        return new SurvivalContext
        {
            AirTempF = e.AirF + BeddingF(bedding, hold),
            WindLevel = e.WindLevel,
            FireDryingWindLevel = e.FireDryingWindLevel,
            Precipitation = e.Precipitation,
            PrecipitationPct = e.PrecipitationPct,
            OverheadCoverLevel = e.OverheadCoverLevel,
            FireBonusF = FireBonusF(e.Warmth, hold),
            TorchHeatF = e.Warmth.TorchHeatF,
            ClothingClo = agent.Body.ClothingClo,
            HandsClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Hands),
            FeetClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Feet),
            ClothingWeightKg = agent.Body.ClothingWeightKg,
            ActivityFactor = hold.ActivityFactor,
            IsSleeping = hold.Sleeping,
        };
    }
}

/// The air a person feels, and what makes it. Terms: "Air" first, then each term that
/// moves it; they add up to FeltF.
public sealed record Feeling(double FeltF, IReadOnlyList<(string Factor, double DeltaF)> Terms, Exposure Exposure);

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
