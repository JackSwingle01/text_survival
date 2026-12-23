using System.Text.Json;

namespace Survival.Web.Tests;

/// The main game's tile menu: a tile the player clicked, as the page's menu shows it: the tile's sheet, then who is there
/// among what the player sees now, each with the player's side panels and their mind. Oracles are the world as the test set it
/// up and the band's menu, which the same menu serves.
public class TileMenuTests
{
    const int Seed = 1;

    static TileMenuDto Look(GameHost h, TileId t) =>
        JsonSerializer.Deserialize(h.Act($"{{\"look\":{{\"x\":{t.X},\"y\":{t.Y}}}}}"), HostJson.Default.ViewDto)!.Look
        ?? throw new Xunit.Sdk.XunitException($"No menu for {t}");

    static (GameHost Host, World World, Agent Player) NewGame()
    {
        var h = new GameHost();
        h.NewGame(Seed);
        return (h, h.World, h.World.Agent(AgentId.Player));
    }

    /// At camp with the companion: she is a row with her vitals, pack and plans, and what she thinks of the player; the player,
    /// whose own panels are the page's side, is not.
    [Fact]
    public void Your_own_tile_lists_the_companion_with_her_panels_mind_and_opinion_and_not_you()
    {
        var (h, w, p) = NewGame();
        var her = w.Agents.Values.Single(a => !a.Mind.FromInput && a.Species == Species.Human);
        var menu = Look(h, p.Tile);
        Assert.DoesNotContain(menu.Actors, a => a.Id == p.Id.Value);
        var row = Assert.Single(menu.Actors, a => a.Id == her.Id.Value);
        Assert.Equal(Names.Person(w, her.Id), row.Name);
        Assert.Equal(Words.SpeciesIcon(Species.Human), row.Icon);
        Assert.Contains(row.Panel.Vitals, v => v.Stat == "food");
        Assert.True(row.Panel.Pack!.CapacityKg > 0);
        Assert.Equal(["Wants", "Camp"], row.Panel.Mind.Take(2).Select(e => e.Fact.Label));
        Assert.Equal(Math.Round(Opinion.Of(her, p), 2), row.Opinion!.Value);
        Assert.DoesNotContain(menu.Sheet!.Groups, g => g.Title == TileSheet.AnimalsGroup);
    }

    /// The companion as a thing on the tile, the dock's button for her, carries the picture her tile menu row shows, whatever
    /// her menu's first verb.
    [Fact]
    public void The_companion_as_a_location_feature_carries_the_icon_her_tile_menu_row_shows()
    {
        var (h, _, p) = NewGame();
        var v = JsonSerializer.Deserialize(h.View(), HostJson.Default.ViewDto)!;
        var her = Assert.Single(v.LocationFeatures, t => t.Kind == "agent");
        Assert.Equal(Assert.Single(Look(h, p.Tile).Actors).Icon, her.Icon);
    }

    /// A pool carries the picture of what it is, since its kind says only that it is a pool; any other location feature
    /// that is no one carries none, and the page uses its kind's.
    [Fact]
    public void A_pool_carries_the_icon_of_what_it_is()
    {
        var (h, w, p) = NewGame();
        var v = JsonSerializer.Deserialize(Scenarios.Apply(h, "den"), HostJson.Default.ViewDto)!;
        string? IconOf(string name) => Assert.Single(v.LocationFeatures, t => t.Name == name).Icon;
        Assert.Equal("ui/target", IconOf("Den in the Deadfall"));
        Assert.Equal("forest", IconOf("Forest Trees"));
        Assert.Equal("ui/foraging", Assert.Single(v.LocationFeatures, t => t.Menu.Any(x => x.Id == v.Forage!.WalkVerb)).Icon);
        Assert.Equal(Assert.Single(Look(h, p.Tile).Sheet!.Groups.SelectMany(g => g.Entries), e => e.Fact.Label == "Den in the Deadfall").Fact.Icon, IconOf("Den in the Deadfall"));

        Items.AddPiece(Items.PileAt(w, p.Tile), Resource.Stone, 0.3);
        v = JsonSerializer.Deserialize(h.View(), HostJson.Default.ViewDto)!;
        Assert.Single(v.LocationFeatures, t => t.Kind == "pile");
        Assert.All(v.LocationFeatures, t => Assert.Equal(t.Kind is "agent" or "pool", t.Icon != null));
    }

    /// Water that is drawn is a water drop, and a stock of anything else is not.
    [Fact]
    public void Only_a_stock_of_water_has_the_water_icon()
    {
        StockPool Stock(Resource r) => new("A stock", "Take it", StockKind.Harvest, 1, [new StockItem(r, 1, 1)], 0);
        Assert.Equal("ui/water", Words.PoolIcon(Stock(Resource.Water)));
        Assert.NotEqual("ui/water", Words.PoolIcon(Stock(Resource.Stone)));
    }

    /// A herd in sight: each animal its own row, named by species and numbered, one of the herd, doing what the map's hover says.
    [Fact]
    public void A_herd_in_sight_is_a_row_an_animal_with_the_herd_beside_and_what_it_is_doing()
    {
        var (h, w, p) = NewGame();
        var near = Sight.InView(w, p).First(t => t != p.Tile && Map.Of(w).TerrainAt(t).IsPassable() && !w.Agents.Values.Any(a => a.Tile == t));
        var herd = Agents.SpawnGroup(w, Species.Caribou, near, 3);
        Sim.Step(w, new Wait(AgentId.Player), 1);
        var rows = Look(h, near).Actors.Where(a => herd.Contains(new AgentId(a.Id))).ToList();
        Assert.Equal(["Caribou 1", "Caribou 2", "Caribou 3"], rows.Select(r => r.Name));
        Assert.All(rows, r => Assert.Equal("One of a herd of 3", r.Group));
        Assert.All(rows, r => Assert.Null(r.Opinion));
        Assert.All(rows, r => Assert.Null(r.Panel.Pack));
        var hover = JsonSerializer.Deserialize(h.View(), HostJson.Default.ViewDto)!.Map.Sightings.Single(s => s.X == near.X && s.Y == near.Y);
        if (hover.Activity is { } activity) Assert.All(rows, r => Assert.Equal(activity, r.Doing));
    }

    /// The stealthiest kind on the farthest ground in view, where the player does not make it out: on a tile in sight, it is not
    /// listed, as the map leaves it off.
    [Fact]
    public void An_animal_in_view_the_player_does_not_notice_is_not_listed()
    {
        var (h, w, p) = NewGame();
        var m = Map.Of(w);
        var stealthiest = Enum.GetValues<Species>().Where(s => s != Species.Human).MaxBy(s => SpeciesTable.Of(s).StealthFactor);
        var hidden = Sight.InView(w, p).Where(t => m.TerrainAt(t).IsPassable() && !w.Agents.Values.Any(a => a.Tile == t))
            .OrderByDescending(t => Math.Abs(t.X - p.Tile.X) + Math.Abs(t.Y - p.Tile.Y))
            .Select(t => w.Agent(Agents.SpawnGroup(w, stealthiest, t, 1)[0]))
            .First(a => !Noticing.Of(w, p).Notices(a));
        Assert.True(Sight.InSight(w, p, hidden.Tile));
        Assert.DoesNotContain(Look(h, hidden.Tile).Actors, a => a.Id == hidden.Id.Value);
    }

    /// Out of sight no one is listed, whoever is truly there; the sheet keeps what the player last saw of the animals there.
    [Fact]
    public void A_tile_out_of_sight_lists_no_one_and_keeps_the_animals_as_last_seen()
    {
        var (h, w, p) = NewGame();
        Scenarios.Apply(h, "sheet");
        var away = Enumerable.Range(0, Map.Of(w).Width).SelectMany(x => Enumerable.Range(0, Map.Of(w).Height).Select(y => new TileId(x, y)))
            .First(t => MapView.Explored(w, p, t) && t != p.Tile && !Sight.InSight(w, p, t) && Map.Of(w).TerrainAt(t).IsPassable());
        Agents.SpawnGroup(w, Species.Wolf, away, 2);
        var menu = Look(h, away);
        Assert.Empty(menu.Actors);
        Assert.NotNull(menu.Sheet!.SeenMinute);
        Assert.Contains(menu.Sheet.Groups, g => g.Title == TileSheet.AnimalsGroup);
    }

    [Fact]
    public void Ground_never_seen_says_so_and_lists_no_one()
    {
        var (h, w, p) = NewGame();
        var unseen = Enumerable.Range(0, Map.Of(w).Width).Select(x => new TileId(x, 0)).First(t => !MapView.Explored(w, p, t));
        Agents.SpawnGroup(w, Species.Wolf, unseen, 2);
        var menu = Look(h, unseen);
        Assert.Null(menu.Sheet);
        Assert.Equal("Unexplored", menu.Place);
        Assert.Null(menu.Terrain);
        Assert.Empty(menu.Actors);
    }
}
