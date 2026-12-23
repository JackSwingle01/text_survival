using Survival;

static class TestKit
{
    /// The clock moved on a minute by hand, nobody living it: only the fires burn it, as the world's minute would.
    internal static void PassMinute(World w)
    {
        w.Minute++;
        Fire.Minute(w, []);
    }

    /// Bled to bloodPct the way the game bleeds a body, so a death it brings is named as the game names one.
    public static void BleedTo(BodyState body, double bloodPct = 0, Cause? by = null)
    {
        Body.Damage(body, new DamageInfo((body.BloodPct - bloodPct) * Body.BloodVolumeMl(body), DamageType.Bleed, BodyTarget.Blood, By: by), Rng.ForSystem(1, "bleed"));
        body.BloodPct = bloodPct; // the ml back to a share can miss by a rounding
        Body.NameDeathIfDead(body, by ?? Body.UnnamedInjuries);
    }

    /// Sleep, food and water full, for tests about something other than the days between.
    public static void TopUp(BodyState body)
    {
        body.SleepDebtMinutes = 0;
        body.CaloriesKcal = Body.CaloriesCapacityKcal(body);
        body.HydrationMl = Body.MaxHydrationMlOf(body);
    }

    /// An NPC at the lean 12% baseline build, its fat target matched to it: the NPC food scenarios were
    /// written against that body, before people started the run well fed for the autumn.
    public static void Lean(World world, AgentId npc)
    {
        var agent = world.Agent(npc);
        agent.Members[0] = BodyState.BaselineHuman();
        (agent.Mind).TargetFatKg = agent.Body.FatKg;
    }

    /// Changes the ground a tile reads from now on. Ground is kept per class, so this changes its whole ground
    /// class: every tile sharing it reads the change.
    /// Under ordinary air unless its water is given.
    public static SurfaceWeather GroundSky(double airF, double wind, double sun, double snowfallWeM, double rainfallM, double? widerAirWaterM = null) =>
        new(airF, wind, sun, snowfallWeM, rainfallM, widerAirWaterM ?? GroundAir.CapacityM(airF) * GroundAir.OrdinaryHumidityLevel);

    public static void EditGround(World world, TileId tile, Action<GroundClassState, SubstrateProfile> edit)
    {
        var state = Ground.At(world, tile);
        edit(state, Ground.Substrate(Map.Of(world), tile));
        Ground.SetClassState(world, tile, state);
    }

    public static SubstrateProfile Loam => Substrate("loam");
    public static SubstrateProfile ForestFloor => Substrate("forestFloor");
    public static SubstrateProfile Slope => Substrate("slope");
    public static SubstrateProfile Peat => Substrate("peat");
    public static SubstrateProfile IceSheet => Substrate("iceSheet");
    static SubstrateProfile Substrate(string id) => Content.Tables.Substrates[id];

    /// The fire, torch and shelter warmth around someone where they stand.
    public static Fire.Warmth WarmthFor(World world, AgentId who, ShelterCover cover = default) =>
        Exposure.At(world, world.Agent(who).Tile, Cover.In(cover, who)).Warmth;

    /// Whether a crossing onto the tile risks a fall enough for a survivor to call the footing treacherous.
    public static bool IsTreacherous(World world, TileId tile) =>
        Traversal.FallPct(Traversal.EffectiveHazardLevel(world, tile)) > Content.Tables.Footing.TreacherousAbovePct;

    /// Below it a body is in severe hypothermia: the cold tests' line, which no rule in the Sim reads.
    public const double SevereHypothermiaThresholdF = 89.6;

    public static double TemperatureChangeFPerHour(BodyState body, SurvivalContext ctx) => Body.CalculateHeatBalance(body, ctx).DegreesFPerHour;

    /// The effect's growth, from its effects.json row.
    public static GrowthDef GrowthOf(EffectKind kind) => Content.Tables.Effects[kind].Growth!;

    /// The trail between two neighbouring tiles as remembered; None where none is.
    public static TrailTier TrailTierAt(GroundMemory memory, TileId a, TileId b) =>
        memory.Trails().Where(t => t.A == a && t.B == b || t.A == b && t.B == a).Select(t => t.Tier).FirstOrDefault();

    public static Rng TestRng() => Rng.ForSystem(1, "test");

    /// A bare seed-17 world and its camp tile.
    public static World Camp(out TileId camp)
    {
        var w = TestWorlds.Bare(17);
        camp = Map.Of(w).Camp;
        return w;
    }

    public static Agent PlayerAt(World w, TileId tile) => w.Agents[AgentId.Player] = new Agent { Id = AgentId.Player, Tile = tile };

    public static Mind MindOf(Agent a) => a.Mind;

    /// An animal of the valley, not a person: the tests' own sorting, never a rule's.
    public static bool IsAnimal(Agent a) => SpeciesTable.Of(a.Species).IsAnimal;

    /// A person the Sim decides for.
    public static bool IsNpc(Agent a) => !a.Mind.FromInput && a.Species == Species.Human;

    /// A look about and the tile underfoot taken in, as the minute loop does on arriving.
    public static void Observe(World world, Agent agent)
    {
        Memories.Glance(world, agent);
        Memories.Receipt(world, agent, agent.Tile);
    }

    /// Where an NPC's plan is headed: its first step's target past packing, topping up and a flee; with no step, where it stands.
    public static TileId? TargetOf(Agent a) => MindOf(a).Plan == null ? null
        : MindOf(a).Steps.FirstOrDefault(s => s.Verb is not (StepVerb.Pack or StepVerb.TopUp or StepVerb.Flee))?.At ?? a.Tile;

    /// The NPC's decision once it has packed its trip kit: each put-down, or take off the pile, is stepped and it decides again.
    public static (Activity Activity, int Minutes) DecideAfterPacking(World w, Agent npc, List<WorldEvent>? events = null)
    {
        for (int i = 0; i < 30; i++)
        {
            var (a, minutes) = Minds.Decide(w, npc, events ?? []);
            bool packing = a is PutDown or PutDownGear or PickUpGear || a is PickUp && MindOf(npc).Steps is [{ Verb: StepVerb.Pack }, ..];
            if (!packing) return (a, minutes);
            Sim.Step(w, a, 1);
        }
        throw new InvalidOperationException($"{npc.Id} was still packing after 30 steps");
    }

    /// 70 F still air, at rest.
    public static SurvivalContext Room() => new() { AirTempF = 70, ActivityFactor = 1.0 };
    public static SurvivalContext Asleep() => Room() with { ActivityFactor = 0.5, IsSleeping = true };

    /// Snow of this water equivalent laid on the tile's ground class: 0.1 m lies about a metre deep.
    public static void SnowOn(World world, TileId tile, double waterEquivalentM = 0.1) =>
        EditGround(world, tile, (g, sub) => new Ground.Column(g, sub).AddSnow(waterEquivalentM));

    public static Region RegionOf(BodyState b, string name) => b.Regions.Single(r => r.Name == name);

    public static void SetLayers(BodyState b, string region, double condition)
    {
        foreach (var layer in RegionOf(b, region).Layers) Body.SetCondition(b, layer, condition);
    }

    /// 15 January, 09:00: a minute when the lakes and rivers are ice. World minute 0, 1 July, is open water.
    public static readonly long JanuaryMinute = Weather.MinuteOn(15);

    /// A body's five faculties, read with no surroundings: what the world sees of its capacities.
    public static (double Strength, double Speed, double Dexterity, double Perception, double Vision) FacultiesOf(BodyState b) =>
        (Body.Strength(b), Body.Speed(b), Body.Dexterity(b), Body.Perception(b), Body.Vision(b));

    /// Moves the clock on by an animal's sensing interval until this species is about, when it attends fully.
    public static void ToActiveHours(World w, Species species)
    {
        for (int i = 0; i < 1440 / 5 && !Fauna.ActiveNow(w, species); i++) w.Minute += 5;
        Assert.True(Fauna.ActiveNow(w, species), $"{species} is never about");
    }

    /// Takes a tile's small game down to none, so an animal there has only what the test puts down.
    public static void NoSmallGame(World w, TileId tile)
    {
        if (!w.Tiles.TryGetValue(tile, out var state)) w.Tiles[tile] = state = new TileState();
        state.SmallGame = new SmallGameStock(TakenLevel: 1, w.Minute);
    }

    /// The tile an agent's plan makes for or works at: its first step that is no flee nor follow; null with no plan.
    public static TileId? PlanTarget(Agent a) =>
        a.Mind.Plan != null && a.Mind.Steps.Find(s => s.Verb is not (StepVerb.Flee or StepVerb.Follow)) is { } step ? step.At : null;

    /// A threat seen at a tile, written through the agent's memory as a look writes one.
    public static void SeeThreat(World w, Agent agent, TileId at, Species species = Species.Wolf) =>
        agent.Mind.Memory.Sighted([new AgentId(-1)], new Sighting(at, species, 1, w.Minute) { Threat = true }, matters: true);

    /// A herd of quarry seen at a tile, written through the agent's memory as a look writes one.
    public static void SeeQuarry(Agent agent, TileId at, Species quarry, int count, long minute = 0) =>
        agent.Mind.Memory.Sighted([new AgentId(-100 - (int)quarry)], new Sighting(at, quarry, count, minute), matters: true);

    /// The sighting its memory holds of this kind there, if any.
    public static Sighting? SightingOf(Agent agent, Species species, TileId at) =>
        agent.Mind.Memory.Sightings.Select(s => s.Value).FirstOrDefault(s => s.Species == species && s.Tile == at);

    public static bool Knows(Agent agent, Species species, TileId at) => SightingOf(agent, species, at) != null;

    /// Running from someone, or, from null, no longer.
    public static void SetFleeing(World w, Agent animal, Agent? from)
    {
        var mind = animal.Mind;
        if (from != null) { if (!Fauna.Fleeing(mind)) Fauna.StartFleeing(w, animal, [from]); }
        else mind.Steps.RemoveAll(s => s.Verb == StepVerb.Flee);
    }

    /// Sets an animal's hunger by emptying its calorie store that far.
    public static void SetHunger(Agent animal, double hunger)
    {
        foreach (var b in animal.Members) b.CaloriesKcal = Body.CaloriesCapacityKcal(b) * (1 - hunger);
    }

    /// The old game's baseline adult in the starting clothes: the body
    /// parity goldens were measured on. The rebuild's baseline is the species round's 68 kg man.
    public static BodyState OldBaselineHuman()
    {
        var b = BodyState.Create(BodyKind.Human, 75, 0.15, 0.30);
        b.Worn.AddRange(Items.StartingClothes());
        // The old game made its leg wraps 60 of 60, whole; today's kit makes them 60 of their kind's 100, worn.
        var wraps = b.Worn.FindIndex(g => g.Kind == "fur_leg_wraps");
        b.Worn[wraps] = new Gear { Kind = "fur_leg_wraps", Durability = 60, MaxDurability = 60 };
        return b;
    }

    /// The pieces recipes.json's header says today's recipes were written in; a resource left out is its range's middle.
    static readonly Dictionary<Resource, double> NominalKg = new()
    {
        [Resource.Stone] = 0.3,
        [Resource.Flint] = 0.3,
        [Resource.Pyrite] = 0.1,
        [Resource.Bone] = 0.3,
        [Resource.Stick] = 0.3,
        [Resource.PineBranch] = 2.0,
        [Resource.BirchBranch] = 2.0,
        [Resource.OakBranch] = 2.0,
        [Resource.PineFirewood] = 2.0,
        [Resource.BirchFirewood] = 2.0,
        [Resource.OakFirewood] = 2.0,
        [Resource.Sinew] = 0.1,
        [Resource.Rope] = 0.2,
        [Resource.Hide] = 1.0,
        [Resource.ScrapedHide] = 0.8,
        [Resource.CuredHide] = 0.7,
        [Resource.HideStrip] = 0.3,
        [Resource.MammothHide] = 3,
        [Resource.ScrapedMammothHide] = 2.4,
        [Resource.CuredMammothHide] = 2.16,
        [Resource.RawMeat] = 0.5,
        [Resource.CookedMeat] = 0.5,
        [Resource.DriedMeat] = 0.5,
        [Resource.RawFish] = 0.5,
        [Resource.CookedFish] = 0.5,
        [Resource.DriedFish] = 0.5,
        [Resource.RawFat] = 0.5,
        [Resource.Tinder] = 0.05,
        [Resource.BirchBark] = 0.05,
        [Resource.Usnea] = 0.05,
        [Resource.Amadou] = 0.05,
        [Resource.PlantFiber] = 0.1,
    };

    /// Kilos of r for setting a scene: an amount of a continuous resource, or as many nominal pieces of a discrete one
    /// as make those kilos, split evenly, each piece inside the kind's range.
    public static void Give(Inventory inv, Resource r, double kg)
    {
        if (!Items.IsDiscrete(r)) { Items.Add(inv, r, kg); return; }
        if (kg <= 0) return;
        var def = Items.Resources[r];
        double nominal = NominalKg.GetValueOrDefault(r, (def.MinPieceKg + def.MaxPieceKg) / 2);
        int n = Math.Max(1, (int)Math.Round(kg / nominal, MidpointRounding.AwayFromZero));
        while (kg / n > def.MaxPieceKg) n++;
        while (n > 1 && kg / n < def.MinPieceKg) n--;
        if (kg / n < def.MinPieceKg) return; // the property tests draw any kilos, and less than one piece is none
        for (int i = 0; i < n; i++) Items.AddPiece(inv, r, kg / n);
    }

    /// An inventory of just that.
    public static Inventory Of(Resource r, double kg)
    {
        var inv = new Inventory();
        Items.AddKg(inv, r, kg);
        return inv;
    }

    /// count nominal pieces of a discrete r.
    public static void GivePieces(Inventory inv, Resource r, int count)
    {
        var def = Items.Resources[r];
        double nominal = Math.Clamp(NominalKg.GetValueOrDefault(r, (def.MinPieceKg + def.MaxPieceKg) / 2), def.MinPieceKg, def.MaxPieceKg);
        for (int i = 0; i < count; i++) Items.AddPiece(inv, r, nominal);
    }

    /// What a recipe input asks for, of one of its alternatives.
    public static void GiveFor(Inventory inv, Resource r, MaterialInput m)
    {
        if (Items.IsDiscrete(r)) GivePieces(inv, r, m.Count);
        else Items.Add(inv, r, m.Kg);
    }

    /// Whether the pack holds enough for the input, in either of its forms.
    public static bool Enough(Inventory inv, MaterialInput m) =>
        m.Discrete().Any() && m.Discrete().Sum(x => Items.Count(inv, x)) >= m.Count
        || m.Continuous().Any() && m.Continuous().Sum(x => Items.Have(inv, x)) >= m.Kg - 1e-9;

    /// Every resource gone, gear kept.
    public static void ClearResources(Inventory inv)
    {
        inv.Amounts.Clear();
        inv.Pieces.Clear();
    }

    public static void Remove(Inventory inv, Resource r)
    {
        inv.Amounts.Remove(r);
        inv.Pieces.Remove(r);
    }

    public static World Supply(World world, AgentId? who = null)
    {
        var pack = Items.Pack(world, who ?? AgentId.Player);
        pack.Gear.Add(Items.Make("fire_striker"));
        for (int i = 0; i < 3; i++) pack.Gear.Add(Items.Make("torch"));
        foreach (var (r, kg) in new[] { (Resource.BirchBark, 1.0), (Resource.Stick, 10.0), (Resource.BirchBranch, 10.0), (Resource.PineBranch, 5.0), (Resource.Bone, 2.0) })
            Give(pack, r, kg);
        return world;
    }

    /// The act offered the agent where it stands that matches, as a mind takes it; throws where none is offered.
    public static T Offered<T>(World w, AgentId who, Func<T, bool>? match = null) where T : Activity =>
        Verbs.At(w, who).All.Select(v => v.Activity).OfType<T>().FirstOrDefault(a => match == null || match(a))
            ?? throw new InvalidOperationException($"{who} is offered no {typeof(T).Name} here");

    /// The offered Graze: eating the forage pool where it stands.
    public static Eat Graze(World w, AgentId who) => Offered<Eat>(w, who, e => e.From is { Kind: LocationFeatureKind.Pool });

    /// The offered meal where food lies but forage: one it may take, else the first.
    public static Eat Feed(World w, AgentId who)
    {
        var meals = Verbs.At(w, who).All.Where(v => v.Activity is Eat { From.Kind: not LocationFeatureKind.Pool }).ToList();
        return (Eat)(meals.FirstOrDefault(v => v.Allowed) ?? meals.FirstOrDefault()
            ?? throw new InvalidOperationException($"{who} is offered nothing to eat here")).Activity;
    }

    public static Drink Drink(World w, AgentId who) => Offered<Drink>(w, who);

    /// A grazing or feeding choice for a watcher to read, whatever lies on the tile. A pool's food is only the meal's name.
    public static Eat Grazing(AgentId who, TileId tile) => new(who, Resource.Usnea, 1, From: new LocationFeature(LocationFeatureKind.Pool, tile, 0));
    public static Eat Feeding(AgentId who, TileId tile) => new(who, Resource.RawMeat, 1, From: new LocationFeature(LocationFeatureKind.Carcass, tile, 0));

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, SkyTimeline> erosionClocks = [];

    /// The open sky's total erosion over minutes 1..minute, each under its own sky. Monotonic; an age is a difference of two.
    public static double ErosionAt(World world, long minute)
    {
        if (minute < 0) throw new ArgumentOutOfRangeException(nameof(minute), minute, "The sky's clocks start at minute 0");
        // A pinned sky has been the sky since minute 0: World refuses to change it once the clock moves.
        if (world.FixedWeather is WeatherSample sky) return Tracks.ErosionPerMinute(sky) * minute;
        return erosionClocks.GetValue(world, _ => new SkyTimeline(Tracks.ErosionPerMinute)).At(world, minute);
    }
}

/// A warm-up world several tests build alike, built once per test run however many tests run at once, and
/// handed to each test as its own save/load copy, so one test's changes never reach another. The copy loads
/// through TestWorlds.Load, onto the seed's shared map.
sealed class SharedWorld(Func<World> build)
{
    readonly Lazy<string> json = new(() => Save.ToJson(build()));

    public World Copy() => TestWorlds.Load(json.Value);
}

/// Animals a test spawned together, in id order. Where one id is wanted, they stand for the first.
readonly record struct Animals(List<AgentId> Ids)
{
    public AgentId this[int i] => Ids[i];
    public int Count => Ids.Count;
    public static implicit operator AgentId(Animals a) => a.Ids[0];
    public static Animals Spawn(World world, Species species, TileId tile, int count) =>
        new(Agents.SpawnGroup(world, species, tile, count));
    /// How many of them are still in the world.
    public int Living(World world) => Ids.Count(world.Agents.ContainsKey);
    public IEnumerable<Agent> In(World world) => Ids.Where(world.Agents.ContainsKey).Select(world.Agent);

}
