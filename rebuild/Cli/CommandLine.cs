using System.Globalization;
using System.Text.Json;
using Survival.Web;

namespace Survival.Cli;

/// The CLI's process: its options, then its commands, from args (each arg one command, e.g. "wait 60")
/// or, failing that, input lines. `--seed N` picks the world seed; `--dev` adds the commands that read
/// the world itself; `--log FILE` appends a JSON line for the session and one for each command (RunLog).
/// A bug report is a seed plus this command list.
static class CommandLine
{
    public const string Options = "Options, before the commands: --seed N, --dev, --log FILE (appends a JSON line for each command)";

    /// Returns the exit code.
    public static int Run(string[] args, TextReader input, TextWriter output, bool inputRedirected)
    {
        int seed = 1;
        bool dev = false;
        string? logFile = null;
        var commandArgs = args.ToList();
        while (commandArgs.Count > 0 && commandArgs[0].StartsWith("--", StringComparison.Ordinal))
        {
            if (commandArgs[0] == "--dev")
            {
                dev = true;
                commandArgs.RemoveAt(0);
            }
            else if (commandArgs[0] == "--seed" && commandArgs.Count >= 2)
            {
                seed = int.Parse(commandArgs[1], CultureInfo.InvariantCulture);
                commandArgs.RemoveRange(0, 2);
            }
            else if (commandArgs[0] == "--log" && commandArgs.Count >= 2)
            {
                logFile = commandArgs[1];
                commandArgs.RemoveRange(0, 2);
            }
            else break;
        }

        bool interactive = commandArgs.Count == 0 && !inputRedirected;
        var log = logFile != null ? new RunLog(logFile) : null;
        log?.Session(seed, dev);
        var cli = new TextFrontEnd(new GameHost(), output, dev);
        cli.Start(seed);
        return Play(cli, commandArgs.Count > 0 ? commandArgs : Lines(input, output, interactive), output, interactive, log);
    }

    /// Runs the commands until they run out, quit, or the run ends. A failed command ends a script with
    /// exit code 1; at the prompt it is only printed. Each command is logged before anything stops.
    public static int Play(TextFrontEnd cli, IEnumerable<string> lines, TextWriter output, bool interactive, RunLog? log)
    {
        foreach (string line in lines)
        {
            if (!interactive) output.WriteLine($"> {line}");
            var before = cli.View;
            bool goOn;
            try
            {
                goOn = cli.Run(line);
            }
            catch (Exception e)
            {
                Log(log, cli, line, before, RunLog.Error, e.Message);
                if (e is not (ArgumentException or InvalidOperationException or FormatException or IOException or JsonException)) throw;
                output.WriteLine($"Error: {e.Message}");
                if (!interactive) return 1; // a broken script should fail, not limp on
                continue;
            }
            if (ViewText.Ending(cli.View) is { } ending && !goOn) Log(log, cli, line, before, RunLog.Ended, ending);
            else if (cli.Skipped is { } skipped) Log(log, cli, line, before, RunLog.Skipped, skipped);
            else Log(log, cli, line, before, RunLog.Ok, null);
            if (!goOn) break;
        }
        return 0;
    }

    static void Log(RunLog? log, TextFrontEnd cli, string line, ViewDto before, string outcome, string? message)
    {
        if (log == null || string.IsNullOrWhiteSpace(line)) return;
        log.Command(line, before, cli.View, outcome, message, cli.Journal, FileOf(line));
    }

    /// The file a `load` or `save` (or a `try` of one) reads or writes; null for any other command.
    static string? FileOf(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).SkipWhile(p => p == "try").ToArray();
        return parts.Length > 0 && parts[0] is "load" or "save" ? TextFrontEnd.SavePath(parts) : null;
    }

    static IEnumerable<string> Lines(TextReader input, TextWriter output, bool interactive)
    {
        while (true)
        {
            if (interactive) output.Write("> ");
            string? line = input.ReadLine();
            if (line == null) yield break;
            yield return line;
        }
    }
}
