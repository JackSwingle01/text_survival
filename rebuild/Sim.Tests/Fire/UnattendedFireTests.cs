using static TestKit;

namespace Survival.Tests;

/// A fire with nobody beside it keeps animals off the food on its tile, #913: Combat.WouldFeedOn weighs its deterrence against
/// their boldness and hunger as a person on the tile is weighed, where an animal stands and when it plans the trip there.
public class UnattendedFireTests
{
    static readonly AgentId P = AgentId.Player;

    /// The strip's middle row.
    static TileId T(int x) => new(x, 2);

    /// A fresh wind from the west, so scent carries east.
    static readonly WeatherSample Westerly = new(0, WeatherCondition.Clear, -5, 0.3, 0, 0.2, WindDirection.West);

    /// The strip at 22:00, nobody on it.
    static World Night()
    {
        var w = PlannerTests.Strip(Westerly);
        w.Minute = 13 * 60;
        return w;
    }

    static Agent Hungry(World w, Species species, TileId at, double hunger)
    {
        var a = PlannerTests.Animal(w, species, at);
        SetHunger(a, hunger);
        return a;
    }

    public enum Store { Pile, Rack }

    /// Three pieces of raw meat in a pile, or three places of it drying on a rack.
    static void Lay(World w, TileId tile, Store store)
    {
        if (store == Store.Pile)
        {
            GivePieces(Items.PileAt(w, tile, new Cause(P, "put down by the player")), Resource.RawMeat, 3);
            return;
        }
        var rack = Stations.Build(w, tile);
        for (int i = 0; i < 3; i++)
            w.Racks[rack].Work.Working.Add(new Transformation { Recipe = "dry_meat", Input = Resource.RawMeat, Put = TestKit.Of(Resource.RawMeat, 1), SetBy = P });
    }

    static double Meat(World w, TileId tile) => Stations.ExposedFood(w, tile) is { } food ? Items.Have(food, Resource.RawMeat) : 0;

    static FireState Light(World w, TileId tile, double pineKg = 8, double kindlingKg = 1.0)
    {
        var f = FireDeterrenceTests.Pit(tile, w.Minute, pineKg, kindlingKg);
        w.Fires[new FireId(w.NextFireId++)] = f;
        return f;
    }

    /// Ten hours, any fire kept strong: an hour at a time, pine laid on whenever it has burned low.
    static void ANight(World w, FireState? fire)
    {
        for (int hour = 0; hour < 10; hour++)
        {
            if (fire != null)
            {
                Assert.Equal(1.0, Fire.IntensityPct(fire), 6);
                if (Fire.TotalKg(fire) < 6) Fire.AddFuel(fire, Resource.PineBranch, 4);
            }
            Sim.Advance(w, 60);
        }
    }

    /// Fifteen tiles downwind of the meat, a hungry wolf smells it; beside a strong fire nobody tends it keeps off all night,
    /// and with no fire it comes and eats.
    [Theory]
    [InlineData(Store.Pile, true)]
    [InlineData(Store.Pile, false)]
    [InlineData(Store.Rack, true)]
    [InlineData(Store.Rack, false)]
    public void AHungryWolf_KeepsOffMeat_BesideAStrongUnattendedFire_AllNight(Store store, bool fire)
    {
        var w = Night();
        var tile = T(20);
        Lay(w, tile, store);
        double meat = Meat(w, tile);
        var lit = fire ? Light(w, tile) : null;
        var wolf = Hungry(w, Species.Wolf, T(35), hunger: 0.85);
        ANight(w, lit);
        Assert.Equal(fire, Meat(w, tile) == meat);
        if (fire) Assert.True(wolf.Mind.Memory.KnowsPile(tile), "it never smelled the meat, so the fire was not tested");
    }

    /// Ravens and a fox on the meat's own tile: they take nothing beside a strong fire, and eat once it is out.
    [Theory]
    [InlineData(Species.Raven, Store.Pile)]
    [InlineData(Species.Raven, Store.Rack)]
    [InlineData(Species.Fox, Store.Pile)]
    [InlineData(Species.Fox, Store.Rack)]
    public void RavensAndFoxes_TakeNothing_BesideAStrongFire_AndEatOnceItIsOut(Species species, Store store)
    {
        var w = Night();
        var tile = T(20);
        NoSmallGame(w, tile); // or they fill up on what they catch
        Lay(w, tile, store);
        double meat = Meat(w, tile);
        var lit = Light(w, tile);
        foreach (var id in Agents.SpawnGroup(w, species, tile, Fauna.Flies(species) ? 4 : 1)) SetHunger(w.Agent(id), 0.8);
        ANight(w, lit);
        Assert.Equal(meat, Meat(w, tile));

        w.Fires.Clear();
        Sim.Advance(w, 120);
        Assert.True(Meat(w, tile) < meat, $"the {species} did not eat once the fire was out");
    }

    /// A cache that lies open is food on the tile too: a fox takes nothing from it beside a strong fire, and eats once it is out.
    [Fact]
    public void AFox_TakesNothingFromAnOpenCache_BesideAStrongFire_AndEatsOnceItIsOut()
    {
        var w = Night();
        var tile = T(20);
        NoSmallGame(w, tile);
        EditGround(w, tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.5, CompactionPct = 0.3, FrozenFractionPct = 1 }));
        var cache = Caches.Place(w, tile, CacheKind.BuriedInSnow);
        GivePieces(w.Caches[cache].Contents, Resource.RawMeat, 3);
        w.Caches[cache].TornOpen = true;
        double Cached() => Items.Have(w.Caches[cache].Contents, Resource.RawMeat);
        double meat = Cached();
        var lit = Light(w, tile);
        SetHunger(w.Agent(Agents.Spawn(w, Species.Fox, tile)), 0.8);
        ANight(w, lit);
        Assert.Equal(meat, Cached());

        w.Fires.Clear();
        Sim.Advance(w, 120);
        Assert.True(Cached() < meat, "the fox did not eat from the open cache once the fire was out");
    }

    /// A fire deters, it is no wall: a starving wolf comes to a pile beside a low fire, and eats.
    [Fact]
    public void AStarvingWolf_StillTakesFromAPile_BesideALowFire()
    {
        var w = Night();
        var tile = T(20);
        Lay(w, tile, Store.Pile);
        double meat = Meat(w, tile);
        var fire = Light(w, tile, pineKg: 0, kindlingKg: 2);
        Assert.InRange(Fire.IntensityPct(fire), 0.05, 0.5);
        var wolf = Hungry(w, Species.Wolf, T(24), hunger: 0.95);
        ToActiveHours(w, Species.Wolf);
        Assert.True(Combat.WouldFeedOn(w, wolf, tile));
        Sim.Advance(w, 60);
        Assert.True(Meat(w, tile) < meat, "the starving wolf did not take from the pile beside the low fire");
    }

    /// The trip is not planned: downwind of a pile beside a strong fire the wolf smells it and does not head for it, nor
    /// forecast food there; with the fire burned down to embers it does both.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWolf_PlansNoTrip_ToAPileAStrongFireGuards_AndDoesToEmbers(bool burning)
    {
        var w = Night();
        var tile = T(20);
        Lay(w, tile, Store.Pile);
        w.Fires[new FireId(w.NextFireId++)] = burning ? FireDeterrenceTests.Pit(tile, w.Minute, pineKg: 8)
            : new FireState { Tile = tile, HasEmbers = true, EmberDurationHours = 1, EmberHoursRemaining = 1, EmberStartTempF = 600 };
        var wolf = Hungry(w, Species.Wolf, T(35), hunger: 0.85);
        ToActiveHours(w, Species.Wolf);
        Minds.Decide(w, wolf, []);
        Assert.True(wolf.Mind.Memory.KnowsPile(tile));
        Assert.Equal(!burning, Fauna.StoreAt(w, wolf, wolf.Mind, tile) != null);
        Assert.Equal(!burning, PlanTarget(wolf) == tile);
    }

    /// A carcass is food on the tile too: a hungry wolf beside it tears none while a strong fire burns, and forecasts none.
    [Fact]
    public void AHungryWolf_TearsNothing_FromACarcass_BesideAStrongFire()
    {
        var w = Night();
        var tile = T(20);
        var carcass = KillChainTests.Caribou(w, tile);
        double kg = Remains.MeatKg(w, tile, carcass);
        var lit = Light(w, tile);
        var wolf = Hungry(w, Species.Wolf, tile, hunger: 0.85);
        Assert.Equal(0, Fauna.MeatAt(w, wolf, wolf.Mind, tile));
        ANight(w, lit);
        Assert.Equal(kg, Remains.MeatKg(w, tile, carcass), 9);
    }

    /// The fire alone, weighed: a strong one keeps a hungry wolf off, embers keep nothing off, and more hunger, or a weaker
    /// fire, means more resolve.
    [Fact]
    public void TheFiresWeight_FallsWithItsIntensity_AndAgainstHunger()
    {
        var w = Night();
        var tile = T(20);
        var wolf = Hungry(w, Species.Wolf, T(21), hunger: 0.85);
        Assert.Null(Combat.ResolveBesideFire(w, wolf, tile));
        Light(w, tile);
        double hungry = Combat.ResolveBesideFire(w, wolf, tile)!.Value;
        Assert.False(Combat.WouldFeedOn(w, wolf, tile));
        SetHunger(wolf, 0.95);
        Assert.True(Combat.ResolveBesideFire(w, wolf, tile) > hungry);
        w.Fires.Clear();
        Light(w, tile, pineKg: 0, kindlingKg: 2);
        Assert.True(Combat.ResolveBesideFire(w, wolf, tile) > hungry);
        w.Fires.Clear();
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = tile, HasEmbers = true, EmberDurationHours = 1, EmberHoursRemaining = 1, EmberStartTempF = 600 };
        Assert.Null(Combat.ResolveBesideFire(w, wolf, tile));
        Assert.True(Combat.WouldFeedOn(w, wolf, tile));
    }
}
