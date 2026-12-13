using System.Globalization;
using System.Text.Json;
using Survival.Web;

namespace Survival.Cli;

/// The CLI's process: its options, then its commands, from args (each arg one command, e.g. "wait 60")
/// or, failing that, input lines. `--seed N` picks the world seed; `--settle [days [band]]` runs the settling pass before
/// the game begins; `--dev` adds the commands that read the world itself; `--log FILE` appends a JSON line for the session and one for each command (PlaytestLog).
/// A bug report is a seed plus this command list.
static class CommandLine
{
    public static readonly string Options = $"""
        Options, before the commands: --seed N (the world), --settle [DAYS [BAND]] (a settling pass before the game,
          {SettlingPass.Days} days and a band of {SettlingPass.People} unless given: minutes of waiting, its progress on stderr), --load FILE (start from a save instead),
          --save FILE (save when the session ends, however it ends: an error, a death, the win),
          --dev, --log FILE (appends a JSON line for the session and each command),
          --band (lead a band from outside instead: see `help` under it).
        """;

    /// Returns the exit code.
    /// progress: where a settling pass says how far it has got. Never the output, so a run's output is its seed,
    /// its options and its commands, whatever the pass printed on the way.
    public static int Run(string[] args, TextReader input, TextWriter output, bool inputRedirected, TextWriter? progress = null)
    {
        int seed = 1;
        bool dev = false, band = false;
        SettleOptions? settle = null;
        string? logFile = null, loadPath = null, savePath = null;
        var commandArgs = args.ToList();
        while (commandArgs.Count > 0 && commandArgs[0].StartsWith("--", StringComparison.Ordinal))
        {
            if (commandArgs[0] is "--dev" or "--band")
            {
                if (commandArgs[0] == "--dev") dev = true;
                else band = true;
                commandArgs.RemoveAt(0);
            }
            else if (commandArgs[0] == "--settle")
            {
                commandArgs.RemoveAt(0);
                settle = SettleOptions.Take(commandArgs);
            }
            else if (commandArgs[0] == "--seed" && commandArgs.Count >= 2)
            {
                seed = int.Parse(commandArgs[1], CultureInfo.InvariantCulture);
                commandArgs.RemoveRange(0, 2);
            }
            else if (commandArgs[0] is "--log" or "--load" or "--save" && commandArgs.Count >= 2)
            {
                if (commandArgs[0] == "--log") logFile = commandArgs[1];
                else if (commandArgs[0] == "--load") loadPath = commandArgs[1];
                else savePath = commandArgs[1];
                commandArgs.RemoveRange(0, 2);
            }
            else break;
        }

        bool interactive = commandArgs.Count == 0 && !inputRedirected;
        if (band) return PlayBand(seed, commandArgs.Count > 0 ? commandArgs : Lines(input, output, interactive), output, interactive);
        var log = logFile != null ? new PlaytestLog(logFile) : null;
        if (loadPath != null && !File.Exists(loadPath))
        {
            output.WriteLine($"Error: no save at {loadPath}");
            return 1;
        }
        if (settle is { Days: < 1 } or { People: < 1 })
        {
            output.WriteLine("Error: --settle takes the days and the band size, each at least 1");
            return 1;
        }
        if (loadPath != null && settle != null)
        {
            output.WriteLine("Error: --settle makes a new world; it does not go with --load");
            return 1;
        }
        log?.Session(seed, dev, settle);
        var cli = new TextFrontEnd(new GameHost(), output, dev);
        if (loadPath != null) cli.Start(loadPath);
        else if (settle != null) cli.StartSettled(seed, settle, progress ?? TextWriter.Null);
        else cli.Start(seed);
        int exit = Play(cli, commandArgs.Count > 0 ? commandArgs : Lines(input, output, interactive), output, interactive, log);
        if (savePath != null) cli.SaveOnExit(savePath);
        return exit;
    }

    /// Runs the commands until they run out, quit, or the run ends. A failed command ends a script with
    /// exit code 1; at the prompt it is only printed. Each command is logged before anything stops.
    public static int Play(TextFrontEnd cli, IEnumerable<string> lines, TextWriter output, bool interactive, PlaytestLog? log)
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
                Log(log, cli, line, before, PlaytestLog.Error, e.Message);
                if (e is not (ArgumentException or InvalidOperationException or FormatException or IOException or JsonException)) throw;
                output.WriteLine($"Error: {e.Message}");
                if (!interactive) return 1; // a broken script should fail, not limp on
                continue;
            }
            if (ViewText.Ending(cli.View) is { } ending && !goOn) Log(log, cli, line, before, PlaytestLog.Ended, ending);
            else if (cli.Skipped is { } skipped) Log(log, cli, line, before, PlaytestLog.Skipped, skipped);
            else Log(log, cli, line, before, PlaytestLog.Ok, null);
            if (!goOn) break;
        }
        return 0;
    }

    /// A band's run: a failed command ends a script, as Play's do.
    static int PlayBand(int seed, IEnumerable<string> lines, TextWriter output, bool interactive)
    {
        var cli = new BandFrontEnd(output);
        cli.Start(seed);
        foreach (string line in lines)
        {
            if (!interactive) output.WriteLine($"> {line}");
            try
            {
                if (!cli.Run(line)) break;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException or JsonException)
            {
                output.WriteLine($"Error: {e.Message}");
                if (!interactive) return 1;
            }
        }
        return 0;
    }

    static void Log(PlaytestLog? log, TextFrontEnd cli, string line, ViewDto before, string outcome, string? message)
    {
        if (log == null || string.IsNullOrWhiteSpace(line)) return;
        log.Command(line, before, cli.View, outcome, message, cli.Journal, cli.SaveFile);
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
