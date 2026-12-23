using Survival.Tests.Verification;

namespace Survival.Tests;

/// Food keeps spoiling after it is cut, wherever it is (#429; spec 2026-11-30-item-effects.md, "Spoiling"): each piece's
/// Spoiling steps once a world minute under the air where it is, by the carcass's decay curve and air bands.
public class SpoilingTests
{
    static readonly AgentId P = AgentId.Player;

    static double Spoiling(Piece p) => p.Severity(EffectKind.Spoiling);

    static double Spoiling(Inventory inv, Resource r) => Assert.Single(Items.PiecesOf(inv, r)).Severity(EffectKind.Spoiling);

    /// The carried meat a hare gives when cut fresh, in a pack cleared of everything else.
    static World WithFreshCut(double tempC, out Inventory pack)
    {
        var w = MakeTests.Noon(out pack, tempC);
        var hare = Carcasses.Create(w, Map.Of(w).Camp, "Hare", BodyState.Create(BodyKind.Quadruped, 2.06, 0.1, 0.5), w.Minute);
        Carcasses.Cut(hare, 1e6, hasCuttingTool: true, handsImpaired: false, ButcherMode.Careful);
        var cut = Items.PiecesOf(Carcasses.TakeReady(hare), Resource.RawMeat).ToList();
        Assert.NotEmpty(cut);
        Assert.All(cut, p => Assert.Equal(0, Spoiling(p)));
        Items.AddPiece(pack, Resource.RawMeat, cut[0]);
        return w;
    }

    static double F(double c) => c * 9 / 5 + 32;

    [Fact]
    public void RawMeatCarriedADay_InWarmAir_SpoilsMoreThanInHardFrost_AsTheCarcasssCurveHasIt()
    {
        var warm = WithFreshCut(20, out var warmPack);
        var frost = WithFreshCut(-25, out var frostPack);
        Sim.Advance(warm, 24 * 60);
        Sim.Advance(frost, 24 * 60);
        double inWarm = Spoiling(warmPack, Resource.RawMeat), inFrost = Spoiling(frostPack, Resource.RawMeat);
        Assert.True(inWarm > inFrost, $"warm {inWarm} against frost {inFrost}");
        // The reference model: a carcass's decay after the day's hours at the air's factor (today's curve); in hard frost
        // the cut freezes through within the hour, and frozen meat holds (#434).
        Assert.Equal(CarcassRot.Level(24 * CarcassRot.Factor(F(20))), inWarm, 6);
        Assert.Equal(CarcassRot.Level(CarcassRot.SteadyHours(F(-25), Assert.Single(Items.PiecesOf(frostPack, Resource.RawMeat)).Kg, 24)), inFrost, 6);
    }

    [Fact]
    public void RawMeatLeftInAHalfMadeProject_SpoilsAsItWouldInAPile_InAPackAndOnATile()
    {
        var w = MakeTests.Noon(out var pack, tempC: 15);
        var camp = Map.Of(w).Camp;
        var reference = Items.PileAt(w, camp);
        var inPack = new MakeProject { Recipe = "stone_club" };
        var onTile = new TileProject { Recipe = "snow_shelter" };
        foreach (var inv in new[] { reference, inPack.Materials, onTile.Materials }) Items.AddPiece(inv, Resource.RawMeat, 0.4);
        (pack.Projects ??= []).Add(inPack);
        w.Projects[camp] = onTile;
        Sim.Advance(w, 12 * 60);
        double pile = Spoiling(reference, Resource.RawMeat);
        Assert.True(pile > 0, $"pile {pile}");
        Assert.Equal(pile, Spoiling(onTile.Materials, Resource.RawMeat), 6);
        Assert.True(Spoiling(inPack.Materials, Resource.RawMeat) > 0);
    }

    [Fact]
    public void CookedMeatSpoilsSlowerThanRaw_UnderTheSameAir_AndDriedMeatNever()
    {
        var w = MakeTests.Noon(out var pack, tempC: 5);
        Items.AddPiece(pack, Resource.RawMeat, 0.3);
        Items.AddPiece(pack, Resource.CookedMeat, 0.3);
        Items.AddPiece(pack, Resource.DriedMeat, 0.3, ItemEffects.SpoilingAt(0.2));
        Sim.Advance(w, 12 * 60);
        double raw = Spoiling(pack, Resource.RawMeat), cooked = Spoiling(pack, Resource.CookedMeat);
        Assert.True(cooked > 0 && cooked < raw, $"cooked {cooked} against raw {raw}");
        Assert.Equal(0.2, Spoiling(pack, Resource.DriedMeat));
    }

    [Fact]
    public void MeatOnADryingRack_SpoilsWhileItDries_AndTheDriedMeatKeepsThatLevel_AndStops()
    {
        var w = MakeTests.Noon(out var pack, tempC: 8);
        var rack = Stations.Build(w, Map.Of(w).Camp);
        Items.AddPiece(pack, Resource.RawMeat, 0.5);
        Sim.Step(w, new PutOn(P, "dry_meat", rack), 1);
        var work = w.Racks[rack].Work;
        double drying = 0;
        for (int hour = 0; hour < 10 * 24 && Items.Have(work.Ready, Resource.DriedMeat) == 0; hour++)
        {
            Sim.Advance(w, 60);
            if (work.Working.Count > 0)
            {
                double now = Effects.Severity(Items.MixedEffects(work.Working[0].Put, work.Working[0].Input), EffectKind.Spoiling);
                Assert.True(now > drying, $"hour {hour}: {now} after {drying}");
                drying = now;
            }
        }
        double dried = Spoiling(work.Ready, Resource.DriedMeat);
        Assert.True(dried >= drying && dried > 0.2, $"dried at {dried}, last seen drying at {drying}");
        Sim.Advance(w, 24 * 60);
        Assert.Equal(dried, Spoiling(work.Ready, Resource.DriedMeat));
    }

    [Fact]
    public void BerriesDryingOnARack_CarryTheirSpoiling_IntoTheDriedBerries()
    {
        var w = MakeTests.Noon(out var pack, tempC: 8);
        var rack = Stations.Build(w, Map.Of(w).Camp);
        Items.AddKg(pack, Resource.Berries, 0.3, ItemEffects.SpoilingAt(0.4));
        Sim.Step(w, new PutOn(P, "dry_berries", rack), 1);
        var work = w.Racks[rack].Work;
        for (int hour = 0; hour < 10 * 24 && Items.Have(work.Ready, Resource.DriedBerries) == 0; hour++) Sim.Advance(w, 60);
        double dried = Items.PiecesOf(work.Ready, Resource.DriedBerries).Min(p => p.Severity(EffectKind.Spoiling));
        Assert.True(dried > 0.4, $"{dried}");
    }

    /// Handed over on a minute things step: the one pass stepped it in the pack, and nothing steps it again on the pile until
    /// the item clock comes round.
    [Fact]
    public void APieceHandedOverMidMinute_IsSteppedExactlyOnce()
    {
        var w = MakeTests.Noon(out var pack, tempC: 20);
        while (w.Minute % ItemEffects.StepMinutes != ItemEffects.StepMinutes - 1) Sim.Advance(w, 1);
        Items.AddPiece(pack, Resource.RawMeat, 0.3);
        var minutes = Sim.Step(w, new PutDown(P, Resource.RawMeat, 0.3), 1).MinutesElapsed;
        Assert.Equal(1, minutes);
        var pile = w.Tiles[Map.Of(w).Camp].Pile!;
        Assert.Equal(0, Items.Have(pack, Resource.RawMeat));
        double Stepped(int times) => Effects.Grown(TestKit.GrowthOf(EffectKind.Spoiling), 0, F(20), 1, times * ItemEffects.StepMinutes);
        Assert.Equal(Stepped(1), Spoiling(pile, Resource.RawMeat), 12);
        Sim.Advance(w, ItemEffects.StepMinutes - 1);
        Assert.Equal(Stepped(1), Spoiling(pile, Resource.RawMeat), 12);
        Sim.Advance(w, 1);
        Assert.Equal(Stepped(2), Spoiling(pile, Resource.RawMeat), 12);
    }

    [Fact]
    public void ACachesContents_AndAPile_Spoil_InTheirTilesAir()
    {
        var w = MakeTests.Noon(out _, tempC: 20);
        var camp = Map.Of(w).Camp;
        var cache = Caches.Place(w, camp, CacheKind.StonePit);
        Items.AddPiece(w.Caches[cache].Contents, Resource.RawMeat, 0.3);
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.3);
        Sim.Advance(w, 60);
        double expected = Effects.Grown(TestKit.GrowthOf(EffectKind.Spoiling), 0, F(20), 1, 60);
        Assert.Equal(expected, Spoiling(w.Caches[cache].Contents, Resource.RawMeat), 9);
        Assert.Equal(expected, Spoiling(w.Tiles[camp].Pile!, Resource.RawMeat), 9);
    }

    /// Through a thaw, meat buried in a snow cache feels the snow's air, never above freezing, and spoils slower than the
    /// same meat on the pile beside it (#433): under about a metre of snow at 8 C (46 F), and under about 35 cm, just
    /// over the cache's depth, at 12 C (54 F), and a 35 cm cache in a 40 F (4.4 C) thaw, where the snow's air sits at exactly freezing (#539).
    [Theory]
    [InlineData(8, 0.15)]
    [InlineData(12, 0.06)]
    [InlineData(4.4, 0.06)]
    public void ThroughAThaw_MeatInASnowCache_SpoilsSlowerThanOnAPile(double tempC, double snowWaterEquivalentM)
    {
        var w = MakeTests.Noon(out _, tempC);
        var camp = Map.Of(w).Camp;
        TestKit.EditGround(w, camp, (g, sub) => new Ground.Column(g, sub).AddSnow(snowWaterEquivalentM));
        var cache = Caches.Place(w, camp, CacheKind.BuriedInSnow);
        Items.AddPiece(w.Caches[cache].Contents, Resource.RawMeat, 0.3);
        Items.AddPiece(Items.PileAt(w, camp), Resource.RawMeat, 0.3);
        Assert.InRange(Exposure.InCache(w, w.Caches[cache], w.Minute).ItemAirF, Content.Tables.UnderSnow.SteadyF, 32);
        Sim.Advance(w, 6 * 60);
        Assert.False(Caches.Uncovered(w, w.Caches[cache]), "the thaw took the snow off the cache");
        double cached = Spoiling(w.Caches[cache].Contents, Resource.RawMeat), piled = Spoiling(w.Tiles[camp].Pile!, Resource.RawMeat);
        Assert.True(cached < piled, $"{cached} in the snow cache, {piled} on the pile");
    }

    /// A snow cache whose snow has thinned below its depth lies open: its meat feels the air, as a pile's does.
    [Fact]
    public void AnUncoveredSnowCache_FeelsTheAir()
    {
        var w = MakeTests.Noon(out _, tempC: 8);
        var camp = Map.Of(w).Camp;
        var cache = Caches.Place(w, camp, CacheKind.BuriedInSnow);
        Assert.True(Caches.Uncovered(w, w.Caches[cache]));
        Assert.Equal(F(8), Exposure.InCache(w, w.Caches[cache], w.Minute).ItemAirF, 9);
    }

    /// Packed: the carrier's air, a fire beside them warming it; no sun, shelter or ground.
    [Fact]
    public void PackedThings_FeelTheSurfaceAir_WarmedByTheFireBesideTheirCarrier()
    {
        var w = MakeTests.Noon(out _, tempC: -10);
        var tile = w.Agent(P).Tile;
        var cold = Exposure.At(w, tile, Cover.Packed(P));
        Assert.Equal(cold.SurfaceAirF, cold.ItemAirF, 9);
        Assert.Equal(0, cold.GroundWettingPctPerMinute);
        MakeTests.Burning(w);
        var byFire = Exposure.At(w, tile, Cover.Packed(P));
        Assert.True(byFire.ItemAirF > cold.ItemAirF + 1, $"{byFire.ItemAirF} by the fire against {cold.ItemAirF}");
        Assert.Equal(byFire.SurfaceAirF + byFire.Warmth.AirHeatF, byFire.ItemAirF, 9);
    }

    [Fact]
    public void FullySpoiledFood_Stays_WithItsWeightAndFoodValue()
    {
        var w = MakeTests.Noon(out var pack, tempC: 30);
        Items.AddPiece(pack, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.99));
        Sim.Advance(w, 24 * 60);
        Assert.Equal(1, Spoiling(pack, Resource.RawMeat));
        Assert.Equal(0.4, Items.Have(pack, Resource.RawMeat));
    }

    /// Cached by a person, taken back out, and eaten: the piece's Spoiling goes with it each way, and the meal reads it.
    [Fact]
    public void APiecesSpoiling_GoesWithIt_IntoACache_BackOut_AndIntoTheMeal()
    {
        var w = MakeTests.Noon(out var pack, tempC: -40); // the coldest band: a minute adds little
        var cache = Caches.Place(w, Map.Of(w).Camp, CacheKind.StonePit);
        Items.AddPiece(pack, Resource.CookedMeat, 0.3, ItemEffects.SpoilingAt(0.6));
        Sim.Step(w, new PutDown(P, Resource.CookedMeat, 0.3, cache), 1);
        Assert.InRange(Spoiling(w.Caches[cache].Contents, Resource.CookedMeat), 0.6, 0.601);
        Sim.Step(w, new PickUp(P, Resource.CookedMeat, 0.3, cache), 1);
        double carried = Spoiling(pack, Resource.CookedMeat);
        Assert.InRange(carried, 0.6, 0.601);
        var eaten = new Inventory();
        Items.Move(pack, eaten, Resource.CookedMeat, 0.3);
        Assert.Equal(Nausea.Chance(Resource.CookedMeat, carried), Nausea.Chance(eaten, Resource.CookedMeat), 12);
    }

    // ---- the item line ----

    [Fact]
    public void ThePackLine_ReadsAPercent_ARangeForMixedPieces_AndNothingWhenFresh()
    {
        var inv = new Inventory();
        Items.AddPiece(inv, Resource.RawMeat, 0.3);
        Items.AddPiece(inv, Resource.RawMeat, 0.4, ItemEffects.SpoilingAt(0.001));
        Assert.Equal("2 cuts of raw meat", Names.Held(inv, Resource.RawMeat));
        var one = new Inventory();
        Items.AddPiece(one, Resource.RawMeat, 0.3, ItemEffects.SpoilingAt(0.4));
        Assert.Equal("1 cut of raw meat, 40% spoiled", Names.Held(one, Resource.RawMeat));
        Items.AddPiece(one, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.05));
        Items.AddPiece(one, Resource.RawMeat, 0.6, ItemEffects.SpoilingAt(0.6));
        Assert.Equal("3 cuts of raw meat, 5–60% spoiled", Names.Held(one, Resource.RawMeat));
        var berries = new Inventory();
        Items.AddKg(berries, Resource.Berries, 0.2, ItemEffects.SpoilingAt(0.25));
        Assert.EndsWith(", 25% spoiled", Names.Held(berries, Resource.Berries));
    }

    // ---- amounts mix by weight ----

    [Fact]
    public void AnAmountAddedToAStack_MixesInByWeight_AndASplitCopies()
    {
        var a = new Inventory();
        Items.AddKg(a, Resource.Honey, 0.3, ItemEffects.SpoilingAt(0.6));
        TestKit.Give(a, Resource.Honey, 0.1);
        Assert.Equal(0.45, Effects.Severity(Items.AmountEffectsOf(a, Resource.Honey), EffectKind.Spoiling), 12);
        var b = new Inventory();
        Items.Move(a, b, Resource.Honey, 0.1);
        Assert.Equal(0.45, Effects.Severity(Items.AmountEffectsOf(b, Resource.Honey), EffectKind.Spoiling), 12);
        Assert.Equal(0.45, Effects.Severity(Items.AmountEffectsOf(a, Resource.Honey), EffectKind.Spoiling), 12);
        Items.MoveAll(a, b, Resource.Honey);
        Assert.Null(a.AmountEffects);
    }

    [Fact]
    public void NauseaReadsAnEatenAmountsSpoiling_AsAPiecesWouldBe()
    {
        var eaten = new Inventory();
        Items.AddKg(eaten, Resource.Berries, 0.1, ItemEffects.SpoilingAt(0.8));
        Assert.Equal(Nausea.Chance(Resource.Berries, 0.8), Nausea.Chance(eaten, Resource.Berries), 12);
        Assert.True(Nausea.Chance(eaten, Resource.Berries) > 0);
    }

    [Fact]
    public void ASavedAndLoadedPack_KeepsEachPiecesSpoiling_AndAnAmounts()
    {
        var w = MakeTests.Noon(out var pack);
        Items.AddPiece(pack, Resource.RawMeat, 0.3, ItemEffects.SpoilingAt(0.1));
        Items.AddPiece(pack, Resource.RawMeat, 0.5, ItemEffects.SpoilingAt(0.65));
        Items.AddKg(pack, Resource.Honey, 0.2, ItemEffects.SpoilingAt(0.3));
        var loaded = Items.Pack(TestWorlds.Load(Save.ToJson(w)), P);
        Assert.Equal(Items.PiecesOf(pack, Resource.RawMeat), Items.PiecesOf(loaded, Resource.RawMeat));
        Assert.Equal(Items.AmountEffectsOf(pack, Resource.Honey), Items.AmountEffectsOf(loaded, Resource.Honey));
    }
}
