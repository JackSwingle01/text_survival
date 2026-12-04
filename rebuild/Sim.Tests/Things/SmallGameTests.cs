using Survival;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// Small game on the land and Hunt small game (#693; spec 2026-12-04-small-game-and-snares): the ground's content,
/// what a hunt leaves, the one stock every taker draws down, and when each kind is about.
public class SmallGameTests
{
    static readonly AgentId P = AgentId.Player;

    // ---- content ----

    static IEnumerable<(string Where, double Density, IReadOnlyList<SmallGameEntry> Animals)> Mixes()
    {
        foreach (var t in Enum.GetValues<Terrain>())
            if (t.Row().SmallGame is { } g) yield return ($"terrain {t}", g.Density, g.Animals);
        foreach (var l in Content.Tables.Locations)
            foreach (var g in l.All.OfType<SiteSmallGame>()) yield return ($"site {l.Id}", g.Density, g.Animals);
    }

    [Fact]
    public void EveryLandTerrain_HasASmallGameDensity()
    {
        foreach (var t in Enum.GetValues<Terrain>().Where(t => t.IsPassable() && t != Terrain.Water))
            Assert.True(t.Row().SmallGame is { Density: > 0 }, $"{t} has no small game");
    }

    [Fact]
    public void EveryMix_NamesOnlySmallGame_WithWeightsAboveZero()
    {
        foreach (var (where, density, animals) in Mixes())
        {
            Assert.True(density > 0 && animals.Count > 0, where);
            Assert.All(animals, a => Assert.True(a.Weight > 0 && SpeciesTable.Of(a.Animal).IsSmallGame, $"{where}: {a.Animal} {a.Weight}"));
        }
    }

    [Fact]
    public void NoSite_NamesAnAgentSpecies()
    {
        foreach (var l in Content.Tables.Locations)
            foreach (var g in l.All.OfType<SiteSmallGame>())
                Assert.All(g.Animals, a => Assert.True(SpeciesTable.Of(a.Animal).IsSmallGame, $"{l.Id} names {a.Animal}, which lives as an agent"));
    }

    [Fact]
    public void EverySmallGameSpecies_HasActivityHours()
    {
        var w = ConservationWorlds.Bare(-5);
        var small = Enum.GetValues<Species>().Where(s => SpeciesTable.Of(s).IsSmallGame).ToList();
        Assert.Equal([Species.Hare, Species.Ptarmigan, Species.GroundSquirrel], small);
        foreach (var s in small)
        {
            var day = Enumerable.Range(0, 24).Select(h => Fauna.ActivityPct(w, s, h * 60L)).ToList();
            Assert.True(day.Max() >= 0.99 && day.Min() < day.Max(), $"{s}: {string.Join(", ", day)}");
        }
    }

    // ---- the hunt ----

    /// The bare world with the player on the land richest in this kind, holding a spear, at the given time of day.
    static World HuntingGround(Species kind, int minuteOfDay, out SmallGameMix ground)
    {
        var w = ConservationWorlds.Bare(-5);
        var m = Map.Of(w);
        TileId best = default;
        double most = 0;
        SmallGameMix? richest = null;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                if (SmallGame.GroundAt(w, new TileId(x, y)) is { } g && g.Animals.Any(a => a.Animal == kind) && g.Density > most)
                    (best, most, richest) = (new TileId(x, y), g.Density, g);
        ground = richest!;
        w.Agent(P).Tile = best;
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        pack.Gear.Add(Items.Make("wooden_spear"));
        w.Minute = Clock(minuteOfDay);
        return w;
    }

    static long Clock(int minuteOfDay) => ((minuteOfDay - Weather.MinuteOfDay(0)) % 1440 + 1440) % 1440;

    static void CarryATorch(World w) =>
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = w.Agent(P).Tile, CarriedBy = P, TorchMinutesLeft = 600 };

    /// Hunts an hour at a time, waiting out what refuses it, until something is taken.
    static SmallGameTaken HuntUntilACatch(World w, AgentId who)
    {
        for (int hour = 0; hour < 24 * 14; hour++)
        {
            var hunt = new HuntSmallGame(who);
            var r = Sim.Refusal(w, hunt) == null ? Sim.Step(w, hunt, 60) : Sim.Step(w, new Wait(who), 60);
            if (r.Events.OfType<SmallGameTaken>().FirstOrDefault() is { } taken) return taken;
        }
        throw new Xunit.Sdk.XunitException("two weeks' hunting took nothing");
    }

    [Fact]
    public void ACatch_LeavesAWholeCarcass_OfAKindFromTheMix_AndLowersTheStock()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out var ground);
        var tile = w.Agent(P).Tile;
        Assert.Equal(1, SmallGame.StockPct(w, tile));
        var taken = HuntUntilACatch(w, P);
        var carcass = Carcasses.Find(w, tile, taken.Carcass)!;
        Assert.Contains(taken.Species, ground.Animals.Select(a => a.Animal));
        Assert.Equal(taken.Species.ToString(), carcass.Animal);
        Assert.False(Carcasses.IsButchered(carcass));
        Assert.Empty(carcass.Pending);
        Assert.True(carcass.Remaining[Resource.RawMeat] > 0);
        Assert.Equal(P, carcass.Cause?.Who);
        Assert.True(SmallGame.StockPct(w, tile) < 1);
    }

    [Fact]
    public void AStockLowered_ByOneHunter_IsLowerForTheNext()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        w.Minute += 100 * 1440L; // October: out of the breeding season, so nothing regrows between the catches
        var tile = w.Agent(P).Tile;
        HuntUntilACatch(w, Npc.Spawn(w, tile));
        double stock = SmallGame.StockPct(w, tile);
        Assert.True(stock < 1);
        double lowered = SmallGame.HuntForecast(w, w.Agent(P), 60).Kcal;
        var state = w.Tiles[tile];
        var left = state.SmallGame;
        state.SmallGame = null;
        Assert.True(lowered < SmallGame.HuntForecast(w, w.Agent(P), 60).Kcal, "the player's hunt here pays less for the NPC's catch");
        state.SmallGame = left;
        HuntUntilACatch(w, P);
        Assert.True(SmallGame.StockPct(w, tile) < stock, "the player's catch comes off what the NPC left");
    }

    [Fact]
    public void TheStock_RegrowsInTheBreedingSeason_AndNotOutsideIt()
    {
        // July is in the breeding season; October is not.
        foreach (var (startDay, regrows) in new[] { (0, true), (100, false) })
        {
            var w = HuntingGround(Species.Hare, 5 * 60, out _);
            w.Minute += startDay * 1440L;
            var tile = w.Agent(P).Tile;
            HuntUntilACatch(w, P);
            double after = SmallGame.StockPct(w, tile);
            w.Minute += 7 * 1440;
            if (regrows) Assert.True(SmallGame.StockPct(w, tile) > after, "a week of summer regrows it");
            else Assert.Equal(after, SmallGame.StockPct(w, tile), 9);
        }
    }

    [Fact]
    public void Hunting_IsRefusedInTheDark_AndAllowedByTorchlight()
    {
        var w = HuntingGround(Species.Hare, 0, out _);
        var refused = Sim.Refusal(w, new HuntSmallGame(P));
        Assert.Equal(Work.Dark, refused);
        Assert.Equal(new MissingState(Lack.Light), refused!.Missing);
        CarryATorch(w);
        Assert.Null(Sim.Refusal(w, new HuntSmallGame(P)));
    }

    // ---- animals (#697) ----

    /// A hare pays everyone the same, but needs scale with the body: on the same ground at the same hour, small game
    /// pays a far larger share of a fox's need than of a sabre-tooth's. Read as a rate: the span's forecast ends at one catch.
    [Fact]
    public void AFoxsHuntForecast_CoversAFarLargerShareOfItsNeed_ThanASabreTooths()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        var tile = w.Agent(P).Tile;
        double ShareOfItsNeed(Species s)
        {
            var a = w.Agent(Agents.Spawn(w, s, tile));
            var (catches, kcal) = SmallGame.HuntRate(w, a);
            return catches * kcal / Fauna.BurnKcalPerMinute(a.Body);
        }
        double fox = ShareOfItsNeed(Species.Fox), cat = ShareOfItsNeed(Species.SaberTooth);
        Assert.True(cat > 0, "the sabre-tooth's forecast pays something");
        Assert.True(fox > 20 * cat, $"fox {fox:P0} of its need, sabre-tooth {cat:P0}");
    }

    /// The rate animals plan by is the span forecast's first minute: one rule, read two ways.
    [Fact]
    public void TheHuntRate_AgreesWithTheForecastsFirstMinute()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        foreach (var hunter in new[] { w.Agent(P), w.Agent(Agents.Spawn(w, Species.Fox, w.Agent(P).Tile)) })
        {
            var (catches, kcal) = SmallGame.HuntRate(w, hunter);
            var minute = SmallGame.HuntForecast(w, hunter, 1);
            Assert.True(catches > 0);
            Assert.Equal(1 - Math.Exp(-catches), minute.CatchPct, 9);
            Assert.Equal(minute.CatchPct * kcal, minute.Kcal, 6);
        }
    }

    /// A person's empty hands are the snatch's floor at every kind, whatever their body's own catch.
    [Fact]
    public void APersonsEmptyHandedHit_IsTheHandsFloor()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        Items.Pack(w, P).Gear.Clear();
        foreach (var s in new[] { Species.Hare, Species.Ptarmigan, Species.GroundSquirrel })
            Assert.Equal(0.02, SmallGame.HitPct(w.Agent(P), s), 9);
    }

    /// A hungry fox on good ground hunts small game itself, and eats what it takes from the carcass on its tile.
    [Fact]
    public void AnAnimalsCatch_LeavesACarcass_ItFeedsFrom_AndLowersTheStock()
    {
        var w = HuntingGround(Species.Hare, 5 * 60, out _);
        var tile = w.Agent(P).Tile;
        w.Agent(P).Tile = new TileId(tile.X + 12, tile.Y); // out of the fox's way
        var fox = w.Agent(Agents.Spawn(w, Species.Fox, tile));
        TestKit.SetHunger(fox, 0.8);
        SmallGameTaken? taken = null;
        for (int i = 0; i < 3 * 1440 && taken == null; i++)
            taken = Sim.Step(w, new Wait(P), 1).Events.OfType<SmallGameTaken>().FirstOrDefault(e => e.Who == fox.Id);
        Assert.NotNull(taken);
        Assert.True(SmallGame.StockPct(w, taken.Tile) < 1);
        var carcass = Carcasses.Find(w, taken.Tile, taken.Carcass)!;
        Assert.Equal(fox.Id, carcass.Cause?.Who);
        double meat = Remains.MeatKg(w, taken.Tile, carcass), hunger = Fauna.Hunger(fox);
        for (int i = 0; i < 30; i++) Sim.Step(w, new Wait(P), 1);
        Assert.True(Remains.MeatKg(w, taken.Tile, carcass) < meat, "it fed from its catch");
        Assert.True(Fauna.Hunger(fox) < hunger);
    }

    [Fact]
    public void AtMidnight_NoGroundSquirrelIsTaken()
    {
        var w = HuntingGround(Species.GroundSquirrel, 0, out var ground);
        Assert.Contains(ground.Animals, a => a.Animal == Species.Hare); // something is about at night, so the night is not empty for want of game
        var taken = new List<Species>();
        for (int night = 0; night < 200 && taken.Count < 3; night++)
        {
            w.Minute = Clock(0) + night * 1440L;
            w.Tiles.GetValueOrDefault(w.Agent(P).Tile)?.SmallGame = null;
            CarryATorch(w);
            TestKit.TopUp(w.Agent(P).Body); // a hunter kept fed and rested, night after night
            var r = Sim.Step(w, new HuntSmallGame(P), 90);
            taken.AddRange(r.Events.OfType<SmallGameTaken>().Select(e => e.Species));
        }
        Assert.NotEmpty(taken);
        Assert.DoesNotContain(Species.GroundSquirrel, taken);
    }
}
