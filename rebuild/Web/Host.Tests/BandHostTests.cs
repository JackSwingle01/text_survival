using System.Text.Json;
using Survival;
using Survival.Web;

namespace Survival.Web.Tests;

/// The band prototype's host: a view of four people at dawn, a day turned on the jobs set, and a
/// dusk report for each.
public class BandHostTests
{
    static BandViewDto View(string json) => JsonSerializer.Deserialize(json, HostJson.Default.BandViewDto)!;

    [Fact]
    public void A_day_of_jobs_comes_back_with_a_line_for_each_person_and_the_camp_pile()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        Assert.Equal(4, dawn.People.Count);
        Assert.Contains(dawn.Jobs.Single(j => j.Id == "build").Choices, b => b.Id == "lean_to" && b.Name.Length > 0);
        var jobs = new DayDto([
            new BandJobDto(dawn.People[0].Id, "forage:food"),
            new BandJobDto(dawn.People[1].Id, "build", Recipe: "lean_to"),
        ]);
        var dusk = View(host.Day(JsonSerializer.Serialize(jobs, HostJson.Default.DayDto)));
        Assert.StartsWith("Dusk. Day 1:", dusk.Report[0]);
        foreach (var p in dawn.People) Assert.Contains(dusk.Report, line => line.StartsWith($"  {p.Name}: "));
        Assert.Contains(dusk.Report, line => line.StartsWith("  Camp pile: "));
        Assert.StartsWith("Day 2:", dusk.When);
    }

    /// Each living person's entry carries their clothing's heat store and insulation, as the player's body view does.
    [Fact]
    public void Each_person_carries_their_clothing_heat_store_and_insulation()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var first = host.World.Agent(new AgentId(dawn.People[0].Id)).Body;
        first.ClothingHeatBufferPct = 0.6;
        var clothing = View(host.View()).People[0].Clothing;
        Assert.Equal(0.6, clothing.Pct, 3);
        Assert.Equal(Body.ClothingHeatCapacityF(first.ClothingWeightKg), clothing.CapacityF, 2);
        Assert.Equal(first.ClothingClo, clothing.Clo, 2);
    }

    [Fact]
    public void A_build_job_with_nothing_to_build_is_refused()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var day = new DayDto([new BandJobDto(dawn.People[0].Id, "Build")]);
        Assert.Throws<ArgumentException>(() => host.Day(JsonSerializer.Serialize(day, HostJson.Default.DayDto)));
    }

    /// A watched day: the band on the live map by name and job while it runs, then the same dusk report as a day lived whole,
    /// then the night watched hour by hour to first light.
    [Fact]
    public void A_watched_day_shows_the_band_at_work_reports_at_dusk_then_runs_the_night_to_first_light()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var jobs = new DayDto([new BandJobDto(dawn.People[0].Id, "water")]);
        Assert.Throws<InvalidOperationException>(() => host.Watch(60));
        var start = JsonSerializer.Deserialize(host.Dawn(JsonSerializer.Serialize(jobs, HostJson.Default.DayDto)), HostJson.Default.BandWatchDto)!;
        Assert.False(start.Dusk);
        var first = Assert.Single(start.Live.Actors, a => a.Name == dawn.People[0].Name);
        Assert.StartsWith("To fetch water for the camp", first.State);
        Assert.StartsWith($"{first.Name}: ", first.Doing);
        BandWatchDto watched = start;
        int calls = 0;
        while (!watched.Dusk && calls++ < 200) watched = JsonSerializer.Deserialize(host.Watch(30), HostJson.Default.BandWatchDto)!;
        Assert.True(watched.Dusk, "no dusk in 100 hours");
        var dusk = View(host.View());
        Assert.StartsWith("Dusk. Day 1:", dusk.Report[0]);
        Assert.Contains(dusk.Report, line => line.StartsWith($"  {dawn.People[0].Name}: fetch water for the camp"));
        Assert.StartsWith("Day 1:", dusk.When);
        Assert.Throws<InvalidOperationException>(() => host.Dawn(JsonSerializer.Serialize(jobs, HostJson.Default.DayDto)));
        long before = host.World.Minute;
        var night = JsonSerializer.Deserialize(host.Watch(60), HostJson.Default.BandWatchDto)!;
        Assert.Equal(before + 60, night.Live.Minute);
        Assert.False(night.FirstLight);
        calls = 0;
        while (!night.FirstLight && calls++ < 100) night = JsonSerializer.Deserialize(host.Watch(60), HostJson.Default.BandWatchDto)!;
        Assert.True(night.FirstLight, "no first light in 100 hours");
        Assert.False(Weather.IsDarkOut(host.World, host.World.Minute));
        Assert.StartsWith("Day 2:", View(host.View()).When);
        Assert.Throws<InvalidOperationException>(() => host.Watch(30));
    }

    /// Clicking where a member stands gives the tile as the player's sheet tells it, then them in its list, with the player's side
    /// panels and what is on their mind.
    [Fact]
    public void A_members_tile_shows_the_tile_then_them_with_their_vitals_pack_and_mind()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var first = dawn.People[0];
        var tile = JsonSerializer.Deserialize(host.Inspect(first.X, first.Y), HostJson.Default.TileMenuDto)!;
        Assert.Contains(tile.Sheet!.Groups, g => g.Title == "The place" && g.Entries.Count > 0);
        Assert.DoesNotContain(tile.Sheet.Groups, g => g.Title == "Animals");
        var row = Assert.Single(tile.Actors, a => a.Name == first.Name);
        Assert.Null(row.Group);
        Assert.False(string.IsNullOrEmpty(row.Doing));
        Assert.Contains(row.Panel.Vitals, v => v.Stat == "food");
        Assert.Contains(row.Panel.Vitals, v => v.Stat == "company");
        Assert.True(row.Panel.Pack!.CapacityKg > 0);
        Assert.Equal(new SheetFactDto("ui/project", "Job", "Free for the day"), row.Panel.Mind[0].Fact);
        Assert.Contains(row.Panel.Mind, e => e.Fact.Label == "Wants");
    }

    [Fact]
    public void The_live_view_carries_the_camp_pile_as_it_is_now()
    {
        var host = new BandHost();
        var before = View(host.New(3)).Live.Pile!;
        Items.AddPiece(Items.PileAt(host.World, Map.Of(host.World).Camp), Resource.BirchBranch, 3);
        Assert.Equal(before.FuelKg + 3, View(host.View()).Live.Pile!.FuelKg, 1);
    }

    /// Four ravens and a cave bear on one tile: each is a row of its own, named by its species and told apart, the ravens each one of
    /// a flock of 4; never the group's words on one animal's stats.
    [Fact]
    public void Animals_on_a_tile_are_each_their_own_row_named_by_species_with_their_group_beside()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var w = host.World;
        var at = w.Agent(new AgentId(dawn.People[0].Id)).Tile;
        var ravens = Agents.SpawnGroup(w, Species.Raven, at, 4);
        var bear = Agents.SpawnGroup(w, Species.CaveBear, at, 1)[0];
        var tile = JsonSerializer.Deserialize(host.Inspect(at.X, at.Y), HostJson.Default.TileMenuDto)!;
        var birds = tile.Actors.Where(a => ravens.Contains(new AgentId(a.Id))).ToList();
        Assert.Equal(["Raven 1", "Raven 2", "Raven 3", "Raven 4"], birds.Select(b => b.Name));
        Assert.All(birds, b => Assert.Equal("One of a flock of 4", b.Group));
        Assert.All(birds, b => Assert.Equal("animals/raven", b.Icon));
        Assert.All(birds, b => Assert.Equal(b.Name, b.Panel.Name));
        var cave = Assert.Single(tile.Actors, a => a.Id == bear.Value);
        Assert.Equal("Cave bear", cave.Name);
        Assert.Null(cave.Group);
        Assert.DoesNotContain(tile.Actors, a => a.Name.Contains("flock") || a.Name.Contains("pack"));
    }

    /// The map is the band's: tiles none of them has seen are unknown, and the live view holds only what they can see.
    [Fact]
    public void The_map_and_the_live_view_hold_only_what_the_band_has_seen()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var map = JsonSerializer.Deserialize(host.TruthMap(), HostJson.Default.MapDto)!;
        Assert.Contains('.', map.Known);
        Assert.True(map.Visible.Count > 0 && map.Visible.Count < map.Width * map.Height);
        var visible = map.Visible.ToHashSet();
        Assert.All(dawn.Live.Actors, a => Assert.Contains(a.Y * map.Width + a.X, visible));
    }

    /// Each watched moment carries the band's sight, the map's Visible at that minute, so the fog can follow the band without the
    /// map; and how much ground they have seen, which grows as they walk into new ground.
    [Fact]
    public void Each_watched_moment_carries_the_sight_the_map_would_show_and_the_ground_explored()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var jobs = new DayDto([.. dawn.People.Select(p => new BandJobDto(p.Id, "forage:fuel"))]);
        var live = JsonSerializer.Deserialize(host.Dawn(JsonSerializer.Serialize(jobs, HostJson.Default.DayDto)), HostJson.Default.BandWatchDto)!.Live;
        int startExplored = live.Explored!.Value;
        for (int i = 0; i < 6; i++) live = JsonSerializer.Deserialize(host.Watch(20), HostJson.Default.BandWatchDto)!.Live;
        var map = JsonSerializer.Deserialize(host.TruthMap(), HostJson.Default.MapDto)!;
        Assert.Equal(map.Visible, live.Visible);
        var visible = live.Visible!.ToHashSet();
        Assert.All(live.Actors, a => Assert.Contains(a.Y * map.Width + a.X, visible));
        Assert.True(live.Explored > startExplored, $"explored stayed at {startExplored} through two hours afield");
    }

    /// An animal the band can see opens as a member does: its body's state, then what it is after and how.
    [Fact]
    public void An_animal_in_sight_shows_its_vitals_and_its_plan()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var w = host.World;
        var beast = w.Agents.Values.First(a => Sim.IsAlive(a) && !Fauna.HasHands(a) && a.Crossing == null);
        beast.Tile = w.Agent(new AgentId(dawn.People[0].Id)).Tile;
        var tile = JsonSerializer.Deserialize(host.Inspect(beast.Tile.X, beast.Tile.Y), HostJson.Default.TileMenuDto)!;
        var panel = Assert.Single(tile.Actors, p => p.Id == beast.Id.Value).Panel;
        Assert.Contains(panel.Vitals, v => v.Stat == "food");
        Assert.Null(panel.Pack);
        Assert.Contains(panel.Mind, e => e.Fact.Label == "Fear");
        Assert.DoesNotContain(panel.Mind, e => e.Fact.Label == "Herd");
    }
    static FollowDto Follow(BandHost host, int id) => JsonSerializer.Deserialize(host.Follow(id), HostJson.Default.FollowDto)!;

    /// Following a member by id: the menu is the tile they stand on, wherever they go, with them in its list as Inspect lists
    /// them; dead, they can be followed no longer, and the page is told so in words.
    [Fact]
    public void A_followed_member_is_shown_on_the_tile_they_move_to_and_dead_is_lost()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var w = host.World;
        var her = w.Agent(new AgentId(dawn.People[0].Id));
        var first = Follow(host, her.Id.Value);
        Assert.Null(first.Lost);
        Assert.Equal((her.Tile.X, her.Tile.Y), (first.Menu!.X, first.Menu.Y));
        Assert.Contains(first.Menu.Actors, a => a.Id == her.Id.Value);
        var away = Survival.Sight.InView(w, her).First(t => t != her.Tile && Map.Of(w).TerrainAt(t).IsPassable());
        her.Tile = away;
        var moved = Follow(host, her.Id.Value);
        Assert.Equal((away.X, away.Y), (moved.Menu!.X, moved.Menu.Y));
        Assert.Equal(host.Inspect(away.X, away.Y), JsonSerializer.Serialize(moved.Menu, HostJson.Default.TileMenuDto));
        foreach (var b in her.Members) Body.MarkDead(b, w.Minute, Body.UnnamedInjuries);
        var dead = Follow(host, her.Id.Value);
        Assert.Null(dead.Menu);
        Assert.Equal("Dead.", dead.Lost);
    }

    /// An animal is followed only while the band sees it, as Inspect lists it only then; one gone from the world is lost too.
    [Fact]
    public void A_followed_animal_is_lost_out_of_the_bands_sight_and_gone_from_the_world()
    {
        var host = new BandHost();
        var dawn = View(host.New(3));
        var w = host.World;
        var at = w.Agent(new AgentId(dawn.People[0].Id)).Tile;
        var raven = Agents.SpawnGroup(w, Species.Raven, at, 1)[0];
        Assert.Contains(Follow(host, raven.Value).Menu!.Actors, a => a.Id == raven.Value);
        var sight = Band.Members(w).Select(w.Agent).SelectMany(a => Survival.Sight.InView(w, a)).ToHashSet();
        var m = Map.Of(w);
        w.Agent(raven).Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y)))
            .First(t => !sight.Contains(t) && m.TerrainAt(t).IsPassable());
        Assert.Equal("Out of the band's sight.", Follow(host, raven.Value).Lost);
        Agents.Remove(w, raven);
        Assert.Equal("Gone from the valley.", Follow(host, raven.Value).Lost);
    }
}
