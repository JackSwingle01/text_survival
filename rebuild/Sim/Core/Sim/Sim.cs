using System.Text.Json.Serialization;

namespace Survival;

/// How a step ended. Refused: no time passed.
public enum StepOutcome { Finished, Refused, Interrupted }

/// What one Sim.Step did. Reason is null only for a step that finished by running the minutes it was given.
public sealed record StepResult(List<WorldEvent> Events, int MinutesElapsed, StepOutcome Outcome, string? Reason, WorkSession? Work = null, StopReason? Stop = null);

/// An NPC's mind passed over a goal at Need or Critical, and why. Not filed in tile journals, so never saved.
public sealed record NeedDropped(long Minute, AgentId Who, TileId Tile,
    Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority, string Reason) : WorldEvent(Minute, Tile);

/// An NPC's pursuit of a goal at Need or Critical gave no step and no reason: a hole in the mind. Not filed, so never saved.
public sealed record NeedStuck(long Minute, AgentId Who, TileId Tile,
    Goal Goal,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Priority>))] Priority Priority, Plan? Plan) : WorldEvent(Minute, Tile);

public sealed record GoalMet(long Minute, AgentId Who, TileId Tile, Goal Goal) : WorldEvent(Minute, Tile);

public static class Sim
{
    /// A refused activity returns at once. Every minute it lives, every other agent lives too, so the world moves
    /// with the clock however the caller chunks its steps.
    /// more: the caller will step this activity again, so work is held, not ended: one search and one tally however it is cut.
    public static StepResult Step(World world, Activity activity, int minutes, bool more = false)
    {
        if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Step needs at least one minute");
        var agent = world.Agent(activity.Who);
        if (!IsAlive(agent)) throw new InvalidOperationException($"{agent.Id} is dead and cannot act");
        var events = new List<WorldEvent>();
        int filed = 0;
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
        if (agent.Doing is { Held: true } held && held.Activity == activity && ActivityRefusal(world, activity) == null)
        {
            (doing, held.Held, held.MinutesLeft, agent.Doing) = (held, false, minutes, null);
        }
        else
        {
            if (agent.Doing != null)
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
                    Stop(world, agent, doing, events);
                    return Stopped(elapsed, interrupt);
                }
            }
            throw new InvalidOperationException("An activity outlived the minutes it was given");
        }
        finally { agent.Stepping = null; }
    }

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

    public static WorkSession? WorkUnderWay(World world, AgentId who) => world.Agent(who).Doing is { Held: true, Work: { } w } ? w : null;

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

    public static bool Looks(Agent agent, Activity? activity) => KeepsWatchLyingUp(agent.Species) || Awake(agent, activity);

    public static bool KeepsWatchLyingUp(Species species) => SpeciesTable.Of(species).IsAnimal;

    public static bool LivesTheFullBody(Species species) => SpeciesTable.Of(species).Body == BodyKind.Human;

    static bool Awake(Agent agent, Activity? activity) =>
        (activity == null || Activities.Of(activity).Holds is not { Sleeping: true }) && agent.Members.Any(b => Body.IsAlive(b) && !Body.IsAsleep(b));

    public static bool Witnesses(World world, Agent agent, WorldEvent e) =>
        e.Tile == agent.Tile && InTheWorld(world, agent) && Awake(agent, ActivityOf(agent));

    public static Activity? ActivityOf(Agent agent) => agent.Doing?.Activity ?? agent.Stepping;

    public static bool InTheWorld(World world, Agent agent) => IsAlive(agent) && !(agent.Id == AgentId.Player && Crossed(world));

    public static readonly StopReason PredatorInSight = StopReason.Stopped("a predator in sight");
    public static readonly StopReason WorsePriority = StopReason.Stopped("a worse priority");
    public static readonly StopReason SomethingToGoFor = StopReason.Stopped("something to go for in sight");
    public static readonly StopReason FireBurnedDown = StopReason.Stopped("the fire burned down to embers");
    public static readonly StopReason SetUpon = StopReason.Stopped("set upon");

    internal static void EndDoing(World world, Agent agent, List<WorldEvent> events)
    {
        if (agent.Doing is Doing d) Stop(world, agent, d, events);
        agent.Doing = null;
        agent.Crossing = null;
    }

    static StepOutcome OutcomeOf(StopReason stop) => stop.Kind switch
    {
        StopKind.Done or StopKind.Finished => StepOutcome.Finished,
        StopKind.Stopped or StopKind.Died => StepOutcome.Interrupted,
    };

    public const string RunOver = "the run is over: you crossed the pass";

    /// The player is out of the world once they stand on the far side: Step refuses them and Advance runs the valley
    /// without them, so nothing can walk them back or let them die after the win.
    static bool Crossed(World world) => Map.Outcome(world) == RunOutcome.Crossed;

    /// Runs the world's clock with nobody acting for the player. A player in a fight waits it out round by round.
    public static List<WorldEvent> Advance(World world, int minutes)
    {
        if (minutes <= 0) throw new ArgumentOutOfRangeException(nameof(minutes), minutes, "Advance needs at least one minute");
        var events = new List<WorldEvent>();
        int filed = 0;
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

    static Refusal? ActivityRefusal(World world, Activity activity)
    {
        var def = Activities.Of(activity);
        if (!def.MayAsleep(activity) && world.Agent(activity.Who) is { Members: [var body] } && Body.IsAsleep(body)) return new(Asleep);
        return def.Refuses(world, activity);
    }

    internal static StopReason? Live(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        var activity = d.Activity;
        StopReason? interrupt;
        if (d.LivedAhead > 0 && Fauna.IsCalm(agent))
        {
            d.LivedAhead--;
            interrupt = null;
        }
        else if (!LivesTheFullBody(agent.Species))
        {
            int stride = Fauna.Stride(world, agent, d);
            d.LivedAhead = stride - 1;
            interrupt = LiveBodies(world, agent, activity, events, stride);
            // Its last member fell in a fight whose aftermath has not taken the dead yet: nobody walks or eats.
            if (interrupt == null && !IsAlive(agent)) interrupt = StopReason.Died;
            if (interrupt == null) interrupt = d.Def.LivesMinute(world, agent, d, events);
            // Last, since its needs, company and bite each live only what no stride has.
            if (stride > 1 && IsAlive(agent)) agent.Body.StrideLivedThroughMinute = world.Minute + stride - 1;
        }
        else
        {
            int feltBefore = Deprivations.Felt(agent.Body);
            interrupt = LivePersonsMinute(world, agent, d, events, out bool droppedAsleep);
            TellDeprivations(world, agent, feltBefore, events);
            if (droppedAsleep) return interrupt;
        }
        interrupt ??= d.Acted;
        d.Lived++;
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
        if (interrupt is not { Kind: StopKind.Died } && !def.MayAsleep(activity) && !def.IsRound && Body.IsAsleep(agent.Body))
        {
            droppedAsleep = true;
            return Body.FellAsleep;
        }
        if (def.IsRound || interrupt is not { Kind: StopKind.Died }) interrupt = def.LivesMinute(world, agent, d, events) ?? interrupt;
        return interrupt;
    }

    /// Across the whole minute, so a meal or a drink that meets a need is told the minute it does.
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

    internal static StopReason? LiveBodies(World world, Agent agent, Activity activity, List<WorldEvent> events, int minutes = 1)
    {
        agent.Mind.Fear = Math.Max(0, agent.Mind.Fear - Fauna.FearDecayPerMinute);
        if (!LivesTheFullBody(agent.Species))
        {
            var stopped = Fauna.Tick(world, agent, events, activity, minutes);
            if (agent.Members is [var body]) Company.Live(world, agent, Fauna.Unstridden(world, body, minutes));
            return stopped;
        }
        int feltBefore = Deprivations.Felt(agent.Body);
        var interrupt = LivePersonsBody(world, agent, activity, events);
        TellDeprivations(world, agent, feltBefore, events);
        return interrupt;
    }

    static StopReason? LivePersonsBody(World world, Agent agent, Activity activity, List<WorldEvent> events)
    {
        var body = agent.Body;
        var interrupt = Body.Tick(world, agent, Surroundings(world, agent, activity), events);
        Company.Live(world, agent);
        body.WoundsLivedThroughMinute = Math.Max(body.WoundsLivedThroughMinute, world.Minute);
        if (agent.Mind.TargetFatKg > 0 && Body.IsAlive(body)) Npc.AdaptTargetFat(agent.Mind, body);
        return interrupt;
    }

    internal static void Stop(World world, Agent agent, Doing d, List<WorldEvent> events)
    {
        d.Def.Ends(world, agent, d, events);
    }

    internal static double ActivityFactor(World world, TileId tile, Activity activity) => HoldOf(world, tile, activity).ActivityFactor;

    static Hold HoldOf(World world, TileId tile, Activity activity) => Activities.Of(activity).HoldAt(world, tile, activity);

    internal static double FireProximityFactor(World world, Agent agent) =>
        ActivityOf(agent) is { } doing ? HoldOf(world, agent.Tile, AsLived(agent, doing)).FireProximityFactor : 0;

    /// A shelter's heat rides with the fire's radiant heat, so the body withholds it as you warm to a sweat.
    static double FireBonusF(Fire.Warmth warmth, Hold hold) => warmth.PitHeatF * hold.FireProximityFactor + warmth.ShelterHeatF;

    static double HandsClo(Agent agent, Hold hold) =>
        Items.SlotClo(agent.Body.Worn, EquipSlot.Hands) + (hold.HandsTucked ? Items.SlotClo(agent.Body.Worn, EquipSlot.Chest) : 0);

    static double BeddingF(BeddingProps? bedding, Hold hold) => hold.Sleeping ? bedding?.WarmthBonusF ?? 0 : 0;

    static Activity AsLived(Agent agent, Activity activity) => Body.IsAsleep(agent.Body) ? new Sleep(agent.Id) : activity;

    internal static SurvivalContext Surroundings(World world, Agent agent, Activity activity)
    {
        activity = AsLived(agent, activity);
        var tile = Traversal.TileLivedIn(world, agent, activity);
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
            AirDryingFactor = exposure.AirDryingFactor,
            FireAirHeatF = exposure.Warmth.AirHeatF,
            Precipitation = exposure.Precipitation,
            PrecipitationPct = exposure.PrecipitationPct,
            OverheadCoverLevel = exposure.OverheadCoverLevel,
            // The shelter's held fire heat rides with the radiant heat, so it is withheld as you warm to a sweat; in the
            // air, it would sweat a sheltered sleeper by a big fire dry.
            FireBonusF = FireBonusF(warmth, hold),
            TorchHeatF = warmth.TorchHeatF,
            ClothingClo = agent.Body.ClothingClo,
            HandsClo = HandsClo(agent, hold),
            FeetClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Feet),
            ClothingWeightKg = agent.Body.ClothingWeightKg,
            ActivityFactor = hold.ActivityFactor,
            IsSleeping = hold.Sleeping,
            IsRestingByFire = hold.Resting && Fire.PitAt(world, tile) is FireId pit && Fire.IsActive(world.Fires[pit]),
            GroundWettingPctPerMinute = exposure.GroundWettingPctPerMinute,
            GroundProtectionLevel = hold.Sleeping ? Shelters.GroundProtectionLevel(bedding) : 0,
            BeddingQualityPct = bedding?.QualityPct ?? SurvivalContext.NoBeddingQualityPct,
        };
    }

    /// Reads only: the shelter is looked at, not caught up.
    public static Feeling Feels(World world, AgentId who, Activity activity)
    {
        var agent = world.Agent(who);
        activity = AsLived(agent, activity);
        var hold = HoldOf(world, agent.Tile, activity);
        var cover = Shelters.CoverNow(world, agent.Tile, hold.Stationary);
        // No body on the ground: reading its wetness would catch up and store the tile's ground.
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

    static string FallingName(WeatherSample sky) => sky.Precipitation switch
    {
        Precipitation.Rain => "Rain",
        Precipitation.Snow or Precipitation.Blizzard => "Snow",
        _ => sky.TemperatureC > Weather.RainAboveC ? "Rain" : "Snow",
    };

    /// Often enough to follow the day's air into the night.
    const int ForecastStepMinutes = 60;

    /// Reads only, as Feels does; the ground's wetting is left out, since reading it would observe the ground.
    public static double CoreAfterF(World world, AgentId who, IEnumerable<(Hold Hold, TileId Tile, int Minutes)> legs)
    {
        var agent = world.Agent(who);
        var body = agent.Body;
        long minute = world.Minute;
        double startCoreF = body.CoreTempF, startBufferPct = body.ClothingHeatBufferPct;
        try
        {
            foreach (var (hold, tile, minutes) in legs)
            {
                for (int left = minutes; left > 0; left -= ForecastStepMinutes)
                {
                    int step = Math.Min(left, ForecastStepMinutes);
                    var d = Body.ProcessTemperature(body, Forecast(world, agent, hold, tile, Weather.Ahead(world, minute + step / 2)), step);
                    body.CoreTempF += d.CoreTempDeltaF;
                    body.ClothingHeatBufferPct += d.ClothingHeatBufferDeltaPct;
                    minute += step;
                }
            }
            return body.CoreTempF;
        }
        finally
        {
            body.CoreTempF = startCoreF;
            body.ClothingHeatBufferPct = startBufferPct;
        }
    }

    static SurvivalContext Forecast(World world, Agent agent, Hold hold, TileId tile, WeatherSample? ahead = null)
    {
        var cover = Shelters.CoverNow(world, tile, hold.Stationary);
        var bedding = Shelters.BeddingOn(world, tile);
        var e = Exposure.At(world, tile, Cover.In(cover, agent.Id), forecastSky: ahead);
        return new SurvivalContext
        {
            AirTempF = e.AirF + BeddingF(bedding, hold),
            WindLevel = e.WindLevel,
            FireDryingWindLevel = e.FireDryingWindLevel,
            AirDryingFactor = e.AirDryingFactor,
            FireAirHeatF = e.Warmth.AirHeatF,
            Precipitation = e.Precipitation,
            PrecipitationPct = e.PrecipitationPct,
            OverheadCoverLevel = e.OverheadCoverLevel,
            FireBonusF = FireBonusF(e.Warmth, hold),
            TorchHeatF = e.Warmth.TorchHeatF,
            ClothingClo = agent.Body.ClothingClo,
            HandsClo = HandsClo(agent, hold),
            FeetClo = Items.SlotClo(agent.Body.Worn, EquipSlot.Feet),
            ClothingWeightKg = agent.Body.ClothingWeightKg,
            ActivityFactor = hold.ActivityFactor,
            IsSleeping = hold.Sleeping,
        };
    }
}

/// The air a person feels, and what makes it: "Air" first, then each term that moves it; they add up to FeltF.
public sealed record Feeling(double FeltF, IReadOnlyList<(string Factor, double DeltaF)> Terms, Exposure Exposure);
