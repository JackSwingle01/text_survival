using System.Text.Json;

namespace Survival.Tests;

/// The save format: every save says which format it is in, and a fixed sample world, committed under
/// Fixtures/, must load and save again byte for byte, so a change to the format is always deliberate
/// as documentation/save-format.md sets out.
public class SaveTests
{
    [Fact]
    public void ASave_CarriesTheFormat()
    {
        using var doc = JsonDocument.Parse(Save.ToJson(World.New(17)));
        Assert.Equal(Save.Format, doc.RootElement.GetProperty("Format").GetString());
    }

    [Fact]
    public void ASaveInAnotherFormat_IsRefused_NamingBoth()
    {
        string json = Save.ToJson(World.New(17));
        string other = json.Replace($"{{\"Format\":\"{Save.Format}\",", "{\"Format\":\"0123456789ab\",");
        var e = Assert.Throws<JsonException>(() => Save.FromJson(other));
        Assert.Contains("format 0123456789ab", e.Message);
        Assert.Contains($"format {Save.Format}", e.Message);
    }

    [Fact]
    public void ASaveWithNoFormat_IsRefused()
    {
        var e = Assert.Throws<JsonException>(() => Save.FromJson("""{"Seed":17,"Minute":0}"""));
        Assert.Contains("no format", e.Message);
    }

    [Fact]
    public void ASaveInAnOldNumberedFormat_IsRefused()
    {
        var e = Assert.Throws<JsonException>(() => Save.FromJson("""{"Version":27,"World":{}}"""));
        Assert.Contains("numbered format 27", e.Message);
        Assert.Contains($"format {Save.Format}", e.Message);
    }

    /// A mind writes no empty pack; one with only unfinished work in it is not empty.
    [Fact]
    public void APackHoldingOnlyUnfinishedWork_IsSaved()
    {
        var w = TestWorlds.New(17);
        var pack = Items.Pack(w, AgentId.Player);
        Items.TakeEverything(pack);
        pack.Projects = [new MakeProject { Recipe = "stone_club" }];
        var loaded = Items.Pack(TestWorlds.Load(Save.ToJson(w)), AgentId.Player);
        Assert.Equal("stone_club", Assert.Single(loaded.Projects ?? []).Recipe);
    }

    record ToyV1(int Minute, string Name);
    record ToyV2(int Minute, string Name, double SnowM);
    record ToyRenamed(int Minute, string Label);
    enum ToyKind { Hare, Wolf }
    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ToyNamed>))]
    enum ToyNamed { Calm, Storm }
    record ToyHolder(ToyKind Kind, ToyNamed Named, Dictionary<AgentId, List<ToyV1>> ByAgent, Activity? Doing);

    static string Describe(Type t) => Save.Describe(t, new JsonSerializerOptions(Save.Options));

    /// The format is the saved types' shape: what the serializer would read differently changes it.
    [Fact]
    public void TheFormat_IsTheShapeOfTheSavedTypes()
    {
        string v1 = Describe(typeof(ToyV1)).Replace("ToyV1", "Toy");
        Assert.NotEqual(v1, Describe(typeof(ToyV2)).Replace("ToyV2", "Toy"));      // a field added
        Assert.NotEqual(v1, Describe(typeof(ToyRenamed)).Replace("ToyRenamed", "Toy")); // a field renamed
        Assert.Equal(v1, Describe(typeof(ToyV1)).Replace("ToyV1", "Toy"));          // and nothing else moves it
    }

    /// The description reaches through collections, nullables, enums, polymorphic bases and custom converters.
    [Fact]
    public void TheFormat_ReachesEverySavedType()
    {
        string d = Describe(typeof(ToyHolder));
        Assert.Contains("enum Hare=0,Wolf=1 by name\n", d);                // enum names and numbers, written by name through the options
        Assert.Contains("enum Calm=0,Storm=1 via System.Text.Json.Serialization.JsonStringEnumConverter`1[", d); // and its own converter
        Assert.Contains("converter Survival.AgentIdConverter", d); // a type written by its own converter
        Assert.Contains("hunt=Survival.Hunt", d);                 // a derived activity by its discriminator
        Assert.Contains("Minute:System.Int32", d);                // the element type inside a map of lists
    }

    [System.Text.Json.Serialization.JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [System.Text.Json.Serialization.JsonDerivedType(typeof(ToyKnows), "knows")]
    interface IToyKnowing { IEnumerable<KeyValuePair<AgentId, ToyV1>> Seen { get; } }
    record ToyKnows(List<ToyV1> Held) : IToyKnowing
    {
        IEnumerable<KeyValuePair<AgentId, ToyV1>> IToyKnowing.Seen => [];
    }
    record ToyKnower(IToyKnowing Knowing);

    /// A polymorphic interface is written as the kind behind it, never as its own members, so neither the save nor its format
    /// asks about them: the web build trims the constructor parameter names off a KeyValuePair, and asking there throws.
    [Fact]
    public void TheFormat_DescribesAnInterfaceByItsKinds_NotItsMembers()
    {
        string d = Describe(typeof(ToyKnower));
        Assert.Contains("knows=Survival.Tests.SaveTests+ToyKnows", d);
        Assert.Contains("Held:System.Collections.Generic.List`1[Survival.Tests.SaveTests+ToyV1]", d);
        Assert.DoesNotContain("KeyValuePair", d);
        Assert.DoesNotContain("KeyValuePair", Describe(typeof(World)));
    }

    [Fact]
    public void TheFormat_ChangesWithAChangeOfMeaning()
    {
        string d = Describe(typeof(ToyV1));
        Assert.NotEqual(Save.Fingerprint(d, "#1 a"), Save.Fingerprint(d, "#2 b"));
        Assert.Equal(Save.Fingerprint(d, "#1 a"), Save.Fingerprint(d, "#1 a"));
    }

    /// A bear part way through a pile it smelled from afar, the pile on its sightings list: saved and loaded, it eats on the same.
    [Fact]
    public void AnAnimalMidFeed_AtAPileItSensed_SavesAndLoads_AndEatsTheSame()
    {
        var w = KillChainTests.Bare();
        var tile = Map.Step(Map.Step(Map.Of(w).Camp, Direction.West), Direction.West);
        TestKit.Give(Items.PileAt(w, tile, new Cause(AgentId.Player, "put down by the player")), Resource.RawMeat, 5);
        var bear = w.Agent(Agents.Spawn(w, Species.Bear, Map.Step(tile, Direction.West)));
        TestKit.SetHunger(bear, 0.85);
        Sim.Advance(w, 30);
        Assert.True(bear.Mind.Memory.KnowsPile(tile));
        Assert.True(Items.Have(w.Tiles[tile].Pile!, Resource.RawMeat) < 5, "the bear has not begun to eat");
        Assert.True(bear.Mind.Choice is Eat { From.Kind: LocationFeatureKind.Pile }, $"{bear.Mind.Choice}");

        var loaded = Save.FromJson(Save.ToJson(w));
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
        Sim.Advance(w, 60);
        Sim.Advance(loaded, 60);
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }

    /// A fox part way into a buried cache it found, then a torn-open one: saved and loaded, the cache, its contents, its
    /// break-in and the sighting come back, and it digs and eats on the same.
    [Fact]
    public void AnAnimalBreakingIntoACache_SavesAndLoads_AndEatsTheSame()
    {
        var w = KillChainTests.Bare();
        var tile = Map.Step(Map.Step(Map.Of(w).Camp, Direction.West), Direction.West);
        TestKit.EditGround(w, tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.6, CompactionPct = 0.3, FrozenFractionPct = 1 }));
        var id = Caches.Place(w, tile, CacheKind.BuriedInSnow, new Cause(AgentId.Player, "buried by the player"));
        TestKit.GivePieces(w.Caches[id].Contents, Resource.RawMeat, 8);
        double meat = Items.Have(w.Caches[id].Contents, Resource.RawMeat);
        var fox = w.Agent(Agents.Spawn(w, Species.Fox, tile));
        TestKit.SetHunger(fox, 0.85);
        Sim.Advance(w, 2);
        Assert.True(w.Caches[id].BreakInMinutesSpent is > 0 and < 5, $"break-in at {w.Caches[id].BreakInMinutesSpent}");
        Assert.True(fox.Mind.Memory.KnowsCache(tile, id));

        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
        Assert.Equal(w.Caches[id].BreakInMinutesSpent, loaded.Caches[id].BreakInMinutesSpent);
        Ground.SetClassState(loaded, tile, Ground.At(w, tile)); // the snow set down by hand, which the weather would have laid
        Sim.Advance(w, 30);
        Sim.Advance(loaded, 30);
        Assert.True(w.Caches[id].TornOpen);
        Assert.True(Items.Have(w.Caches[id].Contents, Resource.RawMeat) < meat, "the fox broke in and ate nothing");
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }
}

/// The committed sample save, in the current format. Loading it and saving again must give the
/// same bytes: a field added, renamed, dropped or written differently fails here, and the fix is a
/// deliberate format change made as documentation/save-format.md says, never a quiet one.
public class SaveFixtureTests
{
    static readonly AgentId P = AgentId.Player;

    /// Set after a format change to regenerate the fixture from SampleWorld.
    const string UpdateVariable = "SURVIVAL_UPDATE_SAVE_FIXTURE";

    /// #349: Frostbite left the effects, and every later kind's number moved down one; a fixture saved before then would
    /// load its Wet as Hyperthermia's old number, so it is regenerated, and holds no number that names nothing.
    [Fact]
    public void TheFixture_HoldsOnlyEffectKindsThatExist()
    {
        var world = Save.WorldFromJson(File.ReadAllText(FixturePath()));
        var kinds = world.Agents.Values.SelectMany(a => a.Body.Effects).Select(e => e.Kind).ToList();
        Assert.NotEmpty(kinds);
        Assert.All(kinds, k => Assert.True(Enum.IsDefined(k), $"effect kind {(int)k}"));
    }

    static string FixturePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Sim.Tests.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "Fixtures", "sample-save.json");
    }

    /// A small world with a bit of most of what a save holds: a fire burning, a pile, a shelter and
    /// bedding, a lean-to with its branches, a crossing made, an NPC, a wolf pack, the player's memory of the pack, explored and remembered ground, rng
    /// streams, a journal, a made thing's parts and an unfinished one in the pack, a worn piece being mended, meat half cooked at the fire, meat spoiled in the pack and waiting on a carcass, a well-fed, dirty, cut, nauseous, sore player and an NPC asleep and stiff, a grave and a person's bones. Not World.New: its two dozen herds would make the fixture half a megabyte.
    internal static World SampleWorld()
    {
        var map = Map.Generate(17);
        var camp = map.Camp;
        var w = new World { Seed = 17, GeneratedMap = map };
        w.Agents[P] = new Agent { Id = P, Tile = camp };
        var shelter = Shelters.Place(w, camp, Shelters.CampOverhang);
        (shelter.WorkingPiece, shelter.WorkingPieceStat, shelter.WorkingPieceLeftPct) = (Resource.Hide, ShelterStat.Insulation, 0.5); // a hide half worked in
        Shelters.PlaceBedding(w, camp, BeddingKind.Camp, new Cause(null, Items.StartingCampCause));
        // A lean-to built beside camp, keeping its branches to give back if a hut goes up over it.
        var leanTo = new Inventory();
        TestKit.GivePieces(leanTo, Resource.PineBranch, 6);
        Shelters.Place(w, new TileId(camp.X, camp.Y + 2), new ShelterDef("Lean-to", ShelterKind.LeanTo), null, new Cause(P, "built by the player"), materials: leanTo);
        TestKit.Supply(w);
        var npc = Npc.Spawn(w, camp);
        Opinion.Set(w.Agent(npc), w.Agent(P), 0.8); // thinks well of the player, as a companion does
        // A plan under way: its steps, a failed source, and where it last looked about from.
        var mind = w.Agent(npc).Mind;
        mind.Plan = new Plan(Goal.Warmth, Priority.Need, w.Minute, 120);
        var east = new TileId(camp.X + 1, camp.Y);
        mind.Steps.Add(new PlanStep(StepVerb.PickUp, east, w.Minute + 60, (int)Resource.Stick, ForageFocus.Fuel, 2, 1, null, [Resource.Stick], [Resource.Stick, Resource.Tinder]));
        mind.Steps.Add(new PlanStep(StepVerb.Fire, camp, w.Minute + 90));
        mind.FailedSources.Add(new FailedSource(StepVerb.Gather, east, 0, w.Minute));
        mind.Memory.LookedFrom = camp;
        mind.Asked = new() { [P] = new Ask(Stat.Water, w.Minute) }; // and asked the player for water
        Agents.SpawnGroup(w, Species.Wolf, new TileId(camp.X + 12, camp.Y), 2); // a pack: two wolves that know each other
        Sim.Step(w, new Wait(P), 5);
        for (int i = 0; i < 10 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++)
            Sim.Step(w, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 1.0), 1);
        Sim.Step(w, new AddFuel(P, Resource.BirchBranch, 2), 1);
        Sim.Step(w, new PutDown(P, Resource.PineBranch, 2), 1);
        Assert.Single(Sim.Step(w, new Give(P, npc, Resource.PineBranch, 1), 1).Events.OfType<Gave>()); // a gift and an answer in the journal
        Assert.Single(Sim.Step(w, new WouldYou(P, npc, AskableJobs.GoalOf(w, AskableJobs.ById("water"), camp)), 1).Events.OfType<Answered>()); // a job asked, agreed
        Assert.Single(Sim.Step(w, new GoYourOwnWay(P, npc), 1).Events.OfType<Answered>()); // and released
        Assert.Single(Sim.Step(w, new ComeWithMe(P, npc), 1).Events.OfType<Answered>()); // then a Come along job, held in the save
        Sim.Step(w, new Travel(P, Direction.East), 60);
        Sim.Step(w, new Wait(P), 30);
        Sim.Step(w, new Travel(P, Direction.West), 60);
        Sim.Step(w, new Rest(P), 60);
        // A club made, with what it is made of, and a second one half done in the pack.
        Items.Pack(w, P).Gear.Add(Items.Make("flint_knife"));
        Items.AddPieces(Items.Pack(w, P), Resource.Stone, [0.4, 0.5]);
        TestKit.Give(Items.Pack(w, P), Resource.PlantFiber, 0.1);
        Sim.Step(w, new Make(P, "stone_club"), Verbs.UntilDoneMinutes);
        Sim.Step(w, new Make(P, "stone_club"), 8);
        // Snow melting at the fire: a litre waiting and half of the next done.
        Sim.Step(w, new PutOn(P, "melt_snow"), 1);
        Sim.Step(w, new Wait(P), 8);
        // Worn gloves taken off to be mended, begun without a minute passing: a repair's project and its piece.
        var gloves = Items.Make("hide_gloves");
        gloves.Durability = 40;
        w.Agent(P).Body.Worn.Add(gloves);
        Items.Pack(w, P).Gear.Add(Items.Make("bone_needle"));
        TestKit.GivePieces(Items.Pack(w, P), Resource.HideStrip, 1);
        TestKit.GivePieces(Items.Pack(w, P), Resource.Sinew, 1);
        Making.Begin(w, new Make(P, "mend", "hide_gloves"), []);
        // A piece of meat half cooked at the fire, cut from a rotting carcass: it keeps its Spoiling;
        // put on part frozen, it cooks slower.
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.4, [new(EffectKind.Spoiling, 0.5, false), new(EffectKind.Frozen, 0.4, false)]);
        Sim.Step(w, new PutOn(P, "cook_meat"), 1);
        Sim.Step(w, new Wait(P), 6);
        // A curing rack with berries half dried and finished dried meat waiting on it.
        var rack = Stations.Build(w, w.Agent(P).Tile);
        TestKit.Give(Items.Pack(w, P), Resource.Berries, 0.3);
        Sim.Step(w, new PutOn(P, "dry_berries", rack), 1);
        w.Racks[rack].Work.Ready.Pieces[Resource.DriedMeat] = [0.2];
        // A good meal and a day without hunger behind it, and the NPC asleep where it dropped.
        Body.Eat(w.Agent(P).Body, Species.Human, 2500);
        w.Agent(P).Body.MinutesWithoutHunger = 24 * 60;
        w.Agent(npc).Body.SleepDebtMinutes = 48 * 60;
        Effects.Set(w.Agent(npc).Body, EffectKind.Asleep, 40 / 90.0);
        Effects.Set(w.Agent(P).Body, EffectKind.Dirty, 0.3);
        // A day's chopping behind the player, and a night on bare ground in the NPC.
        Effects.Set(w.Agent(P).Body, EffectKind.Sore, 0.15);
        Effects.Set(w.Agent(npc).Body, EffectKind.Stiff, 0.45);
        // A cut on the arm and a starving heart: a blow's injury with its site, and internal harm with none.
        var hurt = Rng.ForSystem(3, "sample-injury");
        // The cut dealt in the world: its cause and the minute it landed.
        var cut = new DamageInfo(0.8, DamageType.Sharp, BodyTarget.LeftArm, new Cause(npc, "a knife"), new WoundMaker(Species.Human, ToolType.Knife));
        Body.Damage(w.Agent(P).Body, cut, hurt).StampLanded(w.Minute, P, w.Agent(P).Tile, cut);
        Body.Damage(w.Agent(P).Body, new DamageInfo(0.01, DamageType.Internal, BodyTarget.Heart), hurt);
        // The cut dressed with a moss bandage, and a sealed bandage carried: a remedy item and an injury's dressing.
        var arm = TestKit.RegionOf(w.Agent(P).Body, "Left Arm");
        arm.Dress(arm.Injuries[0], arm.Injuries[0].BleedingLevel * 0.4, new Dressed(Resource.MossBandage, 20 * 60));
        TestKit.GivePieces(Items.Pack(w, P), Resource.SealedBandage, 1);
        // The cut festering, with a fever: an injury's infection and the Fever effect.
        arm.Dress(arm.Injuries[0], arm.Injuries[0].BleedingLevel, arm.Injuries[0].Dressed, infectionLevel: 0.6);
        Effects.Set(w.Agent(P).Body, EffectKind.Fever, 0.2);
        // Two pieces of meat carried, one fresh and one spoiled, the player sick from a bad meal, and a hare's cut meat
        // waiting on its carcass with the decay it was cut at.
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.3);
        Items.AddPiece(Items.Pack(w, P), Resource.RawMeat, 0.35, ItemEffects.SpoilingAt(0.6));
        Items.AddKg(Items.Pack(w, P), Resource.Berries, 0.2, ItemEffects.SpoilingAt(0.3)); // an amount's Spoiling
        Items.AddPiece(Items.Pack(w, P), Resource.RawFish, 0.5, [new(EffectKind.Frozen, 0.8, false)]); // a frozen fish
        Effects.Set(w.Agent(P).Body, EffectKind.Nauseous, 0.4);
        // Willow bark tea drunk half a dose ago, and a cup of chaga tea carried: a draught's effect and a tea.
        Effects.Give(w.Agent(P).Body, EffectKind.Eased, 1, 3 * 60);
        TestKit.GivePieces(Items.Pack(w, P), Resource.ChagaTea, 1);
        var hare = Carcasses.Create(w, new TileId(camp.X - 1, camp.Y), "Hare", BodyState.Create(BodyKind.Quadruped, 2, 0.1, 0.5), w.Minute);
        hare.Pending[Resource.RawMeat] = 0.04;
        hare.Effects = [new(EffectKind.Spoiling, 0.25, false), new(EffectKind.Frozen, 0.6, false)];
        hare.LooseMinute = w.Minute - 30; // broken free of the ground half an hour ago
        var hareGround = new TileId(camp.X - 1, camp.Y);
        SmallGame.Take(w, hareGround, SmallGame.GroundAt(w, hareGround)!); // the hare taken from its ground's stock
        hare.EatenBy = [Species.Fox]; // a fox's marks on it
        (w.Agent(npc).Mind).Plan = new Plan(Goal.Warmth, Priority.Need, w.Minute, 90); // a committed plan, saved by name
        // A path trodden beside camp, and seen: a route in memory.
        w.Trails[new EdgeId(camp, new TileId(camp.X, camp.Y + 1))] = new EdgeTrodden(Tracks.PathAt + 0.05, w.Minute);
        // Camp's ground grazed, an item by a bear and the grass by a herd, noticed underfoot: a held sign with how much of the ground is used.
        var forage = Pools.At(w, camp).Select((def, i) => (def, i)).First(x => x.def is ForagePool);
        Pools.SetGrazed(w, new PoolId(camp, forage.i), ((ForagePool)forage.def).Items[0].Resource, 0.5);
        Pools.SetGrazed(w, new PoolId(camp, forage.i), Pasture.Grass, 0.3);
        Memories.Glance(w, w.Agent(P));
        Sim.Step(w, new Wait(P), 2);
        // A caribou on its way to water, the wolf it sensed kept in mind: a stored plan and a sighting.
        var den = new TileId(camp.X + 12, camp.Y);
        var caribouAgent = w.Agent(Agents.Spawn(w, Species.Caribou, new TileId(camp.X + 15, camp.Y)));
        var caribou = caribouAgent.Mind;
        // A third of the way across to the first tile of its plan: a crossing's progress.
        caribouAgent.Crossing = new Crossing { From = caribouAgent.Tile, Dir = Direction.East, Covered = Crossing.Whole / 3, ElapsedMinutes = 2 };
        caribou.Plan = new Plan(Goal.Water, Priority.Need, w.Minute, 120);
        // When it chose, and how its stats stood then: a stat worse since stops what it chose.
        (caribou.DecidedMinute, caribou.DecidedPriorities) = (w.Minute, new GoalPriorities(new StatPriorities(Priority.None, Priority.Need, Priority.Want, Priority.None)));
        // What it passed over then, and why, so that it is not told again.
        caribou.PassedOver = [new PassedOver(Goal.Company, Priority.Need, "skips: knows none of its kind")];
        caribou.Steps.Add(new PlanStep(StepVerb.Drink, new TileId(camp.X + 17, camp.Y), w.Minute + 90, WorkMinutes: 20, PerMinute: 40));
        caribou.Route = [new TileId(camp.X + 16, camp.Y), new TileId(camp.X + 17, camp.Y)];
        var wolf = Fauna.AnimalsAt(w, den).First();
        caribou.Memory.Sighted([wolf.Id], new Sighting(den, Species.Wolf, 2, w.Minute) { Threat = true }, matters: true);
        // The pack's wolf has the caribou in sight as quarry: a sighting of a herd, by species and count.
        // ... and the camp's pile, smelled: kept until it sees the pile gone.
        wolf.Mind.Memory.Sighted([caribouAgent.Id], new Sighting(new TileId(camp.X + 15, camp.Y), Species.Caribou, 1, w.Minute), matters: true);
        wolf.Mind.Memory.SawPile(camp, w.Minute);
        // Meat buried in snow beside camp, torn open part way by a digger, and on the wolf's list too.
        var buried = Caches.Place(w, new TileId(camp.X + 1, camp.Y), CacheKind.BuriedInSnow, new Cause(P, "buried by the player"));
        TestKit.GivePieces(w.Caches[buried].Contents, Resource.RawMeat, 2);
        Caches.BreakIn(w.Caches[buried]);
        wolf.Mind.Memory.SawCache(buried, new TileId(camp.X + 1, camp.Y), w.Minute);
        // A sinew snare set above camp, sprung on a hare it holds, and known to the player only as set.
        var snareTile = new TileId(camp.X, camp.Y - 1);
        var snared = Carcasses.Create(w, snareTile, "Hare", BodyState.Create(BodyKind.Quadruped, 2, 0.1, 0.5), w.Minute - 60);
        w.Snares[new SnareId(w.NextSnareId++)] = new SnareState { Tile = snareTile, Gear = Items.Make("sinew_snare", 9), SetBy = P, Held = snared.Id };
        Memory.Of(w.Agent(P)).KnowSnare(w, snareTile, new SnareSeen("sinew_snare", SnareFound.Set, w.Minute - 600));
        // A simple snare beside it, broken by an animal too heavy for it, and one found broken before.
        var brokenTile = new TileId(camp.X + 1, camp.Y - 1);
        w.Snares[new SnareId(w.NextSnareId++)] = new SnareState { Tile = brokenTile, Gear = Items.Make("simple_snare"), SetBy = P, BrokenBy = Species.Hyena };
        Memory.Of(w.Agent(P)).KnowSnare(w, new TileId(camp.X - 1, camp.Y - 1), new SnareSeen("simple_snare", SnareFound.Broken, w.Minute - 900, Species.Hyena));
        // The Deadfall Maze's den, raided an hour ago: it stands empty until it fills again.
        var m = Map.Of(w);
        var denPool = Enumerable.Range(0, m.Width * m.Height).Select(i => new TileId(i % m.Width, i / m.Width))
            .SelectMany(t => Pools.At(w, t).Select((def, i) => (def, id: new PoolId(t, i)))).First(x => x.def is SmallGameDen).id;
        (w.Tiles.TryGetValue(denPool.Tile, out var denTile) ? denTile : w.Tiles[denPool.Tile] = new TileState()).Pools = new() { [denPool.Index] = new DenState { RaidedMinute = w.Minute - 60 } };
        // A wet log on the fire and wet tinder carried: a fire's fuel wetness and an amount's Wet.
        Fire.AddFuel(w.Fires[Fire.PitAt(w, camp)!.Value], Resource.PineBranch, 1, wetLevel: 0.6);
        Items.AddKg(Items.Pack(w, P), Resource.BirchBark, 0.05, [new(EffectKind.Wet, 0.4, false)]);
        // Snow dug off a tile's placements: the snow fallen then, kept on the tile.
        Ground.DigOut(w, new TileId(camp.X - 2, camp.Y));
        // Snow melted from the camp: the water taken and the snow fallen then, kept on the tile.
        Ground.TakeSnow(w, camp, 2);
        // A flint axe begun with the oak branch and sinew the player chose, held between two steps: a Make with its Prefer, in Doing.
        TestKit.GivePieces(Items.Pack(w, P), Resource.Flint, 1);
        Items.Pack(w, P).Gear.Add(Items.Make("stone")); // to strike with
        TestKit.GivePieces(Items.Pack(w, P), Resource.OakBranch, 1);
        TestKit.GivePieces(Items.Pack(w, P), Resource.Sinew, 1);
        var axe = new Make(P, "flint_axe", Prefer: [Resource.OakBranch, Resource.Sinew]);
        Making.Begin(w, axe, []);
        w.Agent(P).Doing = new Doing { Plain = axe, MinutesLeft = 30, Lived = 20, Held = true };
        // A person dead and buried beside camp, and another's body scattered to bones that keep whose they are.
        var buriedOne = Npc.Spawn(w, new TileId(camp.X + 2, camp.Y));
        Body.MarkDead(w.Agent(buriedOne).Body, w.Minute, Body.TheCold);
        Remains.Bury(w, LocationFeatures.OfAgent(w, buriedOne), P);
        var scattered = Npc.Spawn(w, new TileId(camp.X + 2, camp.Y + 1));
        Carcasses.Bones(w, new TileId(camp.X + 2, camp.Y + 1), Remains.Human, 70, 3, w.Minute - 9000, Body.TheCold, Remains.ScatterHours, scattered);
        Agents.Remove(w, scattered);
        // A tile remembered with bones, a carcass read as found, a body, a rack and a cache on it: what the map draws and the
        // tile sheet reads as last seen, a minute heard asleep there, and its small game as last hunted.
        Memory.Of(w.Agent(P)).Places[new TileId(camp.X + 3, camp.Y)] = new TileMemory
        {
            SeenMinute = w.Minute,
            VisitedMinute = w.Minute,
            HeardMinute = w.Minute - 30, // heard the fire die there, asleep
            Carcasses = [new SeenCarcass(7, "Caribou", w.Minute - 9000, Bones: true),
                new SeenCarcass(8, "Caribou", w.Minute - 60, Read: new([new WoundMaker(Species.Wolf)], null, [Species.Wolf, Species.Raven]))],
            Bodies = [new SeenBody(w.Minute - 600, new([], DeathLook.Frozen, []))],
            Rack = true,
            Cache = true,
            SmallGame = new SmallGameSeen(0.45, w.Minute - 120),
        };
        // The pack remembered as last seen waiting on its food: its plan's stat and step.
        var pack = Fauna.AnimalsAt(w, den).Select(a => a.Id).ToList();
        Memory.Of(w.Agent(P)).Sightings[pack[0]] = new Sighting(den, Species.Wolf, pack.Count, w.Minute - 40) { Threat = true, Goal = GoalKind.Food, Step = StepVerb.Wait, Others = [.. pack.Skip(1)] };
        // The companion remembered walking home with fuel before it slept, by her activity's own name, and which way.
        Memory.Of(w.Agent(P)).Sightings[npc] = new Sighting(new TileId(camp.X + 3, camp.Y), Species.Human, 1, w.Minute - 25) { Activity = Activities.Save<Travel>(), Toward = camp };
        return w;
    }

    /// The fixture is kept indented so a format change reads as a diff; the tokens are the save's own.
    static string Indented(string json)
    {
        using var doc = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true })) doc.WriteTo(writer);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    [Fact]
    public void TheSampleSave_LoadsAndSavesAgain_ByteForByte()
    {
        string path = FixturePath();
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Indented(Save.WorldToJson(SampleWorld())));
        }
        Assert.True(File.Exists(path), $"No sample save at {path}: see documentation/save-format.md");
        string fixture = File.ReadAllText(path);
        Assert.True(fixture == Indented(Save.WorldToJson(Save.WorldFromJson(fixture))),
            $"The save format changed: loading {Path.GetFileName(path)} and saving again gives different bytes. " +
            "Make the change deliberate: documentation/save-format.md.");
    }

    /// A loaded sample runs on like any world: the format holds everything the world needs.
    [Fact]
    public void TheSampleSave_RunsOn_AsTheWorldItWasSavedFrom()
    {
        var loaded = Save.WorldFromJson(File.ReadAllText(FixturePath()));
        var again = Save.WorldFromJson(File.ReadAllText(FixturePath()));
        Sim.Step(loaded, new Wait(P), 120);
        Sim.Step(again, new Wait(P), 60);
        Sim.Step(again, new Wait(P), 60);
        Assert.Equal(Save.ToJson(loaded), Save.ToJson(again));
    }
}
