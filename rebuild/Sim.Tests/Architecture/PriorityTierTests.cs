using System.Text.RegularExpressions;

namespace Survival.Tests;

/// Every stat's tiers, Critical with the rest, are read once from the body in Priorities: a species may give its body's
/// numbers through its SpeciesTable row, never a tier of its own. A rule that asks what kind of agent it is, a herd's cohesion,
/// prey or predator, hands, a named species, is a special tier for some kinds alone.
public class PriorityTierTests
{
    static readonly Regex KindRead = new(@"\bFauna\.|\bCohesion\b|\bSpecies\.[A-Z]|\bBehavior|\bHasHands\b|\bLivesTheFullBody\b|\bkind\s*==|==\s*Species\b");

    [Fact]
    public void ATiersRule_ReadsTheBody_NeverTheKindOfAgent()
    {
        var path = Path.Combine(ArchitectureTests.SimSourceDir(), "Minds", "Priorities.cs");
        var code = CommentHygieneTests.CodeOnly(File.ReadAllText(path));
        var found = KindRead.Matches(code).Select(m => code.Split('\n')[code.AsSpan(0, m.Index).Count('\n')].Trim()).ToList();
        Assert.True(found.Count == 0, "Priorities reads the kind of agent:\n" + string.Join("\n", found));
    }

    /// Each stat's Critical line is crossed by its body alone: two kinds with the same body reading are at the same tier.
    [Fact]
    public void CompanyIsNeverCritical_ForAnyKind()
    {
        foreach (var pct in new[] { 0.0, 0.1, 0.24 })
            Assert.Equal(Priority.Need, Priorities.CompanyPriority(pct, seeingTo: false));
    }
}
