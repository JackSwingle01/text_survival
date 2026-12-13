namespace Survival.Tests;

/// What an overflowing take tells (#676): what went into the pack as gathered or taken, what did not as left, never both.
public class PackOverflowTellsTests
{
    static readonly AgentId P = AgentId.Player;

    static void LeaveRoom(World w, double roomKg) =>
        TestKit.Give(Items.Pack(w, P), Resource.Stone, Items.PackRoomKg(Items.Pack(w, P)) - roomKg);

    static Inventory Snapshot(World w)
    {
        var copy = Items.CopyResources(Items.Pack(w, P));
        copy.Gear.AddRange(Items.Pack(w, P).Gear);
        return copy;
    }

    [Fact]
    public void AForageThatOverflows_GathersOnlyWhatWentIn_AndLeavesTheRest()
    {
        var w = TestWorlds.FreshPlayer(TestWorlds.Bare(17));
        w.FixedWeather = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
        // No food: food found early spoils a little by the end, which the pack's description shows and a find's tell does not.
        var noFood = Pools.MixedForest.Where(i => Items.Resources[i.Resource].Category != ResourceCategory.Food).ToList();
        w.PoolCache = new() { [Map.Of(w).Camp] = [new ForagePool("forage", 1.0, noFood)] };
        LeaveRoom(w, 0.4);
        var before = Snapshot(w);
        var events = Sim.Step(w, new Gather(P, 0), 120).Events;

        var gathered = Assert.Single(events.OfType<Gathered>());
        var dropped = Assert.Single(events.OfType<Dropped>());
        Assert.Equal(Items.Describe(Items.Without(Items.Pack(w, P), before)), gathered.What);
        Assert.Equal(Items.Describe(w.Tiles[Map.Of(w).Camp].Pile!), dropped.What);
        Assert.True(events.IndexOf(gathered) < events.IndexOf(dropped), "what went in is told first");
    }

    [Fact]
    public void AStationTakeThatOverflows_GathersOnlyWhatWentIn_AndLeavesTheRestAtTheFire()
    {
        var w = MakeTests.Noon(out var pack);
        MakeTests.Burning(w);
        var pit = Fire.PitAt(w, Map.Of(w).Camp)!.Value;
        var ready = new Inventory();
        Items.Add(ready, Resource.Water, 4);
        w.Stations[pit] = new StationState { Ready = ready };
        pack.Gear.Add(Items.Make("waterskin"));
        Items.Add(pack, Resource.Water, 1); // room in the skin for 3 L
        var events = Sim.Step(w, new TakeFinished(P), Stations.HandlingMinutes).Events;

        var gathered = Assert.Single(events.OfType<Gathered>());
        Assert.Equal("3 L water", gathered.What);
        Assert.Empty(events.OfType<Dropped>());
        Assert.Equal(4, Items.Have(pack, Resource.Water), 9);
        Assert.Equal(1, Items.Have(w.Stations[pit].Ready, Resource.Water), 9);
        Assert.Equal("your waterskin is full", Sim.Refusal(w, new TakeFinished(P))?.Reason);
    }

    [Fact]
    public void APickupAskedForMoreThanFits_TakesWhatFits_AndSaysWhatWasLeftInThePile()
    {
        var w = MakeTests.Noon(out _);
        var pile = Items.PileAt(w, Map.Of(w).Camp);
        for (int i = 0; i < 8; i++) Items.AddPiece(pile, Resource.Stick, 0.3);
        LeaveRoom(w, 1.3); // four sticks fit
        var events = Sim.Step(w, new PickUp(P, Resource.Stick, 2.4), 1).Events;

        var took = Assert.Single(events.OfType<PickedUp>());
        var left = Assert.Single(events.OfType<LeftBehind>());
        Assert.Equal((4, 1.2), (took.Pieces, Math.Round(took.Kg, 9)));
        Assert.Equal((4, 1.2), (left.Pieces, Math.Round(left.Kg, 9)));
        Assert.Equal(2.4, took.Kg + left.Kg, 9);
        Assert.Equal("No room in the pack: 4 sticks left in the pile.", Narration.ForPlayer(w, left)!.Text);
    }

    [Fact]
    public void APickupThatStopsShortOfAPieceWithRoomToSpare_LeavesNothingForWantOfRoom()
    {
        var w = MakeTests.Noon(out _);
        var pile = Items.PileAt(w, Map.Of(w).Camp);
        for (int i = 0; i < 3; i++) Items.AddPiece(pile, Resource.Stick, 0.3);
        var events = Sim.Step(w, new PickUp(P, Resource.Stick, 0.5), 1).Events; // one stick: two would weigh more than asked

        Assert.Equal(1, Assert.Single(events.OfType<PickedUp>()).Pieces);
        Assert.Empty(events.OfType<LeftBehind>());
    }

    [Fact]
    public void APickupOfChosenPiecesThatOverflows_LeavesTheChosenThatDidNotFit()
    {
        var w = MakeTests.Noon(out _);
        var pile = Items.PileAt(w, Map.Of(w).Camp);
        foreach (double kg in new[] { 0.25, 0.3, 0.35 }) Items.AddPiece(pile, Resource.Stick, kg);
        LeaveRoom(w, 0.6); // the two lightest of the three chosen
        var chosen = new ChosenPieces([.. Items.PiecesOf(pile, Resource.Stick)]);
        var events = Sim.Step(w, new PickUp(P, Resource.Stick, 0.9, Pieces: chosen), 1).Events;

        var took = Assert.Single(events.OfType<PickedUp>());
        var left = Assert.Single(events.OfType<LeftBehind>());
        Assert.Equal(3, took.Pieces + left.Pieces);
        Assert.Equal(0.9, took.Kg + left.Kg, 9);
    }
}
