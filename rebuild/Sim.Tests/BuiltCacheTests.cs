namespace Survival.Tests;

/// The built caches (#126): a hung cache (tree-hung) and a pit under stones, made through Make, each keeping out every animal
/// but those its abilities let in, the pit dug slower in frozen ground and the hung cache keeping all its scent.
public class BuiltCacheTests
{
    static readonly AgentId P = AgentId.Player;

    static TileId T(int x) => new(x, 2);

    /// A July noon, mild and calm: the ground thawed after its first hours.
    static readonly WeatherSample Mild = new(0, WeatherCondition.Clear, 15, 0.1, 0, 0.2, WindDirection.Calm);

    /// A frosty calm day.
    static readonly WeatherSample Frosty = new(0, WeatherCondition.Clear, -5, 0, 0, 0.2, WindDirection.Calm);

    static void Wooded(World w, TileId tile) => w.PoolCache![tile] = [new TreePool("trees", Resource.BirchFirewood, 100)];

    /// The strip at noon, the player at T(20) with an empty pack and these resources.
    static World Builder(WeatherSample sky, out Inventory pack, params (Resource R, int N)[] given)
    {
        var w = PlannerTests.Strip(sky);
        w.Minute = 3 * 60; // noon
        w.Agents[P] = new Agent { Id = P, Tile = T(20) };
        pack = Items.Pack(w, P);
        TestKit.ClearResources(pack);
        foreach (var (r, n) in given) TestKit.GivePieces(pack, r, n);
        return w;
    }

    static CacheId Built(World w, CacheKind kind) => Assert.Single(Caches.At(w, T(20)), c => w.Caches[c].Kind == kind);

    /// Built by the player through Make on a wooded, thawed tile.
    static (World, CacheId) Build(CacheKind kind)
    {
        World w;
        if (kind == CacheKind.TreeHung)
        {
            w = Builder(Mild, out _, (Resource.Rope, 2));
            Wooded(w, T(20));
            Assert.Equal(Shelters.BuiltReason, Sim.Step(w, new Make(P, "hung_cache"), 60).Stop);
        }
        else
        {
            w = Builder(Mild, out var pack, (Resource.Stone, 10));
            pack.Gear.Add(Items.Make("bone_shovel"));
            TestKit.EditGround(w, T(20), (g, _) => g.Layers[0].FrozenFractionPct = 0);
            Assert.Equal(Shelters.BuiltReason, Sim.Step(w, new Make(P, "stone_pit"), 600).Stop);
        }
        return (w, Built(w, kind));
    }

    /// Each animal hungry on the cache's tile, the same meat in a pile beside it: one kept out eats the pile and leaves the cache
    /// whole; one let in eats from the cache.
    [Theory]
    [InlineData(CacheKind.TreeHung, Species.Wolf, false)]
    [InlineData(CacheKind.TreeHung, Species.Hyena, false)]
    [InlineData(CacheKind.TreeHung, Species.Fox, false)]
    [InlineData(CacheKind.TreeHung, Species.Bear, false)]
    [InlineData(CacheKind.TreeHung, Species.CaveBear, false)]
    [InlineData(CacheKind.TreeHung, Species.Raven, true)]
    [InlineData(CacheKind.StonePit, Species.Wolf, false)]
    [InlineData(CacheKind.StonePit, Species.Hyena, false)]
    [InlineData(CacheKind.StonePit, Species.Fox, false)]
    [InlineData(CacheKind.StonePit, Species.Raven, false)]
    [InlineData(CacheKind.StonePit, Species.SaberTooth, false)]
    [InlineData(CacheKind.StonePit, Species.Bear, true)]
    [InlineData(CacheKind.StonePit, Species.CaveBear, true)]
    public void ABuiltCache_LetsInOnlyWhatItsAbilitiesAllow(CacheKind kind, Species species, bool getsIn)
    {
        var (w, id) = Build(kind);
        w.Agents.Remove(P);
        TestKit.GivePieces(w.Caches[id].Contents, Resource.RawMeat, 3);
        double meat = Items.Have(w.Caches[id].Contents, Resource.RawMeat);
        var animal = PlannerTests.Animal(w, species, T(20));
        TestKit.SetHunger(animal, 0.9);
        Assert.Equal(getsIn, !Conditions.Blocked(w, animal.Id, new LocationFeature(LocationFeatureKind.Cache, T(20), id.Value)));
        if (getsIn)
        {
            Sim.Advance(w, 120);
            Assert.True(Items.Have(w.Caches[id].Contents, Resource.RawMeat) < meat, $"{species} did not eat from the {kind}");
            return;
        }
        var pile = Items.PileAt(w, T(20), new Cause(P, "put down by the player"));
        TestKit.GivePieces(pile, Resource.RawMeat, 3);
        double piled = Items.Have(pile, Resource.RawMeat);
        Sim.Advance(w, 60);
        Assert.True((w.Tiles.GetValueOrDefault(T(20))?.Pile is { } left ? Items.Have(left, Resource.RawMeat) : 0) < piled, $"{species} did not feed");
        Assert.Equal(meat, Items.Have(w.Caches[id].Contents, Resource.RawMeat));
        Assert.False(w.Caches[id].TornOpen);
    }

    [Fact]
    public void AHungCache_TakesTwoRopeAndTwentyMinutes_AndHoldsLittle()
    {
        var w = Builder(Mild, out var pack, (Resource.Rope, 1));
        Wooded(w, T(20));
        Assert.StartsWith("you need 2 ", Sim.Step(w, new Make(P, "hung_cache"), 60).InterruptedReason);
        TestKit.GivePieces(pack, Resource.Rope, 1);
        var r = Sim.Step(w, new Make(P, "hung_cache"), 60);
        Assert.Equal((Shelters.BuiltReason, 20), (r.Stop, r.MinutesElapsed));
        Assert.Equal(0, Items.Count(pack, Resource.Rope));
        var c = w.Caches[Built(w, CacheKind.TreeHung)];
        Assert.Equal(new Cause(P, "built by the player"), c.Cause);
        Assert.True(Caches.Row(CacheKind.TreeHung).CapacityKg < Caches.Row(CacheKind.StonePit).CapacityKg);
        TestKit.GivePieces(pack, Resource.Rope, 2);
        Assert.Equal("there is already a hung cache here", Sim.Step(w, new Make(P, "hung_cache"), 60).InterruptedReason);
    }

    [Fact]
    public void AHungCache_CannotBeMadeWithoutTrees_AndTheRefusalNamesThem()
    {
        var w = Builder(Mild, out _, (Resource.Rope, 2));
        var refused = Verbs.At(w, P).Make.Single(v => v.Activity is Make { Recipe: "hung_cache" }).Refused;
        Assert.Equal(new Refusal("there are no trees here", new MissingState(Lack.Trees)), refused);
        Assert.Equal("there are no trees here", Sim.Step(w, new Make(P, "hung_cache"), 60).InterruptedReason);
        Assert.Empty(w.Caches);
    }

    /// Three hours' digging in thawed ground (WorkPerMinute 1), three times that in ground frozen through (frozenGroundFactor 3).
    [Fact]
    public void DiggingAPit_TakesLongerInFrozenGround()
    {
        var thawed = Builder(Mild, out var thawedPack, (Resource.Stone, 10));
        thawedPack.Gear.Add(Items.Make("bone_shovel"));
        TestKit.EditGround(thawed, T(20), (g, _) => g.Layers[0].FrozenFractionPct = 0);
        var frozen = Builder(Frosty, out var frozenPack, (Resource.Stone, 10));
        frozenPack.Gear.Add(Items.Make("bone_shovel"));
        TestKit.EditGround(frozen, T(20), (g, _) => g.Layers[0].FrozenFractionPct = 1);
        var pit = Recipes.Get("stone_pit");
        double fast = Making.WorkPerMinute(thawed, thawed.Agent(P), thawedPack, pit);
        double slow = Making.WorkPerMinute(frozen, frozen.Agent(P), frozenPack, pit);
        Assert.Equal(3, fast / slow, 2);
        var dug = Sim.Step(thawed, new Make(P, "stone_pit"), 240);
        Assert.Equal(Shelters.BuiltReason, dug.Stop);
        var digging = Sim.Step(frozen, new Make(P, "stone_pit"), 240);
        Assert.NotEqual(Shelters.BuiltReason, digging.Stop);
        Assert.Empty(frozen.Caches);
    }

    /// The same 3 kg of raw meat hung and in a pit, each six tiles from a wolf in calm air: the hung cache keeps all its scent
    /// (scentPct 1) and the wolf smells it; the pit damps it to a tenth (scentPct 0.1), and it does not.
    [Fact]
    public void AWolf_SmellsAHungCacheOfMeat_FromFurtherThanAPit()
    {
        var w = PlannerTests.Strip(Frosty);
        var hung = Caches.Place(w, T(14), CacheKind.TreeHung);
        var pit = Caches.Place(w, T(26), CacheKind.StonePit);
        TestKit.GivePieces(w.Caches[hung].Contents, Resource.RawMeat, 3);
        TestKit.GivePieces(w.Caches[pit].Contents, Resource.RawMeat, 3);
        Assert.Equal(Scent.OfFoodIn(w.Caches[hung].Contents), Scent.OfFoodIn(w.Caches[pit].Contents), 9);
        var wolf = PlannerTests.Animal(w, Species.Wolf, T(20));
        var senses = Senses.Now(w, wolf);
        Assert.True(Scent.OfCache(w.Caches[hung]) > Scent.OfCache(w.Caches[pit]));
        Assert.True(senses.Smells(T(14), Scent.OfCache(w.Caches[hung])), "the wolf does not smell the hung cache");
        Assert.False(senses.Smells(T(26), Scent.OfCache(w.Caches[pit])), "the wolf smells the pit");
    }
}
