namespace Survival.Tests;

/// What the player reads has no em dashes: a comma, colon or full stop says it plainer. Comments may use them.
public class PlayerTextTests
{
    static readonly string[] Roots = ["Sim", Path.Combine("Web", "Host"), Path.Combine("Web", "App", "wwwroot")];
    static readonly string[] Extensions = [".cs", ".json", ".js", ".html"];

    [Fact]
    public void PlayerText_HasNoEmDashes()
    {
        string rebuild = Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;
        char sep = Path.DirectorySeparatorChar;
        var found = Roots.SelectMany(r => Directory.EnumerateFiles(Path.Combine(rebuild, r), "*", SearchOption.AllDirectories))
            .Where(f => Extensions.Contains(Path.GetExtension(f)) && !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, text: OutsideComments(line))))
            .Where(x => x.text.Contains('—'))
            .Select(x => $"{Path.GetRelativePath(rebuild, x.f)}:{x.i + 1}: {x.text.Trim()}")
            .ToList();
        Assert.True(found.Count == 0, "Em dashes in player-facing text:\n" + string.Join("\n", found));
    }

    /// The line before any comment: a line comment, or a line inside a block comment.
    static string OutsideComments(string line)
    {
        string t = line.TrimStart();
        if (t.StartsWith("//") || t.StartsWith("/*") || t.StartsWith('*')) return "";
        int at = line.IndexOf(" //", StringComparison.Ordinal);
        return at < 0 ? line : line[..at];
    }
}
