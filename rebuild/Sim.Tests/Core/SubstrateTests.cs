using System.Text.RegularExpressions;
using static TestKit;

namespace Survival.Tests;

/// Build step 2 (emergent-world-design §9): one reference to any thing, Cause on what persists,
/// signs as a view, conditions and capabilities read off the world.
public class SubstrateTests
{
    static readonly AgentId P = AgentId.Player;

    /// On to the next clock noon: light to work by. Nobody lives the minutes; the fires burn them.
    static void Midday(World w)
    {
        while (Weather.MinuteOfDay(w.Minute) != 12 * 60) TestKit.PassMinute(w);
    }

    /// This many animals spawned together on the tile, by the first of them.
    static AgentId Spawn(World w, Species s, int animals, TileId tile) => Group(w, s, animals, tile)[0];

    static List<AgentId> Group(World w, Species s, int animals, TileId tile) => Agents.SpawnGroup(w, s, tile, animals);

    /// The player kills a caribou on this tile with a spear in hand: the fight's own aftermath leaves the carcass.
    static Carcass PlayerKill(World w, TileId tile)
    {
        var caribou = Spawn(w, Species.Caribou, 1, tile);
        var spear = Items.Make("wooden_spear");
        Items.Pack(w, P).Gear.Add(spear);
        var enc = Combat.Create(w, [new Fighter(P) { Weapon = spear }], [new Fighter(caribou)], tile, 2, Awareness.Engaged, Awareness.Unaware);
        TestKit.BleedTo(w.Agent(caribou).Body);
        Combat.Finish(w, enc, []);
        return w.Tiles[tile].Carcasses!.MaxBy(c => c.Id)!;
    }

    // ---- LocationFeature and LocationFeatures.At ----

    [Fact]
    public void LocationFeaturesAt_NamesEveryKindOnTheTile_Sorted()
    {
        var w = Camp(out var camp);
        TestKit.Supply(w);
        PlayerKill(w, camp);
        Sim.Step(w, new PutDown(P, Resource.PineBranch, 1), 1);
        Sim.Step(w, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 0.3), 1);
        var things = LocationFeatures.At(w, camp).ToList();
        Assert.Equal(things.OrderBy(t => t).ToList(), things);
        var kinds = things.Select(t => t.Kind).ToHashSet();
        foreach (var k in new[] { LocationFeatureKind.Agent, LocationFeatureKind.Carcass, LocationFeatureKind.Pool, LocationFeatureKind.Pile, LocationFeatureKind.Shelter })
            Assert.Contains(k, kinds);
        // A pit is a thing; a carried torch never is.
        if (Fire.PitAt(w, camp) is FireId pit) Assert.Contains(new LocationFeature(LocationFeatureKind.Fire, camp, pit.Value), things);
        Assert.Contains(new LocationFeature(LocationFeatureKind.Agent, camp, P.Value), things);
        Assert.All(things, t => Assert.True(LocationFeatures.Exists(w, t), t.ToString()));
    }

    [Fact]
    public void LocationFeatures_SurviveSaveAndLoad_AndTheRemovalOfOthers()
    {
        var w = Camp(out var camp);
        var first = PlayerKill(w, camp);
        var second = PlayerKill(w, camp);
        var secondRef = new LocationFeature(LocationFeatureKind.Carcass, camp, second.Id);
        Carcasses.Remove(w, camp, first);
        Assert.True(LocationFeatures.Exists(w, secondRef));
        Assert.Same(second, Carcasses.Find(w, camp, secondRef.Index));
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(LocationFeatures.At(w, camp), LocationFeatures.At(loaded, camp));
        Assert.Equal(second.Animal, Carcasses.Find(loaded, camp, secondRef.Index)!.Animal);
    }

    [Fact]
    public void ADeadPerson_IsABody_NotAnAgent()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        Assert.Equal(LocationFeatureKind.Agent, LocationFeatures.OfAgent(w, npc).Kind);
        TestKit.BleedTo(w.Agent(npc).Body);
        var body = LocationFeatures.OfAgent(w, npc);
        Assert.Equal(new LocationFeature(LocationFeatureKind.Body, camp, npc.Value), body);
        Assert.False(LocationFeatures.Exists(w, body with { Kind = LocationFeatureKind.Agent }));
        Assert.Contains(Signs.At(w, camp), s => s.Kind == SignKind.Body && s.LocationFeature == body);
    }

    [Fact]
    public void Trails_AreTracksIndexedByDirection()
    {
        var w = Camp(out var camp);
        var east = new TileId(camp.X + 1, camp.Y);
        for (int i = 0; i < 10; i++) Tracks.RecordMove(w, camp, east, Species.Human);
        var trail = LocationFeature.Trail(camp, Direction.East);
        Assert.Equal(Direction.East, trail.TrailDirection);
        Assert.Contains(trail, LocationFeatures.At(w, camp));
        // One edge is one ref (review): named from either end it is the same thing, listed once, on its west end.
        Assert.Equal(trail, LocationFeature.Trail(east, Direction.West));
        Assert.DoesNotContain(LocationFeatures.At(w, east), t => t.TrailDirection != null);
        Assert.True(LocationFeatures.Exists(w, trail));
        Assert.False(LocationFeatures.Exists(w, new LocationFeature(LocationFeatureKind.Track, east, LocationFeature.TrailIndexBase + (int)Direction.West)));
        Assert.Contains(new LocationFeature(LocationFeatureKind.Track, camp, (int)Species.Human), LocationFeatures.At(w, camp));
    }

    // ---- Cause ----

    [Fact]
    public void Carcasses_KeepWhoKilledThemAndHow()
    {
        var w = Camp(out var camp);
        var byPlayer = PlayerKill(w, camp);
        Assert.Equal(new Cause(P, "the player's wooden spear"), byPlayer.Cause);

        var caribou = Spawn(w, Species.Caribou, 1, camp);
        var pack = Group(w, Species.Wolf, 4, camp);
        var wolves = pack[0];
        var hunt = Combat.Create(w, [.. pack.Select(id => new Fighter(id))], [new Fighter(caribou)], camp, 2, Awareness.Engaged, Awareness.Unaware);
        TestKit.BleedTo(w.Agent(caribou).Body);
        Combat.ResolveHeadless(w, hunt, []);
        var byPack = w.Tiles[camp].Carcasses!.Single(c => c.Id != byPlayer.Id);
        Assert.Equal(new Cause(wolves, "a wolf pack"), byPack.Cause);

        // Bled out on its own: no one is named.
        var lone = Spawn(w, Species.Caribou, 1, camp);
        TestKit.BleedTo(w.Agent(lone).Body);
        w.Minute++; // a minute its wounds have not lived yet
        Fauna.Tick(w, w.Agent(lone), []);
        Assert.Contains(w.Tiles[camp].Carcasses!, c => c.Cause == Body.UnnamedInjuries);
    }

    [Fact]
    public void Piles_FirePitsAndShelters_KeepWhoMadeThem()
    {
        var w = Camp(out var camp);
        TestKit.Supply(w);
        var away = new TileId(camp.X + 6, camp.Y); // an NPC to name, out of the way of the player's pile
        var npc = Npc.Spawn(w, away, away);
        Assert.Equal(new Cause(null, Cause.Natural), w.Shelters[camp].Cause);

        Sim.Step(w, new PutDown(P, Resource.PineBranch, 1), 1);
        Assert.Equal(new Cause(P, "put down by the player"), w.Tiles[camp].PileCause);
        // The pile keeps its maker while it stands; emptied, it is gone with its cause.
        TestKit.Give(Items.PileAt(w, camp, new Cause(npc, "put down by a person")), Resource.OakBranch, 1);
        Assert.Equal(P, w.Tiles[camp].PileCause!.Value.Who);
        Items.TakeFrom(w, P, null, Resource.PineBranch, 9, [], new Inventory());
        Items.TakeFrom(w, P, null, Resource.OakBranch, 9, [], new Inventory());
        Assert.Null(w.Tiles.GetValueOrDefault(camp)?.PileCause);

        for (int i = 0; i < 20 && Fire.PitAt(w, camp) == null; i++)
            Sim.Step(w, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 0.3), 1);
        Assert.Equal(new Cause(P, "lit by the player with a fire striker"), w.Fires[Fire.PitAt(w, camp)!.Value].Cause);

        var east = new TileId(camp.X + 1, camp.Y);
        w.Agent(P).Tile = east;
        TestKit.GivePieces(Items.Pack(w, P), Resource.PineBranch, 6);
        var r = Sim.Step(w, new Make(P, "lean_to"), 60);
        Assert.True(w.Shelters.ContainsKey(east), $"{r.InterruptedReason} at {w.Minute}");
        Assert.Equal(new Cause(P, "built by the player"), w.Shelters[east].Cause);
    }

    [Fact]
    public void Causes_AreSavedAndLoaded_AndNameTheGoneAsLabels()
    {
        var w = Camp(out var camp);
        var wolves = Spawn(w, Species.Wolf, 1, camp);
        var caribou = Spawn(w, Species.Caribou, 1, camp);
        var hunt = Combat.Create(w, [new Fighter(wolves)], [new Fighter(caribou)], camp, 2, Awareness.Engaged, Awareness.Unaware);
        TestKit.BleedTo(w.Agent(caribou).Body);
        Combat.ResolveHeadless(w, hunt, []);
        Agents.Remove(w, wolves); // the killer is gone; its name stays on what it left
        var loaded = TestWorlds.Load(Save.ToJson(w));
        var c = loaded.Tiles[camp].Carcasses!.Single();
        Assert.Equal(new Cause(wolves, "a wolf"), c.Cause);
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
        Assert.Contains(Signs.At(loaded, camp), s => s.Kind == SignKind.Carcass && s.Cause == c.Cause);
    }

    // ---- Signs ----

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void SignsAt_AgreesWithTheFindDump()
    {
        var w = Phase3GateTests.BusyDay.Copy();
        var finds = Report.Finds(w);
        int signRows = 0;
        foreach (var t in w.Tiles.Keys.Concat(w.Agents.Values.Select(a => a.Tile)).Distinct())
            foreach (var s in Signs.At(w, t))
            {
                string? kind = s.Kind switch
                {
                    SignKind.Carcass => "carcass",
                    SignKind.Pile => "pile",
                    SignKind.FirePit => "fire pit",
                    SignKind.Shelter => "shelter",
                    SignKind.Bedding => "bedding",
                    SignKind.Prints => "tracks",
                    SignKind.Body when s.LocationFeature.Index != P.Value => "body",
                    SignKind.Trail when s.LocationFeature.TrailDirection is Direction.East or Direction.South => "trail",
                    _ => null,
                };
                if (kind == null) continue;
                signRows++;
                Assert.Contains(finds, f => f.Tile == t && f.Kind == kind && f.Cause == s.Cause?.ToString()
                    && f.AgeMinutes == (s.MadeMinute is long m ? w.Minute - m : null));
            }
        Assert.True(signRows > 5, $"only {signRows} signs");
        Assert.Contains(finds, f => f.Kind == "carcass" && f.Cause != null);
        Assert.Contains(finds, f => f.Kind == "shelter" && f.Cause == Cause.Natural);
    }

    [Fact]
    public void WorkedAndGrazedGround_AreSigns()
    {
        var w = Camp(out var camp);
        var forage = new PoolId(camp, 0);
        for (int i = 0; i < 12 && Pools.StateOf(w, forage) is not ForageState { HoursForaged: > 0 }; i++) Sim.Step(w, new Gather(P, 0), 60);
        Assert.Equal([SignKind.WorkedGround], Signs.At(w, camp).Where(s => s.LocationFeature == new LocationFeature(LocationFeatureKind.Pool, camp, 0)).Select(s => s.Kind));
        Pools.SetGrazed(w, forage, ((ForagePool)Pools.At(w, camp)[0]).Items[0].Resource, 0.5);
        Assert.Contains(SignKind.Grazed, Signs.At(w, camp).Select(s => s.Kind));
    }

    [Fact]
    public void UsedGround_SignsSayHowMuchOfTheGroundIsUsed()
    {
        var w = TestWorlds.New(1);
        var camp = Map.Of(w).Camp;
        w.PoolCache = new()
        {
            [camp] = [new ForagePool("Ground", 1, [new ForageItem(Resource.Berries, 1, 0.1, 0.2)]), new TreePool("Forest", null, 10),
                new TreePool("Stand", Resource.BirchFirewood, 10, Trees: 4), new StockPool("Deadfall", "Gather deadwood", StockKind.Harvest, 5, [new StockItem(Resource.Stick, 4, 0.4, 168)], RevealAtHours: 0)],
        };
        Pools.ForageStateFor(w, new PoolId(camp, 0)).HoursForaged = 1.5; // the ground thinned to 1/(1 + 3)
        Pools.ForageStateFor(w, new PoolId(camp, 0)).LastForagedMinute = w.Minute;
        Pools.SetGrazed(w, new PoolId(camp, 0), Resource.Berries, 0.6);
        void Fell(int pool, int trees)
        {
            var rng = Rng.ForSystem(7, "felling");
            for (int down = 0; down < trees;) if (Pools.Chop(w, new PoolId(camp, pool), 10, rng).CameDown) down++;
        }
        Fell(1, 3);
        Fell(2, 2);
        Pools.WorkStock(w, new PoolId(camp, 3), 5, null); // one stick of four

        double LevelOf(SignKind kind, int pool) => Signs.At(w, camp).Single(s => s.Kind == kind && s.LocationFeature.Index == pool).Level!.Value;
        Assert.Equal(0.75, LevelOf(SignKind.WorkedGround, 0), 6);
        Assert.Equal(0.6, LevelOf(SignKind.Grazed, 0), 6);
        Assert.Equal(3.0 / Signs.StumpsToClearAnUncountedStand, LevelOf(SignKind.Felled, 1), 6); // an unlimited forest counts its stumps too
        Assert.Equal(0.5, LevelOf(SignKind.Felled, 2), 6);
        Assert.Equal(0.25, LevelOf(SignKind.Picked, 3), 6);
    }

    // ---- reading never writes ----

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void LocationFeaturesSignsAndConditions_NeverChangeTheWorld()
    {
        var w = Phase3GateTests.BusyDay.Copy();
        var camp = Map.Of(w).Camp;
        // Somewhere snowed under and never looked at: Conditions peeks at the ground without keeping it.
        var hidden = HiddenStockTile(w, camp, 40, untouched: true);
        var tiles = w.Tiles.Keys.Concat(w.Agents.Values.Select(a => a.Tile)).Append(hidden).Distinct().ToList();
        string before = Save.ToJson(w);
        int read = 0;
        foreach (var t in tiles)
        {
            _ = Signs.At(w, t).ToList();
            foreach (var thing in LocationFeatures.At(w, t))
            {
                Conditions.Of(w, P, thing);
                Conditions.Occupied(w, P, thing);
                Conditions.Refusal(w, P, thing);
                read++;
            }
        }
        Assert.True(read > 50, $"read only {read} things");
        Assert.Equal(before, Save.ToJson(w));
    }

    // ---- capabilities ----

    [Fact]
    public void Capabilities_AreTheWorkingGearsRowsTogether()
    {
        var pack = new Inventory();
        Assert.Equal(Capability.None, Capabilities.Of(pack));
        pack.Gear.Add(Items.Make("flint_axe"));
        pack.Gear.Add(Items.Make("bone_shovel"));
        pack.Gear.Add(Items.Make("stone"));
        Assert.Equal(Capability.Cutting | Capability.Striking | Capability.Digging, Capabilities.Of(pack));
        pack.Gear[1].Durability = 0; // broken: it does nothing
        Assert.Equal(Capability.Cutting | Capability.Striking, Capabilities.Of(pack));
        Assert.All(Items.GearKinds, g => Assert.NotNull(g.Value.Capabilities));
    }

    /// A hidden stock near camp, found by the player, with the player standing on it. untouched:
    /// one on a tile nothing has observed, left as it is.
    static TileId HiddenStockTile(World w, TileId near, int radius, bool untouched = false)
    {
        for (int r = 1; r <= radius; r++)
            for (int dx = -r; dx <= r; dx++)
                foreach (int dy in new[] { r - Math.Abs(dx), -(r - Math.Abs(dx)) })
                {
                    var t = new TileId(near.X + dx, near.Y + dy);
                    if (!Map.Of(w).InBounds(t) || untouched && w.Tiles.ContainsKey(t)) continue;
                    if (Pools.At(w, t).Any(p => p is StockPool { RevealAtHours: > 0 })) return t;
                }
        throw new InvalidOperationException("no hidden stock near camp");
    }

    static (World W, TileId Tile, int Pool) OnFoundStock()
    {
        var w = Camp(out var camp);
        var tile = HiddenStockTile(w, camp, 40);
        int pool = Pools.At(w, tile).ToList().FindIndex(p => p is StockPool { RevealAtHours: > 0 });
        ((PersonMind)w.Agent(P).Mind).Memory.Discovered.Add(new PoolId(tile, pool));
        w.Agent(P).Tile = tile;
        Midday(w);
        return (w, tile, pool);
    }

    static void SnowUnder(World w, TileId tile, double metres)
    {
        TestKit.EditGround(w, tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = metres, CompactionPct = 0.3, FrozenFractionPct = 1 }));
    }

    [Fact]
    public void AHiddenStock_UnderDeepSnow_IsBuried()
    {
        var (w, tile, pool) = OnFoundStock();
        var t = new LocationFeature(LocationFeatureKind.Pool, tile, pool);
        Assert.DoesNotContain(Conditions.Of(w, P, t), c => c.Kind == ConditionKind.Buried);
        SnowUnder(w, tile, 3);
        Assert.Contains(Conditions.Of(w, P, t), c => c.Kind == ConditionKind.Buried && c.Blocking);
    }

    /// Every gear row states what it can do, through the strict loader.
    [Theory]
    [InlineData("\"capabilities\": [\"Binding\", \"Sewing\"], ", "", "capabilities")]
    [InlineData("\"capabilities\": [\"Binding\", \"Sewing\"]", "\"capabilities\": [\"Sewing\", \"Sewing\"]", "listed twice")]
    [InlineData("\"capabilities\": [\"Binding\", \"Sewing\"]", "\"capabilities\": [\"None\"]", "names None")]
    [InlineData("\"capabilities\": [\"Binding\", \"Sewing\"]", "\"capabilities\": [\"Binding, Sewing\"]", "no Capability 'Binding, Sewing'")]
    [InlineData("\"capabilities\": [\"Binding\", \"Sewing\"]", "\"capabilities\": [\"cutting\"]", "no Capability 'cutting'")]
    public void Loader_RefusesAGearRow_WithBadCapabilities(string from, string to, string named)
    {
        var files = Content.EmbeddedFiles();
        Assert.Contains(from, files["items.json"]);
        int at = files["items.json"].IndexOf(from, StringComparison.Ordinal);
        files["items.json"] = files["items.json"][..at] + to + files["items.json"][(at + from.Length)..];
        Assert.Contains(named, Assert.Throws<InvalidDataException>(() => Content.Parse(files)).Message);
    }

    // ---- conditions in the refusals ----

    /// Buried is on in play, and a digging tool no longer excuses it: digging clears it (ConditionsTests).
    [Fact]
    public void ABuriedPool_RefusesGathering_ShovelOrNot()
    {
        var (w, tile, pool) = OnFoundStock();
        SnowUnder(w, tile, 3);
        var gather = new Gather(P, pool);
        Assert.Equal(Conditions.BuriedReason, Work.Refusal(w, gather)?.Reason);
        Assert.Equal(new MissingCapability(Capability.Digging), Work.Refusal(w, gather)?.Missing);
        Items.Pack(w, P).Gear.Add(Items.Make("bone_shovel")); // something to dig with: still buried, nothing missing
        Assert.Equal(new Refusal(Conditions.BuriedReason), Work.Refusal(w, gather));
    }

    /// Occupied is on (#468): a pack on the tile bars every verb on what it holds against someone who made none of it,
    /// except putting down, which lies on top.
    [Fact]
    public void Occupied_BarsEveryVerbOnWhatThePackHolds()
    {
        var w = Camp(out var camp);
        TestKit.Supply(w);
        var pack = Items.Pack(w, P);
        pack.Gear.Add(Items.Make("flint_knife"));
        var c = PlayerKill(w, camp);
        Sim.Step(w, new PutDown(P, Resource.PineBranch, 1), 1);
        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.IsActive(w.Fires[f])); i++)
            Sim.Step(w, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 0.3), 1);
        Midday(w);
        var npc = Npc.Spawn(w, camp);
        TestKit.Supply(w, npc);
        Items.Pack(w, npc).Gear.Add(Items.Make("flint_knife"));
        var refusals = new (string Name, Func<string?> Refusal)[]
        {
            ("butcher", () => Work.Refusal(w, new Butcher(npc, c.Id))?.Reason),
            ("pick up", () => Work.Refusal(w, new PickUp(npc, Resource.PineBranch, 1))?.Reason),
            ("put down", () => Work.Refusal(w, new PutDown(npc, Resource.BirchBranch, 1))?.Reason),
            ("gather", () => Work.Refusal(w, new Gather(npc, 0))?.Reason),
            ("add fuel", () => Fire.Refusal(w, new AddFuel(npc, Resource.BirchBranch, 1))?.Reason),
            ("charcoal", () => Fire.Refusal(w, new GatherCharcoal(npc))?.Reason),
            ("start fire", () => Fire.Refusal(w, new StartFire(npc, ToolType.FireStriker, Resource.BirchBark, 0.05, 0.3))?.Reason),
            ("improve shelter", () => Shelters.Refusal(w, new ImproveShelter(npc, ShelterStat.Insulation, Resource.PineBranch))?.Reason),
        };
        var before = refusals.Select(r => r.Refusal()).ToList();
        Spawn(w, Species.Wolf, 3, camp);
        const string held = "a wolf pack occupies it";
        var after = refusals.Select(r => (r.Name, r.Refusal())).ToList();
        Assert.Equal(refusals.Select((r, i) => (r.Name, r.Name == "put down" ? before[i] : held)), after);
        var kill = new LocationFeature(LocationFeatureKind.Carcass, camp, c.Id);
        Assert.Contains(Conditions.Of(w, npc, kill), x => x is { Kind: ConditionKind.Occupied, Blocking: true, Reason: held });
    }

    /// Occupied's exemptions: a pack does not hold what the viewer made (a pile, a fire, a shelter), and a pack that
    /// is afraid, running, or busy fighting someone else holds nothing. What the viewer killed is not exempt: a pack
    /// can take your kill. A fire on the tile is no exemption of its own: it clears them only through their fear.
    [Fact]
    public void Occupied_HasItsExemptions()
    {
        var w = Camp(out var camp);
        var npc = Npc.Spawn(w, camp);
        var theirs = Carcasses.Create(w, camp, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute, cause: new Cause(npc, "a person"));
        var t = new LocationFeature(LocationFeatureKind.Carcass, camp, theirs.Id);
        var pack = Group(w, Species.Wolf, 3, camp);
        bool Occupied(LocationFeature f, AgentId viewer) => Conditions.Occupied(w, viewer, f) != null;
        Assert.True(Occupied(t, P), "someone else's kill, with a pack on it");
        Assert.True(Occupied(t, npc), "the viewer's own kill: the wolves have taken it");
        Assert.False(Occupied(t, pack[0]), "a pack does not occupy its kill against itself");
        var goods = Items.PileAt(w, camp, new Cause(npc, "put down by a person"));
        TestKit.Give(goods, Resource.PineBranch, 1);
        var pile = LocationFeatures.PileAt(w, camp)!.Value;
        Assert.False(Occupied(pile, npc), "what the viewer made");
        Assert.True(Occupied(pile, P), "what someone else made");

        // Every wolf of the pack: each one attends on its own.
        var minds = pack.Select(id => Fauna.MindOf(w.Agent(id))).ToList();
        foreach (var mind in minds) mind.Fear = 0.9;
        Assert.False(Occupied(t, P), "an afraid pack");
        foreach (var mind in minds) mind.Fear = 0;
        foreach (var id in pack) TestKit.SetFleeing(w, w.Agent(id), camp);
        Assert.False(Occupied(t, P), "a running pack");
        foreach (var id in pack) TestKit.SetFleeing(w, w.Agent(id), null);
        var enc = Combat.Create(w, [new Fighter(npc)], [.. pack.Select(id => new Fighter(id))], camp, 8, Awareness.Engaged, Awareness.Engaged);
        Assert.False(Occupied(t, P), "a pack fighting someone else");
        w.Encounters.Remove(enc);
        Assert.True(Occupied(t, P));

        TestKit.Supply(w);
        Midday(w);
        for (int i = 0; i < 20 && !(Fire.PitAt(w, camp) is FireId f && Fire.Burns(Fire.Phase(w.Fires[f]))); i++)
            Fire.Act(w, new StartFire(P, ToolType.FireStriker, Resource.BirchBark, 0.05, 1.0), []);
        Assert.True(Fire.Burns(Fire.Phase(w.Fires[Fire.PitAt(w, camp)!.Value])));
        Assert.True(Occupied(t, P), "a fire on the tile: no special case, until it frightens them");
    }

    [Fact]
    public void Occupied_NeverHoldsYourOwnTent()
    {
        var w = Camp(out var camp);
        var east = new TileId(camp.X + 1, camp.Y);
        w.Agent(P).Tile = east;
        Midday(w);
        Items.Pack(w, P).Gear.Add(Items.Make("hide_tent"));
        Sim.Step(w, new Make(P, "tent"), 600);
        Assert.NotNull(w.Shelters[east].Tent);
        Assert.Equal(new Cause(P, "pitched by the player"), w.Shelters[east].Cause);
        Spawn(w, Species.Bear, 1, east);
        Assert.Null(Shelters.Refusal(w, new PackTent(P)));
        var tent = LocationFeatures.ShelterAt(w, east)!.Value;
        Assert.Null(Conditions.Occupied(w, P, tent));
        var npc = Npc.Spawn(w, east);
        Assert.Equal("a bear occupies it", Conditions.Occupied(w, npc, tent)?.Reason);
    }

    /// The things' own wording: unchanged.
    [Fact]
    public void ExistingReasons_AreUnchanged()
    {
        var w = Camp(out var camp);
        Assert.Equal("no such carcass here", Work.Refusal(w, new Butcher(P, 99))?.Reason);
        Assert.Equal("nothing like that here", Work.Refusal(w, new Gather(P, 99))?.Reason);
        Assert.Equal("no pine branches in the pile here", Work.Refusal(w, new PickUp(P, Resource.PineBranch, 1))?.Reason);
        TestKit.Give(Items.Pack(w, P), Resource.PineBranch, 1);
        Assert.Equal("no fire here", Fire.Refusal(w, new AddFuel(P, Resource.PineBranch, 1))?.Reason);
        Assert.Equal("no charcoal here", Fire.Refusal(w, new GatherCharcoal(P))?.Reason);
        Assert.Equal("there's no tent to pack up here", Shelters.Refusal(w, new PackTent(P))?.Reason);
        w.Agent(P).Tile = new TileId(camp.X + 1, camp.Y);
        Assert.Equal("there's no shelter here to improve", Shelters.Refusal(w, new ImproveShelter(P, ShelterStat.Insulation, Resource.PineBranch))?.Reason);
    }

    /// Every feature is acted on from its own tile: a neighbour's is as out of reach as a far one's.
    [Fact]
    public void Conditions_ReachOnlyTheTileItIsOn()
    {
        var w = Camp(out var camp);
        var far = Enumerable.Range(2, 20).Select(d => new TileId(camp.X + d, camp.Y)).First(t => Pools.At(w, t).Count > 0);
        Assert.Equal(Conditions.OutOfReach, Conditions.Refusal(w, P, new LocationFeature(LocationFeatureKind.Pool, far, 0))?.Reason);
        var next = Enum.GetValues<Direction>().Select(d => Map.Step(camp, d)).First(t => Pools.At(w, t).Count > 0);
        Assert.Equal(Conditions.OutOfReach, Conditions.Refusal(w, P, new LocationFeature(LocationFeatureKind.Pool, next, 0))?.Reason);
        Assert.Null(Conditions.Refusal(w, P, new LocationFeature(LocationFeatureKind.Pool, camp, 0)));
    }

    [Fact]
    public void Conditions_AskOnlyOfThingsThatAreThere()
    {
        var w = Camp(out var camp);
        Assert.Throws<ArgumentException>(() => Conditions.Refusal(w, P, new LocationFeature(LocationFeatureKind.Carcass, camp, 12345)));
        Assert.Throws<ArgumentException>(() => Conditions.Of(w, P, new LocationFeature(LocationFeatureKind.Pool, camp, 12345)));
    }

    // ---- the switch rule ----

    /// Every switch over LocationFeatureKind is a switch expression that names every kind and has no default
    /// arm, so adding a kind fails the build (CS8509, an error in Sim) wherever it is not handled.
    [Fact]
    public void EveryLocationFeatureKindSwitch_IsAnExpressionNamingEveryKind_WithNoDefault()
    {
        var dir = ArchitectureTests.SimSourceDir();
        var csproj = File.ReadAllText(Path.Combine(dir, "Sim.csproj"));
        Assert.Matches(@"<WarningsAsErrors>[^<]*CS8509[^<]*</WarningsAsErrors>", csproj);
        var kinds = Enum.GetNames<LocationFeatureKind>();
        int switches = 0;
        var problems = new List<string>();
        foreach (var file in ArchitectureTests.SimFiles())
        {
            var text = string.Join("\n", File.ReadLines(file).Select(l => Regex.Replace(l, @"//.*$", "")));
            if (Regex.IsMatch(text, @"case\s+LocationFeatureKind\.")) problems.Add($"{Path.GetFileName(file)}: a switch statement over LocationFeatureKind");
            foreach (Match sw in Regex.Matches(text, @"\bswitch\s*\{"))
            {
                int depth = 0, end = sw.Index + sw.Length - 1;
                for (int i = end; i < text.Length; i++)
                {
                    if (text[i] == '{') depth++;
                    else if (text[i] == '}' && --depth == 0) { end = i; break; }
                }
                string body = text[(sw.Index + sw.Length)..end];
                // Only the arms of this switch, not of switches nested in it.
                string top = Regex.Replace(body, @"\{[^{}]*\}", "");
                if (!Regex.IsMatch(top, @"LocationFeatureKind\.\w+(\s+or\s+LocationFeatureKind\.\w+)*\s*=>")) continue;
                switches++;
                var named = Regex.Matches(top, @"LocationFeatureKind\.(\w+)").Select(x => x.Groups[1].Value).ToHashSet();
                var missing = kinds.Where(k => !named.Contains(k)).ToList();
                if (missing.Count > 0) problems.Add($"{Path.GetFileName(file)}: a LocationFeatureKind switch without {string.Join(", ", missing)}");
                if (Regex.IsMatch(top, @"(^|[\s,{])_\s*=>")) problems.Add($"{Path.GetFileName(file)}: a LocationFeatureKind switch with a default arm");
            }
        }
        Assert.True(switches >= 4, $"found only {switches} LocationFeatureKind switches");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
