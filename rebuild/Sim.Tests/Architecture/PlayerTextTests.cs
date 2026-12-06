namespace Survival.Tests;

/// What the player reads has no em dashes: a comma, colon or full stop says it plainer. Comments may use them.
/// Nor does it join facts with a middle dot: one fact to a line (documentation/ui-rules.md).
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

    /// Lines that still join facts with a middle dot, by file: the count only shrinks (documentation/ratchets.md, "middle-dot-facts").
    static readonly Dictionary<string, int> MiddleDotLines = new()
    {
        ["Web/Host/Observer.cs"] = 4,
        ["Web/Host/ViewBuilder.cs"] = 3,
        ["Web/App/wwwroot/observe.js"] = 3,
        ["Web/App/wwwroot/observe.html"] = 1,
        ["Web/App/wwwroot/main.js"] = 19,
        ["Web/App/wwwroot/map.js"] = 2,
    };

    [Fact]
    public void PlayerText_JoinsNoFactsWithMiddleDots()
    {
        string rebuild = Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;
        char sep = Path.DirectorySeparatorChar;
        var found = Roots.SelectMany(r => Directory.EnumerateFiles(Path.Combine(rebuild, r), "*", SearchOption.AllDirectories))
            .Where(f => Extensions.Contains(Path.GetExtension(f)) && !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .Select(f => (file: Path.GetRelativePath(rebuild, f).Replace(sep, '/'), lines: File.ReadLines(f)
                .Select((line, i) => (i, text: OutsideComments(line))).Where(x => x.text.Contains('·')).ToList()))
            .Where(x => x.lines.Count > 0 || MiddleDotLines.ContainsKey(x.file))
            .ToList();

        var over = found.Where(x => x.lines.Count > MiddleDotLines.GetValueOrDefault(x.file))
            .SelectMany(x => x.lines.Select(l => $"{x.file}:{l.i + 1}: {l.text.Trim()}")).ToList();
        Assert.True(over.Count == 0, "Facts joined with · in player-facing text (one fact to a line):\n" + string.Join("\n", over));

        var counts = found.ToDictionary(x => x.file, x => x.lines.Count);
        var fixedFiles = MiddleDotLines.Where(e => e.Value > counts.GetValueOrDefault(e.Key)).Select(e => e.Key).ToList();
        Assert.True(fixedFiles.Count == 0, "Fewer middle dots than MiddleDotLines allows; lower its count:\n" + string.Join("\n", fixedFiles));
    }

    /// A percent reads "70%" everywhere: Names.Pct writes it. The "P" format follows the culture, and the
    /// invariant culture the page and the CLI run in writes "70 %".
    [Fact]
    public void PlayerText_FormatsPercentsWithNamesPct()
    {
        string rebuild = Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;
        char sep = Path.DirectorySeparatorChar;
        var percentFormat = new System.Text.RegularExpressions.Regex(@":P\d*\}|""P\d*""");
        var found = new[] { "Sim", Path.Combine("Web", "Host"), "Cli" }
            .SelectMany(r => Directory.EnumerateFiles(Path.Combine(rebuild, r), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, text: OutsideComments(line))))
            .Where(x => percentFormat.IsMatch(x.text))
            .Select(x => $"{Path.GetRelativePath(rebuild, x.f)}:{x.i + 1}: {x.text.Trim()}")
            .ToList();
        Assert.True(found.Count == 0, "The culture's percent format (\"70 %\"); use Names.Pct:\n" + string.Join("\n", found));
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
