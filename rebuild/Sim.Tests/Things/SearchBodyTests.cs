using Survival;
using Xunit;
using Survival.Tests;

/// A dead person's body is searched for what they carried, and never eaten or butchered by a person.
public class SearchBodyTests
{
    static readonly AgentId P = AgentId.Player;

    /// A person dead on the player's tile, carrying a spear and wearing a hide chest.
    static (World W, AgentId Dead) DeadHere()
    {
        var w = KillChainTests.Bare();
        var camp = w.Agent(P).Tile;
        var dead = Npc.Spawn(w, camp);
        var body = w.Agent(dead).Body;
        Items.PackOf(w.Agent(dead))!.Gear.Add(Items.Make("wooden_spear"));
        body.Worn.Add(Items.Make("bear_hide_chest"));
        TestKit.BleedTo(body, by: new Cause(null, "the cold"));
        Body.MarkDead(body, w.Minute, new Cause(null, "the cold"));
        return (w, dead);
    }

    static LocationFeatureVerbs BodyHere(World w, AgentId who, AgentId dead) =>
        Verbs.At(w, who).LocationFeatures.Single(f => f.LocationFeature == LocationFeatures.OfAgent(w, dead));

    [Fact]
    public void A_FreshBody_OffersSearch_AndSearchingLaysItsKitOnAPile_TheBodyStaying()
    {
        var (w, dead) = DeadHere();
        var tile = w.Agent(dead).Tile;
        var search = Assert.Single(BodyHere(w, P, dead).Menu, v => v.Label == "Search the body");
        Assert.True(search.Allowed, search.Refused?.Reason);
        Assert.Equal(Work.SearchBodyMinutes, search.Minutes);
        var stage = Remains.StageOf(w, w.Agent(dead));

        Sim.Step(w, search.Activity, search.Minutes);

        var pile = w.Tiles[tile].Pile!;
        Assert.Contains(pile.Gear, g => g.Kind == "wooden_spear");
        Assert.Contains(pile.Gear, g => g.Kind == "bear_hide_chest");
        Assert.Empty(w.Agent(dead).Body.Worn);
        Assert.True(Items.IsEmpty(Items.PackOf(w.Agent(dead))!));
        Assert.True(Remains.LiesAsBody(w.Agent(dead)), "the body stays");
        Assert.Equal(stage, Remains.StageOf(w, w.Agent(dead)));
        Assert.Equal("there is nothing on it", BodyHere(w, P, dead).Menu.Single(v => v.Label == "Search the body").Refused?.Reason);
    }

    [Fact]
    public void A_Search_CutShort_TakesNothing()
    {
        var (w, dead) = DeadHere();
        Sim.Step(w, new SearchBody(P, dead), Work.SearchBodyMinutes - 1);
        Assert.Null(w.Tiles.GetValueOrDefault(w.Agent(dead).Tile)?.Pile);
        Assert.NotEmpty(w.Agent(dead).Body.Worn);
    }

    [Fact]
    public void A_Skeleton_IsSearched_TooAndBonesAreNot()
    {
        var (w, dead) = DeadHere();
        w.Agent(dead).Body.EffectiveHoursDead = Remains.SkeletalHours(w.Agent(dead).Body.WeightKg) + 1;
        Assert.Equal(RemainsStage.Skeletal, Remains.StageOf(w, w.Agent(dead)));
        Assert.Null(Sim.Refusal(w, new SearchBody(P, dead)));
        w.Agent(dead).Body.EffectiveHoursDead += Remains.ScatterHours;
        Assert.Equal(RemainsStage.Bones, Remains.StageOf(w, w.Agent(dead)));
        Assert.NotNull(Sim.Refusal(w, new SearchBody(P, dead)));
    }

    /// The same person with nothing on them but a half-made club.
    static (World W, AgentId Dead) DeadWithOnlyAProject()
    {
        var (w, dead) = DeadHere();
        w.Agent(dead).Body.Worn.Clear();
        var pack = Items.PackOf(w.Agent(dead))!;
        Items.TakeEverything(pack);
        var club = new MakeProject { Recipe = "stone_club", MinutesDone = 5 };
        Items.AddPiece(club.Materials, Resource.Stone, 0.5);
        pack.Projects = [club];
        return (w, dead);
    }

    [Fact]
    public void AScatteredSkeleton_LeavesUnfinishedWork_WhenThatIsAllItCarried()
    {
        var (w, dead) = DeadWithOnlyAProject();
        var tile = w.Agent(dead).Tile;
        w.Agent(dead).Body.EffectiveHoursDead = Remains.SkeletalHours(w.Agent(dead).Body.WeightKg) + Remains.ScatterHours;
        Sim.Advance(w, 60);
        Assert.False(w.Agents.ContainsKey(dead), "scattered to bones");
        var club = Assert.Single(w.Tiles[tile].Pile?.Projects ?? []);
        Assert.Equal(("stone_club", 5.0), (club.Recipe, club.MinutesDone));
        Assert.Contains(LocationFeatures.At(w, tile), f => f.Kind == LocationFeatureKind.Pile);
    }

    [Fact]
    public void ABody_IsSearched_ForUnfinishedWork_WhenThatIsAllItCarries()
    {
        var (w, dead) = DeadWithOnlyAProject();
        var search = new SearchBody(P, dead);
        Assert.Null(Sim.Refusal(w, search)?.Reason);
        Sim.Step(w, search, Work.SearchBodyMinutes);
        Assert.Equal("stone_club", Assert.Single(w.Tiles[w.Agent(dead).Tile].Pile?.Projects ?? []).Recipe);
        Assert.Equal(Remains.NothingOnIt, Sim.Refusal(w, search)?.Reason);
    }

    [Fact]
    public void An_Npc_IsOffered_TheSearch_AndRunsIt()
    {
        var (w, dead) = DeadHere();
        var npc = Npc.Spawn(w, w.Agent(dead).Tile);
        var search = Assert.Single(BodyHere(w, npc, dead).Menu, v => v.Activity is SearchBody);
        Assert.True(search.Allowed, search.Refused?.Reason);
        Sim.Step(w, search.Activity, search.Minutes);
        Assert.Contains(w.Tiles[w.Agent(dead).Tile].Pile!.Gear, g => g.Kind == "bear_hide_chest");
    }

    [Fact]
    public void A_Body_ElsewhereOrNoBody_IsNotSearched()
    {
        var (w, dead) = DeadHere();
        var living = Npc.Spawn(w, w.Agent(P).Tile);
        Assert.NotNull(Sim.Refusal(w, new SearchBody(P, living)));
        w.Agent(dead).Tile = Map.Step(w.Agent(dead).Tile, Direction.East);
        Assert.Equal(Conditions.OutOfReach, Sim.Refusal(w, new SearchBody(P, dead))?.Reason);
    }

    [Fact]
    public void The_PlayersBody_IsLeftWhole()
    {
        var w = KillChainTests.Bare();
        var npc = Npc.Spawn(w, w.Agent(P).Tile);
        w.Agent(P).Body.Worn.Add(Items.Make("bear_hide_chest"));
        TestKit.BleedTo(w.Agent(P).Body, by: new Cause(null, "the cold"));
        Body.MarkDead(w.Agent(P).Body, w.Minute, new Cause(null, "the cold"));
        Assert.DoesNotContain(BodyHere(w, npc, P).Menu, v => v.Activity is SearchBody);
        Assert.Equal("no body to search", Sim.Refusal(w, new SearchBody(npc, P))?.Reason);
    }

    [Fact]
    public void A_Person_IsOfferedNoEat_OnABody_AndEatingOneIsRefused()
    {
        var (w, dead) = DeadHere();
        Assert.DoesNotContain(BodyHere(w, P, dead).Menu, v => v.Activity is Eat or Butcher);
        var eat = new Eat(P, Resource.RawMeat, 1, From: LocationFeatures.OfAgent(w, dead));
        Assert.Equal(Remains.NoOneEatsAPerson, Sim.Refusal(w, eat));
        var npc = Npc.Spawn(w, w.Agent(dead).Tile);
        Assert.Equal(Remains.NoOneEatsAPerson, Sim.Refusal(w, eat with { Who = npc }));
    }

    [Fact]
    public void A_Person_IsOfferedNoButcheringOrEating_OfAPersonsBones()
    {
        var w = KillChainTests.Bare();
        var camp = w.Agent(P).Tile;
        Items.Pack(w, P).Gear.Add(Items.Make("flint_knife"));
        var bones = Carcasses.Bones(w, camp, Remains.Human, 70, 3, w.Minute, new Cause(null, "the cold"), Remains.ScatterHours);
        var feature = new LocationFeature(LocationFeatureKind.Carcass, camp, bones.Id);
        Assert.DoesNotContain(Verbs.At(w, P).LocationFeatures.Single(f => f.LocationFeature == feature).Menu, v => v.Activity is Eat or Butcher);
        Assert.Equal(Remains.NoOneButchersAPerson, Sim.Refusal(w, new Butcher(P, bones.Id)));
        var bison = Carcasses.Bones(w, camp, "Bison", 800, 60, w.Minute, new Cause(null, "a wolf pack"), Remains.ScatterHours);
        Assert.Null(Sim.Refusal(w, new Butcher(P, bison.Id)));
    }

    [Fact]
    public void A_Raven_StillFeedsOnABody()
    {
        var (w, dead) = DeadHere();
        w.Agent(dead).Tile = Map.Step(w.Agent(dead).Tile, Direction.East); // away from the living, which keep a raven off
        var raven = Animals.Spawn(w, Species.Raven, w.Agent(dead).Tile, 1);
        TestKit.SetHunger(w.Agent(raven), 1);
        var eat = Assert.Single(BodyHere(w, raven, dead).Menu, v => v.Activity is Eat);
        Assert.True(eat.Allowed, eat.Refused?.Reason);
        Assert.DoesNotContain(BodyHere(w, raven, dead).Menu, v => v.Activity is SearchBody);
        Sim.Step(w, eat.Activity, 5);
        Assert.True(w.Agent(dead).Body.PickedKg > 0, "the raven ate nothing");
    }
}
