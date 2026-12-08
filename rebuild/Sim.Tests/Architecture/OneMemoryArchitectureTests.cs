using System.Text.RegularExpressions;

namespace Survival.Tests;

/// Every mind, the planner and perception (Memories) reach what an agent knows only through IMemory: none names a person's
/// Memory's fields, casts to one implementation or names a view or sensing kept for one kind of agent (spec 2026-12-07-one-mind-for-every-agent).
public class OneMemoryArchitectureTests
{
    /// The two implementations, and Sight, which caches a person's view on their Memory.
    static readonly string[] Implementations = ["Memory.cs", "NativeMemory.cs", "IMemory.cs", "SeenFood.cs", "Sight.cs"];

    static readonly (string Pattern, string Why)[] Forbidden =
    [
        (@"\.(Places|Explored|SearchHours|Discovered)\b", "a person's Memory's fields: read IMemory"),
        (@"\bMemory\.Of\(", "the full Memory: read IMemory (Memories.Of)"),
        (@"\b(as|is) (Native)?Memory\b|\((Native)?Memory\)", "a check of which memory it has"),
        (@"\b(AnimalView|MemoryView|Sensed|SensedKind)\b", "a view or sensing of one kind of agent"),
        (@"\bSightings\s*\?\?=|\.Sightings\s*=", "writing sightings past the interface's writes"),
    ];

    static IEnumerable<string> MindFiles() => ArchitectureTests.SimFiles().Where(f =>
        (f.Contains($"{Path.DirectorySeparatorChar}Minds{Path.DirectorySeparatorChar}") || f.Contains($"{Path.DirectorySeparatorChar}Fauna{Path.DirectorySeparatorChar}"))
        && !Implementations.Contains(Path.GetFileName(f)));

    [Fact]
    public void MindsAndThePlanner_KnowTheWorldOnlyThroughIMemory()
    {
        var found = new List<string>();
        foreach (var file in MindFiles())
        {
            var code = CommentHygieneTests.CodeOnly(File.ReadAllText(file));
            foreach (var (pattern, why) in Forbidden)
                foreach (Match m in Regex.Matches(code, pattern))
                    found.Add($"{Path.GetFileName(file)}: '{m.Value}' ({why})");
        }
        Assert.True(found.Count == 0, string.Join("\n", found));
    }

    [Fact]
    public void TheMindsFilesAreFound() => Assert.Contains(MindFiles(), f => Path.GetFileName(f) is "Deciding.cs" or "Forecasts.cs" or "Planner.cs" or "Memories.cs");
}
