namespace Survival.Tests;

/// The contract every IMemory keeps, run against both implementations: a person's full Memory and the NativeMemory of an agent
/// that knows the land. Each writes through the interface, as perception does (Memories), and reads back through it.
public class MemoryContractTests
{
    public static TheoryData<string> Kinds => new() { "full", "native" };

    static readonly TileId Here = new(10, 2), There = new(13, 2);

    static IMemory Make(string kind) => kind == "full" ? new Memory() : new NativeMemory();

    /// A wolf standing on a bare strip, keeping the memory under test.
    static (World World, Agent Watcher) Watching(string kind)
    {
        var w = PlannerTests.Strip();
        var watcher = new Agent
        {
            Id = new AgentId(7),
            Tile = Here,
            Species = Species.Wolf,
            Mind = new Mind { Memory = Make(kind) },
            Members = [BodyState.Create(BodyKind.Quadruped, 40, 0.15, 0.6)],
        };
        w.Agents[watcher.Id] = watcher;
        return (w, watcher);
    }

    static Carcass CaribouAt(World w, TileId tile) =>
        Carcasses.Create(w, tile, "Caribou", BodyState.Create(BodyKind.Quadruped, 100, 0.15, 0.6), w.Minute);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ASightingWritten_IsReadBackAsAThreat_UntilItsTileIsSeenWithoutIt(string kind)
    {
        var (w, watcher) = Watching(kind);
        var memory = watcher.Mind.Memory;
        memory.Sighted([new AgentId(40)], new Sighting(There, Species.Bear, 1, w.Minute) { Threat = true }, matters: true);
        Assert.Equal([There], memory.Threats().Select(s => s.Tile));
        Assert.True(new WorldView(w, memory).Threat(There));
        memory.Forget(w.Minute + 30 * 1440);
        Assert.Equal([There], memory.Threats().Select(s => s.Tile)); // no time limit
        var noticing = Noticing.Of(w, watcher);
        Assert.True(noticing.WouldNotice(There, Species.Bear));
        memory.SawGone(w, watcher, noticing, [(There, Species.Bear)]);
        Assert.Equal([There], memory.Threats().Select(s => s.Tile)); // seen there still
        memory.SawGone(w, watcher, noticing, []);
        Assert.Empty(memory.Sightings);
        Assert.Empty(memory.Threats());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AHerdSeenElsewhere_IsRememberedThereAlone(string kind)
    {
        var (w, watcher) = Watching(kind);
        var memory = watcher.Mind.Memory;
        var elsewhere = new TileId(There.X + 2, There.Y);
        memory.Sighted([new AgentId(40)], new Sighting(There, Species.Bear, 1, w.Minute) { Threat = true }, matters: true);
        memory.Sighted([new AgentId(40)], new Sighting(elsewhere, Species.Bear, 1, w.Minute + 600) { Threat = true }, matters: true);
        Assert.Equal([elsewhere], memory.Threats().Select(s => s.Tile));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ACarcassSeen_IsASource_UntilItIsSeenGone(string kind)
    {
        var (w, watcher) = Watching(kind);
        var memory = watcher.Mind.Memory;
        var carcass = CaribouAt(w, There);
        var noticing = Noticing.Of(w, watcher);
        Assert.True(noticing.Sees(There));
        memory.SawCarcass(w, There, carcass);
        Assert.True(memory.KnowsCarcass(There));
        Assert.Contains(There, memory.FoodTiles);
        memory.SawGone(w, watcher, noticing, []);
        Assert.True(memory.KnowsCarcass(There)); // still there, so still known
        Carcasses.Remove(w, There, carcass);
        memory.SawGone(w, watcher, Noticing.Of(w, watcher), []);
        Assert.False(memory.KnowsCarcass(There));
        Assert.DoesNotContain(There, memory.FoodTiles);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ATileVisited_IsRememberedAsVisited(string kind)
    {
        var (w, watcher) = Watching(kind);
        var memory = watcher.Mind.Memory;
        Assert.NotEqual(true, memory.Place(w, Here)?.Visited);
        memory.Visit(w, watcher, Noticing.Of(w, watcher));
        Assert.Equal(w.Minute, memory.Place(w, Here)?.VisitedMinute);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SaveAndReload_GiveTheSameReads(string kind)
    {
        var (w, watcher) = Watching(kind);
        var memory = watcher.Mind.Memory;
        memory.Sighted([new AgentId(40)], new Sighting(There, Species.Bear, 1, w.Minute) { Threat = true }, matters: true);
        memory.Sighted([new AgentId(41)], new Sighting(new TileId(15, 2), Species.Caribou, 3, w.Minute), matters: true);
        memory.SawCarcass(w, There, CaribouAt(w, There));
        memory.Visit(w, watcher, Noticing.Of(w, watcher));
        memory.LookedFrom = Here;

        var loaded = TestWorlds.Load(Save.ToJson(w), w.GeneratedMap).Agent(watcher.Id).Mind.Memory;

        Assert.IsType(memory.GetType(), loaded);
        Assert.Equal(Reads(w, memory), Reads(w, loaded));
    }

    static string Reads(World w, IMemory m) => string.Join("; ",
        string.Join(",", m.Sightings.Select(s => $"{s.Key}:{s.Value.Species}@{s.Value.Tile}x{s.Value.Count}/{s.Value.Minute}{(s.Value.Threat ? "!" : "")}")),
        string.Join(",", m.Threats().Select(s => s.Tile)),
        string.Join(",", m.Carcasses),
        string.Join(",", m.FoodTiles),
        m.Place(w, Here)?.VisitedMinute,
        m.LookedFrom,
        m.KnowsGround(There),
        m.OpenWater(w, There),
        m.Ground(w, There));
}
