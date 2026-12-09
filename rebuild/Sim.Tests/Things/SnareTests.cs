using Survival;
using Survival.Tests.Verification;

namespace Survival.Tests;

/// Snares (#698; spec 2026-12-04-small-game-and-snares, "Snares"): made from their recipes, set one of your own to a
/// tile, catching from the tile's small game while you are elsewhere, checked, worn out, taken up, and known only
/// as last checked.
public class SnareTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly string[] Kinds = ["simple_snare", "sinew_snare"];

    // ---- content ----

    [Fact]
    public void EverySnare_HoldsAboveZero_AndLastsACatchOrMore()
    {
        var snares = Items.GearKinds.Where(g => g.Value.Snare != null).Select(g => g.Key).Order().ToList();
        Assert.Equal(Kinds.Order(), snares);
        foreach (var kind in snares)
        {
            Assert.True(Items.GearKinds[kind].Snare!.HoldKg > 0, kind);
            Assert.True(Items.GearKinds[kind].MaxDurability >= 1, $"{kind} lasts {Items.GearKinds[kind].MaxDurability} catches");
        }
    }

    [Theory]
    [InlineData("simple_snare", Resource.PlantFiber, 10)]
    [InlineData("sinew_snare", Resource.Sinew, 15)]
    public void BothSnares_AreMadeFromTheirRecipes(string kind, Resource binding, int minutes)
    {
        var w = Ground(12 * 60, out _);
        var pack = Items.Pack(w, P);
        pack.Gear.Add(Items.Make("flint_knife"));
        TestKit.GivePieces(pack, Resource.Stick, 1);
        if (binding == Resource.Sinew) TestKit.GivePieces(pack, Resource.Sinew, 1);
        else TestKit.Give(pack, Resource.PlantFiber, 0.03);
        var step = Sim.Step(w, new Make(P, kind), Verbs.UntilDoneMinutes);
        Assert.Equal(kind, Assert.Single(step.Events.OfType<Made>()).Recipe);
        Assert.Equal(minutes, step.MinutesElapsed);
        Assert.Contains(pack.Gear, g => g.Kind == kind);
        Assert.Equal(0, Items.Have(pack, Resource.Stick));
        Assert.Equal(0, Items.Have(pack, binding), 9);
    }

    // ---- set ----

    [Fact]
    public void Setting_PlacesItOnTheTile_AsTheSetters_InTenMinutes()
    {
        var w = Ground(12 * 60, out var tile, "simple_snare");
        var step = Sim.Step(w, new SetSnare(P, "simple_snare"), 30);
        Assert.Equal(Snares.SetMinutes, step.MinutesElapsed);
        var s = w.Snares[Assert.Single(Snares.At(w, tile))];
        Assert.Equal(P, s.SetBy);
        Assert.Equal("simple_snare", s.Gear.Kind);
        Assert.DoesNotContain(Items.Pack(w, P).Gear, g => g.Kind == "simple_snare");
        Assert.Contains(LocationFeatures.At(w, tile), f => f.Kind == LocationFeatureKind.Snare);
    }

    [Fact]
    public void ASecondSnareOfYourOwn_OnATile_IsRefused_NamingIt()
    {
        var w = Ground(12 * 60, out _, "simple_snare", "sinew_snare");
        Sim.Step(w, new SetSnare(P, "simple_snare"), 30);
        var refused = Sim.Refusal(w, new SetSnare(P, "sinew_snare"));
        Assert.NotNull(refused);
        Assert.Contains("simple snare", refused!.Reason);
    }

    [Fact]
    public void Setting_IsRefusedInTheDark_AndWhereNoSmallGameLives()
    {
        var w = Ground(0, out _, "simple_snare");
        Assert.Equal(Work.Dark, Sim.Refusal(w, new SetSnare(P, "simple_snare")));
        Assert.NotNull(Sim.Refusal(w, new SetSnare(P, "sinew_snare"))); // none carried
        var water = Enumerable.Range(0, Map.Of(w).Width).SelectMany(x => Enumerable.Range(0, Map.Of(w).Height).Select(y => new TileId(x, y)))
            .First(t => SmallGame.GroundAt(w, t) == null);
        w.Agent(P).Tile = water;
        w.Minute = Clock(12 * 60);
        Assert.Equal(SmallGame.NoneHere, Sim.Refusal(w, new SetSnare(P, "simple_snare"))!.Reason);
    }

    // ---- catches ----

    [Fact]
    public void ACatch_HoldsAWholeCarcassInTheSnare_AndLowersTheLevel_UnseenUntilChecked()
    {
        var w = Ground(12 * 60, out var tile, "sinew_snare");
        Sim.Step(w, new SetSnare(P, "sinew_snare"), 30);
        var id = Assert.Single(Snares.At(w, tile));
        var caught = WaitForACatch(w);
        var s = w.Snares[id];
        Assert.Equal(caught.Carcass, s.Held);
        var carcass = Carcasses.Find(w, tile, caught.Carcass)!;
        Assert.Equal(caught.Species.ToString(), carcass.Animal);
        Assert.False(Carcasses.IsButchered(carcass));
        Assert.True(SmallGame.StockPct(w, tile) < 1);

        // Held, it is out of a person's view and hands, though it lies there for anything that smells it.
        var feature = new LocationFeature(LocationFeatureKind.Carcass, tile, caught.Carcass);
        Assert.DoesNotContain(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature == feature);
        Assert.Contains(Conditions.Of(w, P, feature), c => c.Kind == ConditionKind.Snared && c.Blocking);
        Assert.NotNull(Sim.Refusal(w, new Butcher(P, caught.Carcass)));
        Assert.Null(Memory.Of(w.Agent(P)).Places[tile].Carcasses);

        // A snare holding a catch catches nothing more.
        double level = SmallGame.StockPct(w, tile);
        var more = Sim.Step(w, new Wait(P), 3 * 1440);
        Assert.Empty(more.Events.OfType<SnareCaught>());
        Assert.True(SmallGame.StockPct(w, tile) >= level);
    }

    [Fact]
    public void Checking_MovesTheCatchToTheTile_AndResetsTheSnare()
    {
        var w = Ground(12 * 60, out var tile, "sinew_snare");
        Sim.Step(w, new SetSnare(P, "sinew_snare"), 30);
        var id = Assert.Single(Snares.At(w, tile));
        var caught = WaitForACatch(w);
        var step = Sim.Step(w, new CheckSnare(P, id), 30);
        Assert.Equal(Snares.CheckMinutes, step.MinutesElapsed);
        Assert.Equal(caught.Species, Assert.Single(step.Events.OfType<SnareChecked>()).Caught);
        var s = w.Snares[id];
        Assert.Null(s.Held);
        var feature = new LocationFeature(LocationFeatureKind.Carcass, tile, caught.Carcass);
        Assert.Contains(Verbs.At(w, P).LocationFeatures, f => f.LocationFeature == feature);
        Assert.DoesNotContain(Conditions.Of(w, P, feature), c => c.Kind == ConditionKind.Snared);
        // Reset, it catches again.
        WaitForACatch(w);
    }

    [Fact]
    public void NoSnare_HoldsASpeciesHeavierThanItsHold()
    {
        foreach (var kind in Kinds)
            foreach (var s in Enum.GetValues<Species>())
                Assert.Equal(SpeciesTable.Of(s).WeightKg <= Items.GearKinds[kind].Snare!.HoldKg, Snares.Holds(kind, s));
        // A fox is over the simple snare's hold and within the sinew snare's.
        Assert.False(Snares.Holds("simple_snare", Species.Fox));
        Assert.True(Snares.Holds("sinew_snare", Species.Fox));
    }

    [Fact]
    public void ASnare_AtTheEndOfItsWear_IsUsedUp()
    {
        var w = Ground(12 * 60, out var tile, "simple_snare");
        Sim.Step(w, new SetSnare(P, "simple_snare"), 30);
        var id = Assert.Single(Snares.At(w, tile));
        int wear = Items.GearKinds["simple_snare"].MaxDurability;
        for (int i = 1; i <= wear; i++)
        {
            w.Tiles.GetValueOrDefault(tile)?.SmallGame = null; // the same full stock each time: this test is about the snare
            WaitForACatch(w);
            var check = Assert.Single(Sim.Step(w, new CheckSnare(P, id), 30).Events.OfType<SnareChecked>());
            Assert.Equal(i == wear, check.UsedUp);
        }
        Assert.Empty(Snares.At(w, tile));
        Assert.DoesNotContain(Items.Pack(w, P).Gear, g => g.Kind == "simple_snare");
        Assert.Null(Memory.Of(w.Agent(P)).Places[tile].Snare);
    }

    // ---- take up ----

    [Fact]
    public void TakingUp_ReturnsItToThePack_WithItsWear()
    {
        var w = Ground(12 * 60, out var tile, "sinew_snare");
        Sim.Step(w, new SetSnare(P, "sinew_snare"), 30);
        var id = Assert.Single(Snares.At(w, tile));
        var caught = WaitForACatch(w);
        Sim.Step(w, new TakeUpSnare(P, id), 30);
        Assert.Empty(Snares.At(w, tile));
        var back = Assert.Single(Items.Pack(w, P).Gear, g => g.Kind == "sinew_snare");
        Assert.Equal(Items.GearKinds["sinew_snare"].MaxDurability - 1, back.Durability);
        Assert.DoesNotContain(Conditions.Of(w, P, new LocationFeature(LocationFeatureKind.Carcass, tile, caught.Carcass)), c => c.Kind == ConditionKind.Snared); // the catch is left on the tile
        Assert.Null(Memory.Of(w.Agent(P)).Places[tile].Snare);
    }

    [Fact]
    public void OnlyTheSetter_ChecksOrTakesItUp()
    {
        var w = Ground(12 * 60, out var tile, "simple_snare");
        Sim.Step(w, new SetSnare(P, "simple_snare"), 30);
        var id = Assert.Single(Snares.At(w, tile));
        var npc = Npc.Spawn(w, tile);
        Assert.NotNull(Sim.Refusal(w, new CheckSnare(npc, id)));
        Assert.NotNull(Sim.Refusal(w, new TakeUpSnare(npc, id)));
    }

    // ---- what the setter knows ----

    [Fact]
    public void TheSetter_KnowsTheSnare_AsLastChecked()
    {
        var w = Ground(12 * 60, out var tile, "sinew_snare");
        Sim.Step(w, new SetSnare(P, "sinew_snare"), 30);
        var place = Memory.Of(w.Agent(P)).Places[tile];
        var set = place.Snare!.Value;
        Assert.Equal(SnareFound.Set, set.Found);
        Assert.Equal("sinew_snare", set.Gear);
        WaitForACatch(w);
        Assert.Equal(set, place.Snare); // a catch made since does not show
        var id = Assert.Single(Snares.At(w, tile));
        long checkedAt = w.Minute;
        Sim.Step(w, new CheckSnare(P, id), 30);
        Assert.Equal(new SnareSeen("sinew_snare", SnareFound.Catch, checkedAt), place.Snare);
        Sim.Step(w, new CheckSnare(P, id), 30);
        Assert.Equal(SnareFound.Empty, place.Snare!.Value.Found);
    }

    // ---- animals at the snare (#699) ----

    /// A hungry fox on the tile finds a held catch as any carcass, and in taking it breaks the snare.
    [Fact]
    public void AnAnimalTakingTheCatch_BreaksTheSnare()
    {
        var w = Holding(out var tile, out var id, out var hare);
        var fox = w.Agent(Agents.Spawn(w, Species.Fox, tile));
        TestKit.SetHunger(fox, 0.8);
        for (int i = 0; i < 180 && hare.EatenBy?.Contains(Species.Fox) != true; i++) Sim.Step(w, new Wait(P), 1);
        Assert.Contains(Species.Fox, hare.EatenBy!);
        Assert.True(w.Snares[id].Broken, "the fox broke the snare taking its catch");
        Assert.Null(Snares.Holding(w, tile, hare.Id)); // what is left lies open
    }

    /// The setter taking the catch leaves the snare set, to catch again.
    [Fact]
    public void APersonTakingTheCatch_LeavesTheSnareSet()
    {
        var w = Holding(out var tile, out var id, out _);
        w.Agent(P).Tile = tile;
        Sim.Step(w, new CheckSnare(P, id), 30);
        Assert.False(w.Snares[id].Broken);
        Assert.Null(w.Snares[id].Held);
    }

    /// A fox (within a sinew snare's hold) about a snared tile can be caught: it dies, and its carcass is held there.
    [Fact]
    public void AFoxWithinTheHold_CanBeCaught_AndIsHeldDead()
    {
        var (w, tile, id, fox) = AnimalAtASnare(Species.Fox, "sinew_snare");
        var events = Meet(w, id, fox, e => e is SnareCaught c && c.Species == Species.Fox);
        var caught = events.OfType<SnareCaught>().Single(c => c.Species == Species.Fox);
        Assert.False(w.Agents.ContainsKey(fox.Id), "the fox died in the snare");
        Assert.Contains(events.OfType<Killed>(), k => k.Agent == fox.Id);
        Assert.Equal(caught.Carcass, w.Snares[id].Held);
        Assert.Same(w.Snares[id], Snares.Holding(w, tile, caught.Carcass));
    }

    /// An animal over the hold (a fox and a simple snare, a wolf and a sinew one) may spring and break it, and goes
    /// free: never held, whatever it is.
    [Theory]
    [InlineData(Species.Fox, "simple_snare")]
    [InlineData(Species.Wolf, "sinew_snare")]
    public void AnAnimalOverTheHold_MayBreakTheSnare_AndGoesFree(Species species, string kind)
    {
        var (w, _, id, animal) = AnimalAtASnare(species, kind);
        var events = Meet(w, id, animal, e => e is SnareBroken);
        Assert.Equal(animal.Id, events.OfType<SnareBroken>().Single().By);
        Assert.DoesNotContain(events.OfType<SnareCaught>(), c => c.Species == species);
        Assert.True(w.Agents.ContainsKey(animal.Id), "it went free");
        Assert.True(w.Snares[id].Broken);
    }

    /// Checking a broken snare finds it broken, with whatever was left of its catch; it is gone, remembered broken.
    [Fact]
    public void CheckingABrokenSnare_FindsItBroken_AndItIsGone()
    {
        var w = Holding(out var tile, out var id, out var hare);
        w.Snares[id].BrokenBy = Species.Wolf;
        w.Agent(P).Tile = tile;
        var check = Assert.Single(Sim.Step(w, new CheckSnare(P, id), 30).Events.OfType<SnareChecked>());
        Assert.Equal(Species.Wolf, check.BrokenBy);
        Assert.Equal(Species.Hare, check.Caught);
        Assert.False(w.Snares.ContainsKey(id));
        Assert.Equal(SnareFound.Broken, Memory.Of(w.Agent(P)).Places[tile].Snare!.Value.Found);
        Assert.NotNull(Carcasses.Find(w, tile, hare.Id)); // the remains are still there to butcher
    }

    /// A bear breaks the snare taking its catch, #915: checking it, the setter reads the bear in the sign and remembers it.
    [Fact]
    public void CheckingASnareABearBroke_NamesTheBear()
    {
        var w = Holding(out var tile, out var id, out var hare);
        var bear = w.Agent(Agents.Spawn(w, Species.Bear, tile));
        Snares.Taken(w, bear, hare.Id, []);
        Assert.Equal(Species.Bear, w.Snares[id].BrokenBy);
        w.Agent(P).Tile = tile;
        var check = Assert.Single(Sim.Step(w, new CheckSnare(P, id), 30).Events.OfType<SnareChecked>());
        Assert.Equal("The snare is broken. A bear has been at the hare in it.", Narration.Of(w, check)!.Text);
        Assert.Equal(Species.Bear, Memory.Of(w.Agent(P)).Places[tile].Snare!.Value.By);
    }

    /// One that broke a snare it was never held by, its catch since gone, is named all the same.
    [Fact]
    public void ABrokenSnareWithNothingLeft_NamesWhatBrokeIt()
    {
        var w = Ground(12 * 60, out var tile);
        var id = new SnareId(w.NextSnareId++);
        w.Snares[id] = new SnareState { Tile = tile, Gear = Items.Make("simple_snare"), SetBy = P, BrokenBy = Species.Wolf };
        var check = Assert.Single(Sim.Step(w, new CheckSnare(P, id), 30).Events.OfType<SnareChecked>());
        Assert.Equal("The snare is broken. A wolf has broken it.", Narration.Of(w, check)!.Text);
    }

    /// Taking up a broken snare puts nothing back in the pack.
    [Fact]
    public void TakingUpABrokenSnare_ReturnsNothing()
    {
        var w = Holding(out var tile, out var id, out _);
        w.Snares[id].BrokenBy = Species.Wolf;
        w.Agent(P).Tile = tile;
        var check = Assert.Single(Sim.Step(w, new TakeUpSnare(P, id), 30).Events.OfType<SnareChecked>());
        Assert.Equal(Species.Wolf, check.BrokenBy);
        Assert.False(w.Snares.ContainsKey(id));
        Assert.DoesNotContain(Items.Pack(w, P).Gear, g => g.Kind == "sinew_snare");
    }

    // ---- the world ----

    /// The bare world with the player on its richest small-game land at the given time of day, carrying these snares.
    static World Ground(int minuteOfDay, out TileId tile, params string[] snares)
    {
        var w = ConservationWorlds.Bare(-5);
        var m = Map.Of(w);
        double most = 0;
        tile = default;
        for (int x = 0; x < m.Width; x++)
            for (int y = 0; y < m.Height; y++)
                if (SmallGame.GroundAt(w, new TileId(x, y)) is { } g && g.Density > most) (tile, most) = (new TileId(x, y), g.Density);
        w.Agent(P).Tile = tile;
        var pack = Items.Pack(w, P);
        pack.Gear.Clear();
        TestKit.ClearResources(pack);
        foreach (var kind in snares) pack.Gear.Add(Items.Make(kind));
        w.Minute = Clock(minuteOfDay);
        return w;
    }

    /// A sinew snare set on good ground holding a fresh hare, the player away out of the way.
    static World Holding(out TileId tile, out SnareId id, out Carcass hare)
    {
        var w = Ground(12 * 60, out tile);
        hare = Carcasses.Create(w, tile, nameof(Species.Hare), SpeciesTable.NewBody(Species.Hare, Rng.ForSystem(1, "test")), w.Minute);
        id = new SnareId(w.NextSnareId++);
        w.Snares[id] = new SnareState { Tile = tile, Gear = Items.Make("sinew_snare"), SetBy = P, Held = hare.Id };
        w.Agent(P).Tile = new TileId(tile.X + 12, tile.Y);
        return w;
    }

    /// A fresh snare of this kind on good ground, and an animal of this kind standing about its tile.
    static (World, TileId, SnareId, Agent) AnimalAtASnare(Species species, string kind)
    {
        var w = Ground(12 * 60, out var tile);
        var id = new SnareId(w.NextSnareId++);
        w.Snares[id] = new SnareState { Tile = tile, Gear = Items.Make(kind), SetBy = P, Held = null };
        w.Agent(P).Tile = new TileId(tile.X + 12, tile.Y);
        return (w, tile, id, w.Agent(Agents.Spawn(w, species, tile)));
    }

    /// The snares' minutes, the animal kept on the tile, until one shows what is looked for. A catch of the tile's own
    /// small game is let go, and the snare set fresh, so it stays open to the animal.
    static List<WorldEvent> Meet(World w, SnareId id, Agent animal, Func<WorldEvent, bool> until)
    {
        var all = new List<WorldEvent>();
        for (int minute = 0; minute < 100_000; minute++)
        {
            w.Minute++;
            var events = new List<WorldEvent>();
            Snares.Minute(w, events);
            all.AddRange(events);
            if (events.Any(until)) return all;
            if (events.OfType<SnareCaught>().Any())
                w.Snares[id] = new SnareState { Tile = animal.Tile, Gear = Items.Make(w.Snares[id].Gear.Kind), SetBy = P };
        }
        throw new Xunit.Sdk.XunitException($"{animal.Species} never met the snare");
    }

    static long Clock(int minuteOfDay) => ((minuteOfDay - Weather.MinuteOfDay(0)) % 1440 + 1440) % 1440;

    /// Waits an hour at a time, kept fed and rested, until a snare catches.
    static SnareCaught WaitForACatch(World w)
    {
        for (int hour = 0; hour < 24 * 30; hour++)
        {
            TestKit.TopUp(w.Agent(P).Body);
            var r = Sim.Step(w, new Wait(P), 60);
            if (r.Events.OfType<SnareCaught>().FirstOrDefault() is { } caught) return caught;
        }
        throw new Xunit.Sdk.XunitException("a month caught nothing");
    }
}
