using System.Globalization;
using Survival.Cli;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
return CommandLine.Run(args, Console.In, Console.Out, Console.IsInputRedirected, Console.Error);
