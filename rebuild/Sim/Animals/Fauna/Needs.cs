namespace Survival;

/// What a Sensed is of: a threat (Who), a carcass (Carcass), a herd of quarry (Quarry, Count), a pile, or a cache (Cache).
public enum SensedKind { Threat, Carcass, Quarry, Pile, Cache }

/// A threat or quarry, kept KeepSightingMinutes; a carcass, a pile or a cache, until seen bare or gone. Its Kind says which field it fills.
public sealed record Sensed(
    [property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<SensedKind>))]
    SensedKind Kind, TileId Tile, long Minute,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AgentId? Who = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? Carcass = null,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<Species>))]
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Species? Quarry = null, int Count = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CacheId? Cache = null);

/// Water, rest and food on the shared planner: the top stat at Need or above gets a plan.
public static partial class Fauna
{
    const int SenseEveryMinutes = 5, KeepSightingMinutes = 180;
    /// Asleep away from its den, a denning animal sleeps lighter (D).
    const double OpenSleepFactor = 0.75;
    /// Off its hours it lies down from this share of a waking day owed.
    const double OffHoursRestWakingDayPct = 0.2;

    // Sightings are read by loops here and below: these run per tile or per minute, where a lambda costs an object each.
    /// since: only threats sensed from this minute count; sensed false leaves them out. flights: where it ran from (StartFleeing) lately.
    sealed class AnimalView(World world, AnimalMind mind, long since = long.MinValue, bool sensed = true, bool flights = false) : WorldView
    {
        IReadOnlyList<TileId>? threats;
        protected override int ThreatReachTiles => 1;
        protected override IReadOnlyList<TileId> Threats => threats ??= Sensed();
        IReadOnlyList<TileId> Sensed()
        {
            List<TileId>? tiles = null;
            if (mind.Sightings is { } seen)
                for (int i = 0; i < seen.Count; i++)
                    if (seen[i].Kind == SensedKind.Threat && (seen[i].Who == null ? flights && world.Minute - seen[i].Minute <= JustRanMinutes : sensed && seen[i].Minute >= since))
                        (tiles ??= []).Add(seen[i].Tile);
            return tiles ?? (IReadOnlyList<TileId>)[];
        }
        public override bool OpenWater(TileId tile) => Work.HasUnfrozenWater(world, tile);
        public override GroundSeen Ground(TileId tile)
        {
            var surface = Survival.Ground.Underfoot(world, tile);
            return new GroundSeen(surface.SnowDepthM, surface.DrinkableWaterM);
        }
    }

    /// A forecast: what an animal drinks a minute where it stands (Work.WaterAt, from what it knows).
    public static Source? WaterHere(World world, Agent animal) => Work.WaterAt(new AnimalView(world, MindOf(animal)), animal.Tile, animal.Body);

    /// A forecast: the debt a minute's sleep here repays, at the debt as it stands.
    public static double RestPerMinute(Agent animal, TileId tile) =>
        SleepDebt.RepayPerMinute(SpeciesTable.Of(animal.Species), animal.Body.SleepDebtMinutes) * SleepFactor(animal, tile);

    static double SleepFactor(Agent animal, TileId tile) => MindOf(animal).Den is TileId den && den != tile ? OpenSleepFactor : 1;

    /// Outside its active hours it would rather rest: from OffHoursRestWakingDayPct of a waking day's debt, until repaid. Its only
    /// Want: a grazer wants to eat above StartsEatingHunger, held to StopsEatingHunger while it eats; a meat-eater eats when it must (Need).
    static StatPriorities Due(World world, Agent animal, AnimalMind mind)
    {
        var body = animal.Body;
        var water = Priorities.WaterPriority(body.HydrationPct, mind.Plan?.Stat == Stat.Water, lightLeftHours: 0);
        bool resting = mind.Plan?.Stat == Stat.Rest, eating = mind.Plan?.Stat == Stat.Food, seeingTo = mind.Plan is { Stat: Stat.Food, Priority: >= Priority.Need };
        var row = SpeciesTable.Of(animal.Species);
        var rest = Priorities.RestPriority(row, body.SleepDebtMinutes, resting);
        if (!ActiveNow(world, animal.Species) && body.SleepDebtMinutes > (resting ? 0 : OffHoursRestWakingDayPct * SleepDebt.WakingDayMinutes(row))
            && rest < Priority.Need) rest = Priority.Need;
        var food = Priorities.AnimalFoodPriority(body, animal.Species, seeingTo);
        if (food == Priority.Want && (Grazes(animal.Species).Count == 0 || Hunger(animal) <= (eating ? StopsEatingHunger : StartsEatingHunger))) food = Priority.None;
        return new StatPriorities(Priority.None, water == Priority.Want ? Priority.None : water, food, rest == Priority.Want ? Priority.None : rest);
    }

    /// The top stat due gets a plan (PlanFor) on the shared runner; its own interrupts are read on arrival and on its sensing clock.
    static (Activity, int)? Needs(World world, Agent animal, AnimalMind mind, PlanRunner runner, StatPriorities now, Sensing sensing)
    {
        if (Priorities.Top(now, Priority.Want) is not var (stat, priority))
        {
            if (mind.Plan != null) runner.ClearPlan();
            return null;
        }
        var target = mind.Plan != null ? Company.Destination(animal) ?? (mind.Steps is [var h, ..] ? h.At : null) : null;
        // A raven, fox or hyena at a kill a predator holds waits or keeps off unless starving; one passing on to food elsewhere walks on.
        if (stat == Stat.Food && priority < Priority.Critical && HeldKill(world, animal) && (target is not TileId goal || goal == animal.Tile))
            return KeepOff(world, animal, mind, runner);
        if (stat == Stat.Food && WouldComeForSomeone(world, animal)) return null;
        runner.Retier(now);
        TileId? only = null;
        if (mind.Plan is { } plan)
        {
            if (runner.OnTheWay(plan.Priority < Priority.Critical && now.Worst == Priority.Critical) is { } walk) return Act(walk);
            var ends = runner.Interrupt(now, _ => true);
            if (ends == null && runner.FollowSteps() is { } doing) return Act(doing);
            // News of its own (kin leaving, food sensed) remakes the plan for the same goal; the runner's own rules end it.
            if (ends is { Fires: not null }) (stat, priority) = (plan.Stat, plan.Priority);
            // Kin setting out: following them is weighed against staying, not a search of everywhere.
            if (ends != null && LeavingFar(world, animal) is { } lead) only = Company.Headed(lead);
            if (ends == null && mind.Plan != null && mind.Steps.Count > 0) return null;
            runner.ClearPlan();
        }
        if (!sensing.Sensed) Sense(world, animal, mind);
        if (stat == Stat.Food) Disperse(world, animal, mind);
        var pick = PlanFor(world, animal, mind, runner, stat, priority, only);
        var steps = StepsFor(animal, pick);
        if (steps[0].Verb == StepVerb.Eat)
            steps[0] = steps[0] with { Index = (int)BestFoodAt(world, animal, mind, steps[0].At, failed: k => runner.Failed(StepVerb.Eat, steps[0].At, (int)k)).Kind };
        double work = steps[0].WorkMinutes;
        mind.Plan = new Plan(stat, priority, world.Minute, PlanRunner.TimeLimit(pick.Minutes + work));
        var first = runner.Commit(steps, pick.Route, pick.Minutes);
        if (steps[0].Verb == StepVerb.Wait && Flight(world, animal, mind, runner, now) is { } run) return Act(run);
        return first is { } go ? Act(go) : null;
    }

    static InvalidOperationException NoPlanFor(Stat stat) => new($"An animal makes no plan for {stat}");

    readonly record struct Sensing(bool Sensed, bool FoodSeen);

    /// With something due: with no plan, on arrival, and on its sensing clock; with nothing due, a pack on its clock (rivals).
    static Sensing SenseNow(World world, Agent animal, AnimalMind mind, StatPriorities now)
    {
        bool arrived = mind.Choice is Travel && mind.Steps is [var head, ..] && head.At == animal.Tile;
        bool clock = world.Minute % SenseEveryMinutes == 0;
        bool sense = Priorities.Top(now, Priority.Want) != null ? mind.Plan == null || arrived || clock : ShunsStrangers(animal.Species) && clock;
        return sense ? new Sensing(true, Sense(world, animal, mind)) : default;
    }

    static (Activity, int) Act(Move move) => (move.Activity, move.Minutes);
    static Move AsMove((Activity Activity, int Minutes) act) => new(act.Activity, act.Minutes, act.Minutes);

    const int WaitStepMinutes = 45;

    static double Amount(Agent animal, Stat stat) => stat switch
    {
        Stat.Water => (Priorities.WaterAgainPct - animal.Body.HydrationPct) * Body.MaxHydrationMlOf(animal.Body),
        Stat.Food => RoomKcal(animal, animal.Body),
        Stat.Rest => animal.Body.SleepDebtMinutes,
        Stat.Warmth or Stat.Dirty or Stat.Health => throw NoPlanFor(stat),
    };

    /// The pick as steps: its source's verb there for the minutes it takes to fill (a forecast), a walk where it pays nothing
    /// there (a roam, a join), or a wait where nothing pays.
    static List<PlanStep> StepsFor(Agent animal, Pick pick)
    {
        if (pick.At is not TileId at) return [new PlanStep(StepVerb.Wait, animal.Tile, WorkMinutes: WaitStepMinutes)];
        if (pick.PerMinute <= 0) return [new PlanStep(StepVerb.Go, at)];
        double amount = Amount(animal, pick.Stat);
        var verb = pick.Stat switch
        {
            Stat.Water => StepVerb.Drink,
            Stat.Food => StepVerb.Eat,
            Stat.Rest => StepVerb.Rest,
            Stat.Warmth or Stat.Dirty or Stat.Health => throw NoPlanFor(pick.Stat),
        };
        return [new PlanStep(verb, at, WorkMinutes: (int)Math.Min(int.MaxValue / 4, Math.Max(1, amount) / pick.PerMinute), PerMinute: pick.PerMinute)];
    }

    /// Eat, drink or rest until the plan's goal is met, the source gone (marked unless it is quarry) or thinned past its forecast.
    sealed class Stepper(World world, Agent animal, AnimalMind mind) : IStepper
    {
        public Sensing Sensing { get; set; }

        static readonly Interruption[] Own =
        [
            new("its kin are leaving", s => ((Stepper)s).KinLeaving(), OnTheWay: true),
            new("food sensed", s => ((Stepper)s).Head(Stat.Food) is { PerMinute: <= 0 } && ((Stepper)s).Sensing.FoodSeen, OnTheWay: true),
            new("better food sensed", s => ((Stepper)s).BetterFoodSensed(), OnTheWay: true),
            new("a packmate set out", s => ((Stepper)s).PackmateSetOut(), OnTheWay: true),
            new("a threat on the way", s => ((Stepper)s).ThreatOnItsWay(), OnTheWay: true),
        ];

        public IReadOnlyList<Interruption> Interrupts => Own;

        PlanStep? Head(Stat? stat = null) => Sensing.Sensed && mind.Steps is [var head, ..] && head.Verb is not (StepVerb.Flee or StepVerb.Follow)
            && (stat == null || mind.Plan?.Stat == stat) ? head : null;

        bool KinLeaving() => LeavingFar(world, animal) != null;

        bool BetterFoodSensed() => Head(Stat.Food) is { } head && (head.PerMinute < FeedKcalPerMinute && EatsMeat(animal.Species)
            && BetterSensed(world, animal, mind, head.PerMinute) || head is { Verb: StepVerb.Eat, Begun: true } && BetterGroundBeside(world, animal, mind));

        bool PackmateSetOut() => Head(Stat.Food) is { PerMinute: <= 0 } head && ShunsStrangers(animal.Species)
            && PackmatesTrip(world, animal) is TileId trip && trip != head.At;

        bool ThreatOnItsWay() => Head() is { } head && mind.Plan!.Priority < Priority.Critical && mind.Sightings != null
            && ThreatOnTheWay(new AnimalView(world, mind), mind.Route, head.At, animal.Tile);

        /// It crosses where its body may; onto a tile with people a predator would not enter, it waits there (HeldOff).
        public Move? Cross(Direction dir)
        {
            var to = Map.Step(animal.Tile, dir);
            if (!CanMove(animal) || Traversal.Blocked(world, animal, animal.Tile, to) != null) return null;
            if (!Fleeing(mind) && HeldOff(world, animal, to)) return new Move(new Wait(animal.Id), 1, 1);
            return new Move(new Travel(animal.Id, dir), UntilArrived, 0);
        }

        public bool IsSource(PlanStep step) => false;

        public StepWork Work(PlanStep step)
        {
            switch (step.Verb)
            {
                case StepVerb.Go: return StepWork.Done;
                case StepVerb.Rest: return StepWork.Do(AsMove(Rest(animal)));
                case StepVerb.Drink: return WaterHere(world, animal) == null ? StepWork.Failed(mark: true) : StepWork.Do(new Move(new Watering(animal.Id), 1, 1));
                case StepVerb.Wait:
                    if (mind.Plan?.Stat != Stat.Food || IsPrey(animal.Species)) return StepWork.Do(AsMove(mind.Plan?.Stat == Stat.Rest ? Rest(animal) : Wait(animal)));
                    // Nothing to eat nor roam to: a meat-eater waits for kin coming, else lives on its state while the other rules run.
                    return ShunsStrangers(animal.Species) && KinComing(world, animal) ? StepWork.Do(AsMove(Wait(animal))) : StepWork.HandBack;
                case StepVerb.Eat:
                    double rate = FoodAt(world, animal, mind, animal.Tile)?.PerMinute ?? 0;
                    if (rate <= 0) return StepWork.Failed(mark: Marks((FoodKind)step.Index));
                    if (!step.Begun) mind.Steps[0] = step = step with { Begun = true, PerMinute = rate };
                    // Grazed down or crowded, it weighs going on: leaving falls out of the choice (spec "Grazing").
                    if (rate * Planner.StayFactor < step.PerMinute) return StepWork.Failed(mark: false);
                    return StepWork.Do(AsMove(Eat(world, animal, mind)));
                default: throw new InvalidOperationException($"An animal has no {step.Verb} step");
            }
        }

            }

    /// At its source: the hunt if the quarry here pays best, else feeding if it fills it soonest (FillMinutes), else grazing or small game.
    static (Activity, int) Eat(World world, Agent animal, AnimalMind mind)
    {
        double graze = GrazeHere(world, animal)?.PerMinute ?? 0, meat = MeatAt(world, animal, mind, animal.Tile), small = SmallGameHere(world, animal);
        var store = StoreAt(world, animal, mind, animal.Tile);
        if (HuntAt(world, animal, mind, animal.Tile, Hunting(world, animal)) is var hunt && hunt > Math.Max(Math.Max(graze, small), Math.Max(meat, store?.KcalPerMinute ?? 0)))
            return QuarryHere(world, animal) is Agent prey && Refusal(world, new Hunt(animal.Id, prey.Id)) == null && !SideFoughtThisMinute(world, animal)
                ? (new Hunt(animal.Id, prey.Id), 1) : Wait(animal);
        double feed = Math.Min(FillMinutes(animal, meat), store is { } s ? FillMinutes(animal, s.KcalPerMinute, s.BreakInLeft) : double.PositiveInfinity);
        if (feed < FillMinutes(animal, Math.Max(graze, small))) return (new Feed(animal.Id), 1);
        if (small > graze) return (new HuntSmallGame(animal.Id), 1);
        return GrazeRefusal(world, animal) == null ? (new Graze(animal.Id), 1) : Wait(animal);
    }

    static bool EatsMeat(Species s) => Eats(s).Contains(Resource.RawMeat);

    /// A forecast: the meat of a catch it has room for, over the minutes to take one (SmallGame.HuntRate) and eat it.
    static double SmallGameHere(World world, Agent animal)
    {
        if (!EatsMeat(animal.Species) || Sim.Refusal(world, new HuntSmallGame(animal.Id)) != null) return 0;
        var (catches, kcal) = SmallGame.HuntRate(world, animal);
        if (catches <= 0) return 0;
        double eaten = Math.Min(kcal, Math.Max(1, RoomKcal(animal)));
        return eaten / (1 / catches + eaten / FeedKcalPerMinute);
    }

    /// Minutes to fill its room at a rate after a setup: the planner's weighing of sources on one tile (Planner.Choose).
    static double FillMinutes(Agent animal, double kcalPerMinute, int setupMinutes = 0) =>
        kcalPerMinute > 0 ? Math.Max(1, RoomKcal(animal)) / kcalPerMinute + setupMinutes : double.PositiveInfinity;

    static double FeedKcalPerMinute => FeedKgPerMinute * MeatKcalPerKg;

    /// A forecast: the kcal a minute a carcass pays a meat-eater on the tile, here from what it can reach, elsewhere from what it has sensed.
    static double MeatAt(World world, Agent animal, AnimalMind mind, TileId tile)
    {
        if (IsPrey(animal.Species)) return 0;
        if (tile == animal.Tile) return CanFeed(world, animal) && !HeldKill(world, animal) ? FeedKcalPerMinute : 0;
        if (WalkerKeepsOff(world, animal, tile)) return 0;
        if (mind.Sightings is not { } seen) return 0;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Kind == SensedKind.Carcass && seen[i].Tile == tile) return FeedKcalPerMinute;
        return 0;
    }

    /// A forecast: what the pile or cache it would feed at on the tile pays it (StoreAt), its break-in the source's setup.
    public static Source? PileOrCacheSource(World world, Agent animal, TileId tile) =>
        StoreAt(world, animal, MindOf(animal), tile) is { } s ? new Source(s.KcalPerMinute, SetupMinutes: s.BreakInLeft) : null;

    readonly record struct Store(CacheId? Cache, double KcalPerMinute, int BreakInLeft);

    /// The pile or cache on the tile that fills it soonest (FillMinutes), the pile on a tie: here what it reaches, elsewhere what it sensed and gets into.
    static Store? StoreAt(World world, Agent animal, AnimalMind mind, TileId tile)
    {
        bool here = tile == animal.Tile;
        if (here ? StoreRefusal(world, animal) != null : !AnyStoreSensed(mind, tile)) return null;
        Store? best = null;
        foreach (var (feature, cache) in StoresOn(world, animal, tile))
        {
            if (here ? Conditions.Refusal(world, animal.Id, feature) != null : !StoreSensed(mind, tile, cache) || Conditions.Blocked(world, animal.Id, feature)) continue;
            double kcal = 0;
            foreach (var (r, kg) in Bite(StoreContents(world, tile, cache)!, animal, double.PositiveInfinity)) kcal += kg * Items.Resources[r].KcalPerKg;
            int breakIn = cache is CacheId id ? Caches.BreakInLeft(world, world.Caches[id], animal) : 0;
            if (kcal > 0 && (best is not { } b || FillMinutes(animal, kcal, breakIn) < FillMinutes(animal, b.KcalPerMinute, b.BreakInLeft)))
                best = new Store(cache, kcal, breakIn);
        }
        return best != null && !here && !WouldFeedAmong(world, animal, tile) ? null : best;
    }

    /// Any pile or cache sensed on the tile: read before listing its stores, on every tile a food plan weighs.
    static bool AnyStoreSensed(AnimalMind mind, TileId tile)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Tile == tile && seen[i].Kind is SensedKind.Pile or SensedKind.Cache) return true;
        return false;
    }

    static bool StoreSensed(AnimalMind mind, TileId tile, CacheId? cache)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Tile == tile && (cache == null ? seen[i].Kind == SensedKind.Pile : seen[i].Kind == SensedKind.Cache && seen[i].Cache == cache)) return true;
        return false;
    }

    /// The most a minute at a pile could pay it: FeedKgPerMinute of the richest food its diet takes.
    static double RichestBiteKcal(Species s) => Eats(s) is [var richest, ..] ? FeedKgPerMinute * Items.Resources[richest].KcalPerKg : 0;

    static Source? FoodAt(World world, Agent animal, AnimalMind mind, TileId tile, HuntingParty? hunting = null, bool smallGame = true,
        Func<FoodKind, bool>? failed = null) => BestFoodAt(world, animal, mind, tile, hunting, smallGame, failed).Source;

    static (Source? Source, FoodKind Kind) BestFoodAt(World world, Agent animal, AnimalMind mind, TileId tile, HuntingParty? hunting = null,
        bool smallGame = true, Func<FoodKind, bool>? failed = null)
    {
        (Source? Source, FoodKind Kind) best = default;
        void Weigh(FoodKind kind, double rate, int setup = 0)
        {
            if (rate > 0 && failed?.Invoke(kind) != true
                && (best.Source is not { } b || FillMinutes(animal, rate, setup) < FillMinutes(animal, b.PerMinute, b.SetupMinutes)))
                best = (new Source(rate, SetupMinutes: setup), kind);
        }
        Weigh(FoodKind.Meat, MeatAt(world, animal, mind, tile));
        if (StoreAt(world, animal, mind, tile) is { } store) Weigh(FoodKind.Store, store.KcalPerMinute, store.BreakInLeft);
        Weigh(FoodKind.Graze, GrazeAt(world, animal, tile)?.PerMinute ?? 0);
        // Weighed where it stands only: it draws no one across the valley, nor costs a search of it.
        if (smallGame && tile == animal.Tile) Weigh(FoodKind.Quarry, SmallGameHere(world, animal));
        // Quarry away from its tile is a source only when its pack is ready to go together.
        if (mind.Sightings != null && Combat.Hunts(animal.Species) && (hunting ?? Hunting(world, animal)) is var party && (party.Together || tile == animal.Tile))
            Weigh(FoodKind.Quarry, HuntAt(world, animal, mind, tile, party));
        return best;
    }

    /// An Eat step's Index. Only grazing and a store are marked failed: a carcass eaten out is gone of itself, quarry moves.
    public enum FoodKind { Quarry, Meat, Store, Graze }

    static bool Marks(FoodKind kind) => kind is FoodKind.Store or FoodKind.Graze;

    /// Who would hunt with it (Hunters), the room it has to eat into a kill, and whether its pack would set out with it (PackReady).
    readonly record struct HuntingParty(int Hunters, double RoomKcal, bool Together = true);

    /// The gate on a hunt (HuntPays): a kill chance floor at any hunger, and the injury chance it risks, fed to starving (Desperation).
    const double KillChanceFloor = 0.10, CalmInjuryTolerance = 0.15, DesperateInjuryTolerance = 0.75;

    static HuntingParty Hunting(World world, Agent animal) => new(Hunters(world, animal).Count, Math.Max(1, RoomKcal(animal, animal.Body)));

    /// 0 at or below its species' hungryAt to 1 at or above its starvingAt (temperament), from its own hunger; read, never kept.
    public static double Desperation(Agent animal)
    {
        var t = SpeciesTable.Of(animal.Species).Temperament;
        double hunger = Hunger(animal);
        if (hunger <= t.HungryAt) return 0;
        return hunger >= t.StarvingAt ? 1 : (hunger - t.HungryAt) / (t.StarvingAt - t.HungryAt);
    }

    /// Whether a hunt with these chances (Combat.KillChance, Combat.InjuryChance) is a food source to the animal.
    public static bool HuntPays(Agent animal, double killChance, double injuryChance) =>
        killChance >= KillChanceFloor
        && injuryChance <= CalmInjuryTolerance + (DesperateInjuryTolerance - CalmInjuryTolerance) * Desperation(animal);

    static double GatedKillChance(Agent animal, int hunters, Species quarry, int herd) =>
        Combat.KillChance(animal.Species, hunters, quarry, herd) is var kill
        && HuntPays(animal, kill, Combat.InjuryChance(animal.Species, hunters, quarry, herd)) ? kill : 0;

    /// A forecast: the kcal a minute a hunt on the tile pays it, from the herds it has sensed there (HuntAt, its hunters as they are).
    public static double HuntSource(World world, Agent animal, TileId tile) => HuntAt(world, animal, MindOf(animal), tile, Hunting(world, animal));

    /// A forecast: the best gated kill chance (GatedKillChance) of the herds sensed there x the feeding rate x its share; none while afraid.
    static double HuntAt(World world, Agent animal, AnimalMind mind, TileId tile, HuntingParty hunting)
    {
        if (mind.Fear > AfraidLevel || mind.Sightings is not { } seen) return 0;
        double best = 0;
        for (int i = 0; i < seen.Count; i++)
        {
            if (seen[i] is not { Quarry: Species quarry } s || s.Tile != tile) continue;
            double chance = GatedKillChance(animal, hunting.Hunters, quarry, s.Count);
            best = Math.Max(best, chance * FeedKcalPerMinute * Math.Min(1, Carcasses.MeatKcalOf(quarry) / (hunting.Hunters * hunting.RoomKcal)));
        }
        return best;
    }

    /// The quarry on its tile it has the best kill chance against of those that pass the gate (HuntPays), the first in id order on a tie.
    static Agent? QuarryHere(World world, Agent predator)
    {
        int hunters = Hunters(world, predator).Count;
        Agent? best = null;
        double bestChance = 0;
        foreach (var a in Nearby.At(world, predator.Tile))
        {
            if (a.Mind is not AnimalMind || !IsQuarry(a.Species) || !Sim.IsAlive(a) || Combat.EncounterOf(world, a.Id) != null) continue;
            double chance = GatedKillChance(predator, hunters, a.Species, Combat.Side(world, a).Count);
            if (chance > bestChance) (best, bestChance) = (a, chance);
        }
        return best;
    }

    /// Whether a predator that comes for people (ComeForPeople) senses one it would come for now.
    static bool WouldComeForSomeone(World world, Agent predator)
    {
        if (BehaviorOf(predator.Species) != SpeciesBehavior.Pack || Hunger(predator) <= ComesForPeopleHunger || MindOf(predator).Fear > AfraidLevel) return false;
        return PeopleSensed(world, predator).Count > 0;
    }

    /// Its species' sight on open ground in clear weather (Sight.OpenGroundTiles x perception): how far a roam goes.
    static int RoamTiles(Species s) => Math.Max(1, (int)(Sight.OpenGroundTiles * SpeciesTable.Of(s).PerceptionFactor));

    /// A meat-eater that hunts and grazes nothing roams when nothing it senses would keep it (KeepsIt).
    static bool Roams(Agent animal) => Combat.Hunts(animal.Species) && SpeciesTable.Of(animal.Species).GrazeKcalPerMinute <= 0;

    static bool KeepsIt(Agent animal, double kcalPerMinute) => kcalPerMinute >= BurnKcalPerMinute(animal.Body);

    /// A pack sets out for food as one: every one beside it wants food and sees to nothing else, none is on its way to it; starving, it goes.
    static bool PackReady(World world, Agent animal, Priority priority)
    {
        if (priority == Priority.Critical || !ShunsStrangers(animal.Species)) return true;
        foreach (var k in KinBeside(world, animal))
            if (!FoodDue(k) || k.Mind.Plan is { Stat: not Stat.Food }) return false;
        return !KinComing(world, animal);
    }

    /// Its kin standing on its tile or the 8 around it, in id order: a pack spread over a few tiles is together (as Company.CompanyAt).
    static List<Agent> KinBeside(World world, Agent animal)
    {
        var kin = new List<Agent>();
        foreach (var k in Nearby.Within(world, animal.Tile, 2))
            if (IsKin(animal, k) && Math.Abs(k.Tile.X - animal.Tile.X) <= 1 && Math.Abs(k.Tile.Y - animal.Tile.Y) <= 1 && !Sim.Held(world, k.Id)) kin.Add(k);
        return kin;
    }

    static bool KinComing(World world, Agent animal)
    {
        foreach (var k in Nearby.Within(world, animal.Tile, RoamTiles(animal.Species)))
            if (Company.KeepsWith(animal, k) && k.Tile != animal.Tile && Company.Destination(k) == animal.Tile) return true;
        return false;
    }

    /// Where a packmate beside it (KinBeside) is making for on a food plan (a hunt, a carcass or a roam), the first in id order.
    static TileId? PackmatesTrip(World world, Agent animal)
    {
        foreach (var k in KinBeside(world, animal))
            if (k.Mind.Plan is { Stat: Stat.Food } && Company.Destination(k) is TileId at && at != animal.Tile) return at;
        return null;
    }

    /// A roam (a food plan paying nothing): where a packmate beside it goes, beside what a hyena shadows (none when there: it waits), else an open tile.
    static Pick? Roam(World world, Agent animal, WorldView view, Priority priority)
    {
        TileId? target = PackmatesTrip(world, animal);
        // The first of its pack beside it in id order leads a roam; the rest follow it (PlanRunner.Follow) rather than pick their own.
        if (target == null && ShunsStrangers(animal.Species) && KinBeside(world, animal).Exists(k => k.Id.CompareTo(animal.Id) < 0)) return null;
        if (target == null && BehaviorOf(animal.Species) == SpeciesBehavior.Scavenger && Shadowed(world, animal) is TileId shadowed)
        {
            if (BesideShadowed(world, animal, shadowed) is not { } beside) return null;
            target = Nearest(animal.Tile, beside);
        }
        if (target == null)
        {
            var m = Map.Of(world);
            var rng = world.Rng("animal", animal.Id);
            int r = RoamTiles(animal.Species);
            for (int i = 0; i < 8 && target == null; i++)
            {
                int dx = rng.NextInt(2 * r + 1) - r, dy = (r - Math.Abs(dx)) * (rng.NextInt(2) == 0 ? 1 : -1);
                var t = new TileId(animal.Tile.X + dx, animal.Tile.Y + dy);
                if (m.InBounds(t) && m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !view.Threat(t)) target = t;
            }
        }
        return target is TileId to ? Planner.Toward(world, animal.Id, view, Stat.Food, priority, to) : null;
    }

    /// A young wolf (its side's highest id) leaves a big hungry pack when the kill chance alone for the whole kill ÷ (1 + cohesion)
    /// beats its pack's for its share (GatedKillChance); it and they are strangers from then on. A pair stays a pack.
    static void Disperse(World world, Agent animal, AnimalMind mind)
    {
        if (!ShunsStrangers(animal.Species) || mind.Sightings == null || !Combat.Hunts(animal.Species)) return;
        double roomKcal = Math.Max(1, RoomKcal(animal, animal.Body));
        var side = Combat.Side(world, animal);
        if (side.Count < 3 || side.MaxBy(a => a.Id)!.Id != animal.Id || !side.TrueForAll(FoodDue)) return;
        int pack = Math.Min(MaxHunters, side.Count);
        double cohesion = SpeciesTable.Of(animal.Species).Cohesion;
        foreach (var s in mind.Sightings)
        {
            if (s.Kind != SensedKind.Quarry) continue;
            var quarry = s.Quarry!.Value;
            double meat = Carcasses.MeatKcalOf(quarry);
            double with = GatedKillChance(animal, pack, quarry, s.Count) * Math.Min(1, meat / (pack * roomKcal));
            double alone = GatedKillChance(animal, 1, quarry, s.Count) * Math.Min(1, meat / roomKcal) / (1 + cohesion);
            if (alone <= with) continue;
            Opinion.Part(world, animal.Id, side.Skip(1).Select(a => a.Id));
            return;
        }
    }

    /// Food sensed off its tile that pays more than its plan: a carcass its holders have left, a herd come near, while it takes small game.
    static bool BetterSensed(World world, Agent animal, AnimalMind mind, double perMinute)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Kind != SensedKind.Threat && seen[i].Tile != animal.Tile
                && (FoodAt(world, animal, mind, seen[i].Tile)?.PerMinute ?? 0) > perMinute * Planner.StayFactor) return true;
        return false;
    }

    /// Kin setting out for further than the tiles around its own: a step beside it keeps them together (Company.CompanyAt).
    static Agent? LeavingFar(World world, Agent animal) =>
        Company.SettingOut(world, animal) is { } lead && MapGen.Chebyshev(Company.Headed(lead), animal.Tile) > 1 ? lead : null;

    /// Grazing, a tile beside it pays more than its own by StayFactor, its herd counted (Load); a herd's follower leaves the weighing to its lead (Led).
    static bool BetterGroundBeside(World world, Agent animal, AnimalMind mind)
    {
        if (Grazes(animal.Species).Count == 0 || IsPrey(animal.Species) && Led(world, animal)) return false;
        var map = Map.Of(world);
        double stay = (FoodAt(world, animal, mind, animal.Tile)?.PerMinute ?? 0) * Planner.StayFactor;
        foreach (var n in MapGen.Neighbors(animal.Tile))
            if (map.InBounds(n) && (FoodAt(world, animal, mind, n)?.PerMinute ?? 0) > stay) return true;
        return false;
    }

    /// A source it failed at is passed over (PlanRunner.FailedSourceMinutes).
    static Pick PlanFor(World world, Agent animal, AnimalMind mind, PlanRunner runner, Stat stat, Priority priority, TileId? only = null)
    {
        var view = runner.View;
        var body = animal.Body;
        var row = SpeciesTable.Of(animal.Species);
        double earn = row.GrazeKcalPerMinute > 0 ? row.GrazeKcalPerMinute : BurnKcalPerMinute(body);
        double amount = Math.Max(1, Amount(animal, stat));
        double best = stat == Stat.Food ? Math.Max(Math.Max(row.GrazeKcalPerMinute, IsPrey(animal.Species) ? 0 : FeedKcalPerMinute), RichestBiteKcal(animal.Species))
            : double.PositiveInfinity;
        var hunting = stat == Stat.Food && Combat.Hunts(animal.Species) ? Hunting(world, animal) with { Together = PackReady(world, animal, priority) } : default;
        var ask = new Asking(stat, priority, amount, earn, row.Cohesion, t => Company.CompanyAt(world, animal, t), best);
        var den = mind.Den;
        Func<TileId, Source?> sourceAt = stat switch
        {
            Stat.Water => t => runner.Failed(StepVerb.Drink, t, 0) ? null : Work.WaterAt(view, t, body),
            Stat.Food => t => FoodAt(world, animal, mind, t, hunting, smallGame: priority >= Priority.Need, failed: k => runner.Failed(StepVerb.Eat, t, (int)k)),
            _ => t => t == animal.Tile || t == den ? new Source(RestPerMinute(animal, t)) : null,
        };
        bool routeAway = CanMove(animal) && stat switch
        {
            Stat.Water => true,
            Stat.Food => row.GrazeKcalPerMinute > 0 || mind.Sightings?.Exists(s => s.Kind != SensedKind.Threat) == true,
            _ => den != null && den != animal.Tile,
        };
        // Together: one whose food is due joins the food trip kin beside it have set out on, a pack's hunt or a herd's grazing.
        if (stat == Stat.Food && row.Cohesion > 0 && PackmatesTrip(world, animal) is TileId joining
            && Planner.Toward(world, animal.Id, view, stat, priority, joining) is { } join)
            return join with { PerMinute = FoodAt(world, animal, mind, joining, hunting)?.PerMinute ?? 0 };
        // A herd moves as one: the first of its kin on its tile in id order that is seeing to food weighs the ground; the rest eat here or join it.
        if (stat == Stat.Food && priority < Priority.Critical && IsPrey(animal.Species) && row.Cohesion > 0 && only == null && Led(world, animal))
            only = animal.Tile;
        var plan = Planner.Choose(world, animal.Id, view, ask, sourceAt, routeAway, only);
        return (plan.At == null || !KeepsIt(animal, plan.PerMinute)) && stat == Stat.Food && CanMove(animal) && Roams(animal) && hunting.Together
            ? Roam(world, animal, view, priority) ?? plan : plan;
    }

    static bool Led(World world, Agent animal)
    {
        foreach (var k in Nearby.At(world, animal.Tile))
            if (k.Id.CompareTo(animal.Id) < 0 && k.Mind.Plan is { Stat: Stat.Food } && IsKin(animal, k)) return true;
        return false;
    }

    /// Prey sense predators and people, a pack its rivals, hunters quarry, meat-eaters carcasses and piles (Noticing); true: food anew.
    static bool Sense(World world, Agent animal, AnimalMind mind)
    {
        mind.Sightings?.RemoveAll(s => s.Kind is SensedKind.Threat or SensedKind.Quarry && world.Minute - s.Minute > KeepSightingMinutes);
        var behavior = BehaviorOf(animal.Species);
        bool prey = behavior == SpeciesBehavior.Prey, foodSeen = false;
        bool rivals = ShunsStrangers(animal.Species), hunts = !prey && Combat.Hunts(animal.Species);
        var noticing = Noticing.Of(world, animal);
        if (!prey)
        {
            mind.Sightings?.RemoveAll(s => s.Kind == SensedKind.Carcass && noticing.Sees(s.Tile) && !HasMeat(world, s.Tile, s.Carcass!.Value));
            foreach (var (t, c) in noticing.Carcasses())
            {
                if (Remains.MeatKg(world, t, c) <= 0 || mind.Sightings?.Exists(s => s.Kind == SensedKind.Carcass && s.Carcass == c.Id) == true) continue;
                (mind.Sightings ??= []).Add(new Sensed(SensedKind.Carcass, t, world.Minute, Carcass: c.Id));
                foodSeen = true;
            }
            if (Eats(animal.Species).Count > 0) foodSeen |= SensePiles(world, animal, mind, noticing) | SenseCaches(world, animal, mind, noticing);
        }
        if (!prey && !rivals && !hunts) return Done();
        List<Sensed>? herds = null;
        foreach (var other in noticing.Agents(Matters)) Consider(other);
        if (hunts)
        {
            foreach (var h in herds ?? [])
                if (mind.Sightings?.Exists(s => s.Kind == SensedKind.Quarry && s.Quarry == h.Quarry && s.Tile == h.Tile) != true) foodSeen = true;
            mind.Sightings?.RemoveAll(s => s.Kind == SensedKind.Quarry && s.Quarry!.Value is var q && (noticing.WouldNotice(s.Tile, q) || herds?.Exists(h => h.Tile == s.Tile && h.Quarry == q) == true));
            if (herds != null) (mind.Sightings ??= []).AddRange(herds);
        }
        return Done();

        bool Threat(Agent other) => (prey || rivals) && IsThreatTo(world, animal, other);
        bool Quarry(Agent other) => hunts && IsQuarry(other.Species) && other.Mind is AnimalMind && Sim.IsAlive(other);
        bool Matters(Agent other) => (prey || other.Mind is not PersonMind) && (Threat(other) || Quarry(other));

        void Consider(Agent other)
        {
            if (Threat(other))
            {
                mind.Sightings ??= [];
                mind.Sightings.RemoveAll(s => s.Kind == SensedKind.Threat && s.Who == other.Id);
                mind.Sightings.Add(new Sensed(SensedKind.Threat, other.Tile, world.Minute, Who: other.Id));
                return;
            }
            herds ??= [];
            int at = herds.FindIndex(h => h.Tile == other.Tile && h.Quarry == other.Species);
            if (at < 0) herds.Add(new Sensed(SensedKind.Quarry, other.Tile, world.Minute, Quarry: other.Species, Count: 1));
            else herds[at] = herds[at] with { Count = herds[at].Count + 1 };
        }

        bool Done()
        {
            if (mind.Sightings?.Count == 0) mind.Sightings = null;
            return foodSeen;
        }
    }

    static bool SensePiles(World world, Agent animal, AnimalMind mind, Noticing noticing)
    {
        mind.Sightings?.RemoveAll(s => s.Kind == SensedKind.Pile && noticing.Sees(s.Tile) && !EatsFrom(StoreContents(world, s.Tile, null), animal));
        bool found = false;
        foreach (var t in noticing.FoodTiles())
        {
            if (StoreSensed(mind, t, null) || !EatsFrom(Stations.ExposedFood(world, t)!, animal)) continue;
            (mind.Sightings ??= []).Add(new Sensed(SensedKind.Pile, t, world.Minute));
            found = true;
        }
        return found;
    }

    /// Caches it gets into holding what it eats, by scent (Scent.OfCache) or on its tile; one gone, shut, or seen empty of it is forgotten.
    static bool SenseCaches(World world, Agent animal, AnimalMind mind, Noticing noticing)
    {
        mind.Sightings?.RemoveAll(s => s.Kind == SensedKind.Cache && s.Cache!.Value is var id && (Caches.Find(world, id) is not { } c
            || Conditions.Blocked(world, animal.Id, Feature(id, c)) || noticing.Sees(c.Tile) && !EatsFrom(c.Contents, animal)));
        bool found = false;
        foreach (var (id, c) in noticing.Caches())
        {
            if (StoreSensed(mind, c.Tile, id) || !EatsFrom(c.Contents, animal) || Conditions.Blocked(world, animal.Id, Feature(id, c))) continue;
            (mind.Sightings ??= []).Add(new Sensed(SensedKind.Cache, c.Tile, world.Minute, Cache: id));
            found = true;
        }
        return found;
    }

    static LocationFeature Feature(CacheId id, CacheState c) => new(LocationFeatureKind.Cache, c.Tile, id.Value);

    static bool HasMeat(World world, TileId tile, int carcass) =>
        world.Tiles.GetValueOrDefault(tile)?.Carcasses?.Find(c => c.Id == carcass) is { } c && Remains.MeatKg(world, tile, c) > 0;

    /// To prey, one it flees (a person in the world, a predator of another species); to one that shuns strangers of its kind, those (rivals).
    static bool IsThreatTo(World world, Agent animal, Agent other) => other.Id != animal.Id && Sim.IsAlive(other)
        && (other.Mind is AnimalMind
            ? IsPrey(animal.Species) ? Flees(animal, other)
                : other.Species == animal.Species && ShunsStrangers(animal.Species) && !IsKin(animal, other)
            : Flees(animal, other) && Sim.InTheWorld(world, other));

    static bool ThreatOnTheWay(AnimalView view, List<TileId> route, TileId at, TileId here)
    {
        foreach (var t in route) if (view.Avoids(t, here)) return true;
        return view.Threat(at);
    }
}
