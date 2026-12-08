using Survival;
using Xunit;
using Xunit.Abstractions;

/// Packs and predators on the planner (spec 2026-11-22-animal-life, "Agents and herds", "The planner", "The animal mind"):
/// packs come from opinion, and predators hunt through the shared planner. Driven through the world on the planner's strip.
public class PackTests(ITestOutputHelper output)
{
    static TileId T(int x, int y = 2) => new(x, y);

    static List<Agent> Wolves(World w, TileId at, int count, double hunger)
    {
        var pack = Agents.SpawnGroup(w, Species.Wolf, at, count).Select(w.Agent).ToList();
        foreach (var wolf in pack)
        {
            TestKit.SetHunger(wolf, hunger);
            wolf.Body.SleepDebtMinutes = 0;
        }
        return pack;
    }

    /// A herd of four bison six tiles off on the strip, against a pair of wolves (a kill chance of 0.35, and one of them wounded
    /// in 0.74 of hunts): hungry, the pair leaves them alone for an hour, more than it will risk (Fauna.HuntPays); starving, it
    /// takes them on, as does a starving pack of eight (six hunting).
    [Theory]
    [InlineData(2, 0.8, 60, false)]
    [InlineData(2, 0.9, 6 * 60, true)]
    [InlineData(8, 0.9, 6 * 60, true)]
    public void APairOfWolves_LeavesBisonAlone_UntilStarving(int wolves, double hunger, int minutes, bool hunts)
    {
        var w = PlannerTests.Strip();
        var bison = Agents.SpawnGroup(w, Species.Bison, T(26), 4);
        var pack = Wolves(w, T(20), wolves, hunger);
        var fought = new List<WorldEvent>();
        for (int i = 0; i < minutes && fought.Count == 0; i++)
            fought.AddRange(Sim.Advance(w, 1).Where(e => e is EncounterEnded f && bison.Contains(f.Agent) || e is Killed k && bison.Contains(k.Agent)));
        output.WriteLine($"{wolves} wolves at hunger {hunger}: {string.Join(", ", fought)}");
        Assert.Equal(hunts, fought.Count > 0);
    }

    /// With nothing sensed, a hungry pack roams: it heads off to the edge of its sight, together, and goes on from there.
    [Fact]
    public void APackWithNothingSensed_Roams_Together()
    {
        var w = PlannerTests.Strip();
        var pack = Wolves(w, T(20), 3, hunger: 0.8);
        var visited = new HashSet<TileId>();
        int apart = 0;
        for (int i = 0; i < 12 * 60; i++)
        {
            Sim.Advance(w, 1);
            visited.Add(pack[0].Tile);
            if (pack.Max(a => MapGen.Manhattan(a.Tile, pack[0].Tile)) > 1) apart++;
        }
        output.WriteLine($"{visited.Count} tiles, apart {apart} minutes");
        Assert.True(visited.Count >= 10, $"it roamed over {visited.Count} tiles");
        Assert.True(visited.Max(t => Math.Abs(t.X - 20)) >= 8, "it never went far");
        Assert.True(apart < 60, $"the pack was spread over more than a tile for {apart} minutes");
    }

    /// Strange wolves are rivals: two hungry packs three tiles apart with nothing to hunt range about, and keep apart,
    /// giving way when they come near.
    [Fact]
    public void RivalPacks_GiveWay_AndKeepApart()
    {
        const double Hungry = 0.8;
        var w = PlannerTests.Strip();
        // Dens three tiles apart.
        var one = Agents.SpawnGroup(w, Species.Wolf, T(18), 3).Select(w.Agent).ToList();
        var other = Agents.SpawnGroup(w, Species.Wolf, T(22), 3).Select(w.Agent).ToList();
        foreach (var wolf in one.Concat(other)) TestKit.SetHunger(wolf, Hungry);
        Assert.DoesNotContain(other, o => Company.IsKin(one[0], o));
        int together = 0;
        var visited = new HashSet<TileId>();
        for (int i = 0; i < 24 * 60; i++)
        {
            Sim.Advance(w, 1);
            foreach (var wolf in one.Concat(other)) visited.Add(wolf.Tile);
            if (i % 60 == 0) foreach (var wolf in one.Concat(other)) TestKit.SetHunger(wolf, Hungry);
            if (one.Any(a => other.Any(b => MapGen.Manhattan(a.Tile, b.Tile) <= 1))) together++;
        }
        output.WriteLine($"within a tile of each other {together} of {24 * 60} minutes; tiles {visited.Count}");
        Assert.True(visited.Count >= 5, $"the packs kept to {visited.Count} tiles: they never ranged");
        // Giving way, a pack steps off a rival it has just seen.
        Assert.True(together < 240, $"the rival packs were within a tile of each other {together} minutes");
        Assert.DoesNotContain(other, o => one.Any(a => Company.IsKin(a, o)));
    }

    /// Time together, as the world steps: a fed wolf and a fed bear, strangers of other kinds, come to count each other as
    /// company after three days on one tile; apart, they stay strangers.
    [Theory]
    [Trait("Category", TestCategories.LongRun)]
    [InlineData(true)]
    [InlineData(false)]
    public void AWolfAndABear_BecomeCompany_OnlyByTimeTogether(bool together)
    {
        var w = PlannerTests.Strip();
        var wolf = Wolves(w, T(5), 1, hunger: 0)[0];
        var bear = w.Agent(Agents.Spawn(w, Species.Bear, together ? T(5) : T(35)));
        Assert.False(Company.IsKin(wolf, bear));
        for (int h = 0; h < 3 * 24; h++)
        {
            Sim.Advance(w, 60);
            foreach (var a in new[] { wolf, bear }) TestKit.SetHunger(a, 0); // fed, so neither roams
        }
        output.WriteLine($"{Opinion.Of(wolf, bear):F3} / {Opinion.Of(bear, wolf):F3}; tiles {wolf.Tile} {bear.Tile}");
        Assert.Equal(together, Company.IsKin(wolf, bear));
        Assert.Equal(together, Company.IsKin(bear, wolf));
    }

    /// A wolf attacking a bison: after the fight each thinks ill of the other, and the wolf's pack, not drawn in, is
    /// untouched. Fights are drawn until one ends with both alive (the dead are forgotten).
    [Fact]
    public void AWolfAndTheBisonItAttacked_HoldAGrudgeAfter()
    {
        for (int trial = 0; trial < 20; trial++)
        {
            var w = PlannerTests.Strip();
            for (int i = 0; i < trial; i++) Agents.Spawn(w, Species.Hare, T(40)); // other ids, other draws
            var pack = Wolves(w, T(20), 2, hunger: 0);
            var bison = w.Agent(Agents.Spawn(w, Species.Bison, T(20)));
            var enc = Combat.Create(w, [new Fighter(pack[0].Id)], [new Fighter(bison.Id)], T(20), 5, Awareness.Engaged, Awareness.Engaged);
            Combat.ResolveHeadless(w, enc, []);
            if (!w.Agents.ContainsKey(pack[0].Id) || !w.Agents.ContainsKey(bison.Id)) continue;
            output.WriteLine($"trial {trial}: {Opinion.Of(pack[0], bison):F3} / {Opinion.Of(bison, pack[0]):F3}");
            Assert.True(Opinion.Of(pack[0], bison) < 0);
            Assert.True(Opinion.Of(bison, pack[0]) < 0);
            Assert.Equal(0, Opinion.Of(pack[1], bison));
            Assert.True(Company.IsKin(pack[0], pack[1]));
            return;
        }
        Assert.Fail("every fight left one dead");
    }

    /// A kill with six wolves on it is defended harder than one with two: a hunter with a spear coming for a wolf on its
    /// kill drives the pair off more often than the six (each defends with its own boldness and the packmates there).
    [Fact]
    public void AKillWithSixWolves_IsDefendedHarder_ThanOneWithTwo()
    {
        const int Trials = 100;
        double hurt = 0;
        int GivenUp(int wolves)
        {
            int given = 0;
            hurt = 0;
            for (int seed = 0; seed < Trials; seed++)
            {
                var w = PlannerTests.Strip();
                var tile = T(20);
                for (int skip = 0; skip < seed; skip++) Agents.Remove(w, Agents.Spawn(w, Species.Hare, tile));
                Combat.LeaveCarcass(w, tile, Species.Caribou, BodyState.Create(SpeciesTable.Of(Species.Caribou).Body, 110, 0.08, 0.47), new Cause(null, "a test"));
                var pack = Wolves(w, tile, wolves, hunger: 0.3);
                foreach (var wolf in pack) wolf.Mind.Choice = TestKit.Feed(w, wolf.Id);
                Assert.True(Fauna.HoldsAKill(w, pack[0]));
                var hunter = Npc.Spawn(w, tile);
                var spear = Items.Make("wooden_spear");
                Items.PackOf(w.Agent(hunter))!.Gear.Add(spear);
                var enc = Fauna.BeginHunt(w, hunter, pack[0].Id, spear);
                var result = Combat.ResolveHeadless(w, enc, []);
                if (result is CombatResult.Victory or CombatResult.AnimalFled or CombatResult.AnimalDisengaged) given++;
                hurt += w.Agents.TryGetValue(hunter, out var h) ? Combat.WoundLevel(h.Body) : 1;
            }
            return given;
        }
        int two = GivenUp(2);
        double hurtByTwo = hurt;
        int six = GivenUp(6);
        output.WriteLine($"hunter's wounds: two {hurtByTwo / Trials:F2}, six {hurt / Trials:F2}");
        output.WriteLine($"given up: two {two} of {Trials}, six {six} of {Trials}");
        Assert.True(six < two, $"six gave up {six} of {Trials}, two {two}");
    }

    /// A young wolf leaves a big hungry pack when going alone pays: six starving wolves sensing a caribou, whose share of
    /// it is a sixth, lose their youngest; three, whose third is worth more than a lone wolf's chance at the whole, keep it.
    [Theory]
    [InlineData(6, true)]
    [InlineData(3, false)]
    public void AYoungWolf_LeavesABigHungryPack_WhenGoingAlonePays(int size, bool leaves)
    {
        var w = PlannerTests.Strip();
        var pack = Wolves(w, T(20), size, hunger: 0.95);
        foreach (var wolf in pack) wolf.Body.FatKg = 0.005 * wolf.Body.WeightKg; // a fat store all but gone: room for most of a kill
        Agents.Spawn(w, Species.Caribou, T(26));
        Sim.Advance(w, 2);
        var youngest = pack.MaxBy(a => a.Id)!;
        Assert.Equal(leaves, !pack.Where(a => a != youngest).Any(a => Company.IsKin(a, youngest)));
        Assert.All(pack.Where(a => a != youngest), a => Assert.True(pack.Where(b => b != youngest && b != a).All(b => Company.IsKin(a, b))));
    }
}
