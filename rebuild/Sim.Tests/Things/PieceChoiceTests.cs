namespace Survival.Tests;

/// A person names the pieces they eat or move (#436): the 60% spoiled cut eaten before the fresh one, the fresh meat
/// cached and the old kept. With none named, lightest first, as before.
public class PieceChoiceTests
{
    static readonly AgentId P = AgentId.Player;
    const Resource Meat = Resource.RawMeat;

    static readonly Piece Fresh = new(0.3, ItemEffects.SpoilingAt(0.05));
    static readonly Piece Old = new(0.5, ItemEffects.SpoilingAt(0.6));
    static readonly Piece Middling = new(0.4, ItemEffects.SpoilingAt(0.3));

    /// A pack holding a fresh light cut, a middling one and an old heavy one.
    static World WithCuts(out Inventory pack)
    {
        var w = MakeTests.Noon(out pack);
        foreach (var p in new[] { Fresh, Middling, Old }) Items.AddPiece(pack, Meat, p);
        return w;
    }

    static List<double> Spoiling(Inventory inv) => [.. Items.SeveritiesOf(inv, Meat, EffectKind.Spoiling).Select(s => Math.Round(s, 2))];

    static ChosenPieces Named(params Piece[] pieces) => new(pieces);

    [Fact]
    public void EatingANamedPiece_EatsThatPiece_NotTheLightest()
    {
        var w = WithCuts(out var pack);
        var ate = Assert.Single(Sim.Step(w, new Eat(P, Meat, Old.Kg, Named(Old)), Work.EatMinutes).Events.OfType<Ate>());
        Assert.Equal(Old.Kg, ate.Kg, 9);
        Assert.Equal([Fresh.Kg, Middling.Kg], Items.PiecesOf(pack, Meat).Select(p => p.Kg));
    }

    [Fact]
    public void EatingWithNoPieceNamed_EatsTheLightest()
    {
        var w = WithCuts(out var pack);
        Sim.Step(w, new Eat(P, Meat, Fresh.Kg), Work.EatMinutes);
        Assert.Equal([Middling.Kg, Old.Kg], Items.PiecesOf(pack, Meat).Select(p => p.Kg));
    }

    [Fact]
    public void CachingNamedPieces_MovesThosePieces_AndLeavesTheRest()
    {
        var w = WithCuts(out var pack);
        var cleft = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        Sim.Step(w, new PutDown(P, Meat, Fresh.Kg + Old.Kg, cleft, Named(Fresh, Old)), 1);
        Assert.Equal([0.05, 0.6], Spoiling(w.Caches[cleft].Contents));
        Assert.Equal([0.3], Spoiling(pack));
    }

    [Fact]
    public void CachingWithNoPieceNamed_MovesTheLightest()
    {
        var w = WithCuts(out var pack);
        var cleft = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        Sim.Step(w, new PutDown(P, Meat, Fresh.Kg + Middling.Kg, cleft), 1);
        Assert.Equal([Fresh.Kg, Middling.Kg], Items.PiecesOf(w.Caches[cleft].Contents, Meat).Select(p => p.Kg));
        Assert.Equal([Old.Kg], Items.PiecesOf(pack, Meat).Select(p => p.Kg));
    }

    [Fact]
    public void TakingANamedPieceFromACache_TakesThatPiece()
    {
        var w = MakeTests.Noon(out var pack);
        var cleft = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        foreach (var p in new[] { Fresh, Middling, Old }) Items.AddPiece(w.Caches[cleft].Contents, Meat, p);
        Sim.Step(w, new PickUp(P, Meat, Old.Kg, cleft, Named(Old)), 1);
        Assert.Equal([0.6], Spoiling(pack));
        Assert.Equal([0.05, 0.3], Spoiling(w.Caches[cleft].Contents));
    }

    [Fact]
    public void PuttingDownANamedPiece_AndPickingItUp_MovesThatPieceEachWay()
    {
        var w = WithCuts(out var pack);
        Sim.Step(w, new PutDown(P, Meat, Middling.Kg, null, Named(Middling)), 1);
        var pile = w.Tiles[w.Agent(P).Tile].Pile!;
        Assert.Equal([0.3], Spoiling(pile));
        Sim.Step(w, new PutDown(P, Meat, Fresh.Kg, null, Named(Fresh)), 1);
        Sim.Step(w, new PickUp(P, Meat, Middling.Kg, null, Named(Middling)), 1);
        Assert.Equal([0.05], Spoiling(pile));
        Assert.Equal([0.3, 0.6], Spoiling(pack));
    }

    [Fact]
    public void BuryingANamedPiece_BuriesThatPiece()
    {
        var w = WithCuts(out var pack);
        TestKit.EditGround(w, w.Agent(P).Tile, (g, _) => g.Layers.Add(new SurfaceLayer { Material = SurfaceMaterial.Snow, ThicknessM = 0.5, CompactionPct = 0.3, FrozenFractionPct = 1 }));
        Sim.Step(w, new Bury(P, Meat, Old.Kg, Named(Old)), 1);
        var buried = Assert.IsType<CacheId>(Caches.BuriedAt(w, w.Agent(P).Tile));
        Assert.Equal([0.6], Spoiling(w.Caches[buried].Contents));
        Assert.Equal([0.05, 0.3], Spoiling(pack));
    }

    [Fact]
    public void ANamedPieceNotHeld_IsRefused()
    {
        var w = WithCuts(out var pack);
        var gone = new Piece(0.45, ItemEffects.SpoilingAt(0.6));
        Assert.NotNull(Work.Refusal(w, new Eat(P, Meat, gone.Kg, Named(gone))));
        Assert.NotNull(Work.Refusal(w, new PutDown(P, Meat, gone.Kg, null, Named(gone))));
        Assert.NotNull(Work.Refusal(w, new PutDown(P, Meat, Old.Kg * 2, null, Named(Old, Old))));
        Assert.Equal(3, Items.Count(pack, Meat));
    }

    /// Pieces spoil on every minute, so the piece a person named a while ago is still found by its kilos.
    [Fact]
    public void ANamedPiece_IsStillFound_AfterItHasSpoiledOn()
    {
        var w = WithCuts(out var pack);
        var named = Named(Items.PiecesOf(pack, Meat).Single(p => p.Kg == Old.Kg));
        Sim.Step(w, new Wait(P), 60);
        Assert.NotEqual(named.Pieces[0], Items.PiecesOf(pack, Meat).Single(p => p.Kg == Old.Kg));
        Sim.Step(w, new Eat(P, Meat, Old.Kg, named), Work.EatMinutes);
        Assert.Equal([Fresh.Kg, Middling.Kg], Items.PiecesOf(pack, Meat).Select(p => p.Kg));
    }

    /// Of two pieces at the same kilos, the one whose effects are nearest the named one's.
    [Fact]
    public void OfTwoPiecesAtOneWeight_TheNearestInItsEffects_IsTheOneMoved()
    {
        var to = new Inventory();
        var from = new Inventory();
        Items.AddPiece(from, Meat, new Piece(0.4, ItemEffects.SpoilingAt(0.1)));
        Items.AddPiece(from, Meat, new Piece(0.4, ItemEffects.SpoilingAt(0.7)));
        Items.Move(from, to, Meat, 0.4, chosen: Named(new Piece(0.4, ItemEffects.SpoilingAt(0.15))));
        Assert.Equal([0.1], Spoiling(to));
        Assert.Equal([0.7], Spoiling(from));
    }

    /// Named pieces move lightest first while they fit the room, as unnamed ones do.
    [Fact]
    public void NamedPieces_MoveLightestFirst_WithinTheRoom()
    {
        var to = new Inventory();
        var from = new Inventory();
        foreach (var p in new[] { Fresh, Middling, Old }) Items.AddPiece(from, Meat, p);
        double moved = Items.Move(from, to, Meat, Old.Kg + Fresh.Kg, limitKg: 0.6, chosen: Named(Old, Fresh));
        Assert.Equal(Fresh.Kg, moved, 9);
        Assert.Equal([0.05], Spoiling(to));
    }

    [Fact]
    public void TheSameNamedPieces_AreTheSameWork()
    {
        Assert.Equal(new Eat(P, Meat, Old.Kg, Named(Old)), new Eat(P, Meat, Old.Kg, Named(Old)));
        Assert.NotEqual(new Eat(P, Meat, Old.Kg, Named(Old)), new Eat(P, Meat, Old.Kg, Named(Middling)));
    }

    [Fact]
    public void PuttingANamedPieceOnTheFire_PutsOnThatPiece_AndTheMenuOffersEachPiece()
    {
        var w = WithCuts(out var pack);
        var id = new FireId(w.NextFireId++);
        w.Fires[id] = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open, BurningKg = { [Resource.BirchFirewood] = 5 } };
        var cook = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Fire).Menu
            .Single(v => v.Activity is PutOn { Recipe: "cook_meat" });
        Sim.Step(w, cook.Variants!.Single(x => x.Label == "the 0.4 kg cut of raw meat, 30% spoiled").Activity, 1);
        Assert.Equal(Middling.Kg, Assert.Single(Stations.At(w, id).Working).InputKg, 9);
        Assert.Equal([0.05, 0.6], Spoiling(pack));
    }

    // ---- the fire: a dry stick, not the wet one that is lightest ----

    static readonly HeldEffect[] Soaked = [new(EffectKind.Wet, 0.7, false)];

    static readonly Piece WetStick = new(0.2, Soaked);
    static readonly Piece DryStick = new(0.4, []);

    /// The player by a burning fire, holding a light wet stick and a heavier dry one.
    static World ByAFire(out Inventory pack, out FireId id)
    {
        var w = MakeTests.Noon(out pack);
        id = new FireId(w.NextFireId++);
        w.Fires[id] = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open, BurningKg = { [Resource.BirchFirewood] = 3 } };
        Items.AddPiece(pack, Resource.Stick, WetStick);
        Items.AddPiece(pack, Resource.Stick, DryStick);
        return w;
    }

    [Fact]
    public void AddingANamedDryStick_PutsThatStickOn_NotTheLightest()
    {
        var w = ByAFire(out var pack, out var id);
        Sim.Step(w, new AddFuel(P, Resource.Stick, DryStick.Kg, Named(DryStick)), 1);
        Assert.Equal([WetStick.Kg], Items.PiecesOf(pack, Resource.Stick).Select(p => p.Kg));
        Assert.Equal(0, Fire.WetLevel(w.Fires[id], Resource.Stick), 9);
    }

    [Fact]
    public void AddingWithNoStickNamed_PutsOnTheLightest_TheWetOne()
    {
        var w = ByAFire(out var pack, out var id);
        Sim.Step(w, new AddFuel(P, Resource.Stick, WetStick.Kg), 1);
        Assert.Equal([DryStick.Kg], Items.PiecesOf(pack, Resource.Stick).Select(p => p.Kg));
        Assert.True(Fire.WetLevel(w.Fires[id], Resource.Stick) > 0.6);
    }

    [Fact]
    public void AStickNamedThatIsNotHeld_IsRefusedOnTheFire()
    {
        var w = ByAFire(out _, out _);
        Assert.NotNull(Sim.Refusal(w, new AddFuel(P, Resource.Stick, 0.3, Named(new Piece(0.3, [])))));
    }

    [Fact]
    public void TheFireMenu_OffersEachStick_WhereTheyDifferInWetness_AndEachChoicePutsItsStickOn()
    {
        var w = ByAFire(out var pack, out _);
        var add = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Fire).Menu
            .Single(v => v.Activity is AddFuel { Fuel: Resource.Stick });
        Assert.Equal(["the 0.2 kg stick, 70% wet", "the 0.4 kg stick"], add.Variants!.Select(x => x.Label));
        Sim.Step(w, add.Variants![1].Activity, 1);
        Assert.Equal([WetStick.Kg], Items.PiecesOf(pack, Resource.Stick).Select(p => p.Kg));
    }

    [Fact]
    public void TheFireMenu_OffersNoChoice_WhereTheSticksAreAlike()
    {
        var w = MakeTests.Noon(out var pack);
        w.Fires[new FireId(w.NextFireId++)] = new FireState { Tile = w.Agent(P).Tile, Pit = PitType.Open, BurningKg = { [Resource.BirchFirewood] = 3 } };
        Items.AddPiece(pack, Resource.Stick, 0.2);
        Items.AddPiece(pack, Resource.Stick, 0.4);
        var add = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Fire).Menu
            .Single(v => v.Activity is AddFuel { Fuel: Resource.Stick });
        Assert.Null(add.Variants);
    }

    [Fact]
    public void StrikingWithANamedDryChaga_LightsOnThatPiece_WhereTheWetOneIsTooWet()
    {
        var w = MakeTests.Noon(out var pack);
        pack.Gear.Add(Items.Make("hand_drill"));
        var wet = new Piece(0.05, Soaked);
        var dry = new Piece(0.1, []);
        Items.AddPiece(pack, Resource.Chaga, wet);
        Items.AddPiece(pack, Resource.Chaga, dry);
        Assert.NotNull(Sim.Refusal(w, new StartFire(P, ToolType.HandDrill, Resource.Chaga, wet.Kg, 0, PitType.Open, Named(wet))));
        var strike = new StartFire(P, ToolType.HandDrill, Resource.Chaga, dry.Kg, 0, PitType.Open, Named(dry));
        Assert.Null(Sim.Refusal(w, strike));
        Sim.Step(w, strike, 1);
        Assert.Equal([wet.Kg], Items.PiecesOf(pack, Resource.Chaga).Select(p => p.Kg));
    }

    // ---- the offer ----

    [Fact]
    public void EatIsOffered_PieceByPiece_MostSpoiledFirst_AndEachChoiceEatsItsPiece()
    {
        var w = WithCuts(out var pack);
        var eat = Verbs.At(w, P).Pack.Single(v => v.Activity is Eat);
        var ways = eat.Variants!;
        Assert.Equal(["the 0.5 kg cut of raw meat, 60% spoiled", "the 0.4 kg cut of raw meat, 30% spoiled", "the 0.3 kg cut of raw meat, 5% spoiled"], ways.Select(x => x.Label));
        Sim.Step(w, ways[0].Activity, Work.EatMinutes);
        Assert.Equal([0.05, 0.3], Spoiling(pack));
    }

    [Fact]
    public void PiecesThatLookTheSame_AreNotOfferedOneByOne()
    {
        var w = MakeTests.Noon(out var pack);
        TestKit.GivePieces(pack, Meat, 3);
        Assert.Null(Verbs.At(w, P).Pack.Single(v => v.Activity is Eat).Variants);
        var putDown = Verbs.At(w, P).Pack.Single(v => v.Activity is PutDown { Into: null });
        Assert.DoesNotContain(putDown.Variants!, x => x.Label.StartsWith("the "));
    }

    [Fact]
    public void PuttingInACache_IsOfferedPieceByPiece_AfterTheCounts()
    {
        var w = WithCuts(out var pack);
        var cleft = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        var put = Verbs.At(w, P).Pack.Single(v => v.Activity is PutDown { Into: not null });
        var fresh = put.Variants!.Single(x => x.Label == "the 0.3 kg cut of raw meat, 5% spoiled");
        Sim.Step(w, fresh.Activity, 1);
        Assert.Equal([0.05], Spoiling(w.Caches[cleft].Contents));
    }

    [Fact]
    public void TakingFromACache_IsOfferedPieceByPiece()
    {
        var w = MakeTests.Noon(out var pack);
        var cleft = Caches.Place(w, w.Agent(P).Tile, CacheKind.RockCleft);
        foreach (var p in new[] { Fresh, Old }) Items.AddPiece(w.Caches[cleft].Contents, Meat, p);
        var take = Verbs.At(w, P).LocationFeatures.Single(t => t.LocationFeature.Kind == LocationFeatureKind.Cache).Menu.Single(v => v.Activity is PickUp);
        Sim.Step(w, take.Variants!.Single(x => x.Label == "the 0.5 kg cut of raw meat, 60% spoiled").Activity, 1);
        Assert.Equal([0.6], Spoiling(pack));
    }

    [Fact]
    public void AnEatWithNamedPieces_KeepsThemThroughASave()
    {
        var w = WithCuts(out _);
        var eat = new Eat(P, Meat, Old.Kg, Named(Old));
        w.Agent(P).Doing = new Doing { Work = new WorkSession { Activity = eat, TargetMinutes = Work.EatMinutes }, MinutesLeft = 5 };
        var loaded = TestWorlds.Load(Save.ToJson(w), w.GeneratedMap);
        Assert.Equal(eat, loaded.Agent(P).Doing!.Activity);
    }
}
