using Survival.Web;

namespace Survival.Cli;

/// The CLI's --dev mode: what reads the world behind the view (GameHost.World), for debugging and bug
/// reports. The default mode never does. `rest` is here because the player is offered no Rest verb.
sealed class Dev(GameHost host, TextWriter output)
{
    public const string Commands = "report [days], truth (the tile as it truly is), rest N\n";

    /// Starts recording every event Sim passes, for PrintUnheard: once per world, after a new game or a load.
    public void Watch() => host.World.Tap = [];

    /// The events since the last call that the player would not hear of (Narration.Heard gives no line for them), as the record.
    public void PrintUnheard(ViewDto view)
    {
        var world = host.World;
        var tap = world.Tap ?? throw new InvalidOperationException("Watch the world before printing what it did");
        var watched = tap.OfType<Witnessed>().SelectMany(x => x.Seen).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var e in tap)
            if (e is not Witnessed && !watched.Contains(e) && Narration.ForPlayer(world, e) == null) output.WriteLine($"  [raw {ViewText.Clock(view, e.Minute)}] {e}");
        tap.Clear();
    }

    /// Runs a dev command. False when it is not one. view: the host's view after a command that changed
    /// the world, null after one that only printed.
    public bool Run(string[] parts, out string? view)
    {
        view = null;
        switch (parts[0])
        {
            case "report":
                ReportCommand.Run(host.World, parts);
                view = host.View();
                return true;
            case "truth":
                foreach (var line in Report.Look(host.World, AgentId.Player)) output.WriteLine($"  {line}");
                return true;
            case "rest":
                var result = Sim.Step(host.World, new Rest(AgentId.Player), TextFrontEnd.Minutes(parts));
                foreach (var line in Narration.Heard(host.World, result.Events)) output.WriteLine($"  {line.Text}");
                output.WriteLine($"  Rest: {result.Outcome.ToString().ToLowerInvariant()} after {result.MinutesElapsed} min{(result.Reason != null ? $": {result.Reason}" : "")}");
                // The host's verbs were built for the world before the rest: a fresh view rebuilds them.
                view = host.View();
                return true;
            default:
                return false;
        }
    }
}
