#:package Microsoft.CodeAnalysis.CSharp@5.0.0
#:property PublishAot=false

// Rewrites rebuild/Sim/Sonar.globalconfig after a SonarAnalyzer upgrade: every rule the package has is
// set to none, except the rules the file already sets to another severity, which keep theirs. Roslyn
// reads no wildcard or space-named category, so each rule needs its own line.
//
//   dotnet run --file rebuild/Tools/SonarConfig/SonarConfig.cs     (from the repository root, after a restore of rebuild/Sim)

using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.Diagnostics;

const string SimDir = "rebuild/Sim";
var configPath = Path.Combine(SimDir, "Sonar.globalconfig");

var version = Regex.Match(File.ReadAllText(Path.Combine(SimDir, "Sim.csproj")),
    "\"SonarAnalyzer.CSharp\" Version=\"([^\"]+)\"").Groups[1].Value;
var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
var dll = Path.Combine(packages, "sonaranalyzer.csharp", version, "analyzers", "SonarAnalyzer.CSharp.dll");
if (!File.Exists(dll)) throw new FileNotFoundException($"Restore {SimDir} first: no {dll}");

Type?[] types;
// Its code-fix types need Roslyn's Workspaces, which this tool doesn't load; the analyzers don't.
try { types = Assembly.LoadFrom(dll).GetTypes(); }
catch (ReflectionTypeLoadException e) { types = e.Types; }

var ids = new SortedSet<string>(StringComparer.Ordinal);
foreach (var type in types)
    if (type is not null && !type.IsAbstract && typeof(DiagnosticAnalyzer).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) != null)
        foreach (var descriptor in ((DiagnosticAnalyzer)Activator.CreateInstance(type)!).SupportedDiagnostics)
            ids.Add(descriptor.Id);

var lines = File.ReadAllLines(configPath);
var rule = new Regex(@"^dotnet_diagnostic\.(\S+)\.severity = (\S+)$");
var on = lines.Select(l => rule.Match(l)).Where(m => m.Success && m.Groups[2].Value != "none")
    .Select(m => m.Groups[1].Value).ToHashSet();
var missing = on.Where(id => !ids.Contains(id)).ToList();
if (missing.Count > 0) throw new InvalidOperationException($"Not in SonarAnalyzer {version}: {string.Join(", ", missing)}");

var head = lines.TakeWhile(l => !(rule.Match(l) is { Success: true } m && m.Groups[2].Value == "none"));
var off = ids.Where(id => !on.Contains(id)).Select(id => $"dotnet_diagnostic.{id}.severity = none");
File.WriteAllLines(configPath, head.Concat(off));
Console.WriteLine($"SonarAnalyzer {version}: {ids.Count} rules, {on.Count} on, {ids.Count - on.Count} off");
