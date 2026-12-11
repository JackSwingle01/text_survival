namespace Survival.Tests;

/// Carried water is held in water containers only: at most what they hold, and none at all without one.
public class WaterContainerTests
{
    static readonly AgentId P = AgentId.Player;

    static readonly StockPool Stream = new("Stream", "Draw water", StockKind.Harvest, 1, [new StockItem(Resource.Water, 100, 1.0, 0.1)], 0);

    /// The player at camp with an empty pack, a stream to draw from beside them.
    static World AtAStream(out Inventory pack)
    {
        var w = MakeTests.Noon(out pack);
        (w.PoolCache ??= [])[Map.Of(w).Camp] = [Stream];
        return w;
    }

    [Fact]
    public void OneWaterskin_HoldsFourLitres_AndFillingAtAPoolStopsThere()
    {
        var w = AtAStream(out var pack);
        pack.Gear.Add(Items.Make("waterskin"));
        Assert.Equal(4, Items.WaterCapacityL(pack));

        var r = Sim.Step(w, new Gather(P, 0), 60);
        Assert.Equal("your waterskin is full", r.InterruptedReason);
        Assert.Equal(4, Items.Have(pack, Resource.Water), 9);
        Assert.Equal("your waterskin is full", Sim.Refusal(w, new Gather(P, 0))?.Reason);

        // Water handed over by any other way stops at the same four litres.
        Items.Take(pack, Resource.Water, 1);
        var left = Items.Receive(w, w.Agent(P), Water(5), events: null, dropExcess: false);
        Assert.Equal(4, Items.Have(pack, Resource.Water), 9);
        Assert.Equal(4, Items.Have(left, Resource.Water), 9);
    }

    [Fact]
    public void NoContainer_CarriesNoWaterAway_ButCanStillDrinkWhereWaterIs()
    {
        var w = AtAStream(out var pack);
        var camp = Map.Of(w).Camp;
        Assert.Equal("you need a water container", Sim.Refusal(w, new Gather(P, 0))?.Reason);

        TestKit.Give(Items.PileAt(w, camp), Resource.Water, 3);
        Assert.NotNull(Sim.Refusal(w, new PickUp(P, Resource.Water, 1)));
        Items.Receive(w, w.Agent(P), Water(2), events: null);
        Assert.Equal(0, Items.Have(pack, Resource.Water));

        var m = Map.Of(w);
        w.Agent(P).Tile = Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))).First(m.BesideRiver);
        w.Agent(P).Body.HydrationMl = 1000;
        Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P), 5).Stop);
        Assert.Equal(0, Items.Have(pack, Resource.Water));
    }

    [Fact]
    public void NoContainer_DrinksTheFiresMeltedWater_WhereItStands()
    {
        var w = AtAStream(out var pack);
        MakeTests.Burning(w);
        var pit = Fire.PitAt(w, Map.Of(w).Camp)!.Value;
        var ready = new Inventory();
        Items.Add(ready, Resource.Water, 3);
        w.Stations[pit] = new StationState { Ready = ready };
        Assert.Equal("you need a water container", Sim.Refusal(w, new TakeFinished(P))?.Reason);

        w.Agent(P).Body.HydrationMl = 1000;
        Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P), 5).Stop);
        Assert.Equal(2, Items.Have(w.Stations[pit].Ready, Resource.Water), 9);
        Assert.Equal(0, Items.Have(pack, Resource.Water));
    }

    [Fact]
    public void TheWaterskinsWater_TakesNoRoomInThePack_ButWeighsOnTheLoad()
    {
        var w = AtAStream(out var pack);
        pack.Gear.Add(Items.Make("waterskin"));
        var agent = w.Agent(P);
        double room = Items.PackRoomKg(pack), carried = Items.CarriedKg(agent), load = Items.EncumbrancePct(agent);
        Items.Add(pack, Resource.Water, 4);
        Assert.Equal(room, Items.PackRoomKg(pack), 9);
        Assert.Equal(carried + 4, Items.CarriedKg(agent), 9);
        Assert.True(Items.EncumbrancePct(agent) > load);
    }

    [Fact]
    public void AHideASinewAndARope_SewnTogether_MakeAWaterskin()
    {
        var r = Recipes.Get("waterskin");
        Assert.Equal(
            [(Resource.CuredHide, 1), (Resource.Sinew, 1), (Resource.Rope, 1)],
            r.Materials.Select(i => (Assert.Single(i.AnyOf), i.Count)).ToArray());

        var w = MakeTests.Noon(out var pack);
        pack.Gear.Add(Items.Make("bone_needle"));
        TestKit.Give(pack, Resource.CuredHide, 0.5);
        TestKit.Give(pack, Resource.Sinew, 0.1);
        TestKit.Give(pack, Resource.Rope, 0.2);
        MakeTests.BegunIn(w, "waterskin");
        Making.Complete(w, w.Agent(P), r, Outcomes.Parse("succeed=1").Single(), []);
        Assert.Single(pack.Gear, g => g.Kind == "waterskin");
        Assert.Equal(0, Items.Have(pack, Resource.CuredHide) + Items.Have(pack, Resource.Sinew) + Items.Have(pack, Resource.Rope));
    }

    [Fact]
    public void EveryoneStartsWithAWaterskin()
    {
        Assert.Contains(Items.StartingPack().Gear, g => g.Kind == "waterskin");
    }

    static Inventory Water(double l)
    {
        var inv = new Inventory();
        Items.Add(inv, Resource.Water, l);
        return inv;
    }
}
