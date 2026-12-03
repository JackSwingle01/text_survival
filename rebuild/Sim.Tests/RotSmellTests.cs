namespace Survival.Tests;

/// Rot smells (#431; spec 2026-11-30-item-effects.md, "Scent"): a thing's scent is given off x(1 + k x Spoiling), so a
/// rotting pile or carcass is smelled further; animals eating spoiled meat never get Nauseous.
public class RotSmellTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Calm = new(0, WeatherCondition.Clear, -5, 0, 0, 0.2, WindDirection.Calm);

    static TileId T(int x) => new(x, 2);

    static Agent HungryWolf(World w, TileId at)
    {
        var wolf = PlannerTests.Animal(w, Species.Wolf, at);
        TestKit.SetHunger(wolf, 0.7);
        return wolf;
    }

    static void PileOfMeat(World w, TileId at, double spoiling)
    {
        var pile = Items.PileAt(w, at, new Cause(P, "put down by the player"));
        for (int i = 0; i < 3; i++) Items.AddPiece(pile, Resource.RawMeat, 1, ItemEffects.SpoilingAt(spoiling));
    }

    /// Calm air, twelve tiles: a wolf (2.5) smells 3 kg of fresh raw meat 6 x 0.6 x 2.5 = 9 tiles off, and of fully
    /// spoiled meat, giving off four times as much, twice that.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void AWolf_SmellsSpoiledMeat_FromFurtherThanFresh(double spoiling, bool smelled)
    {
        var w = PlannerTests.Strip(Calm);
        PileOfMeat(w, T(8), spoiling);
        var wolf = HungryWolf(w, T(20));
        Assert.Equal(smelled, Senses.Now(w, wolf).Smells(T(8), Scent.OfFoodIn(w.Tiles[T(8)].Pile!)));
        Fauna.Decide(w, wolf);
        Assert.Equal(smelled, (Fauna.MindOf(wolf).Sightings ?? []).Any(s => s.Kind == SensedKind.Pile && s.Tile == T(8)));
    }

    [Fact]
    public void FullyRotten_GivesOffFourTimesAsMuch_SmelledTwiceAsFar()
    {
        var fresh = new Inventory();
        var rotten = new Inventory();
        Items.AddPiece(fresh, Resource.RawMeat, 1);
        Items.AddPiece(rotten, Resource.RawMeat, 1, ItemEffects.SpoilingAt(1));
        Assert.Equal(2 * Scent.OfFoodIn(fresh), Scent.OfFoodIn(rotten), 9);
    }

    /// Above freezing (5 °C), a caribou's blood scent has fallen to its floor by a day, and its rot climbs on after.
    [Fact]
    public void ACarcass_IsSmelledFromFurther_AtThreeDaysThanAtOne_InWarmAir()
    {
        var w = KillChainTests.Bare(5);
        var c = KillChainTests.Caribou(w, Map.Of(w).Camp);
        double atDeath = Carcasses.Scent(w, c);
        Sim.Advance(w, 24 * 60);
        double oneDay = Carcasses.Scent(w, c);
        Sim.Advance(w, 48 * 60);
        double threeDays = Carcasses.Scent(w, c);
        Assert.True(oneDay < atDeath, $"the blood has not faded: {atDeath} then {oneDay}");
        Assert.True(threeDays > oneDay, $"the rot does not climb: {oneDay} then {threeDays}");
        Assert.True(Scent.ReachTiles(threeDays, 2.5, 1) > Scent.ReachTiles(oneDay, 2.5, 1));
    }

    [Fact]
    public void AWolf_EatingSpoiledMeat_IsNeverNauseous()
    {
        var w = PlannerTests.Strip(Calm);
        PileOfMeat(w, T(20), 1);
        var wolf = HungryWolf(w, T(20));
        double meat = Items.Have(w.Tiles[T(20)].Pile!, Resource.RawMeat);
        Sim.Advance(w, 60);
        Assert.True((w.Tiles[T(20)].Pile is { } pile ? Items.Have(pile, Resource.RawMeat) : 0) < meat, "the wolf did not eat");
        Assert.All(wolf.Members, b => Assert.False(Effects.Has(b, EffectKind.Nauseous)));
    }
}
