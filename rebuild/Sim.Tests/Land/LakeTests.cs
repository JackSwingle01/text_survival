namespace Survival.Tests;

/// A shallow Water tile holds a lake you stand beside: drawn from, drunk from and washed in like a named site's water,
/// never waded, and named Lake or Frozen lake.
public class LakeTests
{
    static readonly AgentId P = AgentId.Player;

    /// A lake tile with a forest tile beside it, on seed 17, neither a site's nor by a river.
    static (World W, TileId Lake, TileId Forest) LakeBesideForest()
    {
        var w = TestWorlds.Bare(17);
        var m = Map.Of(w);
        bool Plain(TileId t) => m.SiteAt(t) == null && m.CaveAt(t) == Cave.None && !m.BesideRiver(t) && t != m.Camp;
        foreach (var lake in Enumerable.Range(0, m.Width).SelectMany(x => Enumerable.Range(0, m.Height).Select(y => new TileId(x, y))))
            if (m.TerrainAt(lake) == Terrain.Water && Plain(lake))
                foreach (var n in MapGen.Neighbors(lake))
                    if (m.InBounds(n) && m.TerrainAt(n) == Terrain.Forest && Plain(n) && Map.Blocked(m, n, lake) == null) return (w, lake, n);
        throw new InvalidOperationException("seed 17 has no lake beside a forest");
    }

    static Verb? DrawWater(World w) => Verbs.At(w, P).All.SingleOrDefault(v => v.Label == "Draw water");

    [Fact]
    public void AnOpenLake_OffersDrawWater_AndFillsAnEmptySkin_AFrozenOneOffersNone()
    {
        var (w, lake, _) = LakeBesideForest();
        var me = w.Agent(P);
        me.Tile = lake;
        me.Crossing = null;
        var pack = Items.PackOf(me)!;
        Items.Take(pack, Resource.Water, Items.Have(pack, Resource.Water));
        Assert.Equal(0, Items.Have(pack, Resource.Water));
        Assert.True(Items.WaterCapacityL(pack) > 0, "the player starts with a waterskin");
        Assert.False(Map.IsFrozen(Map.Of(w), lake, w.Minute));

        var draw = DrawWater(w);
        Assert.NotNull(draw);
        Assert.True(draw.Allowed, draw.Refused?.Reason);
        Assert.Equal("your waterskin is full", Sim.Step(w, draw.Activity, 60).Reason);
        Assert.Equal(Items.WaterCapacityL(pack), Items.Have(pack, Resource.Water), 9);

        Items.Take(pack, Resource.Water, Items.Have(pack, Resource.Water));
        w.Minute = TestKit.JanuaryMinute;
        Assert.True(Map.IsFrozen(Map.Of(w), lake, w.Minute));
        Assert.Null(DrawWater(w));
        Assert.NotNull(Sim.Refusal(w, draw.Activity));
    }

    [Fact]
    public void StandingOnAnOpenLake_WetsNoMoreThanTheForestBesideIt()
    {
        var (w, lake, forest) = LakeBesideForest();
        w.FixedWeather = new WeatherSample(0, WeatherCondition.Clear, 18, 0.1, 0, 0.1, WindDirection.North);
        Assert.False(Map.IsFrozen(Map.Of(w), lake, w.Minute));
        double WetAfterTenMinutesOn(TileId tile)
        {
            var me = w.Agent(P);
            me.Tile = tile;
            me.Crossing = null;
            Effects.Set(me.Body, EffectKind.Wet, 0);
            Sim.Step(w, new Wait(P), 10);
            return Effects.Severity(me.Body, EffectKind.Wet);
        }
        double onForest = WetAfterTenMinutesOn(forest);
        double onLake = WetAfterTenMinutesOn(lake);
        Assert.True(onLake <= onForest + 1e-9, $"{onLake:F3} wet on the lake, {onForest:F3} on the forest");
    }

    [Fact]
    public void ATileBesideAnOpenLake_DrinksFromIt()
    {
        var (w, _, forest) = LakeBesideForest();
        var me = w.Agent(P);
        me.Tile = forest;
        me.Crossing = null;
        Items.Take(Items.PackOf(me)!, Resource.Water, Items.Have(Items.PackOf(me)!, Resource.Water));
        me.Body.HydrationMl = 1000;
        Assert.True(Work.HasOpenWater(w, forest));
        Assert.Equal(Work.Drank, Sim.Step(w, new Drink(P), 5).Stop);
        Assert.True(me.Body.HydrationMl > 1000);
    }

    [Fact]
    public void ALakeTile_IsNamedLake_OrFrozenLake()
    {
        var (w, lake, _) = LakeBesideForest();
        var m = Map.Of(w);
        Assert.Equal("Lake", Map.Describe(m, lake, w.Minute));
        Assert.Equal("Frozen lake", Map.Describe(m, lake, TestKit.JanuaryMinute));
        Assert.Equal("the lake", Narration.Place(w, lake));
    }
}
