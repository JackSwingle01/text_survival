using System.Globalization;
using System.Text.Json;
using Survival.Cli;
using Survival.Web;

// Commands come from args (each arg one command, e.g. "wait 60") or, failing that, stdin lines.
// Options first (TextFrontEnd.Commands): `--seed N`, `--load FILE`, `--save FILE`, and `--dev`, which adds
// the commands that read the world itself. A bug report is a seed plus this command list.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int seed = 1;
bool dev = false;
string? loadPath = null, savePath = null;
var commandArgs = args.ToList();
while (commandArgs.Count > 0 && commandArgs[0].StartsWith("--", StringComparison.Ordinal))
{
    if (commandArgs[0] == "--dev")
    {
        dev = true;
        commandArgs.RemoveAt(0);
    }
    else if (commandArgs[0] is "--seed" or "--load" or "--save" && commandArgs.Count >= 2)
    {
        string value = commandArgs[1];
        if (commandArgs[0] == "--seed") seed = int.Parse(value, CultureInfo.InvariantCulture);
        else if (commandArgs[0] == "--load") loadPath = value;
        else savePath = value;
        commandArgs.RemoveRange(0, 2);
    }
    else break;
}

bool interactive = commandArgs.Count == 0 && !Console.IsInputRedirected;
var cli = new TextFrontEnd(new GameHost(), Console.Out, dev);
if (loadPath != null && !File.Exists(loadPath))
{
    Console.WriteLine($"Error: no save at {loadPath}");
    return 1;
}
if (loadPath != null) cli.Start(loadPath);
else cli.Start(seed);
int exit = 0;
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
        if (interactive) continue;
        exit = 1; // a broken script should fail, not limp on
        break;
    }
}
if (savePath != null) cli.SaveOnExit(savePath);
return exit;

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
