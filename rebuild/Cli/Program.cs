using System.Globalization;
using Survival.Cli;

// The options and commands are CommandLine's.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
return CommandLine.Run(args, Console.In, Console.Out, Console.IsInputRedirected);
