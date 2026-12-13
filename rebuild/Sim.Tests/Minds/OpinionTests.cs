using Survival;
using Xunit;
using Xunit.Abstractions;

/// Opinion, -1 to 1, held by every agent of any other (decision 2026-12-06-opinion-replaces-familiarity): who counts as
/// company, what time together and an attack do to it, and what a newborn inherits. Looks are run directly on the strip.
public class OpinionTests(ITestOutputHelper output)
{
    static TileId T(int x, int y = 2) => new(x, y);
    const int LooksADay = 1440 / Opinion.LookEveryMinutes;

    static void Looks(World w, int looks)
    {
        for (int i = 0; i < looks; i++)
        {
            w.Minute += Opinion.LookEveryMinutes;
            Opinion.Look(w);
        }
    }

    [Fact]
    public void ACaribou_TakesAStrangeCaribouForCompany_AWolfDoesNotTakeAStrangeWolf()
    {
        var w = PlannerTests.Strip();
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        var strangeCaribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, T(20)));
        var strangeWolf = w.Agent(Agents.Spawn(w, Species.Wolf, T(20)));

        Assert.True(Company.IsKin(caribou, strangeCaribou));
        Assert.True(Company.IsKin(strangeCaribou, caribou));
        Assert.False(Company.IsKin(wolf, strangeWolf));
        Assert.False(Company.IsKin(strangeWolf, wolf));
    }

    /// A bison and a caribou are strangers (0) to each other; a few days on one tile make them company. A grudge stays put.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TimeTogether_MakesCompany_AcrossSpecies_ButChangesNoNegativeOpinion(bool grudge)
    {
        var w = PlannerTests.Strip();
        var bison = w.Agent(Agents.Spawn(w, Species.Bison, T(10)));
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        Assert.False(Company.IsKin(bison, caribou));
        if (grudge) Opinion.Set(bison, caribou, -0.2);

        Looks(w, 3 * LooksADay);

        output.WriteLine($"bison of caribou {Opinion.Of(bison, caribou):F3}, caribou of bison {Opinion.Of(caribou, bison):F3}");
        Assert.True(Company.IsKin(caribou, bison));
        if (grudge)
        {
            Assert.Equal(-0.2, Opinion.Of(bison, caribou), 9);
            Assert.False(Company.IsKin(bison, caribou));
        }
        else Assert.True(Company.IsKin(bison, caribou));
    }

    [Fact]
    public void AnAttack_LeavesBothSidesNegative_AndThirtyDaysApartHalvesIt()
    {
        var w = PlannerTests.Strip();
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        Opinion.Set(caribou, wolf, 0.3);

        Opinion.Attacked(w, [wolf.Id], [caribou.Id]);
        double wolfOf = Opinion.Of(wolf, caribou), caribouOf = Opinion.Of(caribou, wolf);
        Assert.Equal(-OpinionWriters.Attacked.Drop, wolfOf, 9);
        Assert.Equal(-OpinionWriters.Attacked.Drop, caribouOf, 9);

        caribou.Tile = T(40);
        Looks(w, 30 * LooksADay);

        output.WriteLine($"after 30 days apart: wolf of caribou {Opinion.Of(wolf, caribou):F3}, caribou of wolf {Opinion.Of(caribou, wolf):F3}");
        Assert.InRange(Opinion.Of(wolf, caribou) / wolfOf, 0.45, 0.55);
        Assert.InRange(Opinion.Of(caribou, wolf) / caribouOf, 0.45, 0.55);
    }

    [Fact]
    public void ASecondAttack_DeepensTheGrudge_ToNoLowerThanMinusOne()
    {
        var w = PlannerTests.Strip();
        var a = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var b = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        for (int i = 0; i < 3; i++, w.Minute++) Opinion.Attacked(w, [a.Id], [b.Id]); // fights a minute apart: one minute writes a row once
        Assert.Equal(-1, Opinion.Of(a, b), 9);
        Assert.Equal(-1, Opinion.Of(b, a), 9);
    }

    [Fact]
    public void ANewborn_InheritsItsMothersOpinions()
    {
        var w = PlannerTests.Strip();
        var mother = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var friend = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var foe = w.Agent(Agents.Spawn(w, Species.Bear, T(10)));
        Opinion.Set(mother, friend, 0.4);
        Opinion.Set(friend, mother, 0.35);
        Opinion.Set(mother, foe, -0.6);
        var young = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));

        Opinion.Inherit(w, mother, young);

        Assert.Equal(0.4, Opinion.Of(young, friend), 9);
        Assert.Equal(-0.6, Opinion.Of(young, foe), 9);
        Assert.Equal(Opinion.SeededOpinion, Opinion.Of(young, mother), 9);
        Assert.Equal(Opinion.SeededOpinion, Opinion.Of(mother, young), 9);
        Assert.Equal(0.35, Opinion.Of(friend, young), 9);
    }

    [Fact]
    public void AGroupArrivingTogether_StartsAtTheSeededOpinion_OfAnySpecies()
    {
        var w = PlannerTests.Strip();
        var herd = Agents.SpawnGroup(w, Species.Caribou, T(10), 3).Select(w.Agent).ToList();
        Assert.All(herd, a => Assert.All(herd.Where(b => b != a), b => Assert.Equal(Opinion.SeededOpinion, Opinion.Of(a, b), 9)));
    }

    [Fact]
    public void ALearnedValueFadedUnderTheLine_IsDropped()
    {
        var w = PlannerTests.Strip();
        var a = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var b = w.Agent(Agents.Spawn(w, Species.Caribou, T(40)));
        Opinion.Set(a, b, 0.015);
        Looks(w, 30 * LooksADay);
        Assert.Null(a.Mind.LearnedOpinions);
    }

    /// Company of another kind may go where it cannot: a caribou with a raven for company stays when the raven flies off over deep water.
    [Fact]
    public void ACaribou_DoesNotFollowItsCompany_WhereItCannotGo()
    {
        var w = PlannerTests.StripWithDeepWater(T(10, 1));
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10, 2)));
        var raven = w.Agent(Agents.Spawn(w, Species.Raven, T(10, 2)));
        Opinion.Set(caribou, raven, 0.3);
        Assert.True(Company.IsKin(caribou, raven));
        Assert.Null(Traversal.Blocked(w, raven, raven.Tile, T(10, 1)));
        raven.Crossing = new Crossing { From = raven.Tile, Dir = Direction.North };

        Sim.Advance(w, 1);

        Assert.NotEqual(Direction.North, caribou.Crossing?.Dir);
    }

    /// A wolf may come to count a raven and a caribou as company; neither joins its hunt, so no one fights on both sides.
    [Fact]
    public void AWolfsCompanyThatNeverHunts_StaysOutOfItsHunt()
    {
        var w = PlannerTests.Strip();
        var wolf = w.Agent(Agents.Spawn(w, Species.Wolf, T(10)));
        var raven = w.Agent(Agents.Spawn(w, Species.Raven, T(10)));
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        foreach (var a in new[] { wolf, raven, caribou }) TestKit.SetHunger(a, 0.9);
        Opinion.Set(wolf, raven, 0.3);
        Opinion.Set(wolf, caribou, 0.3);
        Opinion.Set(caribou, raven, 0.3);
        Assert.Contains(raven, Combat.Side(w, wolf));

        Assert.Equal([wolf], Fauna.Hunters(w, wolf));
        Fauna.PackHunt(w, wolf, caribou, []);
    }

    // ---- death and what others hold of the dead: decision 2026-12-13-death-is-found ----

    /// A friend dies out of sight: the player's opinion of them and where they last saw them stand. Standing over the body ends
    /// both, and the player is told.
    [Fact]
    public void ADeath_ChangesNoOpinion_TheBodyFound_EndsIt_AndThePlayerIsTold()
    {
        var w = PlannerTests.Strip();
        w.Minute = 9 * 60;
        var player = TestKit.PlayerAt(w, T(5));
        var friend = w.Agent(Npc.Spawn(w, T(6), T(6)));
        Opinion.Set(player, friend, 0.5);
        TestKit.Observe(w, player);
        Assert.Equal(T(6), Memories.Of(player).LastSeen![friend.Id].Tile);

        friend.Tile = T(38);
        Body.MarkDead(friend.Body, w.Minute, new Cause(null, "a test"));
        Sim.Advance(w, 20);
        Assert.InRange(Opinion.Of(player, friend), 0.49, 0.5);
        Assert.Equal(T(6), Memories.Of(player).LastSeen![friend.Id].Tile);

        player.Tile = T(37);
        var lines = Sim.Step(w, new Wait(player.Id), 1).Events.Select(e => Narration.ForPlayer(w, e)?.Text).OfType<string>().ToList();
        output.WriteLine(string.Join("\n", lines));
        Assert.Contains($"You find {Names.Person(w, friend.Id)}'s body.", lines);
        Assert.False(Opinion.Holds(player, friend.Id));
        Assert.Equal(Opinion.SameKindOpinion, Opinion.Of(player, friend));
        Assert.False(Memories.Of(player).LastSeen?.ContainsKey(friend.Id) == true);
    }

    /// A friend buried out of sight, as their body would be: the grave found ends what the finders held of them, the player
    /// is told, and the companion beside them learns of it the same way.
    [Fact]
    public void AGraveFound_EndsTheOpinion_AsTheBodyWould()
    {
        var (w, player, companion, friend) = AFriendBuriedOutOfSight();
        Sim.Advance(w, 20);
        Assert.True(Opinion.Holds(player, friend));
        Assert.True(Opinion.Holds(companion, friend));

        foreach (var finder in new[] { player, companion }) (finder.Tile, finder.Crossing, finder.Doing) = (T(38), null, null);
        var events = Sim.Step(w, new Wait(player.Id), 1).Events;
        var lines = events.Select(e => Narration.ForPlayer(w, e)?.Text).OfType<string>().ToList();
        output.WriteLine(string.Join("\n", lines));

        Assert.Contains($"You find {Names.Person(w, friend)}'s grave.", lines);
        foreach (var finder in new[] { player, companion })
        {
            var found = Assert.Single(events.OfType<FoundRemains>(), e => e.Who == finder.Id);
            Assert.Equal((friend, T(38), SignKind.Grave), (found.Dead, found.Tile, found.Remains));
            Assert.False(Opinion.Holds(finder, friend));
            Assert.False(Memories.Of(finder).LastSeen?.ContainsKey(friend) == true);
        }
    }

    /// Buried where no one comes, the dead are never found: what the others held of them fades apart.
    [Fact]
    public void AGraveNeverFound_LeavesTheOpinionToFade()
    {
        var (w, player, companion, friend) = AFriendBuriedOutOfSight();
        Sim.Advance(w, 20);
        Looks(w, LooksADay);
        foreach (var holder in new[] { player, companion })
        {
            Assert.True(Opinion.Holds(holder, friend));
            Assert.InRange(Opinion.Of(holder, friend, Species.Human), 0.45, 0.5 - 1e-9);
        }
    }

    /// The player and a companion, both thinking well of a friend last seen beside them; the friend dies far off and a
    /// stranger buries them there.
    static (World W, Agent Player, Agent Companion, AgentId Friend) AFriendBuriedOutOfSight()
    {
        var w = PlannerTests.Strip();
        w.Minute = 9 * 60;
        var player = TestKit.PlayerAt(w, T(5));
        var companion = w.Agent(Npc.Spawn(w, T(5), T(5)));
        var friend = w.Agent(Npc.Spawn(w, T(6), T(6)));
        foreach (var holder in new[] { player, companion })
        {
            Opinion.Set(holder, friend, 0.5);
            TestKit.Observe(w, holder);
            Assert.Equal(T(6), Memories.Of(holder).LastSeen![friend.Id].Tile);
        }
        friend.Tile = T(38);
        Body.MarkDead(friend.Body, w.Minute, new Cause(null, "a test"));
        var stranger = Npc.Spawn(w, T(38), T(38));
        Remains.Bury(w, LocationFeatures.OfAgent(w, friend.Id), stranger);
        Assert.False(w.Agents.ContainsKey(friend.Id));
        return (w, player, companion, friend.Id);
    }

    /// Scattered to bones, a body is still the body: one who knew them finds them in the bones.
    [Fact]
    public void BonesFound_AreTheBodyFound()
    {
        var w = PlannerTests.Strip();
        w.Minute = 9 * 60;
        var player = TestKit.PlayerAt(w, T(5));
        var friend = w.Agent(Npc.Spawn(w, T(38), T(38)));
        Opinion.Set(player, friend, 0.5);
        Body.MarkDead(friend.Body, w.Minute, new Cause(null, "a test"));
        friend.Body.EffectiveHoursDead = Remains.SkeletalHours(friend.Body.WeightKg) + Remains.ScatterHours;
        Sim.Advance(w, 60);
        Assert.False(w.Agents.ContainsKey(friend.Id), "scattered to bones");
        Assert.True(Opinion.Holds(player, friend.Id));

        player.Tile = T(38);
        var events = Sim.Step(w, new Wait(player.Id), 1).Events;

        Assert.Equal(SignKind.Bones, Assert.Single(events.OfType<FoundRemains>()).Remains);
        Assert.Contains($"You find {Names.Person(w, friend.Id)}'s bones.", events.Select(e => Narration.ForPlayer(w, e)?.Text));
        Assert.False(Opinion.Holds(player, friend.Id));
    }

    /// Its id never comes again, so what others held of one taken out of the world stays, and fades apart as any opinion does.
    [Fact]
    public void OneRemovedFromTheWorld_LeavesWhatOthersHeldOfIt_ToFade()
    {
        var w = PlannerTests.Strip();
        var caribou = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        var gone = w.Agent(Agents.Spawn(w, Species.Caribou, T(10)));
        Opinion.Set(caribou, gone, 0.5);
        Agents.Remove(w, gone.Id);
        Looks(w, LooksADay);
        Assert.True(Opinion.Holds(caribou, gone.Id));
        Assert.InRange(Opinion.Of(caribou, gone.Id, Species.Caribou), 0.45, 0.5 - 1e-9);
    }
}
