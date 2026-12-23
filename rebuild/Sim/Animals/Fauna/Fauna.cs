namespace Survival;

/// An opportunist neither hunts nor holds a carcass, and eats what it finds. A forager
/// lives from a camp and carries food home.
public enum SpeciesBehavior { Prey, Pack, Solitary, Scavenger, Opportunist, Forager }

public enum Diet { Carnivore, Omnivore, Herbivore }

/// Every animal is its own agent and decides one minute at a time, in id order; a herd is its kin on its tile.
public static partial class Fauna
{
    public static SpeciesBehavior BehaviorOf(Species s) => SpeciesTable.Of(s).Behavior;

    public static bool IsPredator(Species s) => BehaviorOf(s) is SpeciesBehavior.Pack or SpeciesBehavior.Solitary or SpeciesBehavior.Scavenger;

    public static bool IsPrey(Species s) => BehaviorOf(s) == SpeciesBehavior.Prey;

    public static bool RangesNear(World world, TileId tile, Species s) =>
        Nearby.Within(world, tile, RangesNearTiles).Any(a => a.Species == s && Sim.IsAlive(a));

    const int RangesNearTiles = 10;

    /// What a pack hunts: prey but not megafauna, for the death risk a combat forecast would weigh.
    public static bool IsQuarry(Species s) => IsPrey(s) && !Population.IsMegafauna(s) && !HasHands(s);

    public static Diet DietOf(Species s) => SpeciesTable.Of(s).Diet;

    public static IReadOnlyList<Fodder> Grazes(Species s) => SpeciesTable.Of(s).Grazes;

    /// What it eats from piles and carcasses: its diet's foods, richest first.
    public static IReadOnlyList<Resource> Eats(Species s) => EatsByDiet[DietOf(s)];

    static readonly IReadOnlyDictionary<Diet, IReadOnlyList<Resource>> EatsByDiet = Content.Tables.Diets
        .ToDictionary(d => d.Key, d => (IReadOnlyList<Resource>)[.. d.Value.OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r)]);

    public const double FearDecayPerMinute = 0.015;
    /// Field metabolism over basal, at the low end of the range documentation/rebuild/2026-11-21-species-stats-research.md gives, since fights and flight charge their own.
    const double FieldMetabolismFactor = 1.6;
    /// Grazed level a kcal eaten takes off an item or a pasture field, by intake, not bulk.
    const double GrazedLevelPerKcal = 0.0001 / 60 * 110 / 13;

    /// A predator's camp is its den, where it is put unless given one; nothing else has one. It knows the land.
    public static Mind NewMind(World world, Species species, TileId tile, TileId? den = null) =>
        new() { Camp = IsPredator(species) ? den ?? tile : null, LastFedMinute = world.Minute, Memory = new NativeMemory() };

    public static IEnumerable<Agent> AnimalsAt(World world, TileId tile) =>
        Nearby.At(world, tile).Where(a => !HasHands(a));

    public static bool Fleeing(Mind mind) => mind.Steps is [{ Verb: StepVerb.Flee }, ..];

    public static bool LyingUp(Mind mind) => mind.Choice is Rest or Sleep;
    public static bool Eating(Mind mind) => mind.Choice is Eat;

    /// 0 fed to 1 starving: how far its calorie stores are from full, derived, so every minute lived costs it food.
    public static double Hunger(Agent animal)
    {
        double held = 0, capacity = 0;
        foreach (var b in animal.Members)
        {
            if (!Body.IsAlive(b)) continue;
            held += b.CaloriesKcal;
            capacity += Body.CaloriesCapacityKcal(b);
        }
        return capacity <= 0 ? 0 : Math.Clamp(1 - held / capacity, 0, 1);
    }

    public static double BurnKcalPerMinute(BodyState body) => Body.MetabolismKcalPerDay(body, FieldMetabolismFactor) / 1440;

    /// A living animal's minute: its burn, its water, rest and hunger, and mending while fed and nothing is harming it.
    internal static void Live(World world, Agent animal, BodyState body, bool sleeping, int minutes = 1)
    {
        double burn = BurnKcalPerMinute(body) * minutes;
        Body.SpendKcal(body, animal.Species, burn);
        world.Intake?.Spent(animal, burn);
        Body.LiveNeeds(body, animal.Species, sleeping, SleepFactor(animal, animal.Tile), world.Rng("body", animal.Id), minutes);
        if (Hurt(body) && Body.IsAlive(body) && Body.LethalRates(body, animal.Species) == (0, 0, 0) && body.CaloriesPct > MendMinCaloriesPct) Mend(body, animal.Species);
    }

    const double MendMinCaloriesPct = 0.10;

    /// Its store's room plus the fat and muscle lost below its kind's build: a starved wolf gorges, and the surplus goes back on.
    public static double RoomKcal(Agent animal, BodyState b) =>
        Math.Max(0, Body.CaloriesCapacityKcal(b) - b.CaloriesKcal) + Math.Max(0, SpeciesTable.Of(animal.Species).FatPct * b.WeightKg - b.FatKg) * Body.KcalPerKgFat
        + Body.LostMuscleKg(b, animal.Species) * Body.KcalPerKgMuscle;

    public static double RoomKcal(Agent animal) => animal.Members.Where(Body.IsAlive).Sum(b => RoomKcal(animal, b));

    static void Nourish(Agent animal, double kcal)
    {
        double room = RoomKcal(animal);
        if (kcal <= 0 || room <= 0) return;
        kcal = Math.Min(kcal, room);
        foreach (var b in animal.Members.Where(Body.IsAlive)) Body.Eat(b, animal.Species, kcal * RoomKcal(animal, b) / room);
    }


    /// The blood mends at this rate, whole in about three and a half calendar days: Mend runs it on the slow clock.
    public const double MendPctPerMinute = 0.0002;

    /// Days a full-depth injury takes to heal unless its species says otherwise: the old mending, 0.0002 of condition a minute.
    public const double DefaultHealDays = 1 / MendPctPerMinute / 1440;

    /// How many minutes a calm animal lives at once: nothing in them changes what it does, and it still looks about on its glances.
    public const int StrideMinutes = 5;

    /// Whole, unafraid and wanting for nothing that harms it, so its minutes differ only in how many there are.
    internal static bool IsCalm(Agent animal) => !Sim.LivesTheFullBody(animal.Species) && animal.Mind.Fear <= 0 && animal.Members is [var b]
        && b.Effects.Count == 0 && b.SprintSpentLevel <= 0 && b.CaloriesKcal > 0 && b.HydrationMl > 0 && Body.IsMended(b) && !Bleeding.IsBleeding(b);

    /// The minutes of what it is doing to live now: a stride lying, standing or grazing, else one. A stride ends on the clock's
    /// StrideMinutes, so no glance cuts one short.
    internal static int Stride(World world, Agent animal, Doing d) =>
        d.Activity is Sleep or Rest or Wait or Eat { From.Kind: LocationFeatureKind.Pool } && IsCalm(animal) ? Math.Clamp(d.MinutesLeft, 1, StrideMinutes - (int)((world.Minute - 1) % StrideMinutes)) : 1;

    internal static int Unstridden(World world, BodyState body, int minutes) => MinutesSince(world, body.StrideLivedThroughMinute, minutes);

    static int MinutesSince(World world, long livedThroughMinute, int minutes) =>
        (int)Math.Clamp(world.Minute + minutes - 1 - livedThroughMinute, 0, minutes);

    /// Asleep while it sleeps. In a fight the dead stay listed for the aftermath, because units name members by index.
    public static StopReason? Tick(World world, Agent animal, List<WorldEvent> events, Activity? doing = null, int minutes = 1)
    {
        var mind = animal.Mind;
        FearOfFlame(world, animal, mind);
        bool anyDied = false, anyHurt = false;
        foreach (var body in animal.Members)
        {
            if (world.Minute + minutes - 1 <= body.WoundsLivedThroughMinute) continue;
            int due = MinutesSince(world, Math.Max(body.WoundsLivedThroughMinute, body.StrideLivedThroughMinute), minutes);
            body.WoundsLivedThroughMinute = Math.Max(body.WoundsLivedThroughMinute, world.Minute);
            if (body.Effects.Count > 0 || body.SprintSpentLevel > 0 || Bleeding.IsBleeding(body)) Body.TickWounds(body, world.Rng("body", animal.Id));
            if (due > 0 && Body.IsAlive(body)) Live(world, animal, body, doing is Sleep, due);
            // Dead of thirst its brain is gone, not mending: dead whether or not it reads as hurt.
            if (!Body.IsAlive(body)) anyDied = true;
            else
            {
                Body.ForgetHealedAttacker(body);
                anyHurt |= Hurt(body);
            }
        }
        if (!anyHurt && !anyDied || Combat.EncounterOf(world, animal.Id) != null) return null;
        if (anyDied)
        {
            foreach (var body in animal.Members.Where(b => !Body.IsAlive(b)).ToList())
            {
                var cause = body.WoundedBy is Cause w ? new Cause(w.Who, $"wounds from {w.What}") : Body.CauseOfDeath(body);
                Body.MarkDead(body, world.Minute, cause);
                Combat.LeaveCarcass(world, animal.Tile, animal.Species, body, cause);
                events.Add(new Killed(world.Minute, animal.Id, animal.Species, body.WeightKg, animal.Tile, By: cause.Who));
                animal.Members.Remove(body);
            }
            if (animal.Members.Count == 0)
            {
                Agents.Remove(world, animal.Id);
                return StopReason.Died;
            }
        }
        return null;
    }

    static bool Hurt(BodyState body) => !Body.IsMended(body);

    static void Mend(BodyState body, Species species)
    {
        if (body.BloodPct < 1) body.BloodPct = Math.Min(1, body.BloodPct + MendPctPerMinute * SlowClock.Factor);
        Body.Heal(body, SlowClock.Factor / 1440, SpeciesTable.Of(species).Healing);
    }


    internal static readonly ActivityDef[] Activities =
    [
        new ActivityDef<Hunt>("hunt")
        {
            Refuse = Refusal,
            Begin = (world, h, events) => new Begun(Minutes: Begin(world, h, events)),
            Holds = Hold.Fighting,
            Page = _ => "hunt",
        },
    ];

    /// Any agent of another kind is quarry to a body whose gut takes meat; its own kind it never hunts.
    public static Refusal? Refusal(World world, Hunt hunt)
    {
        var hunter = world.Agent(hunt.Who);
        if (hunt.Prey == hunt.Who || !world.Agents.TryGetValue(hunt.Prey, out var prey) || prey.Tile != hunter.Tile || !Sim.IsAlive(prey))
            return new("no such quarry here");
        if (prey.Species == hunter.Species) return new("it hunts none of its own kind", Never: true);
        if (!Eats(hunter.Species).Contains(Resource.RawMeat)) return new("its gut takes no meat", Never: true);
        return Combat.EncounterOf(world, hunt.Prey) != null ? new("already fighting") : null;
    }

    /// Hands: tools, a pack, a weapon, a fire; and to an animal, a person.
    public static bool HasHands(Agent a) => HasHands(a.Species);

    public static bool HasHands(Species s) => SpeciesTable.Of(s).Abilities.HasFlag(Ability.Hands);

    /// By the hunter's body: hands stalk the weakest of a herd with a weapon; a body without them hunts as its side does.
    static int Begin(World world, Hunt h, List<WorldEvent> events) => HasHands(world.Agent(h.Who))
        ? StalkWithAWeapon(world, h, events)
        : PackHunt(world, world.Agent(h.Who), world.Agent(h.Prey), events);

    /// The player's stalk lasts this minute of setting out, and their Fight rounds are the stalk; anyone else's is fought headless.
    static int StalkWithAWeapon(World world, Hunt h, List<WorldEvent> events)
    {
        var hunter = world.Agent(h.Who);
        var enc = BeginHunt(world, h.Who, Weakest(world, world.Agent(h.Prey)).Id, Combat.BestWeapon(hunter), events);
        if (h.Who == AgentId.Player) return 1;
        Combat.ResolveHeadless(world, enc, events);
        return Math.Max(1, enc.Rounds);
    }

    /// The least fit of this one's herd of its kind, since the hunt was weighed on its kind, the lower id on a tie.
    internal static Agent Weakest(World world, Agent prey) => Combat.Side(world, prey).Where(a => a.Species == prey.Species)
        .OrderBy(a => Body.Fitness(a.Body, a.Species)).ThenBy(a => a.Id).First();

    /// A minute's eating where food lies, from the one thing it eats at. False, and nothing eaten, where a new meal would be refused.
    internal static bool FeedMinute(World world, Agent animal, LocationFeature from, List<WorldEvent> events, int minutes = 1)
    {
        if (from.Kind == LocationFeatureKind.Pool) return Graze(world, animal, minutes);
        if (FeedRefusal(world, animal, from) != null) return false;
        Action feed = from.Kind switch
        {
            LocationFeatureKind.Carcass => () => TearAt(world, animal, from, events),
            LocationFeatureKind.Body => () => PickAt(world, animal, new AgentId(from.Index)),
            LocationFeatureKind.Cache => () => BiteAt(world, animal, new CacheId(from.Index), events),
            LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack => () => BiteAt(world, animal, null, events),
            LocationFeatureKind.Pool or LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
                or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => throw new ArgumentException($"Nothing to eat at a {from.Kind}", nameof(from)),
        };
        feed();
        return true;
    }

    /// Nothing on it its body eats, people or a fire it will not come at, or the thing's own conditions.
    internal static Refusal? FeedRefusal(World world, Agent animal, LocationFeature from) => from.Kind switch
    {
        LocationFeatureKind.Pool => GrazeRefusal(world, animal),
        LocationFeatureKind.Carcass => Carcasses.Find(world, from.Tile, from.Index) is not { } c || Remains.MeatKg(world, from.Tile, c) <= 0
            ? new("no meat left on it") : KeptOff(world, animal) ?? Conditions.Refusal(world, animal.Id, from),
        LocationFeatureKind.Body => BehaviorOf(animal.Species) != SpeciesBehavior.Opportunist ? new("it does not pick at a body", Never: true)
            : !(world.Agents.TryGetValue(new AgentId(from.Index), out var d) && d.Tile == animal.Tile && Pickable(world, d)) ? new("no flesh left on it")
            : KeptOff(world, animal) ?? Conditions.Refusal(world, animal.Id, from),
        LocationFeatureKind.Cache => StoreRefusal(world, animal, from, new CacheId(from.Index)),
        LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack => StoreRefusal(world, animal, from, null),
        LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Bedding or LocationFeatureKind.Snare or LocationFeatureKind.Grave => new("nothing to eat there", Never: true),
    };

    static Refusal? StoreRefusal(World world, Agent animal, LocationFeature from, CacheId? cache)
    {
        if (StoreContents(world, animal.Tile, cache) is not { } store || !EatsFrom(store, animal)) return new("nothing in it it eats");
        return KeptOff(world, animal) ?? Conditions.Refusal(world, animal.Id, from);
    }

    /// What it takes, and the pool grazed down by it: each item by all of it, each pasture field by its share of what is left.
    static bool Graze(World world, Agent animal, int minutes)
    {
        if (GrazeHere(world, animal) is not { } graze || PoolRefusal(world, animal) != null) return false;
        var body = animal.Body;
        double kcal = Math.Min(graze.PerMinute * minutes, RoomKcal(animal, body));
        if (kcal <= 0) return true;
        Body.Eat(body, animal.Species, kcal);
        world.Intake?.Took(animal, IntakeKind.Grazed, kcal, null);
        animal.Mind.LastFedMinute = world.Minute;
        if (ForageHere(world, animal.Tile) is not (PoolId id, ForagePool pool)) return true;
        var eats = Grazes(animal.Species);
        double fieldsLeft = 0;
        for (int i = 0; i < eats.Count; i++) fieldsLeft += pool.Pasture.Of(eats[i]) * (1 - Pools.GrazedLevel(world, id, eats[i]));
        for (int i = 0; i < eats.Count; i++)
        {
            var f = eats[i];
            if (!Grows(pool, f)) continue;
            double level = Pools.GrazedLevel(world, id, f);
            if (level >= 0.95) continue;
            double share = f.Field != null ? pool.Pasture.Of(f) * (1 - level) / fieldsLeft : 1;
            Pools.SetGrazed(world, id, f, Math.Min(1.0, level + kcal * share * GrazedLevelPerKcal * (1 - level)));
        }
        return true;
    }

    /// A forecast: the kcal a minute's grazing pays it where it stands.
    public static Source? GrazeHere(World world, Agent animal) => GrazeAt(world, animal, animal.Tile);

    /// Its full rate by what is left of the forage it grazes, times min(1, capacity / load); null where nothing it eats grows.
    static Source? GrazeAt(World world, Agent animal, TileId tile)
    {
        double rate = SpeciesTable.Of(animal.Species).GrazeKcalPerMinute;
        var eats = Grazes(animal.Species);
        if (rate <= 0 || eats.Count == 0 || ForageHere(world, tile) is not (PoolId id, ForagePool pool)) return null;
        // Read on every tile a food plan weighs, so summed, not listed, and indexed, since an interface's enumerator is boxed.
        double held = 0, leftHeld = 0;
        bool fields = false;
        var worked = Pools.StateOf(world, id) as ForageState;
        for (int i = 0; i < eats.Count; i++)
        {
            double weight = eats[i].Field != null ? pool.Pasture.Of(eats[i]) : Grows(pool, eats[i]) ? 1 : 0;
            if (weight <= 0) continue;
            fields |= eats[i].Field != null;
            held += weight;
            leftHeld += weight * (1 - Pools.GrazedLevel(worked, eats[i], world.Minute));
        }
        if (leftHeld <= 0) return null;
        double left = leftHeld / held;
        double capacity = TileCapacity(fields ? pool.Density * held : pool.Density / MeanForageDensity(world), left);
        return new Source(rate * left * Math.Min(1, capacity / Load(world, animal, tile, eats, pool)));
    }

    static bool Grows(ForagePool pool, Fodder f)
    {
        if (f.Field != null) return pool.Pasture.Of(f) > 0;
        for (int i = 0; i < pool.Items.Count; i++) if (pool.Items[i].Resource == f.Item) return true;
        return false;
    }

    /// The intake a tile of average forage holds: twenty caribou's intake, about three mammoths'.
    const double AverageTileKcalPerMinute = 260;

    /// The intake a tile holds, times what is left of what this grazer eats there. Richness: density times a herbivore's pasture, or against the valley's mean for an omnivore.
    static double TileCapacity(double richness, double left) => AverageTileKcalPerMinute * richness * left;

    /// The mean forage density over the valley's open land, ungrazed. Fixed at generation, so worked out once and never saved.
    static double MeanForageDensity(World world)
    {
        if (world.MeanForageDensityCache is { } mean) return mean;
        double sum = 0;
        int count = 0;
        foreach (var t in Population.OpenLand(world))
            if (ForageHere(world, t) is (_, ForagePool p)) { sum += p.Density; count++; }
        return (world.MeanForageDensityCache = count > 0 ? sum / count : 1).Value;
    }

    /// A grazer's intake as load on a tile: its species' rate scaled by its weight against the species', to the 3/4 power.
    static double Intake(Agent a)
    {
        var row = SpeciesTable.Of(a.Species);
        return row.GrazeKcalPerMinute * Math.Pow(a.Body.WeightKg / row.WeightKg, 0.75);
    }

    /// Its intake and that of the living on and stepping onto the tile that graze what it would there.
    static double Load(World world, Agent animal, TileId tile, IReadOnlyList<Fodder> eats, ForagePool pool)
    {
        Span<bool?> sharesBySpecies = stackalloc bool?[SpeciesCount];
        double load = Intake(animal) + LoadOn(world, animal, tile, tile, eats, pool, sharesBySpecies);
        foreach (var d in Map.Directions) load += LoadOn(world, animal, Map.Step(tile, d), tile, eats, pool, sharesBySpecies);
        if (tile == animal.Tile || SpeciesTable.Of(animal.Species).Cohesion <= 0) return load;
        // Its herd goes where it goes: on a tile it weighs going to, their intake is there too.
        var with = Nearby.At(world, animal.Tile);
        for (int i = 0; i < with.Count; i++)
            if (with[i].Id != animal.Id && with[i].Tile == animal.Tile && with[i].Crossing == null && Company.IsKin(animal, with[i])) load += Intake(with[i]);
        return load;
    }

    static readonly int SpeciesCount = Enum.GetValues<Species>().Max(s => (int)s) + 1;

    static double LoadOn(World world, Agent animal, TileId on, TileId tile, IReadOnlyList<Fodder> eats, ForagePool pool, Span<bool?> sharesBySpecies)
    {
        var here = Nearby.At(world, on);
        double load = 0;
        for (int i = 0; i < here.Count; i++)
        {
            var other = here[i];
            if (other.Id == animal.Id) continue;
            var row = SpeciesTable.Of(other.Species);
            if (row.GrazeKcalPerMinute <= 0
                || !(other.Crossing is { } c ? Map.Step(c.From, c.Dir) == tile : other.Tile == tile) || !Sim.IsAlive(other)) continue;
            if (sharesBySpecies[(int)other.Species] ??= Shares(eats, row.Grazes, pool)) load += Intake(other);
        }
        return load;
    }

    static bool Shares(IReadOnlyList<Fodder> eats, IReadOnlyList<Fodder> theirs, ForagePool pool)
    {
        for (int i = 0; i < eats.Count; i++)
            if (Grows(pool, eats[i]))
                for (int j = 0; j < theirs.Count; j++) if (theirs[j] == eats[i]) return true;
        return false;
    }

    internal static (PoolId, ForagePool)? ForageHere(World world, TileId tile) =>
        Pools.At(world, tile) is [ForagePool pool, ..] ? (new PoolId(tile, 0), pool) : null;

    static Refusal? GrazeRefusal(World world, Agent animal)
    {
        if (GrazeHere(world, animal) == null) return new("nothing here it eats");
        return PoolRefusal(world, animal);
    }

    static Refusal? PoolRefusal(World world, Agent animal) =>
        ForageHere(world, animal.Tile) is (PoolId id, _) && Grazes(animal.Species).Count > 0
            ? Conditions.Refusal(world, animal.Id, new LocationFeature(LocationFeatureKind.Pool, id.Tile, id.Index)) : null;

    /// Defending a kill: the one hunted, then each of its side holding it bold enough toward the hunter, up to MaxHunters, each coming in with its boldness past even.
    const double EvenBoldness = 0.5;

    static List<Fighter> Defenders(World world, Agent animal, Agent hunter)
    {
        var defenders = new List<Fighter>();
        foreach (var a in Combat.Side(world, animal))
        {
            if (a.Id != animal.Id && (defenders.Count >= MaxHunters || !HoldsAKill(world, a))) continue;
            double bold = Combat.BoldnessToward(world, a, hunter);
            if (a.Id == animal.Id || bold >= EvenBoldness) defenders.Add(new Fighter(a.Id) { BoldnessDelta = bold - EvenBoldness });
        }
        return defenders;
    }

    /// Defending a kill: a predator attending a carcass with meat on its tile.
    public static bool HoldsAKill(World world, Agent animal) =>
        IsPredator(animal.Species) && MeatHere(world, animal.Tile) > 0 && Attending(world, animal, animal.Mind);

    public const double AfraidLevel = 0.5;

    /// As much as a flame on its tile deters it; a fight weighs the fire its own way.
    static void FearOfFlame(World world, Agent animal, Mind mind)
    {
        if (world.Fires.Count == 0 || !IsPredator(animal.Species) || Combat.EncounterOf(world, animal.Id) != null) return;
        const double OnItsTileM = 0;
        double fright = Combat.FireDeterrence(SpeciesTable.Of(animal.Species), Fire.FlamesOn(world, animal.Tile).Select(f => (f.IntensityPct, OnItsTileM)));
        mind.Fear = Math.Max(mind.Fear, Math.Min(1, fright));
    }

    internal static bool Attending(World world, Agent a, Mind mind) =>
        mind.Fear <= AfraidLevel && !Fleeing(mind) && Combat.EncounterOf(world, a.Id) == null;

    /// None over what the viewer made, which a kill is not, or a living one, which is met in an encounter; fire works through fear.
    internal static HashSet<AgentId> Occupants(World world, LocationFeature t, AgentId viewer)
    {
        if (t.Kind == LocationFeatureKind.Agent || MadeBy(world, t) == viewer) return [];
        var occupants = new HashSet<AgentId>();
        foreach (var a in Nearby.At(world, t.Tile))
            if (IsPredator(a.Species) && Sim.IsAlive(a) && !Ours(world, a, viewer) && Attending(world, a, a.Mind)) occupants.Add(a.Id);
        return occupants;
    }

    static bool Ours(World world, Agent a, AgentId viewer) =>
        a.Id == viewer || world.Agents.TryGetValue(viewer, out var them) && Company.IsKin(them, a);

    static AgentId? MadeBy(World world, LocationFeature t) => t.Kind switch
    {
        LocationFeatureKind.Pile => world.Tiles.GetValueOrDefault(t.Tile)?.PileCause?.Who,
        LocationFeatureKind.Fire => world.Fires.GetValueOrDefault(new FireId(t.Index))?.Cause?.Who,
        LocationFeatureKind.Shelter => Shelters.At(world, t.Tile)?.Cause?.Who,
        LocationFeatureKind.Cache => Caches.Find(world, new CacheId(t.Index))?.Cause?.Who,
        LocationFeatureKind.Snare => world.Snares.GetValueOrDefault(new SnareId(t.Index))?.SetBy,
        LocationFeatureKind.Bedding => world.Beddings.GetValueOrDefault(t.Tile)?.Cause.Who,
        LocationFeatureKind.Grave => world.Graves.GetValueOrDefault(new AgentId(t.Index))?.Cause.Who,
        LocationFeatureKind.Carcass => null, // a kill, which a pack takes from its killer
        LocationFeatureKind.Agent or LocationFeatureKind.Body or LocationFeatureKind.Pool or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Rack => null,
    };

    public static double MeatHere(World world, TileId tile) =>
        world.Tiles.GetValueOrDefault(tile)?.Carcasses?.Sum(c => Remains.MeatKg(world, tile, c)) ?? 0;

    internal const double FeedKgPerMinute = 0.1;

    internal static double WantKg(Agent animal) => Math.Min(RoomKcal(animal) / MeatKcalPerKg, FeedKgPerMinute * animal.Members.Count);

    static void Fed(World world, Agent animal, double kcal)
    {
        Nourish(animal, kcal);
        if (kcal > 0) animal.Mind.LastFedMinute = world.Minute;
    }

    static void TearAt(World world, Agent animal, LocationFeature from, List<WorldEvent> events)
    {
        if (Carcasses.Find(world, from.Tile, from.Index) is not { } c) return;
        double kg = Carcasses.EatMeat(c, animal.Species, WantKg(animal));
        if (kg > 0)
        {
            world.Intake?.Took(animal, IntakeKind.Carcass, kg * MeatKcalPerKg, c.Cause);
            Snares.Taken(world, animal, c.Id, events);
        }
        Fed(world, animal, kg * MeatKcalPerKg);
    }

    static void PickAt(World world, Agent animal, AgentId body)
    {
        double kg = Remains.Pick(world, body, animal.Species, WantKg(animal));
        if (kg > 0) world.Intake?.Took(animal, IntakeKind.Remains, kg * MeatKcalPerKg, null);
        Fed(world, animal, kg * MeatKcalPerKg);
    }

    static void BiteAt(World world, Agent animal, CacheId? cache, List<WorldEvent> events)
    {
        if (cache is CacheId id && Caches.BreakInLeft(world, world.Caches[id], animal) > 0)
        {
            Caches.BreakIn(world.Caches[id]);
            return;
        }
        double kcal = 0;
        foreach (var (r, kg) in Bite(StoreContents(world, animal.Tile, cache)!, animal, RoomKcal(animal), animal.Members.Count))
        {
            double got = Items.TakeFrom(world, animal.Id, cache, r, kg, events) * Items.Resources[r].KcalPerKg;
            kcal += got;
            if (got > 0) world.Intake?.Took(animal, IntakeKind.Store, got, null);
        }
        Fed(world, animal, kcal);
    }

    /// A minute's take at a pile or cache, richest first, up to FeedKgPerMinute a head and roomKcal: StoreAt and FeedMinute both read it.
    static List<(Resource Resource, double Kg)> Bite(Inventory pile, Agent animal, double roomKcal, int heads = 1)
    {
        var bite = new List<(Resource, double)>();
        double kgLeft = FeedKgPerMinute * heads;
        foreach (var r in Eats(animal.Species))
        {
            if (kgLeft <= 0 || roomKcal <= 0) break;
            double kcalPerKg = Items.Resources[r].KcalPerKg, kg = Math.Min(Math.Min(kgLeft, Items.Have(pile, r)), roomKcal / kcalPerKg);
            if (kg <= 0) continue;
            bite.Add((r, kg));
            kgLeft -= kg;
            roomKcal -= kg * kcalPerKg;
        }
        return bite;
    }

    internal static bool EatsFrom(Inventory? store, Agent animal) => store != null && Bite(store, animal, double.PositiveInfinity).Count > 0;

    internal static Inventory? StoreContents(World world, TileId tile, CacheId? cache) =>
        cache is CacheId id ? Caches.Find(world, id)?.Contents : Stations.ExposedFood(world, tile);

    static IEnumerable<(LocationFeature Feature, CacheId? Cache)> StoresOn(World world, Agent animal, TileId tile)
    {
        if ((LocationFeatures.PileAt(world, tile) ?? Stations.FeatureWith(world, tile, Eats(animal.Species))) is LocationFeature pile) yield return (pile, null);
        foreach (var id in Caches.At(world, tile)) yield return (new LocationFeature(LocationFeatureKind.Cache, tile, id.Value), id);
    }

    /// Why it would eat at no pile or cache on its tile.
    static Refusal? StoreRefusal(World world, Agent animal)
    {
        var stores = StoresOn(world, animal, animal.Tile).ToList();
        if (stores.Count == 0) return new("nothing here it can reach to eat");
        var eaten = stores.Where(s => EatsFrom(StoreContents(world, animal.Tile, s.Cache), animal)).ToList();
        if (eaten.Count == 0) return new("nothing in the pile or cache it eats");
        if (KeptOff(world, animal) is { } kept) return kept;
        Refusal? first = null;
        foreach (var s in eaten)
        {
            var barred = Conditions.Refusal(world, animal.Id, s.Feature);
            if (barred == null) return null;
            first ??= barred;
        }
        return first;
    }

    /// Food on its tile is gone for while the people there or a fire nobody tends keep it off: Combat.WouldFeedOn.
    static Refusal? KeptOff(World world, Agent animal)
    {
        if (Combat.WouldFeedOn(world, animal, animal.Tile)) return null;
        return Combat.ResolveOnTile(world, animal, animal.Tile) != null
            ? new("people it will not come at are here") : new("a fire it will not come near burns here");
    }

    internal static double MeatKcalPerKg => Items.Resources[Resource.RawMeat].KcalPerKg;

    static IEnumerable<Carcass> Edible(World world, Agent animal) =>
        (world.Tiles.GetValueOrDefault(animal.Tile)?.Carcasses ?? []).Where(c => Remains.MeatKg(world, animal.Tile, c) > 0
            && Conditions.Refusal(world, animal.Id, new LocationFeature(LocationFeatureKind.Carcass, animal.Tile, c.Id)) == null);

    /// A body lying with flesh on it, never the player's, which the run's end shows whole.
    internal static bool Pickable(World world, Agent d) => d.Id != AgentId.Player && Remains.LiesAsBody(d) && Remains.StageOf(world, d) == RemainsStage.Flesh;

    static IEnumerable<AgentId> PickableBodies(World world, Agent animal) =>
        Nearby.At(world, animal.Tile).Where(d => Pickable(world, d)
            && Conditions.Refusal(world, animal.Id, LocationFeatures.OfAgent(world, d.Id)) == null).Select(d => d.Id);

    /// Flesh here it would come to by Combat.WouldFeedOn: a kill, or a body for an opportunist.
    public static bool CanFeed(World world, Agent animal) =>
        (Edible(world, animal).Any() || BehaviorOf(animal.Species) == SpeciesBehavior.Opportunist && PickableBodies(world, animal).Any())
        && Combat.WouldFeedOn(world, animal, animal.Tile);


    /// The hunters against the quarry's lead and a few of its herd; noticed prey start alert at range.
    internal static int PackHunt(World world, Agent pack, Agent prey, List<WorldEvent> events)
    {
        if (HasHands(prey)) return ComeFor(world, pack, prey, events);
        var hunters = Hunters(world, pack).Select(a => new Fighter(a.Id)).ToList();
        bool noticed = PreyNotices(world, pack, prey);
        var defenders = Combat.SendSide(world, prey.Id).Where(d => !hunters.Exists(h => h.Agent == d.Agent)).ToList();
        var enc = Combat.Create(world, hunters, defenders, pack.Tile, noticed ? 15 : 5, Awareness.Engaged,
            noticed ? Awareness.Alert : Awareness.Unaware, events: events);
        Combat.ResolveHeadless(world, enc, events);
        return Math.Max(1, enc.Rounds);
    }

    /// Hunting together: the one that starts it, then each of its side whose own food priority agrees and that is not afraid.
    internal static List<Agent> Hunters(World world, Agent lead)
    {
        var hunters = new List<Agent> { lead };
        foreach (var a in HuntingSide(world, lead).Skip(1))
            if (hunters.Count < MaxHunters && FoodDue(a) && a.Mind.Fear <= AfraidLevel) hunters.Add(a);
        return hunters;
    }

    static IEnumerable<Agent> HuntingSide(World world, Agent lead) => Combat.Side(world, lead).Where(a => a == lead || Combat.Hunts(a.Species));

    public static bool FoodDue(Agent a) => Priorities.FoodPriority(a, seeingTo: a.Mind.Plan?.Goal == Goal.Food) >= Priority.Need;

    public const int MaxHunters = 6;

    /// While at least half its kind is about by the sky and the sun, in a den too: it wakes to the day outside.
    public static bool ActiveNow(World world, Species s) => ActivityPct(world, s, world.Minute) >= ActivePct;

    /// Minutes from now to the first minute in its hours, up to most; most when in them now or none come sooner.
    public static int MinutesUntilActive(World world, Species s, int most)
    {
        if (ActiveNow(world, s)) return most;
        for (int m = 1; m < most; m++)
            if (ActivityPct(world, s, world.Minute + m) >= ActivePct) return m;
        return most;
    }

    const double ActivePct = 0.5, OffHoursActivityPct = 0.25, MiddayLullLevel = 0.4;

    public static double ActivityPct(World world, Species s, long minute) => SpeciesTable.Of(s).Activity switch
    {
        ActivityPattern.Diurnal => Weather.IsDarkOut(world, minute) ? 0 : 1 - MiddayLullLevel * Sun.ClimbLevel(minute),
        ActivityPattern.Midday => Weather.IsDarkOut(world, minute) ? 0 : Sun.ClimbLevel(minute),
        ActivityPattern.Nocturnal => Weather.IsDarkOut(world, minute) ? 1 : OffHoursActivityPct,
        ActivityPattern.Crepuscular => Sun.IsNearHorizon(minute, SleepDebt.WakingDayMinutes(SpeciesTable.Of(s))) ? 1 : OffHoursActivityPct,
    };

    const int AmbushFromM = 5;

    /// One who saw the pack coming meets it ready at the grid's edge; anyone else is ambushed.
    static int ComeFor(World world, Agent pack, Agent person, List<WorldEvent> events)
    {
        double delta = Combat.BoldnessToward(world, pack, person) - 0.5;
        var hunters = HuntingSide(world, pack).Take(MaxHunters).Select(a => new Fighter(a.Id) { BoldnessDelta = delta }).ToList();
        bool ready = SawItComing(world, person, pack);
        var enc = Combat.Create(world, [new Fighter(person.Id) { Weapon = Combat.BestWeapon(person) }], hunters, person.Tile, AmbushFromM,
            ready ? Awareness.Engaged : Awareness.Unaware, Awareness.Engaged, ready ? Opening.Approach : Opening.Ambush, events);
        if (person.Id == AgentId.Player) return 1;
        Combat.ResolveHeadless(world, enc, events);
        return Math.Max(1, enc.Rounds);
    }

    static bool SawItComing(World world, Agent person, Agent animal) =>
        Sim.Looks(person, Sim.ActivityOf(person))
        && Memories.LastSeenMinute(person, animal.Id) is long seen && world.Minute - seen <= Memories.GlanceMinutes;

    /// More eyes in its herd notice more; a bigger pack is harder to hide.
    public static bool PreyNotices(World world, Agent predator, Agent prey)
    {
        var preyMind = prey.Mind;
        double vigilance = 0.5 + Math.Log(Combat.Side(world, prey).Count + 1) * 0.25;
        vigilance *= Fleeing(preyMind) ? Noticing.FleeingAttentionFactor : LyingUp(preyMind) ? Noticing.LyingUpAttentionFactor : 1.0;
        if (!Fleeing(preyMind) && LyingUp(preyMind) && world.Minute - preyMind.FledMinute < JustRanMinutes) vigilance *= Noticing.JustRanAttentionFactor;
        if (!ActiveNow(world, prey.Species)) vigilance *= Noticing.OffHoursAttentionFactor;
        double stealth = 0.5 - Combat.Side(world, predator).Count * 0.02, hunger = Hunger(predator);
        if (hunger > 0.7) stealth += 0.15;
        if (hunger > 0.9) stealth += 0.15;
        stealth *= SpeciesTable.Of(predator.Species).StealthFactor;
        stealth = Math.Max(0.2, stealth);
        var rng = world.Rng("animal", prey.Id);
        return rng.NextDouble() * vigilance > rng.NextDouble() * stealth;
    }

    /// Every fighter, and kin that watched: fear by how it went. One the Sim decides for runs from its foes if it scattered, or,
    /// not a predator, did not win; own is how the fight ended for it.
    internal static void AfterEncounter(World world, AgentId id, CombatResult own, IReadOnlyList<Agent> foes)
    {
        if (!world.Agents.TryGetValue(id, out var agent)) return;
        var mind = agent.Mind;
        mind.LastEncounterMinute = world.Minute;
        mind.Fear = Math.Max(mind.Fear, Combat.FearAfter(own));
        bool scattered = own is CombatResult.Fled or CombatResult.AnimalDisengaged;
        if (scattered || (!IsPredator(agent.Species) && own != CombatResult.Victory)) Minds.Run(world, agent, foes);
    }

    public const int JustRanMinutes = 30;

    /// It runs from these as it last saw them, and they stand as a threat for JustRanMinutes wherever it next sees them.
    /// None left, it has nothing to run from.
    public static void StartFleeing(World world, Agent agent, IReadOnlyList<Agent> from)
    {
        if (from.Count == 0) return;
        Ran(world, agent, from);
        PlanRunner.FleeFrom(agent.Mind, from[0].Tile);
    }

    /// It ran from these, the first of them a threat for JustRanMinutes wherever it next sees it; its flee is its own to start.
    public static void Ran(World world, Agent agent, IReadOnlyList<Agent> from)
    {
        if (from.Count == 0) return;
        Memories.Ran(world, agent, from);
        agent.Mind.FledFrom = from[0].Id;
        agent.Mind.FledMinute = world.Minute;
    }

    /// A wounded animal the player saw get away bolts from those who hurt it.
    internal static void Escaped(World world, AgentId id, IReadOnlyList<Agent> from) => StartFleeing(world, world.Agent(id), from);



    public const int HuntStartDistanceM = 34;

    /// The hunter Engaged, the animal and a few of its herd Unaware, or Alert if already running.
    public static Encounter BeginHunt(World world, AgentId hunter, AgentId animal, Gear? weapon = null, List<WorldEvent>? events = null)
    {
        var prey = world.Agent(animal);
        var mind = prey.Mind;
        var hunterAgent = world.Agent(hunter);
        if (hunterAgent.Tile != prey.Tile) throw new ArgumentException($"{animal} is on {prey.Tile}, not {hunterAgent.Tile}");
        var awareness = Fleeing(mind) ? Awareness.Alert : Awareness.Unaware;
        double watchfulness = SightingDetectionFactor(world, hunter, animal);
        var animals = HoldsAKill(world, prey) ? Defenders(world, prey, hunterAgent) : Combat.SendSide(world, animal);
        animals = animals.Select(f => f with { DetectionFactor = watchfulness }).ToList();
        return Combat.Create(world, [new Fighter(hunter) { Weapon = weapon }], animals,
            prey.Tile, HuntStartDistanceM, Awareness.Engaged, awareness, events: events);
    }

    /// What it last chose stands for the activity and its learned fear for nervousness; one factor of the matching pool is picked at random.
    public static double SightingDetectionFactor(World world, AgentId hunter, AgentId animal)
    {
        var agent = world.Agent(animal);
        var mind = agent.Mind;
        var pool = Combat.WoundLevel(agent.Body) > 0.05 ? Sightings.Wounded
            : Fleeing(mind) || mind.Fear > 0.7 ? Sightings.Alert
            : Eating(mind) ? Sightings.Grazing
            : LyingUp(mind) ? Sightings.Resting
            : Sightings.Moving;
        return pool[world.Rng("combat", hunter).NextInt(pool.Count)];
    }

    static readonly SightingPools Sightings = Content.Tables.Sightings;
}

public sealed record SightingPools(IReadOnlyList<double> Grazing, IReadOnlyList<double> Resting, IReadOnlyList<double> Wounded,
    IReadOnlyList<double> Alert, IReadOnlyList<double> Moving);
