using Survival.Web;

namespace Survival.Cli;

/// The CLI's --dev mode: what reads the world behind the view (GameHost.World), for debugging and bug
/// reports. The default mode never does. `rest` is here because the player is offered no Rest verb.
sealed class Dev(GameHost host, TextWriter output)
{
    public const string Commands = "report [days], look, rest N";

    /// Starts recording every event Sim passes, for PrintUnheard: once per world, after a new game or a load.
    public void Watch() => host.World.Tap = [];

    /// The events since the last call that the player would not hear of (Narration.ForPlayer gives no line), as the record.
    public void PrintUnheard(ViewDto view)
    {
        var world = host.World;
        foreach (var e in world.Tap ?? [])
            if (Narration.ForPlayer(world, e) == null) output.WriteLine($"  [raw {ViewText.Clock(view, e.Minute)}] {e}");
        world.Tap?.Clear();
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
            case "look":
                foreach (var line in Report.Look(host.World, AgentId.Player)) output.WriteLine($"  {line}");
                return true;
            case "rest":
                int minutes = parts.Length == 2 && int.TryParse(parts[1], out int m) && m > 0 ? m : throw new ArgumentException("rest takes minutes: rest N");
                var result = Sim.Step(host.World, new Rest(AgentId.Player), minutes);
                foreach (var e in result.Events)
                    if (Narration.ForPlayer(host.World, e) is { } line) output.WriteLine($"  {line.Text}");
                output.WriteLine($"  Rest: {result.Outcome.ToString().ToLowerInvariant()} after {result.MinutesElapsed} min{(result.Reason != null ? $": {result.Reason}" : "")}");
                // The host's verbs were built for the world before the rest: a fresh view rebuilds them.
                view = host.View();
                return true;
            default:
                return false;
        }
    }
}
