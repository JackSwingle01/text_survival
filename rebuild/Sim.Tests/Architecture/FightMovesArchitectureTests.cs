using System.Text.RegularExpressions;

namespace Survival.Tests;

/// The fight moves are listed once, by Combat.Moves, and offered as verbs (Verbs.At's Fight): the page shows the
/// verbs, and the combat mind chooses among the moves. Neither lists them itself (#471).
public class FightMovesArchitectureTests
{
    static string Rebuild => Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;

    static string Code(string file) => CommentHygieneTests.CodeOnly(File.ReadAllText(Path.Combine(Rebuild, file)));

    /// Walking CombatAction's values, asking a move's refusal of Combat itself, or building a fight move.
    static readonly Regex Lists = new(@"GetValues<CombatAction>|Combat\.Refusal\(|Combat\.Actions\(|new Fight\(");

    /// The host builds the view and starts the moves; the script lists combat.actions as the view gives them.
    [Fact]
    public void ThePage_ListsNoFightMoveItself()
    {
        var host = Directory.EnumerateFiles(Path.Combine(Rebuild, "Web", "Host"), "*.cs").Select(f => Path.GetRelativePath(Rebuild, f));
        Assert.All(host, f => Assert.DoesNotMatch(Lists, Code(f)));
    }

    [Fact]
    public void TheCombatMind_ListsNoFightMoveItself()
    {
        string mind = Code(ArchitectureTests.SimFile("CombatAI.cs"));
        Assert.DoesNotMatch(Lists, mind);
        Assert.DoesNotMatch(new Regex(@"\bRefusal\("), mind);
    }
}
