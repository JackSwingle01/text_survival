using Survival;
using Xunit.Abstractions;

/// The settling pass (Settling.cs) and the march it puts in the NPC mind. The quick tests run a small band for a few
/// hours through the same code as the game's twenty people and ten days; the Slow one runs the game's own.
public class SettlingTests(ITestOutputHelper output)
{
    const int Seed = 11;

    static SettlingPass Small(int people = 5, int minutes = 240) => SettlingPass.Begin(TestWorlds.Bare(Seed), people, minutes);

    static World Settled(SettlingPass pass, int slice)
    {
        while (!pass.Done) pass.Advance(slice);
        return pass.Finish();
    }

    static List<Agent> People(World w) => [.. w.Agents.Values.Where(a => TestKit.IsNpc(a))];

    [Fact]
    public void TheBand_SetsOutFromTheCamp_InHouseholdsOfTwoToFour()
    {
        var w = TestWorlds.Bare(Seed);
        SettlingPass.Begin(w, 10, 60);
        var band = People(w);
        Assert.Equal(10, band.Count);
        Assert.All(band, a => Assert.Equal(Map.Of(w).Camp, a.Tile));
        Assert.Equal([1, 1, 2, 2, 2, 3, 3, 3, 3, 0], band.Select(a => a.Mind.LearnedOpinions?.Count ?? 0));
        Assert.Equal([band[1].Id], band[0].Mind.LearnedOpinions!.Keys);
    }

    [Fact]
    public void ThePlayer_IsOutOfTheWorld_UntilThePassEnds_AndArrivesFresh()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 3, 120);
        Assert.False(w.Agents.ContainsKey(AgentId.Player));
        pass.Advance(120);
        Assert.False(w.Agents.ContainsKey(AgentId.Player));
        pass.Finish();
        var player = w.Agent(AgentId.Player);
        var fresh = TestWorlds.New(Seed).Agent(AgentId.Player);
        Assert.Equal(Map.Of(w).Camp, player.Tile);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(fresh.Body, Save.Options), System.Text.Json.JsonSerializer.Serialize(player.Body, Save.Options));
        Assert.Single(People(w), a => Company.IsCompany(a, player) && a.Tile == player.Tile);
        Assert.Equal(120, w.Minute);
    }

    [Fact]
    public void WhoeverStandsOnTheFarSide_HasLeftTheWorld_AndItsKinStillThinkOfIt()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 2, 60);
        var (gone, kin) = (People(w)[0], People(w)[1]);
        gone.Tile = Map.Of(w).Exit;
        pass.Advance(1);
        Assert.False(w.Agents.ContainsKey(gone.Id));
        Assert.Equal((1, 1, 0), (pass.Crossed, pass.InValley, pass.Dead));
        Assert.True(Opinion.Holds(kin, gone.Id), "leaving the world tells no one: what its kin hold of it fades (decision 2026-12-13-death-is-found)");
    }

    [Fact]
    public void AMarcher_WalksTowardTheFarSide_ByDay()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 4, 180);
        var camp = Map.Of(w).Camp;
        pass.Advance(180);
        var way = pass.ToExit(People(w)[0].Id);
        Assert.All(People(w), a => Assert.True(way.MinutesTo(a.Tile) < way.MinutesTo(camp), $"{a.Id} is at {a.Tile}, no nearer the far side than the camp {camp}"));
        // Its camp is where it last chose from: the tile it stands on, or the one it has just stepped off.
        Assert.All(People(w), a => Assert.True((a.Mind).Camp is TileId c && MapGen.Manhattan(a.Tile, c) <= 1, $"{a.Id} at {a.Tile} camps at {(a.Mind).Camp}"));
    }

    /// A step of the march serves the march; any other walk a person takes with nothing hunting it serves a stat of its own.
    static bool Walks(World w, Agent a) => Minds.Decide(w, a, []).Activity is Travel && (a.Mind).LastDecision!.Serves == Goal.March;

    /// The march halts for the dark and, short of dusk, for the camp it must make; on a pass tile it stops for nothing,
    /// and nobody starts into the pass too late to get through it.
    [Fact]
    public void ByNight_AMarcherHalts_ButOnThePass_ItStopsForNothing()
    {
        var w = TestWorlds.Bare(Seed);
        w.Minute = 14 * 60;
        Assert.True(Weather.IsDarkOut(w, w.Minute));
        var map = Map.Of(w);
        var pass = SettlingPass.Begin(w, 2, 24 * 60);
        var (halted, committed) = (People(w)[0], People(w)[1]);
        halted.Mind.LearnedOpinions = null;
        committed.Mind.LearnedOpinions = null;
        Assert.False(Walks(w, halted));
        var way = pass.ToExit(committed.Id);
        var onPass = map.Pass.Where(t => t != map.Exit).OrderBy(t => t).First();
        committed.Tile = onPass;
        var step = Minds.Decide(w, committed, []).Activity as Travel;
        Assert.NotNull(step);
        Assert.True(way.MinutesTo(Map.Step(onPass, step.Dir)) < way.MinutesTo(onPass));

        var late = SettlingPass.Begin(TestWorlds.Bare(Seed), 1, 60);
        Assert.False(late.MayEnterThePass);
        Assert.True(pass.MayEnterThePass);
    }

    /// A marcher with nobody ahead makes camp three hours short of dusk; one whose household is ahead on the way goes on.
    [Fact]
    public void KinAheadOnTheWay_PullAMarcherOn_PastTheDuskHalt()
    {
        World AtDusk(out Agent behind, out Agent ahead)
        {
            var w = TestWorlds.Bare(Seed);
            w.Minute += Weather.MinutesUntilDark(w, w.Minute) - 60;
            var pass = SettlingPass.Begin(w, 2, 24 * 60);
            (behind, ahead) = (People(w)[0], People(w)[1]);
            var way = pass.ToExit(behind.Id);
            ahead.Tile = way.RouteBack(behind.Tile)[1];
            return w;
        }
        var together = AtDusk(out var pulled, out _);
        Assert.True(Walks(together, pulled));
        var apart = AtDusk(out var alone, out _);
        alone.Mind.LearnedOpinions = null;
        Assert.False(Walks(apart, alone));
    }

    [Fact]
    [Trait("Category", TestCategories.LongRun)]
    public void AfterThePass_NobodyMarches_AndASavedWorldGoesOnAsTheOneInMemory()
    {
        var w = Settled(Small(people: 3, minutes: 120), 120);
        Assert.Null(w.Settling);
        Assert.Equal(120, w.PlayerBeganMinute);
        var loaded = TestWorlds.Load(Save.ToJson(w));
        Assert.Equal(120, loaded.PlayerBeganMinute);
        Sim.Advance(w, 60);
        Sim.Advance(loaded, 60);
        Assert.Equal(Save.ToJson(w), Save.ToJson(loaded));
    }

    [Fact]
    public void APassCutIntoSlices_EndsAsTheSameWorld_AsOneRunThrough()
    {
        string whole = Save.ToJson(Settled(Small(), 240));
        string sliced = Save.ToJson(Settled(Small(), 7));
        Assert.Equal(whole, sliced);
    }

    [Fact]
    public void AWorld_IsNotSaved_DuringItsPass_NorFinishedEarly()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 2, 30);
        pass.Advance(10);
        Assert.Throws<InvalidOperationException>(() => Save.ToJson(w));
        Assert.Throws<InvalidOperationException>(() => pass.Finish());
        Assert.Equal(10, pass.ElapsedMinutes);
        pass.Advance(1000);
        Assert.Equal(30, pass.ElapsedMinutes);
        pass.Finish();
        Assert.Throws<InvalidOperationException>(() => pass.Advance(1));
    }

    /// Stopped part way, the pass ends at that minute: whoever has not crossed stays as an ordinary NPC, as at the end
    /// of a full pass, and the player's game and its weather's grace begin then, not on the day the pass was to end.
    [Fact]
    public void AStoppedPass_EndsAtTheCurrentMinute_WithTheMarchersLeftAsOrdinaryNpcs()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 3, 5 * 1440);
        Weather.At(w, 60); // the weather as the pass would have had the player arrive, five days on
        pass.Advance(60);
        pass.Stop();
        Assert.True(pass.Done);
        Assert.Equal((60, 60), (pass.ElapsedMinutes, pass.LengthMinutes));
        var marchers = People(w).Select(a => a.Id).ToList();
        pass.Finish();
        Assert.Equal((60L, 60L), (w.Minute, w.PlayerBeganMinute));
        Assert.True(w.Agents.ContainsKey(AgentId.Player));
        Assert.Equal(3, pass.Crossed + pass.Dead + pass.InValley);
        Assert.All(marchers, id => Assert.Null(SettlingPass.MarchOf(w, id)));

        var unsettled = TestWorlds.Bare(Seed);
        unsettled.PlayerBeganMinute = 60;
        for (long m = 60; m < 14 * 1440; m += 360) Assert.Equal(Weather.At(unsettled, m), Weather.At(w, m));
    }

    [Fact]
    public void APassStoppedBeforeItsFirstMinute_IsDone_AndTheGameBeginsAtOnce()
    {
        var w = TestWorlds.Bare(Seed);
        var pass = SettlingPass.Begin(w, 2, 240);
        pass.Stop();
        Assert.True(pass.Done);
        pass.Finish();
        Assert.Equal(0L, w.Minute);
    }

    /// The game's own pass, twice: the same seed settles the same world. It prints what became of the band.
    [Fact]
    [Trait("Category", TestCategories.Slow)]
    public void TheGamesPass_SettlesTheSameWorld_FromTheSameSeed()
    {
        string Run()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var made = TestWorlds.New(Seed);
            var (pits, piles, shelters) = (made.Fires.Count, made.Tiles.Values.Count(t => t.Pile != null), made.Shelters.Count);
            var pass = SettlingPass.Begin(Seed);
            while (!pass.Done) pass.Advance(360);
            var w = pass.Finish();
            output.WriteLine($"seed {Seed}: {pass.Crossed} crossed, {pass.Dead} died, {pass.InValley} live on, in {clock.Elapsed.TotalSeconds:0} s");
            var settlers = People(w).Where(a => Sim.IsAlive(a) && !Company.IsCompany(a, w.Agent(AgentId.Player))).ToList();
            output.WriteLine($"  left behind: {w.Fires.Count - pits} fire pits, {w.Tiles.Values.Count(t => t.Pile != null) - piles} piles, " +
                $"{w.Shelters.Count - shelters} shelters, {People(w).Count(a => !Sim.IsAlive(a))} bodies, {w.Trails.Count} trodden edges; camp {Map.Of(w).Camp}, far side {Map.Of(w).Exit}; " +
                $"on the camp's pile {(w.Tiles.GetValueOrDefault(Map.Of(w).Camp)?.Pile is { } left ? Items.WeightKg(left) : 0):0.0} kg of {Items.WeightKg(made.Tiles[Map.Of(w).Camp].Pile!):0.0}");
            foreach (var a in settlers) output.WriteLine($"  {Names.Person(w, a.Id)} at {a.Tile}, camp {(a.Mind).Camp}, holding opinions of {a.Mind.LearnedOpinions?.Count ?? 0}");
            Assert.Equal(pass.InValley, settlers.Count);
            Assert.Equal(SettlingPass.People, pass.Crossed + pass.Dead + pass.InValley);
            Assert.Equal(SettlingPass.Days * 1440, w.Minute);
            Assert.Equal(11, Weather.DayNumber(w.Minute));
            return Save.ToJson(w);
        }
        Assert.Equal(Run(), Run());
    }
}
