using Survival;
using Xunit.Abstractions;
public class DebugPack(ITestOutputHelper o)
{
    [Fact]
    public void Trace()
    {
        var w = TestWorlds.New(17);
        Npc.Companion(w);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Sim.Advance(w, 6 * 60);
        o.WriteLine($"total {sw.ElapsedMilliseconds} ms, agents {w.Agents.Count}");
    }
}
