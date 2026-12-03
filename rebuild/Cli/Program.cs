using System.Globalization;
using System.Text.Json;
using Survival.Cli;
using Survival.Web;

// Commands come from args (each arg one command, e.g. "wait 60") or, failing that, stdin lines.
// `--seed N` first picks the world seed; `--dev` adds the commands that read the world itself.
// A bug report is a seed plus this command list.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int seed = 1;
bool dev = false;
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
    else break;
}

bool interactive = commandArgs.Count == 0 && !Console.IsInputRedirected;
var cli = new TextFrontEnd(new GameHost(), Console.Out, dev);
cli.Start(seed);
foreach (string line in commandArgs.Count > 0 ? commandArgs : ReadStdin())
{
    if (!interactive) Console.WriteLine($"> {line}");
    try
    {
        if (!cli.Run(line)) break;
    }
    catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException or IOException or JsonException)
    {
        Console.WriteLine($"Error: {e.Message}");
        if (!interactive) return 1; // a broken script should fail, not limp on
    }
}
return 0;

IEnumerable<string> ReadStdin()
{
    while (true)
    {
        if (interactive) Console.Write("> ");
        string? line = Console.ReadLine();
        if (line == null) yield break;
        yield return line;
    }
}
