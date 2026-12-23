using System.Text.Json;

namespace Survival.Web.Tests;

/// The tile sheet (#602, spec 2026-12-03 "what the player reads"): what the player is shown of a tile they know, read
/// through the view the host builds. Oracles are the spec's groups and rules (documentation/ui-rules.md) and the world as
/// the test set it up, never the sheet's own code.
public class TileSheetTests
{
    const int Seed = 1;
    static readonly string[] Groups = ["The place", "Here", "Animals", "Forage", "Ground", "Shelter from the weather"];

    static ViewDto Parse(string json) => JsonSerializer.Deserialize(json, HostJson.Default.ViewDto)!;

    static TileMenuDto Menu(GameHost h, TileId t) =>
        Parse(h.Act($"{{\"look\":{{\"x\":{t.X},\"y\":{t.Y}}}}}")).Look ?? throw new Xunit.Sdk.XunitException($"No menu for {t}");

    static TileSheetDto Look(GameHost h, TileId t) => Menu(h, t).Sheet ?? throw new Xunit.Sdk.XunitException($"No sheet for {t}");

    static string Json(TileSheetDto s) => JsonSerializer.Serialize(s, HostJson.Default.TileSheetDto);

    static IEnumerable<SheetFactDto> Facts(SheetGroupDto g) => g.Entries.SelectMany(e => e.Lines.Prepend(e.Fact));

    static SheetGroupDto Group(TileSheetDto s, string title) => s.Groups.Single(g => g.Title == title);

    static (GameHost Host, World World, Agent Player) Scenario(string name)
    {
        var h = new GameHost();
        h.NewGame(Seed);
        Scenarios.Apply(h, name);
        return (h, h.World, h.World.Agent(AgentId.Player));
    }

    /// The old camp in the sheet scenario: the tile with the lean-to.
    static TileId OldCamp(World w) => w.Shelters.Single(s => s.Value.Name == "Lean-to").Key;

    static IEnumerable<TileId> Known(World w, Agent p)
    {
        var m = Map.Of(w);
        return Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).Where(t => MapView.Explored(w, p, t));
    }

    /// A small-game hotspot or den the player has found is named under Here and marked on the map as a discovery; unfound, neither.
    [Theory]
    [InlineData(typeof(SmallGameFind))]
    [InlineData(typeof(SmallGameDen))]
    public void A_found_small_game_hotspot_or_den_is_named_under_Here_and_marked_on_the_map(Type kind)
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var m = Map.Of(w);
        var hotspot = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .SelectMany(t => Pools.At(w, t).Select((def, i) => new PoolId(t, i)))
            .First(id => Pools.Def(w, id).GetType() == kind);
        string name = Pools.Def(w, hotspot).Name;
        p.Tile = hotspot.Tile;
        Memory.Of(p).Places.TryAdd(hotspot.Tile, new TileMemory { SeenMinute = w.Minute }); // stood there, as whoever found it has
        bool Marked() => MapView.Remembered(w, p).Places.Any(x => (x.X, x.Y) == (hotspot.Tile.X, hotspot.Tile.Y) && x.Discovery);

        Assert.DoesNotContain(Group(Look(h, hotspot.Tile), "Here").Entries, e => e.Fact.Label == name);
        Assert.False(Marked());
        Memory.Of(p).Discovered.Add(hotspot);
        Assert.Contains(Group(Look(h, hotspot.Tile), "Here").Entries, e => e.Fact.Label == name);
        Assert.True(Marked());
    }

    /// Each discovered find is its own line, named as the find is, not one "Something you discovered" for all.
    [Fact]
    public void Two_discovered_finds_on_a_tile_are_two_lines_each_with_its_own_name()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var m = Map.Of(w);
        var ids = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .Select(t => Pools.At(w, t).Select((def, i) => new PoolId(t, i)).Where(id => Pools.Def(w, id) is StockPool).Take(2).ToList())
            .First(l => l.Count == 2);
        var tile = ids[0].Tile;
        p.Tile = tile;
        Memory.Of(p).Places.TryAdd(tile, new TileMemory { SeenMinute = w.Minute });
        foreach (var id in ids) Memory.Of(p).Discovered.Add(id);

        var labels = Group(Look(h, tile), "Here").Entries.Select(e => e.Fact.Label).ToList();
        Assert.DoesNotContain("Something you discovered", labels);
        foreach (var id in ids) Assert.Contains(Pools.Def(w, id).Name, labels);
    }

    /// In sight the menu's list is who is there, so the sheet's animals are left off it.
    [Fact]
    public void A_known_tile_opens_with_its_groups_in_order_and_Ground_and_Shelter_closed()
    {
        var (h, w, p) = Scenario("sheet");
        Assert.True(Sight.InSight(w, p, OldCamp(w)));
        var sheet = Look(h, OldCamp(w));
        Assert.Equal(Groups.Where(g => g != TileSheet.AnimalsGroup), sheet.Groups.Select(g => g.Title));
        Assert.Equal([true, true, true, false, false], sheet.Groups.Select(g => g.Open));
    }

    /// Each location feature once under Here, with its facts beneath it: the cold pit, the lean-to, the carcass.
    [Fact]
    public void The_old_camp_lists_its_pit_shelter_and_carcass_once_each()
    {
        var (h, w, _) = Scenario("sheet");
        var here = Group(Look(h, OldCamp(w)), "Here").Entries.Select(e => e.Fact).ToList();
        Assert.Equal("Cold", Assert.Single(here, f => f.Label == "Fire pit").Value);
        Assert.Equal("Lean-to", Assert.Single(here, f => f.Label == "Shelter").Value);
        Assert.Equal("Caribou", Assert.Single(here, f => f.Label == "Carcass").Value);
    }

    /// Used ground is listed under Here as its sign, with when it was last used: the camp's ground, foraged and grazed.
    [Fact]
    public void Worked_and_grazed_ground_are_listed_with_when_they_were_last_used()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var camp = w.Agent(AgentId.Player).Tile;
        var forage = new PoolId(camp, 0);
        for (int i = 0; i < 12 && Pools.StateOf(w, forage) is not ForageState { HoursForaged: > 0 }; i++) Sim.Step(w, new Gather(AgentId.Player, 0), 60);
        Pools.SetGrazed(w, forage, ((ForagePool)Pools.At(w, camp)[0]).Items[0].Resource, 0.5);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var here = Group(Look(h, camp), "Here").Entries;
        foreach (var label in new[] { "Worked ground", "Grazed ground" })
            Assert.Equal("Last", Assert.Single(here, e => e.Fact.Label == label).Lines.Single().Label);
    }

    /// A body that cannot walk has no time to cross a tile, and its sheet still opens.
    [Fact]
    public void A_player_who_cannot_walk_gets_the_sheet_without_a_time_to_cross()
    {
        var (h, w, p) = Scenario("sheet");
        foreach (var leg in p.Body.Regions.Where(r => r.Name.EndsWith("Leg")))
            foreach (var layer in leg.Layers) Body.SetCondition(p.Body, layer, 0);
        Assert.DoesNotContain(Group(Look(h, OldCamp(w)), "The place").Entries, e => e.Fact.Label == "To cross");
    }

    [Fact]
    public void Prints_and_a_herd_in_sight_show_with_their_count_activity_and_when()
    {
        var (h, w, p) = Scenario("sheet");
        var wolves = Known(w, p).Select(t => Look(h, t)).SelectMany(s => Group(s, "Here").Entries)
            .Where(e => e.Fact.Label == "Prints" && e.Fact.Value == "Wolf").Select(e => e.Lines.ToDictionary(l => l.Label)).ToList();
        // Four walked in from the tile south of it, a minute before the player looked: count as a number, heading and age.
        Assert.Contains(wolves, l => l["Count"].Value == "4" && l["Heading"].Value == "North" && l["Made"].Minute is long made && w.Minute - made <= 2);
        var animal = w.Agents.Values.First(a => a.Species == Species.Caribou && Sight.InSight(w, p, a.Tile));
        var herd = Menu(h, animal.Tile).Actors.Where(a => a.Name.StartsWith("Caribou")).ToList();
        Assert.Equal(6, herd.Count);
        Assert.All(herd, a => Assert.Equal("One of a herd of 6", a.Group));
        var hover = Parse(h.View()).Map!.Sightings.First(s => s.X == animal.Tile.X && s.Y == animal.Tile.Y);
        Assert.False(string.IsNullOrEmpty(hover.Activity));
        Assert.Equal(hover.Activity, herd[0].Doing);
    }

    /// ui-rules: one fact to a line, never joined by a separator.
    [Fact]
    public void Every_fact_is_its_own_line_with_no_separator()
    {
        var (h, w, p) = Scenario("sheet");
        foreach (var t in Known(w, p).Where((_, i) => i % 7 == 0).Append(OldCamp(w)))
            foreach (var f in Look(h, t).Groups.SelectMany(Facts))
            {
                Assert.False(string.IsNullOrEmpty(f.Icon), $"{f.Label} has no icon");
                foreach (var text in new[] { f.Label, f.Value ?? "" })
                    Assert.DoesNotMatch("[·;|•]| - ", text);
            }
    }

    /// WLD-15: the terrain as the place it is, not the flattened code word ("water", "rock").
    [Fact]
    public void Terrain_is_named_as_the_place_not_a_flattened_category()
    {
        var (h, w, p) = Scenario("sheet");
        var m = Map.Of(w);
        var expected = new Dictionary<Terrain, string> { [Terrain.Water] = "Frozen lake", [Terrain.Rock] = "Rocky ground", [Terrain.Plain] = "Open plain", [Terrain.Forest] = "Forest" };
        int checkedTiles = 0;
        foreach (var t in Known(w, p).Where(t => m.CaveAt(t) == Cave.None && expected.ContainsKey(m.TerrainAt(t)) && m.SiteAt(t) == null).Take(60))
        {
            var place = Group(Look(h, t), "The place");
            Assert.Equal(expected[m.TerrainAt(t)], place.Entries.Single(e => e.Fact.Label == "Terrain").Fact.Value);
            checkedTiles++;
        }
        Assert.True(checkedTiles > 10, $"{checkedTiles} tiles");
    }

    /// Ground gives the snow in cm, what lies on top, standing water in cm and the footing in a word, only what is there:
    /// bare in July, snow in January, and the footing word follows the ground.
    [Fact]
    public void Ground_gives_snow_and_water_in_cm_and_a_footing_word_that_changes_with_the_ground()
    {
        var july = new GameHost();
        july.NewGame(Seed);
        var camp = july.World.Agent(AgentId.Player).Tile;
        var bare = Group(Look(july, camp), "Ground").Entries.Select(e => e.Fact).ToList();
        Assert.Equal(["Footing"], bare.Select(f => f.Label));
        Assert.Equal("Good", bare[0].Value);

        var (h, w, p) = Scenario("sheet");
        var footings = new HashSet<string>();
        foreach (var t in Known(w, p).Where(t => Map.Of(w).TerrainAt(t).IsPassable()))
        {
            var ground = Group(Look(h, t), "Ground").Entries.Select(e => e.Fact).ToList();
            Assert.Equal("Footing", ground[^1].Label);
            footings.Add(ground[^1].Value!);
            var labels = ground.Select(f => f.Label).ToList();
            Assert.Equal(labels.OrderBy(l => Array.IndexOf<string>(["Snow", "Surface", "Standing water", "Footing"], l)), labels);
            foreach (var f in ground.Where(f => f.Label is "Snow" or "Standing water")) Assert.Matches(@"^[1-9]\d* cm$", f.Value);
            foreach (var f in ground.Where(f => f.Label == "Surface")) Assert.Contains(f.Value, (string[])["Crust", "Slush", "Ice", "Mud"]);
            if (t == p.Tile)
                Assert.Equal($"{Math.Round(Ground.Within(w, t).SnowDepthM * 100)} cm", ground.Single(f => f.Label == "Snow").Value);
        }
        Assert.True(footings.Count >= 2, $"one footing word across the winter's ground: {string.Join(", ", footings)}");
    }

    [Fact]
    public void Out_of_sight_the_sheet_says_when_it_was_last_seen_and_in_sight_it_does_not()
    {
        var (h, w, p) = Scenario("trails"); // walked out along the route and back: ground behind them out of sight
        Assert.Null(Look(h, p.Tile).SeenMinute);
        var away = Known(w, p).First(t => !Sight.InSight(w, p, t) && t != p.Tile);
        var sheet = Look(h, away);
        Assert.Equal(Memory.Of(p).Explored!.At(away)!.Value.SeenMinute, sheet.SeenMinute);
        Assert.True(sheet.SeenMinute < w.Minute);
    }

    [Fact]
    public void A_look_runs_no_time_and_a_tile_never_seen_has_no_sheet()
    {
        var h = new GameHost();
        var before = Parse(h.NewGame(Seed));
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var m = Map.Of(w);
        var unseen = Enumerable.Range(0, m.Width).Select(x => new TileId(x, 0)).First(t => !MapView.Explored(w, p, t));
        var v = Parse(h.Act($"{{\"look\":{{\"x\":{unseen.X},\"y\":{unseen.Y}}}}}"));
        Assert.Equal(before.Minute, v.Minute);
        Assert.Null(v.Look!.Sheet);
    }

    /// Remains laid on the player's own tile and taken in (#605): each from a body hurt and killed as the world would.
    static TileSheetDto Found(Action<World, TileId> lay)
    {
        var (h, w, p) = Scenario("sheet");
        lay(w, p.Tile);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        return Look(h, p.Tile);
    }

    static BodyState Caribou(World w, DamageInfo? blow = null, Cause? died = null)
    {
        var body = SpeciesTable.NewBody(Species.Caribou, w.Rng("test"));
        if (blow != null) Body.Damage(body, blow, w.Rng("test"));
        if (died is { } cause) while (Body.IsAlive(body)) Body.Damage(body, new DamageInfo(0.05, DamageType.Internal, BodyTarget.Heart, By: cause), w.Rng("test"));
        return body;
    }

    static IReadOnlyList<(string Label, string? Value)> Lines(TileSheetDto s, string label) =>
        [.. Group(s, "Here").Entries.Single(e => e.Fact.Label == label).Lines.Select(l => (l.Label, l.Value))];

    /// What waits at the fire is named by what it is: melted water is water, a cooked cut is meat, each with its icon.
    static IReadOnlyList<SheetFactDto> AtTheFire(Action<Inventory, StationState> put)
    {
        var sheet = Found((w, t) =>
        {
            if (Fire.PitAt(w, t) == null) w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = t };
            var pit = Fire.PitAt(w, t)!.Value;
            w.Fires[pit].BurningKg[Resource.BirchFirewood] = 5;
            var s = new StationState();
            put(s.Ready, s);
            w.Stations[pit] = s;
        });
        return Group(sheet, "Here").Entries.Single(e => e.Fact.Label == "Fire pit").Lines.Where(l => l.Label != "Fuel").ToList();
    }

    [Fact]
    public void Melted_water_at_the_fire_is_named_water_with_the_water_icon()
    {
        var line = Assert.Single(AtTheFire((ready, _) => Items.Add(ready, Resource.Water, 4)));
        Assert.Equal(("ui/water", "Water", "Ready, 4 L"), (line.Icon, line.Label, line.Value));
    }

    [Fact]
    public void A_cooked_cut_at_the_fire_is_named_meat_and_one_cooking_beside_it_too()
    {
        var lines = AtTheFire((ready, s) =>
        {
            Items.AddPiece(ready, Resource.CookedMeat, 0.4);
            s.Working.Add(new Transformation { Recipe = "cook_meat", Input = Resource.RawMeat, Put = new Inventory { Pieces = { [Resource.RawMeat] = [0.7] } }, SetBy = AgentId.Player });
        });
        Assert.Equal([("ui/meat", "Cooked meat", "Ready, 0.4 kg"), ("ui/meat", "Raw meat", "Working, 0.7 kg")],
            lines.Select(l => (l.Icon, l.Label, l.Value)));
    }

    /// Out of sight, the fire's line is the resource remembered waiting there, as of the visit.
    [Fact]
    public void Out_of_sight_the_fire_shows_the_resource_remembered_waiting()
    {
        var (h, w, p) = Scenario("trails");
        var away = Known(w, p).First(t => !Sight.InSight(w, p, t) && Map.Of(w).TerrainAt(t).IsPassable());
        var mem = Memory.Of(p).Places[away];
        mem.Fire = FirePhase.Steady;
        mem.VisitedMinute = w.Minute - 60;
        mem.Station = new StationMark(StationStage.Ready, Resource.Water);
        var line = Assert.Single(Group(Look(h, away), "Here").Entries.Single(e => e.Fact.Label == "Fire pit").Lines, l => l.Icon != "ui/fuel");
        Assert.Equal(("ui/water", "Water", "Ready", w.Minute - 60), (line.Icon, line.Label, line.Value, line.Minute));
    }

    [Fact]
    public void The_sheet_scenario_sets_a_snare_at_the_old_camp()
    {
        var (h, w, _) = Scenario("sheet");
        var camp = OldCamp(w);
        Assert.Single(Snares.At(w, camp));
        Assert.Contains(Group(Look(h, camp), "Here").Entries, e => e.Fact.Label == "Simple Snare" && e.Fact.Value == "Set");
    }

    /// A snare is shown as its setter last left it (#698): a catch made since shows only once they check it.
    [Fact]
    public void A_snare_shows_as_last_checked_on_the_sheet_and_the_map()
    {
        var (h, w, p) = Scenario("sheet");
        var t = p.Tile;
        long setAt = w.Minute;
        var id = new SnareId(w.NextSnareId++);
        w.Snares[id] = new SnareState { Tile = t, Gear = Items.Make("sinew_snare"), SetBy = p.Id };
        Memory.Of(p).KnowSnare(w, t, new SnareSeen("sinew_snare", SnareFound.Set, setAt));
        Sim.Step(w, new Wait(AgentId.Player), 30);
        // Since then it has taken a hare, unseen.
        var hare = Carcasses.Create(w, t, "Hare", SpeciesTable.NewBody(Species.Hare, w.Rng("test")), w.Minute);
        w.Snares[id].Held = hare.Id;
        Sim.Step(w, new Wait(AgentId.Player), 1);

        var line = Assert.Single(Group(Look(h, t), "Here").Entries, e => e.Fact.Label == "Sinew Snare").Fact;
        Assert.Equal(("Set", (long?)setAt), (line.Value, line.Minute));
        Assert.DoesNotContain(Group(Look(h, t), "Here").Entries, e => e.Fact.Label == "Carcass");
        Assert.True(Parse(h.View()).Map.Places.Single(m => (m.X, m.Y) == (t.X, t.Y)).Snare);

        long checkedAt = w.Minute;
        Sim.Step(w, new CheckSnare(p.Id, id), Snares.CheckMinutes);
        line = Assert.Single(Group(Look(h, t), "Here").Entries, e => e.Fact.Label == "Sinew Snare").Fact;
        Assert.Equal(("Took a catch", (long?)checkedAt), (line.Value, line.Minute));
        Assert.Contains(Group(Look(h, t), "Here").Entries, e => e.Fact.Label == "Carcass" && e.Fact.Value == "Hare");
    }

    /// A snare found broken names what broke it, as read at the check: #915.
    [Fact]
    public void A_broken_snare_names_its_breaker_on_the_sheet()
    {
        var (h, w, p) = Scenario("snare-broken");
        var line = Assert.Single(Group(Look(h, p.Tile), "Here").Entries, e => e.Fact.Label == "Simple Snare").Fact;
        Assert.Equal("Broken by a bear", line.Value);
    }

    [Fact]
    public void A_wolf_kill_shows_a_wolfs_tooth_marks()
    {
        var sheet = Found((w, t) => Carcasses.Create(w, t, "Caribou",
            Caribou(w, new DamageInfo(1, DamageType.Pierce, Maker: new WoundMaker(Species.Wolf))), w.Minute));
        Assert.Contains(("Tooth marks", "Wolf"), Lines(sheet, "Carcass"));
    }

    /// A discovery's carcass died of something: the found scenario's frozen hare, killed where wolves range.
    [Fact]
    public void A_found_carcass_a_wolf_killed_shows_its_tooth_marks_and_the_wolf_ate_from_it()
    {
        var (h, _, p) = Scenario("found");
        var lines = Lines(Look(h, p.Tile), "Carcass");
        Assert.Contains(("Tooth marks", "Wolf"), lines);
        Assert.Contains(("Eaten by", "Wolf"), lines);
    }

    /// The spear is told, the one who held it never: not their name, not "a person".
    [Fact]
    public void A_speared_kill_shows_a_spear_wound_and_no_one_s_name()
    {
        string? name = null;
        var sheet = Found((w, t) =>
        {
            var npc = Npc.Spawn(w, Map.Step(t, Direction.North));
            name = Names.Person(w, npc);
            Carcasses.Create(w, t, "Caribou", Caribou(w, new DamageInfo(1, DamageType.Pierce, Maker: new WoundMaker(Species.Human, ToolType.Spear))),
                w.Minute, cause: new Cause(npc, $"{name}'s wooden spear"));
        });
        Assert.Equal([("Spear wound", null)], Lines(sheet, "Carcass"));
        Assert.DoesNotContain(name!, Json(sheet));
    }

    [Fact]
    public void A_starved_animal_shows_Starved_and_no_wounds()
    {
        var sheet = Found((w, t) => Carcasses.Create(w, t, "Caribou", Caribou(w, died: Body.Starvation), w.Minute, cause: Body.Starvation));
        Assert.Equal([("No wounds", null), ("Condition", "Starved")], Lines(sheet, "Carcass"));
    }

    /// Animals in the sim do not die of the cold (Body.LiveNeeds has no warmth), though a found one can; a person does,
    /// and is found frozen.
    [Fact]
    public void A_person_dead_of_the_cold_shows_Frozen()
    {
        var sheet = Found((w, t) =>
        {
            var dead = w.Agent(Npc.Spawn(w, t)).Body;
            while (Body.IsAlive(dead)) Body.Damage(dead, new DamageInfo(0.05, DamageType.Internal, BodyTarget.Heart, By: Body.TheCold), w.Rng("test"));
            Body.MarkDead(dead, w.Minute, Body.TheCold);
        });
        Assert.Contains(("Condition", "Frozen"), Lines(sheet, "A body"));
    }

    [Fact]
    public void A_carcass_eaten_by_foxes_shows_their_marks()
    {
        var sheet = Found((w, t) =>
        {
            var c = Carcasses.Create(w, t, "Caribou", Caribou(w), w.Minute);
            c.EatenBy = [Species.Fox];
        });
        Assert.Contains(("Eaten by", "Fox"), Lines(sheet, "Carcass"));
    }

    [Fact]
    public void Bones_show_only_their_stage_and_age()
    {
        long died = 0;
        var sheet = Found((w, t) =>
        {
            var c = Carcasses.Create(w, t, "Caribou", Caribou(w, new DamageInfo(1, DamageType.Pierce, Maker: new WoundMaker(Species.Wolf))), w.Minute - 2000);
            c.EatenBy = [Species.Fox];
            c.EffectiveHours = Remains.GoneHours / 2;
            died = c.DiedMinute;
        });
        var bones = Group(sheet, "Here").Entries.Single(e => e.Fact.Label == "Bones");
        Assert.Equal("Caribou", bones.Fact.Value);
        Assert.Equal(new SheetFactDto("ui/clock", "Died", null, died), Assert.Single(bones.Lines));
    }

    /// A grave reads when it was dug and never whose it is: that is learned only by one who knew them.
    [Fact]
    public void A_grave_shows_when_it_was_dug()
    {
        long dug = 0;
        var sheet = Found((w, t) =>
        {
            var dead = Npc.Spawn(w, t);
            Body.MarkDead(w.Agent(dead).Body, w.Minute, Body.TheCold);
            Remains.Bury(w, LocationFeatures.OfAgent(w, dead), AgentId.Player);
            dug = w.Minute;
        });
        var grave = Group(sheet, "Here").Entries.Single(e => e.Fact.Label == "Grave");
        Assert.Null(grave.Fact.Value);
        Assert.Equal(new SheetFactDto("ui/clock", "Dug", null, dug), Assert.Single(grave.Lines));
    }

    /// Spec: "The remains entry has no field for a cause." The reading the entry is built from, and what memory keeps of
    /// remains, hold no cause and no one's id at any depth.
    [Fact]
    public void The_remains_view_types_have_no_cause_field()
    {
        static IEnumerable<Type> Fields(Type t) => t.GetProperties().Select(p => Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType)
            .SelectMany(p => p.IsGenericType ? p.GetGenericArguments() : [p]);
        foreach (var type in new[] { typeof(RemainsReading), typeof(SeenCarcass), typeof(SeenBody), typeof(WoundMaker) })
            Assert.All(Fields(type), f => Assert.True(f != typeof(Cause) && f != typeof(AgentId), $"{type.Name} holds a {f.Name}"));
    }

    /// Property (spec, "Checks by risk"): after the player looks, any change to the world on a tile out of sight leaves
    /// that tile's sheet as it was. Few cases here, one per kind of change, on every known tile out of sight it can reach.
    [Fact]
    public void A_change_on_a_tile_out_of_sight_leaves_its_sheet_unchanged()
    {
        Action<World, TileId>[] changes =
        [
            (w, t) => w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = t, BurningKg = { [Resource.BirchBranch] = 2 } },
            (w, t) => Shelters.Place(w, t, new ShelterDef("Lean-to", ShelterKind.LeanTo)),
            (w, t) => Carcasses.Create(w, t, "Caribou", SpeciesTable.NewBody(Species.Caribou, w.Rng("test")), w.Minute),
            (w, t) => Items.AddPiece(Items.PileAt(w, t), Resource.BirchBranch, 3),
            (w, t) => Agents.SpawnGroup(w, Species.Wolf, t, 4),
            (w, t) => { for (int i = 0; i < 5; i++) Tracks.RecordMove(w, Map.Step(t, Direction.West), t, Species.Caribou); },
            (w, t) => { var g = Ground.At(w, t); g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.5, CompactionPct = 0.2, FrozenFractionPct = 1 }); Ground.SetClassState(w, t, g); },
        ];
        var (h, w0, p0) = Scenario("trails");
        var awayTiles = Known(w0, p0).Where(t => !Sight.InSight(w0, p0, t) && Map.Of(w0).TerrainAt(t).IsPassable()).ToList();
        Assert.True(awayTiles.Count > 3, $"{awayTiles.Count} known tiles out of sight");
        for (int c = 0; c < changes.Length; c++)
        {
            var (host, w, p) = Scenario("trails");
            var t = awayTiles[c * 7919 % awayTiles.Count];
            var before = Json(Look(host, t));
            changes[c](w, t);
            Assert.False(Sight.InSight(w, p, t));
            Assert.Equal(before, Json(Parse(host.View()).Look!.Sheet!));
        }
    }
    /// Small game (#694): unknown until hunted here, then the word on forage's tiers with when it was seen, on the sheet
    /// and the map.
    [Fact]
    public void Small_game_is_unknown_until_hunted_then_the_sheet_and_the_map_show_its_word_and_when()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        PlaceMarkDto? Mark() => MapView.Remembered(w, p).Places.SingleOrDefault(m => (m.X, m.Y) == (p.Tile.X, p.Tile.Y));
        Assert.DoesNotContain(Facts(Group(Look(h, p.Tile), "Forage")), f => f.Label == "Small game");
        Assert.Null(Mark()?.SmallGame);

        for (int i = 0; i < 48 && Sim.Refusal(w, new HuntSmallGame(AgentId.Player)) != null; i++) Sim.Step(w, new Wait(AgentId.Player), 30);
        Sim.Step(w, new HuntSmallGame(AgentId.Player), 1);
        var seen = Memory.Of(p).Places[p.Tile].SmallGame!.Value;
        string word = Pools.QualityWord(seen.Density);
        var fact = Facts(Group(Look(h, p.Tile), "Forage")).Single(f => f.Label == "Small game");
        Assert.Equal((Names.Cap(word), (long?)seen.Minute), (fact.Value, fact.Minute));
        Assert.Equal((word, (long?)seen.Minute), (Mark()!.SmallGame, Mark()!.SmallGameMinute));
    }

    // ---- a pile, #1043 ----

    /// A pile reads by its weight, then four parts that are always there, so the sheet keeps its height as goods come and go:
    /// food by what it would feed, fuel, water and the rest, each opening to its goods.
    [Fact]
    public void A_pile_is_its_weight_then_its_food_fuel_water_and_the_rest_each_with_its_goods()
    {
        var pile = new SortedDictionary<Resource, double> { [Resource.CookedMeat] = 0.5, [Resource.Berries] = 0.2, [Resource.BirchBranch] = 2, [Resource.Stone] = 1.5 };
        var e = TileSheet.PileEntry(pile, visited: 90, unfinished: []);
        Assert.Equal(new SheetFactDto("cache", "Pile", "4.2 kg", 90), e.Fact);
        double kcal = 0.5 * Items.Resources[Resource.CookedMeat].KcalPerKg + 0.2 * Items.Resources[Resource.Berries].KcalPerKg;
        Assert.Equal([("Food", $"{kcal.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture)} kcal"), ("Fuel", "2 kg"), ("Water", "0 L"), ("Other", "1.5 kg")],
            e.Parts!.Select(p => (p.Fact.Label, p.Fact.Value!)));
        Assert.All(e.Parts!, p => Assert.Null(p.Fact.Minute)); // the pile's own line says when, once
        Assert.Equal([Names.Title(Resource.CookedMeat), Names.Title(Resource.Berries)], e.Parts![0].Lines.Select(l => l.Label));
        Assert.Equal((Names.Title(Resource.Stone), "1.5 kg"), Assert.Single(e.Parts![3].Lines) is var stone ? (stone.Label, stone.Value) : default);
        Assert.Empty(e.Parts![2].Lines);
    }

    /// Standing on it, the player sees a half-made club on the pile, with other goods or without; from memory the sheet can't tell.
    [Fact]
    public void Unfinished_work_on_the_pile_underfoot_is_on_the_sheet()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        foreach (var npc in w.Agents.Values.Where(a => a.Id != p.Id).Select(a => a.Id).ToList()) Agents.Remove(w, npc); // no one adds to the pile
        var pile = Items.PileAt(w, p.Tile);
        pile.Projects = [new MakeProject { Recipe = "stone_club" }];
        Sim.Step(w, new Wait(AgentId.Player), 1);
        SheetEntryDto OnTheSheet() => Group(Look(h, p.Tile), "Here").Entries.Single(e => e.Fact.Label == "Pile");
        Assert.Equal(["Unfinished: stone club"], OnTheSheet().Lines.Select(l => l.Label));

        Items.AddPiece(pile, Resource.Stone, 1);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        Assert.Equal([Names.Title(Resource.Stone), "Unfinished: stone club"], OnTheSheet().Parts!.Single(x => x.Fact.Label == "Other").Lines.Select(l => l.Label));
    }

    /// Underfoot, the player's own camp pile on the sheet has its parts, as it is now.
    [Fact]
    public void The_pile_underfoot_has_its_parts()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        Items.AddPiece(Items.PileAt(w, p.Tile), Resource.BirchBranch, 1);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var pile = Group(Look(h, p.Tile), "Here").Entries.Single(e => e.Fact.Label == "Pile");
        Assert.Null(pile.Fact.Minute);
        Assert.Equal(["Food", "Fuel", "Water", "Other"], pile.Parts!.Select(x => x.Fact.Label));
        Assert.Contains(pile.Parts![1].Lines, l => l.Label == Names.Title(Resource.BirchBranch));
    }

    // ---- a person's opinion of you (#759) ----

    /// A new game: the companion with the player at camp, having seen them feed the fire and, a minute later, take from the pile.
    static (GameHost Host, World World, Agent Player, Agent Companion) Fed()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var her = w.Agents.Values.Single(a => (!a.Mind.FromInput && a.Species == Species.Human));
        Assert.Equal(p.Tile, her.Tile);
        Opinion.Write(her, p, OpinionWriters.FedTheFire, w.Minute - 30);
        Opinion.Write(her, p, OpinionWriters.TookFromThePile, w.Minute - 29);
        return (h, w, p, her);
    }

    static TileActorDto Entry(TileMenuDto menu, Agent who) => menu.Actors.Single(a => a.Id == who.Id.Value);

    // ---- what a person is doing ----

    /// The companion feeding the fire: the sheet's line and the map's hover read it, with the fire's icon.
    [Fact]
    public void A_person_in_sight_shows_what_they_are_doing_on_the_sheet_and_the_map()
    {
        var (h, w, p, her) = Fed();
        her.Doing = new Doing { Plain = new AddFuel(her.Id, Resource.Stick, 0.3), MinutesLeft = 1 };
        Assert.Equal("Tending the fire", Entry(Menu(h, p.Tile), her).Doing);
        var seen = Parse(h.View()).Map!.Sightings.Single(s => s.Name == Names.Person(w, her.Id));
        Assert.Equal(("Tending the fire", "ui/fire"), (seen.Activity, seen.ActivityIcon));
    }

    /// Her mind, one fact to a line: what she wants, her camp, and her plan with when it began, the time it is given and its
    /// steps beneath it, each where it is from her in words, never a tile's numbers; never what her row already says she is doing.
    [Fact]
    public void A_persons_mind_is_one_fact_to_a_line_with_the_plans_steps_beneath_it()
    {
        var (h, w, p, her) = Fed();
        var camp = Memories.CampOf(w, p)!.Value;
        her.Mind.Camp = camp;
        her.Tile = new TileId(camp.X - 2, camp.Y);
        her.Mind.Plan = new Plan(Goal.Warmth, Priority.Want, w.Minute - 5, 600);
        her.Mind.Steps = [new PlanStep(StepVerb.Go, her.Tile), new PlanStep(StepVerb.Fire, camp)];
        var mind = Entry(Menu(h, her.Tile), her).Panel.Mind;
        Assert.Equal(["Wants", "Camp", "Plan"], mind.Select(e => e.Fact.Label));
        Assert.Equal("Camp", mind[1].Fact.Label);
        Assert.Equal($"{Names.Title(Map.Of(w).TerrainAt(camp))}, 2 tiles east", mind[1].Fact.Value);
        var plan = mind[2];
        Assert.Equal("For warmth", plan.Fact.Value);
        Assert.Equal([("Time", "5 min of 10 h", null), ("Walking", "Here", null), ("Feeding the fire", "Camp", null)],
            plan.Lines.Select(l => (l.Label, l.Value, l.Minute)));
        Assert.All(mind.SelectMany(e => e.Lines.Prepend(e.Fact)), f => Assert.DoesNotMatch(@"\d+,\d+", $"{f.Label} {f.Value}"));
    }

    /// Walking back to the player's camp with wood for the fire, her plan's stat and the walk, and the way she heads, never
    /// where to; walking out for more with no plan, the walk alone.
    [Fact]
    public void A_person_walking_reads_their_plan_and_which_way_they_head()
    {
        var (h, w, p, her) = Fed();
        var camp = Memories.CampOf(w, p)!.Value;
        her.Tile = new TileId(camp.X - 1, camp.Y);
        her.Mind.Plan = new Plan(Goal.Warmth, Priority.Want, w.Minute, 600);
        her.Mind.Steps = [new PlanStep(StepVerb.Fire, camp)];
        her.Doing = new Doing { Plain = new Travel(her.Id, Direction.East), MinutesLeft = 20 };
        Assert.Equal("Walking east for warmth", Entry(Menu(h, her.Tile), her).Doing);
        her.Mind.Plan = null;
        her.Mind.Steps = [new PlanStep(StepVerb.Gather, new TileId(camp.X - 1, camp.Y - 5))]; // going out for more
        her.Doing = new Doing { Plain = new Travel(her.Id, Direction.North), MinutesLeft = 20 };
        Assert.Equal("Walking north", Entry(Menu(h, her.Tile), her).Doing);
    }

    /// The scenario the page's hover frame is shot in: the companion a tile off, bringing wood home for the fire.
    [Fact]
    public void The_working_scenario_shows_the_companion_walking_home_for_warmth()
    {
        var (h, _, _) = Scenario("working");
        var her = Parse(h.View()).Map!.Sightings.Single(s => s.Name != null);
        Assert.Equal(("Walking east for warmth", "ui/follow"), (her.Activity, her.ActivityIcon));
    }

    /// Every step and every activity a sighting can carry has its icon, so none breaks the hover or the sheet.
    [Fact]
    public void Every_step_and_activity_has_an_icon()
    {
        foreach (var step in Enum.GetValues<StepVerb>())
            Assert.NotNull(Words.ActivityIcon(new Sighting(default, Species.Wolf, 1, 0) { Goal = GoalKind.Food, Step = step }));
        foreach (var def in Activities.All) Assert.NotEmpty(Words.ActivityIcon(def.Save));
    }

    [Fact]
    public void A_person_on_your_tile_carries_their_opinion_of_you_and_what_moved_it_latest_first()
    {
        var (h, w, p, her) = Fed();
        var opinion = Entry(Menu(h, p.Tile), her).Opinion!;
        Assert.Equal(Math.Round(Opinion.Of(her, p), 2), opinion.Value);
        var (their, them) = her.Body.Sex == Sex.Female ? ("her", "her") : ("his", "him");
        Assert.Equal([($"You took from {their} pile", (long?)w.Minute - 29), ($"You fed the fire at {their} camp", w.Minute - 30)],
            opinion.Causes.Select(c => (c.Label, c.Minute)));
        Assert.Contains("\"opinion\":{\"value\":", h.View());
    }

    /// Something given to her by hand is one of her causes too, said as the gift.
    [Fact]
    public void A_person_you_gave_to_names_the_gift()
    {
        var (h, w, p, her) = Fed();
        Opinion.Write(her, p, OpinionWriters.GaveMe, w.Minute - 2);
        Opinion.Write(her, p, OpinionWriters.GaveWhatINeeded, w.Minute - 1);
        var them = her.Body.Sex == Sex.Female ? "her" : "him";
        Assert.Equal([$"You gave {them} what was needed", $"You gave {them} something"],
            Entry(Menu(h, p.Tile), her).Opinion!.Causes.Take(2).Select(c => c.Label));
    }

    /// The other side of the scale: a fight leaves the opinion below zero, said as the fight.
    [Fact]
    public void A_person_you_fought_carries_a_bad_opinion()
    {
        var (h, w, p, her) = Fed();
        Opinion.Write(her, p, OpinionWriters.Attacked, w.Minute);
        var opinion = Entry(Menu(h, p.Tile), her).Opinion!;
        Assert.True(opinion.Value < 0, $"{opinion.Value}");
        Assert.StartsWith("You fought ", opinion.Causes[0].Label);
    }

    [Fact]
    public void A_person_who_has_seen_nothing_of_you_carries_their_opinion_and_no_causes()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        var w = h.World;
        var p = w.Agent(AgentId.Player);
        var stranger = w.Agent(Npc.Spawn(w, p.Tile));
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var opinion = Entry(Menu(h, p.Tile), stranger).Opinion!;
        Assert.Equal(Math.Round(Opinion.Of(stranger, p), 2), opinion.Value);
        Assert.Empty(opinion.Causes);
    }

    /// Only one standing with you: a person seen on another tile carries none, nor does a herd.
    [Fact]
    public void A_person_on_another_tile_and_a_herd_carry_no_opinion()
    {
        var (h, w, p, her) = Fed();
        var near = Sight.InView(w, p).First(t => t != p.Tile && Map.Of(w).TerrainAt(t).IsPassable());
        her.Tile = near;
        Agents.SpawnGroup(w, Species.Caribou, near, 3);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var there = Menu(h, near).Actors;
        Assert.Contains(there, a => a.Name == Names.Person(w, her.Id));
        Assert.Contains(there, a => a.Name.StartsWith("Caribou"));
        Assert.All(there, a => Assert.Null(a.Opinion));
    }

    [Fact]
    public void The_opinion_scenario_shows_the_companion_s_two_causes()
    {
        var (h, w, p) = Scenario("opinion");
        var her = w.Agents.Values.Single(a => (!a.Mind.FromInput && a.Species == Species.Human));
        var opinion = Entry(Menu(h, p.Tile), her).Opinion!;
        Assert.Equal(2, opinion.Causes.Count);
    }
}
