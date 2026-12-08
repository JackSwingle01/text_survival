namespace Survival;

/// An opportunist (ravens, foxes) neither hunts nor holds a carcass, and eats what it finds (Scavenging.cs). A forager (people)
/// lives from a camp and carries food home.
public enum SpeciesBehavior { Prey, Pack, Solitary, Scavenger, Opportunist, Forager }

public enum Diet { Carnivore, Omnivore, Herbivore }

/// What an animal is seen doing, in one word (Fauna.ActivityOf): what a player times a hunt or an escape by.
public enum SeenActivity { Resting, Grazing, Hunting, Traveling }

/// Every animal is its own agent and decides one minute at a time, in id order; a herd is its kin on its tile.
public static partial class Fauna
{
    public static SpeciesBehavior BehaviorOf(Species s) => SpeciesTable.Of(s).Behavior;

    public static bool IsPredator(Species s) => BehaviorOf(s) is SpeciesBehavior.Pack or SpeciesBehavior.Solitary or SpeciesBehavior.Scavenger;

    public static bool IsPrey(Species s) => BehaviorOf(s) == SpeciesBehavior.Prey;

    /// What a pack hunts: prey but not megafauna, for the death risk a combat forecast would weigh.
    public static bool IsQuarry(Species s) => IsPrey(s) && !Population.IsMegafauna(s) && !HasHands(s);

    public static Diet DietOf(Species s) => SpeciesTable.Of(s).Diet;

    public static IReadOnlyList<Resource> Grazes(Species s) => SpeciesTable.Of(s).Grazes;

    /// What it eats from piles and carcasses: its diet's foods (species.json "diets"), richest first.
    public static IReadOnlyList<Resource> Eats(Species s) => EatsByDiet[DietOf(s)];

    static readonly IReadOnlyDictionary<Diet, IReadOnlyList<Resource>> EatsByDiet = Content.Tables.Diets
        .ToDictionary(d => d.Key, d => (IReadOnlyList<Resource>)[.. d.Value.OrderByDescending(r => Items.Resources[r].KcalPerKg).ThenBy(r => r)]);

    const double FearDecayPerMinute = 0.015;
    /// Field metabolism over basal: 1.6-3 times (research §1; Nagy 1999), the low end, since fights and flight charge their own.
    const double FieldMetabolismFactor = 1.6;
    /// Grazed level a kcal eaten takes off a resource (0.0001 a kg-hour at 110 kg and 13 kcal a minute): by intake, not bulk.
    const double GrazedLevelPerKcal = 0.0001 / 60 * 110 / 13;
    /// Long enough for any crossing: a crossing ends itself on arrival.
    const int UntilArrived = int.MaxValue;

    /// A predator dens (its camp) where it is put unless given a den; nothing else has one. It knows the land (NativeMemory).
    public static Mind NewMind(World world, Species species, TileId tile, TileId? den = null) =>
        new() { Camp = IsPredator(species) ? den ?? tile : null, LastFedMinute = world.Minute, Memory = new NativeMemory() };

    public static IEnumerable<Agent> AnimalsAt(World world, TileId tile) =>
        Nearby.At(world, tile).Where(a => !HasHands(a));

    public static bool Fleeing(Mind mind) => mind.Steps is [{ Verb: StepVerb.Flee }, ..];

    public static bool LyingUp(Mind mind) => mind.Choice is Rest;
    public static bool Eating(Mind mind) => mind.Choice is Eat;
    /// Eating anything but forage: at a kill, a body or a store, where company does not draw it off (Together).
    static bool Feeding(Mind mind) => mind.Choice is Eat { From.Kind: not LocationFeatureKind.Pool };

    /// Every choice Decide makes, as the word a watcher reads it by; a flight is a Travel. Null before its first choice.
    public static SeenActivity? ActivityOf(Mind mind) => mind.Choice switch
    {
        null => null,
        Survival.Rest or Survival.Wait => SeenActivity.Resting,
        Eat or Drink => SeenActivity.Grazing,
        Hunt or HuntSmallGame => SeenActivity.Hunting,
        Travel => SeenActivity.Traveling,
        var c => throw new InvalidOperationException($"No word for an animal's {c.GetType().Name}"),
    };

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
    internal static void Live(World world, Agent animal, BodyState body, bool sleeping)
    {
        double burn = BurnKcalPerMinute(body);
        Body.SpendKcal(body, burn);
        world.Intake?.Spent(animal, burn);
        Body.LiveNeeds(body, animal.Species, sleeping, SleepFactor(animal, animal.Tile), world.Rng("body", animal.Id));
        if (Hurt(body) && Body.IsAlive(body) && Body.LethalRates(body, animal.Species) == (0, 0, 0) && body.CaloriesPct > MendMinCaloriesPct) Mend(body, animal.Species);
    }

    const double MendMinCaloriesPct = 0.10;

    /// Its store's room plus the fat lost below its kind's build: a starved wolf gorges, and the surplus goes back on as fat.
    static double RoomKcal(Agent animal, BodyState b) =>
        Math.Max(0, Body.CaloriesCapacityKcal(b) - b.CaloriesKcal) + Math.Max(0, SpeciesTable.Of(animal.Species).FatPct * b.WeightKg - b.FatKg) * Body.KcalPerKgFat;

    static double RoomKcal(Agent animal) => animal.Members.Where(Body.IsAlive).Sum(b => RoomKcal(animal, b));

    static void Nourish(Agent animal, double kcal)
    {
        double room = RoomKcal(animal);
        if (kcal <= 0 || room <= 0) return;
        kcal = Math.Min(kcal, room);
        foreach (var b in animal.Members.Where(Body.IsAlive)) Body.Eat(b, kcal * RoomKcal(animal, b) / room);
    }


    /// The blood mends at this rate, whole in about three and a half days.
    public const double MendPctPerMinute = 0.0002;

    /// Days a full-depth injury takes to heal unless its species says otherwise: the old mending, 0.0002 of condition a minute.
    public const double DefaultHealDays = 1 / MendPctPerMinute / 1440;

    /// Asleep while its activity is Rest. In a fight the dead stay listed (units name members by index) for the aftermath.
    public static StopReason? Tick(World world, Agent animal, List<WorldEvent> events, Activity? doing = null)
    {
        var mind = animal.Mind;
        mind.Fear = Math.Max(0, mind.Fear - FearDecayPerMinute);
        FearOfFlame(world, animal, mind);
        bool anyDied = false, anyHurt = false;
        foreach (var body in animal.Members)
        {
            if (world.Minute <= body.WoundsLivedThroughMinute) continue;
            body.WoundsLivedThroughMinute = world.Minute;
            if (body.Effects.Count > 0 || body.SprintSpentLevel > 0 || Bleeding.IsBleeding(body)) Body.TickWounds(body, world.Rng("body", animal.Id));
            if (Body.IsAlive(body)) Live(world, animal, body, doing is Rest);
            // Dead of thirst its brain is gone, not mending: dead whether or not it reads as hurt.
            if (!Body.IsAlive(body)) anyDied = true;
            else if (!Hurt(body)) body.WoundedBy = null;
            else anyHurt = true;
        }
        if (!anyHurt && !anyDied || Combat.EncounterOf(world, animal.Id) != null) return null;
        if (anyDied)
        {
            foreach (var body in animal.Members.Where(b => !Body.IsAlive(b)).ToList())
            {
                var cause = body.WoundedBy is Cause w ? new Cause(w.Who, $"wounds from {w.What}") : body.DeathCause ?? new Cause(null, "its wounds");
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

    static bool Mobile(BodyState body) => Body.Speed(body) > 0;

    static bool Hurt(BodyState body) => !Body.IsMended(body);

    static void Mend(BodyState body, Species species)
    {
        if (body.BloodPct < 1) body.BloodPct = Math.Min(1, body.BloodPct + MendPctPerMinute);
        Body.Heal(body, 1.0 / 1440, SpeciesTable.Of(species).Healing);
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

    /// By the hunter's body: hands stalk the weakest of a herd with a weapon (Stalk); a body without them hunts as its side does.
    static int Begin(World world, Hunt h, List<WorldEvent> events) => HasHands(world.Agent(h.Who))
        ? StalkWithAWeapon(world, h, events)
        : PackHunt(world, world.Agent(h.Who), world.Agent(h.Prey), events);

    /// The player's stalk lasts this minute of setting out (their Fight rounds are the stalk); anyone else's is fought headless.
    static int StalkWithAWeapon(World world, Hunt h, List<WorldEvent> events)
    {
        var hunter = world.Agent(h.Who);
        var enc = BeginHunt(world, h.Who, Weakest(world, world.Agent(h.Prey)).Id, Combat.BestWeapon(hunter), events);
        if (h.Who == AgentId.Player) return 1;
        Combat.ResolveHeadless(world, enc, events);
        return Math.Max(1, enc.Rounds);
    }

    /// The least fit of this one's herd and kind (the hunt was weighed on its kind), the lower id on a tie.
    internal static Agent Weakest(World world, Agent prey) => Combat.Side(world, prey).Where(a => a.Species == prey.Species)
        .OrderBy(a => Body.Fitness(a.Body, a.Species)).ThenBy(a => a.Id).First();

    /// A minute's eating where food lies (MouthFeeding), from the one thing it eats at.
    internal static void FeedMinute(World world, Agent animal, LocationFeature from, List<WorldEvent> events)
    {
        Action feed = from.Kind switch
        {
            LocationFeatureKind.Pool => () => GrazeMinute(world, animal),
            LocationFeatureKind.Carcass => () => TearAt(world, animal, from, events),
            LocationFeatureKind.Body => () => PickAt(world, animal, new AgentId(from.Index)),
            LocationFeatureKind.Cache => () => BiteAt(world, animal, new CacheId(from.Index), events),
            LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack => () => BiteAt(world, animal, null, events),
            LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
                or LocationFeatureKind.Bedding or LocationFeatureKind.Snare => throw new ArgumentException($"Nothing to eat at a {from.Kind}", nameof(from)),
        };
        feed();
    }

    /// Nothing on it its body eats, people it will not come at, or the thing's own conditions (occupied, shut).
    internal static Refusal? FeedRefusal(World world, Agent animal, LocationFeature from) => from.Kind switch
    {
        LocationFeatureKind.Pool => GrazeRefusal(world, animal),
        LocationFeatureKind.Carcass => Carcasses.Find(world, from.Tile, from.Index) is not { } c || Remains.MeatKg(world, from.Tile, c) <= 0
            ? new("no meat left on it") : Conditions.Refusal(world, animal.Id, from),
        LocationFeatureKind.Body => BehaviorOf(animal.Species) != SpeciesBehavior.Opportunist ? new("it does not pick at a body", Never: true)
            : !(world.Agents.TryGetValue(new AgentId(from.Index), out var d) && d.Tile == animal.Tile && Pickable(world, d)) ? new("no flesh left on it") : Conditions.Refusal(world, animal.Id, from),
        LocationFeatureKind.Cache => StoreRefusal(world, animal, from, new CacheId(from.Index)),
        LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack => StoreRefusal(world, animal, from, null),
        LocationFeatureKind.Agent or LocationFeatureKind.Shelter or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Bedding or LocationFeatureKind.Snare => new("nothing to eat there", Never: true),
    };

    static Refusal? StoreRefusal(World world, Agent animal, LocationFeature from, CacheId? cache)
    {
        if (StoreContents(world, animal.Tile, cache) is not { } store || !EatsFrom(store, animal)) return new("nothing in it it eats");
        if (!WouldFeedAmong(world, animal, animal.Tile)) return new("people it will not come at are here");
        return Conditions.Refusal(world, animal.Id, from);
    }

    /// What it takes, and the pool grazed down by what it took (GrazedLevelPerKcal, GrazeAt).
    static void GrazeMinute(World world, Agent animal)
    {
        if (GrazeHere(world, animal) is not { } graze) return;
        var body = animal.Body;
        double kcal = Math.Min(graze.PerMinute, RoomKcal(animal, body));
        if (kcal <= 0) return;
        Body.Eat(body, kcal);
        world.Intake?.Took(animal, IntakeKind.Grazed, kcal, null);
        animal.Mind.LastFedMinute = world.Minute;
        if (ForageHere(world, animal.Tile) is not (PoolId id, ForagePool pool)) return;
        foreach (var r in Grazes(animal.Species).Where(r => pool.Items.Any(i => i.Resource == r)))
        {
            double level = Pools.GrazedLevel(world, id, r);
            if (level >= 0.95) continue;
            Pools.SetGrazed(world, id, r, Math.Min(1.0, level + kcal * GrazedLevelPerKcal * (1 - level)));
        }
    }

    /// A forecast: the kcal a minute's grazing pays it where it stands (GrazeAt).
    public static Source? GrazeHere(World world, Agent animal) => GrazeAt(world, animal, animal.Tile);

    /// Its full rate by what is left of the forage it grazes, times min(1, capacity / load); null where nothing it eats grows.
    static Source? GrazeAt(World world, Agent animal, TileId tile)
    {
        double rate = SpeciesTable.Of(animal.Species).GrazeKcalPerMinute;
        var eats = Grazes(animal.Species);
        if (rate <= 0 || eats.Count == 0 || ForageHere(world, tile) is not (PoolId id, ForagePool pool)) return null;
        // Read on every tile a food plan weighs, so counted, not listed, and indexed (an interface's enumerator is boxed).
        double sum = 0;
        int count = 0;
        for (int i = 0; i < eats.Count; i++)
        {
            if (!Grows(pool, eats[i])) continue;
            sum += 1 - Pools.GrazedLevel(world, id, eats[i]);
            count++;
        }
        if (count == 0) return null;
        double left = sum / count;
        if (left <= 0) return null;
        double capacity = TileCapacity(pool.Density / MeanForageDensity(world), left);
        return new Source(rate * left * Math.Min(1, capacity / Load(world, animal, tile, eats, pool)));
    }

    static bool Grows(ForagePool pool, Resource r)
    {
        for (int i = 0; i < pool.Items.Count; i++) if (pool.Items[i].Resource == r) return true;
        return false;
    }

    /// The intake a tile of average forage holds: twenty caribou's (20 x 13 kcal a minute), about three mammoths'.
    const double AverageTileKcalPerMinute = 260;

    /// The intake a tile holds: its richness against the valley's mean, times what is left of what this grazer eats there.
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
    static double Load(World world, Agent animal, TileId tile, IReadOnlyList<Resource> eats, ForagePool pool)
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

    static double LoadOn(World world, Agent animal, TileId on, TileId tile, IReadOnlyList<Resource> eats, ForagePool pool, Span<bool?> sharesBySpecies)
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

    static bool Shares(IReadOnlyList<Resource> eats, IReadOnlyList<Resource> theirs, ForagePool pool)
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
        return ForageHere(world, animal.Tile) is (PoolId id, _) && Grazes(animal.Species).Count > 0
            ? Conditions.Refusal(world, animal.Id, new LocationFeature(LocationFeatureKind.Pool, id.Tile, id.Index)) : null;
    }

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

    /// As much as a flame on its tile deters it (Combat.FireDeterrence); a fight weighs the fire its own way.
    static void FearOfFlame(World world, Agent animal, Mind mind)
    {
        if (world.Fires.Count == 0 || !IsPredator(animal.Species) || Combat.EncounterOf(world, animal.Id) != null) return;
        const double OnItsTileM = 0;
        double fright = Combat.FireDeterrence(SpeciesTable.Of(animal.Species), Fire.FlamesOn(world, animal.Tile).Select(f => (f.IntensityPct, OnItsTileM)));
        mind.Fear = Math.Max(mind.Fear, Math.Min(1, fright));
    }

    internal static bool Attending(World world, Agent a, Mind mind) =>
        mind.Fear <= AfraidLevel && !Fleeing(mind) && Combat.EncounterOf(world, a.Id) == null;

    /// None over what the viewer made (a kill is not made), or a living one (met in an encounter); fire works through fear.
    internal static HashSet<AgentId> Occupants(World world, LocationFeature t, AgentId viewer)
    {
        if (t.Kind == LocationFeatureKind.Agent || MadeBy(world, t) == viewer) return [];
        return Nearby.At(world, t.Tile)
            .Where(a => !Ours(world, a, viewer) && IsPredator(a.Species) && Sim.IsAlive(a) && Attending(world, a, a.Mind))
            .Select(a => a.Id).ToHashSet();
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
        LocationFeatureKind.Carcass => null, // a kill, which a pack takes from its killer
        LocationFeatureKind.Agent or LocationFeatureKind.Body or LocationFeatureKind.Pool or LocationFeatureKind.Track or LocationFeatureKind.Trodden
            or LocationFeatureKind.Rack => null,
    };

    public static double MeatHere(World world, TileId tile) =>
        world.Tiles.GetValueOrDefault(tile)?.Carcasses?.Sum(c => Remains.MeatKg(world, tile, c)) ?? 0;

    const double FeedKgPerMinute = 0.1;

    static double WantKg(Agent animal) => Math.Min(RoomKcal(animal) / MeatKcalPerKg, FeedKgPerMinute * animal.Members.Count);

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
        if (!WouldFeedAmong(world, animal, animal.Tile)) return new("people it will not come at are here");
        Refusal? first = null;
        foreach (var s in eaten)
        {
            var barred = Conditions.Refusal(world, animal.Id, s.Feature);
            if (barred == null) return null;
            first ??= barred;
        }
        return first;
    }

    /// Food on a tile with people is gone for as engagement is: its resolve toward them, fire included (Combat.WouldEnter).
    static bool WouldFeedAmong(World world, Agent animal, TileId tile)
    {
        if (!Nearby.At(world, tile).Any(a => HasHands(a) && Sim.InTheWorld(world, a))) return true;
        return Combat.WouldEnter(world, animal, tile);
    }

    static double MeatKcalPerKg => Items.Resources[Resource.RawMeat].KcalPerKg;

    static IEnumerable<Carcass> Edible(World world, Agent animal) =>
        (world.Tiles.GetValueOrDefault(animal.Tile)?.Carcasses ?? []).Where(c => Remains.MeatKg(world, animal.Tile, c) > 0
            && Conditions.Refusal(world, animal.Id, new LocationFeature(LocationFeatureKind.Carcass, animal.Tile, c.Id)) == null);

    /// A body lying with flesh on it, never the player's (the run's end shows it whole).
    static bool Pickable(World world, Agent d) => d.Id != AgentId.Player && Remains.LiesAsBody(d) && Remains.StageOf(world, d) == RemainsStage.Flesh;

    static IEnumerable<AgentId> PickableBodies(World world, Agent animal) =>
        Nearby.At(world, animal.Tile).Where(d => Pickable(world, d)
            && Conditions.Refusal(world, animal.Id, LocationFeatures.OfAgent(world, d.Id)) == null).Select(d => d.Id);

    static bool CanFeed(World world, Agent animal) =>
        Edible(world, animal).Any() || BehaviorOf(animal.Species) == SpeciesBehavior.Opportunist && PickableBodies(world, animal).Any();


    /// The hunters against the quarry's lead and a few of its herd (Combat.SendSide); noticed prey start alert at range.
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

    static bool FoodDue(Agent a) => Priorities.AnimalFoodPriority(a.Body, a.Species,
        seeingTo: a.Mind.Plan?.Stat == Stat.Food) >= Priority.Need;

    public const int MaxHunters = 6;
    const double OffHoursVigilanceFactor = 0.7;

    /// While at least half its kind is about by the sky and the sun (shares D), in a den too: it wakes to the day outside.
    public static bool ActiveNow(World world, Species s) => ActivityPct(world, s, world.Minute) >= 0.5;

    const double OffHoursActivityPct = 0.25, MiddayLullLevel = 0.4;

    public static double ActivityPct(World world, Species s, long minute) => SpeciesTable.Of(s).Activity switch
    {
        ActivityPattern.Diurnal => Weather.IsDarkOut(world, minute) ? 0 : 1 - MiddayLullLevel * Weather.SunHeightLevel(minute),
        ActivityPattern.Midday => Weather.IsDarkOut(world, minute) ? 0 : Weather.SunHeightLevel(minute),
        ActivityPattern.Nocturnal => Weather.IsDarkOut(world, minute) ? 1 : OffHoursActivityPct,
        ActivityPattern.Crepuscular => Weather.IsTwilight(minute) ? 1 : OffHoursActivityPct,
        var pattern => throw new ArgumentOutOfRangeException(nameof(s), pattern, $"No share about for {s}'s activity"),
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

    /// More eyes in its herd notice more; a bigger pack is harder to hide (both Combat.Side).
    public static bool PreyNotices(World world, Agent predator, Agent prey)
    {
        var preyMind = prey.Mind;
        double vigilance = 0.5 + Math.Log(Combat.Side(world, prey).Count + 1) * 0.25;
        vigilance *= Fleeing(preyMind) ? 1.3 : LyingUp(preyMind) ? 0.6 : 1.0;
        if (!Fleeing(preyMind) && LyingUp(preyMind) && world.Minute - preyMind.FledMinute < JustRanMinutes) vigilance *= 1.4;
        if (!ActiveNow(world, prey.Species)) vigilance *= OffHoursVigilanceFactor;
        double stealth = 0.5 - Combat.Side(world, predator).Count * 0.02, hunger = Hunger(predator);
        if (hunger > 0.7) stealth += 0.15;
        if (hunger > 0.9) stealth += 0.15;
        stealth *= SpeciesTable.Of(predator.Species).StealthFactor;
        stealth = Math.Max(0.2, stealth);
        var rng = world.Rng("animal", prey.Id);
        return rng.NextDouble() * vigilance > rng.NextDouble() * stealth;
    }

    /// Fear by how it went; a predator that killed feeds; prey that did not win, and anything that scattered, runs.
    internal static void AfterEncounter(World world, AgentId id, CombatResult own, bool killedOne, TileId tile)
    {
        if (!world.Agents.TryGetValue(id, out var animal)) return;
        var mind = animal.Mind;
        mind.LastEncounterMinute = world.Minute;
        bool predator = IsPredator(animal.Species);
        mind.Fear = Math.Max(mind.Fear, Combat.FearAfter(own));
        bool scattered = own is CombatResult.Fled or CombatResult.AnimalDisengaged;
        if (scattered || (!predator && own != CombatResult.Victory)) StartFleeing(world, mind, tile);
        animal.Doing = null;
    }

    internal const int JustRanMinutes = 30;

    /// Where it ran from stands as a threat for JustRanMinutes (FlightView): the flee detour takes it out of that reach.
    internal static void StartFleeing(World world, Mind mind, TileId from)
    {
        mind.FledFrom = from;
        mind.FledMinute = world.Minute;
        PlanRunner.FleeFrom(mind, from);
    }

    /// A wounded animal the player saw get away bolts from where it was hurt.
    internal static void Escaped(World world, AgentId id, TileId tile)
    {
        var animal = world.Agent(id);
        StartFleeing(world, animal.Mind, tile);
        animal.Doing = null;
    }


    internal static IPursuits Pursuing(World world, Agent animal) => new Pursuit(world, animal);

    /// A mouth alone on the shared runner (PlanRunner): the flee detour, its company, the walk in force, else what is due
    /// on the planner (Needs), its role's food (a hunt of people, carrion), steps it has set out on, and idling.
    sealed class Pursuit : IPursuits
    {
        readonly World world;
        readonly Agent animal;
        readonly Mind mind;
        readonly StatPriorities now;

        public Pursuit(World world, Agent animal)
        {
            (this.world, this.animal, mind) = (world, animal, animal.Mind);
            var stepper = new Stepper(world, animal, mind) { Looked = Looked(world, animal, mind) };
            Runner = stepper.Runner = new PlanRunner(world, animal, new WorldView(world, mind.Memory), stepper);
            now = Due(world, animal, mind);
        }

        public PlanRunner Runner { get; }

        public Move? Flee() => Flight(world, animal, mind, Runner, now);

        public Move? KeepWith() => Together(world, animal, mind, Runner, now);

        /// Only on a plan for what is still due; a meal it would keep off or a person it would come for is weighed first (Needs).
        public Move? OnTheWay()
        {
            if (mind.Plan == null || Priorities.Top(now, Priority.Want) is not var (stat, priority)) return null;
            var target = Company.Destination(animal) ?? (mind.Steps is [var h, ..] ? h.At : null);
            if (stat == Stat.Food && (priority < Priority.Critical && HeldKill(world, animal) && (target is not TileId goal || goal == animal.Tile)
                || WouldComeForSomeone(world, animal))) return null;
            Runner.Retier(now);
            return mind.Plan is { } plan ? Runner.OnTheWay(plan.Priority < Priority.Critical && now.Worst == Priority.Critical) : null;
        }

        public Move Pursue() => AsMove(Needs(world, animal, mind, Runner, now) ?? ComeForPeople(world, animal, mind, Runner)
            ?? Scavenge(world, animal, mind, Runner) ?? (Runner.FollowSteps() is { } step ? Act(step) : ((Activity, int)?)null) ?? Idle(world, animal));
    }

    /// From where it ran lately (StartFleeing) and, with nothing at Need or a Need that found nothing (a Wait), from threats it
    /// remembers: a pack from rivals seen at its last look.
    static Move? Flight(World world, Agent animal, Mind mind, PlanRunner runner, StatPriorities now)
    {
        bool sensed = now.Worst < Priority.Need || now.Worst == Priority.Need && mind.Steps is [{ Verb: StepVerb.Wait }, ..];
        long since = ShunsStrangers(animal.Species) ? world.Minute - Memories.GlanceMinutes : long.MinValue;
        var from = new FlightView(world, mind, since, sensed);
        if (CanMove(animal)) return runner.Flee(mind.Camp ?? animal.Tile, from);
        runner.GiveUpFlight();
        return null;
    }

    sealed class FlightView(World world, Mind mind, long since, bool sensed) : WorldView(world, mind.Memory)
    {
        IReadOnlyList<TileId>? threats;

        protected override IReadOnlyList<TileId> Threats => threats ??= Read();

        IReadOnlyList<TileId> Read()
        {
            var tiles = sensed ? [.. TilesOf(mind.Memory.Threats(World.Minute).Where(s => s.Minute >= since))] : new List<TileId>();
            if (mind.FledFrom is TileId from && World.Minute - mind.FledMinute <= JustRanMinutes) tiles.Add(from);
            return tiles;
        }
    }

    /// Company that cohere keep with it (PlanRunner.Follow) while nothing is at Need; feeding and hunting hold it.
    /// Alone, on its look clock, it goes to company it makes out with nothing due, or first of all when hungry.
    static Move? Together(World world, Agent animal, Mind mind, PlanRunner runner, StatPriorities now)
    {
        bool hungryAlone = now.Food is Priority.Need && Priorities.Top(now, Priority.Need)?.Stat == Stat.Food && !WithKin(world, animal);
        if (SpeciesTable.Of(animal.Species).Cohesion <= 0 || Feeding(mind) || mind.Choice is Hunt or HuntSmallGame || !CanMove(animal)
            || now.Worst >= Priority.Need && !hungryAlone || runner.View.ThreatTo(animal.Tile) != null)
        {
            runner.StopFollowing();
            return null;
        }
        bool look = world.Minute % KinLookEveryMinutes == 0 && (hungryAlone || mind.Plan == null);
        // With kin on the tiles around its own it is with them (Company.CompanyAt): a herd spreads to graze, not onto one tile.
        return runner.Follow(look, () => AsMove(Wait(world, animal)), spread: 1);
    }

    static bool HeldOff(World world, Agent animal, TileId to)
    {
        if (!IsPredator(animal.Species) || !Nearby.At(world, to).Any(a => HasHands(a) && Sim.InTheWorld(world, a))) return false;
        return !Combat.WouldEnter(world, animal, to);
    }

    /// What it does is taken from the verbs offered it where it stands (Verbs.At), as a person's is.
    static Here Offered(World world, Agent animal) => animal.Mind.Offered ??= Verbs.At(world, animal.Id);

    /// Null where none is offered or it is refused (a failed step); refused for a faculty at zero, it lies still (Rest).
    static (Activity, int)? Take(World world, Agent animal, Offers section, Func<Activity, bool> which) => section.Pick(which) switch
    {
        null => null,
        { Refused: null } v => (v.Activity, 1),
        { Refused.Missing: MissingFaculty } => Rest(world, animal),
        _ => null,
    };

    /// Kind null: on any thing (a snared catch is offered on its snare). Going on with a meal, it asks only whether it may still.
    static (Activity, int)? TakeAt(World world, Agent animal, LocationFeatureKind? kind, Func<Activity, bool> which)
    {
        if (animal.Mind.Choice is Eat { From: { } at } last && at.Tile == animal.Tile && (kind == null || at.Kind == kind) && which(last)
            && Sim.Refusal(world, last) == null) return (last, 1);
        foreach (var f in Offered(world, animal).LocationFeatures)
            if ((kind == null || f.LocationFeature.Kind == kind) && Take(world, animal, f.Menu, which) is { } act) return act;
        return null;
    }

    /// Taken as offered (a refusal in a fight is the minute's own), and kept while it goes on idling.
    static (Activity, int) Idly(World world, Agent animal, Func<Activity, bool> which) =>
        (animal.Mind.Choice is { } last && which(last) ? last : Offered(world, animal).Tile.Pick(which)?.Activity
            ?? throw new InvalidOperationException($"{animal.Id} is offered no way to idle"), 1);

    static (Activity, int) Rest(World world, Agent animal) => Idly(world, animal, a => a is Survival.Rest);

    static (Activity, int) Wait(World world, Agent animal) => Idly(world, animal, a => a is Survival.Wait);

    static (Activity, int)? DrinkOffered(World world, Agent animal) => Take(world, animal, Offered(world, animal).Tile, a => a is Survival.Drink);

    static (Activity, int)? SmallGameOffered(World world, Agent animal) => Take(world, animal, Offered(world, animal).Tile, a => a is Survival.HuntSmallGame);

    static (Activity, int)? GrazeOffered(World world, Agent animal) => TakeAt(world, animal, LocationFeatureKind.Pool, a => a is Eat);

    /// A herd is offered as one (its first): the hunt goes at its side (Combat.SendSide) whichever is named.
    static (Activity, int)? HuntOf(World world, Agent animal, AgentId prey) =>
        TakeAt(world, animal, LocationFeatureKind.Agent, a => a is Hunt h && (h.Prey == prey || Combat.Side(world, world.Agent(prey)).Exists(s => s.Id == h.Prey)));

    static Move? Walk(World world, Agent animal, Direction dir) =>
        Offered(world, animal).Walk.Pick(a => a is Travel t && t.Dir == dir) is { Refused: null } walk ? new Move(walk.Activity, UntilArrived, 0) : null;

    /// A kill (unless a predator holds it: HeldKill), else a body, else the store StoreAt picks; the menu read only where CanFeed or StoreAt finds food.
    static (Activity, int)? FeedHere(World world, Agent animal, bool stores = true)
    {
        if (!HeldKill(world, animal) && CanFeed(world, animal) && (TakeAt(world, animal, null, a => a is Eat { From.Kind: LocationFeatureKind.Carcass })
            ?? TakeAt(world, animal, LocationFeatureKind.Body, a => a is Eat)) is { } meat)
            return meat;
        if (!stores || StoreAt(world, animal, animal.Mind, animal.Tile) is not { } store) return null;
        foreach (var f in Offered(world, animal).LocationFeatures)
            if (f.LocationFeature.Kind is LocationFeatureKind.Cache ? store.Cache?.Value == f.LocationFeature.Index : store.Cache == null)
                if (Take(world, animal, f.Menu, a => a is Eat { From.Kind: LocationFeatureKind.Pile or LocationFeatureKind.Fire or LocationFeatureKind.Rack or LocationFeatureKind.Cache }) is { } bite)
                    return bite;
        return null;
    }

    /// Idle, it starts grazing above one hunger and stops below the next; meat on its tile it eats down to sated.
    const double StartsEatingHunger = 0.5, StopsEatingHunger = 0.2, SatedHunger = 0.1;

    /// Nothing due: the meat or pile on its tile while it has room, else up in its hours and lying up out of them.
    static (Activity, int) Idle(World world, Agent animal)
    {
        double hunger = Hunger(animal);
        if (hunger > SatedHunger && FeedHere(world, animal) is { } feed) return feed;
        return ActiveNow(world, animal.Species) ? Wait(world, animal) : Rest(world, animal);
    }

    const double ComesForPeopleHunger = 0.4, StalksHunger = 0.6, StarvingHunger = 0.8;
    const int StalkEveryMinutes = 30, StarvingStalkEveryMinutes = 5;

    /// A pack comes for a person it would come for on its tile; hungrier, it goes after one it senses, on its stalking clock.
    static (Activity, int)? ComeForPeople(World world, Agent pack, Mind mind, PlanRunner runner)
    {
        if (BehaviorOf(pack.Species) != SpeciesBehavior.Pack || mind.Fear > AfraidLevel) return null;
        double hunger = Hunger(pack);
        if (hunger <= ComesForPeopleHunger || !ActiveNow(world, pack.Species) && hunger <= StalksHunger) return null;
        if (!SideFoughtThisMinute(world, pack) && PersonHere(world, pack) is Agent person && HuntOf(world, pack, person.Id) is { } hunt) return hunt;
        if (hunger <= StalksHunger) return null;
        return world.Minute % (hunger > StarvingHunger ? StarvingStalkEveryMinutes : StalkEveryMinutes) == 0 ? Stalk(world, pack, runner) : null;
    }

    static bool CanMove(Agent animal) => Mobile(animal.Body);

    /// A hungry pack goes after a person it senses and would come for, weighed afresh each time.
    static (Activity, int)? Stalk(World world, Agent animal, PlanRunner runner) =>
        CanMove(animal) && runner.GoToNearest(PeopleSensed(world, animal)) is { } go ? Act(go) : null;

    /// The person here it has the most resolve toward and would come for, the first in id order on a tie.
    static Agent? PersonHere(World world, Agent predator)
    {
        Agent? best = null;
        double bestResolve = double.NegativeInfinity;
        foreach (var a in Nearby.At(world, predator.Tile))
        {
            if (a.Id == predator.Id || Combat.EncounterOf(world, a.Id) != null || WouldComeFor(world, predator, a) is not double resolve) continue;
            if (resolve > bestResolve) (best, bestResolve) = (a, resolve);
        }
        return best;
    }

    static double? WouldComeFor(World world, Agent predator, Agent a)
    {
        if (!HasHands(a) || !Sim.InTheWorld(world, a)) return null;
        double resolve = Combat.ResolveToward(world, predator, a);
        return resolve >= Combat.PressingEnterResolve ? resolve : null;
    }

    /// The tiles of the people it notices (Noticing) and would come for now.
    static HashSet<TileId> PeopleSensed(World world, Agent predator)
    {
        var found = new HashSet<TileId>();
        var noticing = Noticing.Of(world, predator);
        foreach (var h in Nearby.People(world))
            if (!found.Contains(h.Tile) && Combat.EncounterOf(world, h.Id) == null && noticing.Notices(h) && WouldComeFor(world, predator, h) != null)
                found.Add(h.Tile);
        return found;
    }

    static HashSet<TileId> MeatKnown(Agent animal, int radius)
    {
        var found = new HashSet<TileId>();
        foreach (var (t, _) in animal.Mind.Memory.Carcasses)
            if (MapGen.Manhattan(t, animal.Tile) is var d && d > 0 && d <= radius) found.Add(t);
        return found;
    }


    public const int HuntStartDistanceM = 34;

    /// The hunter Engaged, the animal and a few of its herd Unaware (Alert if already running).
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
