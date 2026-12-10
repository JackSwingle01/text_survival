namespace Survival.Tests;

/// The user's decisions on the forage restore's flags: every followed clue pays, walking searches, and the old
/// events' discoveries roll what is there.
public class ForageFollowupTests
{
    static readonly AgentId P = AgentId.Player;
    static readonly WeatherSample Mild = new(0, WeatherCondition.Cloudy, 5, 0.1, 0, 0.8, WindDirection.North);
    static readonly ForagePool Forage = new("forage", 1.0, Pools.MixedForest);

    static World WithPools(params PoolDef[] pools)
    {
        var w = TestWorlds.New(17);
        w.FixedWeather = Mild;
        w.PoolCache = new() { [Map.Of(w).Camp] = pools };
        return w;
    }

    static TileId Camp(World w) => Map.Of(w).Camp;
    static int ClueIndex(Func<ClueDef, bool> which) => Clues.Table.Clues.Select((c, i) => (c, i)).First(x => which(x.c)).i;

    [Fact]
    public void EveryFollowedClue_Pays_NotOnlyTheFirst()
    {
        int deadfall = ClueIndex(c => c.Text == "Fresh deadfall from the wind");
        int torn = ClueIndex(c => c.Text == "Branches torn down by recent wind");
        double one = Clues.YieldFactor([deadfall], ForageFocus.Fuel, Resource.Stick);
        double both = Clues.YieldFactor([deadfall, torn], ForageFocus.Fuel, Resource.Stick);
        Assert.True(one > 1);
        Assert.True(both > one, $"two clues naming kindling pay {both}, one {one}");
        Assert.True(Clues.YieldFactor([torn, deadfall], ForageFocus.Fuel, Resource.Stick) > Clues.YieldFactor([torn], ForageFocus.Fuel, Resource.Stick));
    }

    [Fact]
    public void TheForageWords_NeverSayPickedOver_ThePlaceGoesBarren()
    {
        var lines = Clues.Table.Clues.Select(c => c.Text).Append(Clues.Table.Failure).ToList();
        Assert.DoesNotContain(lines, l => l.Contains("picked", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(Clues.Table.Clues, c => c.When == ClueWhen.NearlyDepleted && c.Text.Contains("barren"));
    }

    // ---- walking searches ----

    [Fact]
    public void KeepWalking_SearchesTheGround_AtTheWalkingRate()
    {
        var w = WithPools(Forage);
        var r = Sim.Step(w, new WalkAbout(P), Work.WalkAboutMinutes);
        double searched = Memory.Of(w.Agent(P)).Places[Camp(w)].SearchedHours;
        Assert.True(searched > 0);
        Assert.True(searched <= r.MinutesElapsed * Body.Perception(w.Agent(P).Body) / 60.0 * Traversal.TravelSearchPct + 1e-9);
    }

    [Fact]
    public void ACrossing_SearchesTheTileLeftAndTheTileEntered_HalfEach()
    {
        var w = TestWorlds.New(17);
        w.FixedWeather = Mild;
        var from = w.Agent(P).Tile;
        var go = Verbs.At(w, P).Walk.First(v => v.Allowed);
        var r = Sim.Step(w, go.Activity, go.Minutes);
        var to = w.Agent(P).Tile;
        Assert.NotEqual(from, to);
        var places = Memory.Of(w.Agent(P)).Places;
        double left = places[from].SearchedHours, entered = places[to].SearchedHours;
        Assert.True(left > 0 && entered > 0, $"left {left}, entered {entered}");
        Assert.Equal(left, entered, 6);
        Assert.True(left + entered <= r.MinutesElapsed * Body.Perception(w.Agent(P).Body) / 60.0 * Traversal.TravelSearchPct + 1e-9);
    }

    // ---- the old events' discoveries roll what is there ----

    static List<PoolDef> Rolled(string find, int count) =>
        [.. Enumerable.Range(0, count).Select(i => Pools.Make(Content.Tables.Discoveries.Finds[find], Rng.ForSystem(i, $"find {find}"), 1))];

    static IReadOnlyList<string> FoundOf(PoolDef p) => p switch { StockPool s => s.Found!, PileFind f => f.Found!, _ => throw new InvalidOperationException(p.Name) };

    [Theory]
    [InlineData("OldCampsite"), InlineData("KillSite"), InlineData("HiddenCache"), InlineData("BoneScatter"), InlineData("SquirrelCache"),
     InlineData("FireOrigin"), InlineData("BearCache")]
    public void AnOldEventsDiscovery_RollsWhatIsThere_SoTwoAreNotAlike(string find)
    {
        var opening = Content.Tables.Discoveries.Finds[find].Found!.Single();
        var rolled = Rolled(find, 200);
        Assert.All(rolled, p => Assert.All(FoundOf(p), line => Assert.StartsWith(opening, line)));
        Assert.True(rolled.Select(p => FoundOf(p).Single()).Distinct().Count() > 1, $"every {find} reads the same");
    }

    [Fact]
    public void AnOldCampsite_CanHoldNothing_OrALeftBehindTool()
    {
        var camps = Rolled("OldCampsite", 200).Cast<StockPool>().ToList();
        Assert.Contains(camps, c => c.Items.Count == 0 && c.Gear == null);
        Assert.Contains(camps, c => c.Gear is { Count: > 0 });
    }

    [Theory]
    [InlineData("KillSite"), InlineData("BearCache")]
    public void AKillSiteOrABearsCache_IsMeatToSalvage_AsTheOldEventGaveIt(string find)
    {
        Assert.All(Rolled(find, 50), p =>
        {
            var s = Assert.IsType<StockPool>(p);
            Assert.Equal(StockKind.Salvage, s.Kind);
            Assert.Contains(s.Items, i => i.Resource == Resource.RawMeat);
        });
    }
}
