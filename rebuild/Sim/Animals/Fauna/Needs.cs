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
    const string KinLeaving = "its kin are leaving";
    const int SenseEveryMinutes = 5, KeepSightingMinutes = 180, PlanAgainEveryMinutes = 120;
    /// Asleep away from its den, a denning animal sleeps lighter (D).
    const double OpenSleepFactor = 0.75;
    /// Off its hours it lies down from this share of a waking day owed.
    const double OffHoursRestWakingDayPct = 0.2;

    // Sightings are read by loops here and below: these run per tile or per minute, where a lambda costs an object each.
    /// since: only threats sensed from this minute count.
    sealed class AnimalView(World world, HerdMind mind, long since = long.MinValue) : WorldView
    {
        IReadOnlyList<TileId>? threats;
        protected override int ThreatReachTiles => 1;
        protected override IReadOnlyList<TileId> Threats => threats ??= Sensed();
        IReadOnlyList<TileId> Sensed()
        {
            List<TileId>? tiles = null;
            if (mind.Sightings is { } seen)
                for (int i = 0; i < seen.Count; i++)
                    if (seen[i].Kind == SensedKind.Threat && seen[i].Minute >= since) (tiles ??= []).Add(seen[i].Tile);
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

    /// Outside its active hours it would rather rest: from OffHoursRestWakingDayPct of a waking day's debt, until repaid.
    static (Stat Stat, Priority Priority)? Due(World world, Agent animal, HerdMind mind)
    {
        var body = animal.Body;
        var water = Priorities.WaterPriority(body.HydrationPct, mind.Plan?.Stat == Stat.Water, lightLeftHours: 0);
        bool resting = mind.Plan?.Stat == Stat.Rest;
        var row = SpeciesTable.Of(animal.Species);
        var rest = Priorities.RestPriority(row, body.SleepDebtMinutes, resting);
        if (!ActiveNow(world, animal.Species) && body.SleepDebtMinutes > (resting ? 0 : OffHoursRestWakingDayPct * SleepDebt.WakingDayMinutes(row))
            && rest < Priority.Need) rest = Priority.Need;
        var food = Priorities.AnimalFoodPriority(body, animal.Species, seeingTo: mind.Plan?.Stat == Stat.Food);
        var priorities = new StatPriorities(Priority.None, water, food, rest);
        // A plan holds until its stat is seen to or another outranks the priority it was made at (as an NPC's goal does).
        if (mind.Plan is { } plan && priorities[plan.Stat] >= Priority.Need)
        {
            bool outranked = false;
            foreach (var s in Priorities.Ladder) outranked |= Priorities.Outranks(s, priorities[s], plan.Stat, plan.Priority);
            if (!outranked) return (plan.Stat, priorities[plan.Stat]);
        }
        return Priorities.Top(priorities, Priority.Need);
    }

    static (Activity, int)? Needs(World world, Agent animal, HerdMind mind)
    {
        bool closed = ShunsStrangers(animal.Species);
        if (Due(world, animal, mind) is not var (stat, priority))
        {
            EndPlan(mind);
            if (!closed) return null;
            if (world.Minute % SenseEveryMinutes == 0) Sense(world, animal, mind);
            return GiveWay(world, animal, mind);
        }
        // A raven, fox or hyena at a kill a predator holds waits or keeps off unless starving; one passing on to food elsewhere walks on.
        if (stat == Stat.Food && priority < Priority.Critical && HeldKill(world, animal) && (TargetOf(mind) is not TileId target || target == animal.Tile))
            return KeepOff(world, animal, mind);
        if (stat == Stat.Food && WouldComeForSomeone(world, animal)) return null;
        // Alone, a hungry animal goes to kin it can make out first; prey a tile from kin are with them, or they'd crowd it.
        if (stat == Stat.Food && priority < Priority.Critical && !WithKin(world, animal) && Cohere(world, animal, mind) is { } toKin) return toKin;
        bool arrived = false;
        if (mind.Plan != null && mind.Route is [var next, ..] && next == animal.Tile)
        {
            mind.Route.RemoveAt(0);
            arrived = mind.Route.Count == 0;
            if (arrived) mind.Route = null;
        }
        bool sensed = mind.Plan == null || arrived || world.Minute % SenseEveryMinutes == 0;
        bool foodSeen = sensed && Sense(world, animal, mind);
        if (arrived && stat == Stat.Food) mind.Steps![0] = mind.Steps[0] with { PerMinute = FoodAt(world, animal, mind, animal.Tile)?.PerMinute ?? 0 };
        if (Interrupt(new Interruption(world, animal, mind, stat, priority, sensed, foodSeen)) is string why)
        {
            if (!sensed) Sense(world, animal, mind);
            // Kin setting out: following them is weighed against staying, not a search of everywhere.
            TileId? theirs = why == KinLeaving && Following(world, animal) is { } follow
                ? TargetOf(MindOf(world.Agent(follow.Follows!.Value))) is TileId at && at != animal.Tile ? at : follow.At : null;
            if (stat == Stat.Food) Disperse(world, animal, mind);
            Commit(world, mind, stat, priority, PlanFor(world, animal, mind, new AnimalView(world, mind), stat, priority, theirs));
        }
        if (mind.Route is [var onward, ..]) return (new Travel(animal.Id, Way(animal.Tile, onward)), UntilArrived);
        if (TargetOf(mind) == null)
        {
            // Nothing to eat nor roam to: a meat-eater waits for kin coming, else lives on its state, keeping the plan.
            if (stat == Stat.Food && !IsPrey(animal.Species)) return ShunsStrangers(animal.Species) && KinComing(world, animal) ? Wait(animal) : null;
            return GiveWay(world, animal, mind) ?? (stat == Stat.Rest ? Rest(animal) : Wait(animal));
        }
        return stat switch
        {
            Stat.Rest => Rest(animal),
            Stat.Food => Eat(world, animal, mind),
            _ => (new Watering(animal.Id), 1),
        };
    }

    /// Below Critical, with no plan holding it, it runs from a threat it senses beside it.
    static (Activity, int)? GiveWay(World world, Agent animal, HerdMind mind)
    {
        bool closed = ShunsStrangers(animal.Species);
        if (!CanMove(animal) || new AnimalView(world, mind, closed ? world.Minute - SenseEveryMinutes : long.MinValue).ThreatTo(animal.Tile) is not TileId threat)
            return null;
        // It steps a tile off a threat beside it; prey with one on their tile keep their way (Flee).
        if ((!closed && threat == animal.Tile) || FleeDirection(world, animal, threat) is not Direction away)
        {
            StartFleeing(world, mind, threat);
            return Flee(world, animal, mind);
        }
        StartFleeing(world, mind, animal.Tile);
        return (new Travel(animal.Id, away), UntilArrived);
    }

    /// At its source: the hunt if the quarry here pays best, else feeding if it fills it soonest (FillMinutes), else grazing or small game.
    static (Activity, int) Eat(World world, Agent animal, HerdMind mind)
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
    static double MeatAt(World world, Agent animal, HerdMind mind, TileId tile)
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
    static Store? StoreAt(World world, Agent animal, HerdMind mind, TileId tile)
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
    static bool AnyStoreSensed(HerdMind mind, TileId tile)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Tile == tile && seen[i].Kind is SensedKind.Pile or SensedKind.Cache) return true;
        return false;
    }

    static bool StoreSensed(HerdMind mind, TileId tile, CacheId? cache)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Tile == tile && (cache == null ? seen[i].Kind == SensedKind.Pile : seen[i].Kind == SensedKind.Cache && seen[i].Cache == cache)) return true;
        return false;
    }

    /// The most a minute at a pile could pay it: FeedKgPerMinute of the richest food its diet takes.
    static double RichestBiteKcal(Species s) => Eats(s) is [var richest, ..] ? FeedKgPerMinute * Items.Resources[richest].KcalPerKg : 0;

    static Source? FoodAt(World world, Agent animal, HerdMind mind, TileId tile, HuntingParty? hunting = null, bool smallGame = true)
    {
        Source? best = null;
        void Weigh(double rate, int setup = 0)
        {
            if (rate > 0 && (best is not { } b || FillMinutes(animal, rate, setup) < FillMinutes(animal, b.PerMinute, b.SetupMinutes))) best = new Source(rate, SetupMinutes: setup);
        }
        Weigh(MeatAt(world, animal, mind, tile));
        if (StoreAt(world, animal, mind, tile) is { } store) Weigh(store.KcalPerMinute, store.BreakInLeft);
        Weigh(GrazeAt(world, animal, tile)?.PerMinute ?? 0);
        // Weighed where it stands only: it draws no one across the valley, nor costs a search of it.
        if (smallGame && tile == animal.Tile) Weigh(SmallGameHere(world, animal));
        // Quarry away from its tile is a source only when its pack is ready to go together.
        if (mind.Sightings != null && Combat.Hunts(animal.Species) && (hunting ?? Hunting(world, animal)) is var party && (party.Together || tile == animal.Tile))
            Weigh(HuntAt(world, animal, mind, tile, party));
        return best;
    }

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
    static double HuntAt(World world, Agent animal, HerdMind mind, TileId tile, HuntingParty hunting)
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
            if (a.Mind is not HerdMind || !IsQuarry(a.Species) || !Sim.IsAlive(a) || Combat.EncounterOf(world, a.Id) != null) continue;
            double chance = GatedKillChance(predator, hunters, a.Species, Combat.Side(world, a).Count);
            if (chance > bestChance) (best, bestChance) = (a, chance);
        }
        return best;
    }

    /// Whether a predator that comes for people (ComeForPeople) senses one it would come for now.
    static bool WouldComeForSomeone(World world, Agent predator)
    {
        if (BehaviorOf(predator.Species) != HerdBehavior.Pack || Hunger(predator) <= ComesForPeopleHunger || MindOf(predator).Fear > AfraidLevel) return false;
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
            if (!FoodDue(k) || MindOf(k).Plan is { Stat: not Stat.Food }) return false;
        return !KinComing(world, animal);
    }

    /// Its kin standing on its tile or the 8 around it, in id order: a pack spread over a few tiles is together (as KinAt).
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
            if (IsKin(animal, k) && k.Tile != animal.Tile && TargetOf(MindOf(k)) == animal.Tile) return true;
        return false;
    }

    /// Where a packmate beside it (KinBeside) is making for on a food plan (a hunt, a carcass or a roam), the first in id order.
    static TileId? PackmatesTrip(World world, Agent animal)
    {
        foreach (var k in KinBeside(world, animal))
            if (MindOf(k) is { Plan.Stat: Stat.Food, Route.Count: > 0 } walking && TargetOf(walking) is TileId at && at != animal.Tile) return at;
        return null;
    }

    /// A roam (a food plan paying nothing): where a packmate beside it goes, beside what a hyena shadows (none when there: it waits), else an open tile.
    static Chosen? Roam(World world, Agent animal, WorldView view)
    {
        TileId? target = PackmatesTrip(world, animal);
        // The first of its pack beside it in id order leads a roam; the rest follow it (Cohere) rather than pick their own.
        if (target == null && ShunsStrangers(animal.Species) && KinBeside(world, animal).Exists(k => k.Id.CompareTo(animal.Id) < 0)) return null;
        if (target == null && BehaviorOf(animal.Species) == HerdBehavior.Scavenger && Shadowed(world, animal) is TileId shadowed)
        {
            if (BesideShadowed(world, animal, shadowed) is not { } beside) return null;
            target = Nearest(animal.Tile, beside);
        }
        if (target == null)
        {
            var m = Map.Of(world);
            var rng = world.Rng("herds", animal.Id);
            int r = RoamTiles(animal.Species);
            for (int i = 0; i < 8 && target == null; i++)
            {
                int dx = rng.NextInt(2 * r + 1) - r, dy = (r - Math.Abs(dx)) * (rng.NextInt(2) == 0 ? 1 : -1);
                var t = new TileId(animal.Tile.X + dx, animal.Tile.Y + dy);
                if (m.InBounds(t) && m.TerrainAt(t).IsPassable() && m.CaveAt(t) == Cave.None && !view.Threat(t)) target = t;
            }
        }
        return target is TileId to ? Planner.Toward(world, animal.Id, view, to) : null;
    }

    /// A young wolf (its side's highest id) leaves a big hungry pack when the kill chance alone for the whole kill ÷ (1 + cohesion)
    /// beats its pack's for its share (GatedKillChance); it and they are strangers from then on.
    static void Disperse(World world, Agent animal, HerdMind mind)
    {
        if (!ShunsStrangers(animal.Species) || mind.Sightings == null || !Combat.Hunts(animal.Species)) return;
        double roomKcal = Math.Max(1, RoomKcal(animal, animal.Body));
        var side = Combat.Side(world, animal);
        if (side.Count < 2 || side.MaxBy(a => a.Id)!.Id != animal.Id || !side.TrueForAll(FoodDue)) return;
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

    /// The plan's target: its head step's tile, the source it makes for or stands at (null: no plan, or nothing pays).
    public static TileId? TargetOf(HerdMind mind) => mind.Plan != null && mind.Steps is [var head, ..] ? head.At : null;

    /// A one-step plan: the step to the chosen source, its verb from the stat, its route stored; none when nothing pays.
    static void Commit(World world, HerdMind mind, Stat stat, Priority priority, Chosen chosen)
    {
        mind.Plan = new Plan(stat, priority, world.Minute);
        mind.Steps = chosen.At is TileId at ? [new PlanStep(VerbOf(stat), at, PerMinute: chosen.PerMinute)] : null;
        mind.Route = chosen.Route.Count > 0 ? chosen.Route : null;
    }

    static void EndPlan(HerdMind mind) => (mind.Plan, mind.Steps, mind.Route) = (null, null, null);

    static StepVerb VerbOf(Stat stat) => stat switch
    {
        Stat.Water => StepVerb.Drink,
        Stat.Food => StepVerb.Eat,
        Stat.Rest => StepVerb.Rest,
        Stat.Warmth or Stat.Dirty or Stat.Health => throw new ArgumentOutOfRangeException(nameof(stat), stat, "No animal plan sees to it"),
    };

    static Direction Way(TileId from, TileId to)
    {
        foreach (var d in Map.Directions) if (Map.Step(from, d) == to) return d;
        throw new ArgumentException($"{to} is not a step from {from}");
    }


    /// What the interrupts read: the stat and priority due, whether it sensed this minute, and whether that found food anew.
    readonly record struct Interruption(World World, Agent Animal, HerdMind Mind, Stat Stat, Priority Priority, bool Sensed, bool FoodSeen)
    {
        public Plan Plan => Mind.Plan!;
        public TileId? Target => TargetOf(Mind);
        public double PerMinute => Mind.Steps is [var head, ..] ? head.PerMinute : 0;
        public bool Food => Stat == Stat.Food;
    }

    delegate string? InterruptCheck(in Interruption c);

    /// The animal mind's interrupt list, in order: the first reason given ends the plan, and it plans again. Each past
    /// "time to look again" reads a plan with a target; staying put is weighed again every two hours, or on food sensed.
    static readonly InterruptCheck[] Interrupts =
        [NoPlan, EveryDecision, StatRose, FoodSensed, BetterFoodSensed, PackmateSetOut, LookAgain, KinGoing, ThreatOnRoute, AtTheSource, NextRefused];

    static string? Interrupt(in Interruption c)
    {
        foreach (var check in Interrupts)
            if (check(in c) is string why) return why;
        return null;
    }

    static string? NoPlan(in Interruption c) => c.Mind.Plan == null ? "no plan" : null;

    static string? EveryDecision(in Interruption c) => c.World.ReplanEveryDecision ? "planning every decision" : null;

    static string? StatRose(in Interruption c) => c.Plan.Stat != c.Stat || c.Priority > c.Plan.Priority ? "a stat rose above the plan's" : null;

    static string? FoodSensed(in Interruption c) => c.FoodSeen && c.Food && c.PerMinute <= 0 ? "food sensed" : null;

    static string? BetterFoodSensed(in Interruption c) =>
        c.Sensed && c.Food && c.PerMinute < FeedKcalPerMinute && EatsMeat(c.Animal.Species) && BetterSensed(c.World, c.Animal, c.Mind, c.PerMinute)
            ? "better food sensed" : null;

    static string? PackmateSetOut(in Interruption c) =>
        c.Food && c.PerMinute <= 0 && ShunsStrangers(c.Animal.Species) && PackmatesTrip(c.World, c.Animal) is TileId trip && trip != c.Target
            ? "a packmate set out" : null;

    static string? LookAgain(in Interruption c) => c.Target == null && c.World.Minute % PlanAgainEveryMinutes == 0 ? "time to look again" : null;

    static string? KinGoing(in Interruption c) =>
        c.Target != null && Following(c.World, c.Animal) is { } follow && c.World.Agent(follow.Follows!.Value) is var lead
        && (lead.Crossing is { ElapsedMinutes: <= 1 } || lead.LastLeft?.Minute >= c.World.Minute - 1) ? KinLeaving : null;

    static string? ThreatOnRoute(in Interruption c) =>
        c.Target is TileId at && c.Priority < Priority.Critical && c.Mind.Sightings != null
        && ThreatOnTheWay(new AnimalView(c.World, c.Mind), c.Mind.Route, at, c.Animal.Tile) ? "a threat on the way" : null;

    /// At its target: the source gone or thinned, or, for a meat-eater a roam's food would not keep, time to look again.
    static string? AtTheSource(in Interruption c)
    {
        if (c.Target is not TileId at || c.Mind.Route != null) return null;
        var animal = c.Animal;
        if (animal.Tile != at) return "off its way";
        if (c.Stat == Stat.Water) return WaterHere(c.World, animal) == null ? "the source is gone" : null;
        if (!c.Food) return null;
        // Grazed down or crowded, it weighs going on: leaving falls out of the choice (spec "Grazing").
        double rate = FoodAt(c.World, animal, c.Mind, animal.Tile)?.PerMinute ?? 0;
        if (rate <= 0) return "the source is gone";
        if (Roams(animal) && !KeepsIt(animal, rate)) return c.World.Minute % PlanAgainEveryMinutes == 0 ? "time to look again" : null;
        return rate * Planner.StayFactor < c.PerMinute ? "the source has thinned" : null;
    }

    static string? NextRefused(in Interruption c)
    {
        if (c.Target == null || c.Mind.Route is not [var next, ..]) return null;
        var animal = c.Animal;
        return MapGen.Manhattan(animal.Tile, next) != 1 || !CanMove(animal) || Traversal.Blocked(c.World, animal, animal.Tile, next) != null
            || HeldOff(c.World, animal, next) ? "the next step is refused" : null;
    }

    /// Food sensed off its tile that pays more than its plan: a carcass its holders have left, a herd come near, while it takes small game.
    static bool BetterSensed(World world, Agent animal, HerdMind mind, double perMinute)
    {
        if (mind.Sightings is not { } seen) return false;
        for (int i = 0; i < seen.Count; i++)
            if (seen[i].Kind != SensedKind.Threat && seen[i].Tile != animal.Tile
                && (FoodAt(world, animal, mind, seen[i].Tile)?.PerMinute ?? 0) > perMinute * Planner.StayFactor) return true;
        return false;
    }

    static Chosen PlanFor(World world, Agent animal, HerdMind mind, WorldView view, Stat stat, Priority priority, TileId? only = null)
    {
        var body = animal.Body;
        var row = SpeciesTable.Of(animal.Species);
        double earn = row.GrazeKcalPerMinute > 0 ? row.GrazeKcalPerMinute : BurnKcalPerMinute(body);
        double amount = Math.Max(1, stat switch
        {
            Stat.Water => (Priorities.WaterAgainPct - body.HydrationPct) * Body.MaxHydrationMlOf(body),
            Stat.Food => RoomKcal(animal, body),
            _ => body.SleepDebtMinutes,
        });
        double best = stat == Stat.Food ? Math.Max(Math.Max(row.GrazeKcalPerMinute, IsPrey(animal.Species) ? 0 : FeedKcalPerMinute), RichestBiteKcal(animal.Species))
            : double.PositiveInfinity;
        var hunting = stat == Stat.Food && Combat.Hunts(animal.Species) ? Hunting(world, animal) with { Together = PackReady(world, animal, priority) } : default;
        var ask = new Asking(amount, earn, row.Cohesion, t => KinAt(world, animal, t), best);
        var den = mind.Den;
        Func<TileId, Source?> sourceAt = stat switch
        {
            Stat.Water => t => Work.WaterAt(view, t, body),
            Stat.Food => t => FoodAt(world, animal, mind, t, hunting, smallGame: priority >= Priority.Need),
            _ => t => t == animal.Tile || t == den ? new Source(RestPerMinute(animal, t)) : null,
        };
        // Rest is here or at a den; food elsewhere is grazing, or a carcass, pile or quarry sensed (else a meat-eater roams).
        bool routeAway = CanMove(animal) && stat switch
        {
            Stat.Water => true,
            Stat.Food => row.GrazeKcalPerMinute > 0 || mind.Sightings?.Exists(s => s.Kind != SensedKind.Threat) == true,
            _ => den != null && den != animal.Tile,
        };
        // Hunting together: a pack animal whose food is due joins the food trip a packmate on its tile has set out on.
        if (stat == Stat.Food && ShunsStrangers(animal.Species) && PackmatesTrip(world, animal) is TileId joining
            && Planner.Toward(world, animal.Id, view, joining) is { } join)
            return join with { PerMinute = FoodAt(world, animal, mind, joining, hunting)?.PerMinute ?? 0 };
        var chosen = Planner.Choose(world, animal.Id, view, ask, sourceAt, routeAway, only);
        return (chosen.At == null || !KeepsIt(animal, chosen.PerMinute)) && stat == Stat.Food && CanMove(animal) && Roams(animal) && hunting.Together
            ? Roam(world, animal, view) ?? chosen : chosen;
    }

    /// Kin standing on the tile or one of the 8 around it, or crossing onto one of them: a herd
    /// spread over a few tiles while it grazes stays one herd. One crossing stands on the tile it left, so two rings are read.
    static bool KinAt(World world, Agent animal, TileId tile)
    {
        for (int dx = -2; dx <= 2; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                var standing = Nearby.At(world, new TileId(tile.X + dx, tile.Y + dy));
                for (int i = 0; i < standing.Count; i++)
                {
                    var k = standing[i];
                    if (k.Id == animal.Id || !IsKin(animal, k)) continue;
                    var at = k.Crossing is { } c ? Map.Step(c.From, c.Dir) : k.Tile;
                    if (Math.Abs(at.X - tile.X) <= 1 && Math.Abs(at.Y - tile.Y) <= 1) return true;
                }
            }
        return false;
    }

    /// Prey sense predators and people, a pack its rivals, hunters quarry, meat-eaters carcasses and piles (Noticing); true: food anew.
    static bool Sense(World world, Agent animal, HerdMind mind)
    {
        mind.Sightings?.RemoveAll(s => s.Kind is SensedKind.Threat or SensedKind.Quarry && world.Minute - s.Minute > KeepSightingMinutes);
        var behavior = BehaviorOf(animal.Species);
        bool prey = behavior == HerdBehavior.Prey, foodSeen = false;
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
        bool Quarry(Agent other) => hunts && IsQuarry(other.Species) && other.Mind is HerdMind && Sim.IsAlive(other);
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

    static bool SensePiles(World world, Agent animal, HerdMind mind, Noticing noticing)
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
    static bool SenseCaches(World world, Agent animal, HerdMind mind, Noticing noticing)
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
        && (other.Mind is HerdMind
            ? IsPrey(animal.Species) ? Flees(animal, other)
                : other.Species == animal.Species && ShunsStrangers(animal.Species) && !IsKin(animal, other)
            : Flees(animal, other) && Sim.InTheWorld(world, other));

    static bool ThreatOnTheWay(AnimalView view, List<TileId>? route, TileId at, TileId here)
    {
        foreach (var t in route ?? []) if (view.Avoids(t, here)) return true;
        return view.Threat(at);
    }
}
