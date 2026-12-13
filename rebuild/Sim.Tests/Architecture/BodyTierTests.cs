using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;

namespace Survival.Tests;

/// A body is read in tiers, each reading only the ones below it (Sim/Body/BodyTiers/; the decision record "A body
/// is read in tiers, and the world reads only its faculties"). Read from the compiled code (ArchUnitNET):
/// capacities do not depend on faculties, faculties do not depend on fitness, and nothing in the tiers reads
/// Body, the interface over them, so no tier reaches a higher one through it. There are no cycles among them.
/// The screen alone reads a body's capacities, blood and breath, through BodyReadOut.
public class BodyTierTests
{
    /// The capacities are private to the faculties, so no test can name them; found by name, and listed before
    /// Faculties, so a type inside them is theirs (TierOf takes the first tier a type is or is in).
    internal static readonly Type CapacitiesType = typeof(Faculties).GetNestedType("Capacities", BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("Faculties has no nested Capacities");

    /// The tiers, lowest first. Types of one rank are read beside each other, and neither reads the other.
    static readonly (Type Tier, int Rank)[] Tiers =
    [
        (typeof(TissueReads), 0),
        (typeof(BloodAndBreath), 1),
        (CapacitiesType, 2),
        (typeof(Faculties), 3),
        (typeof(Alive), 3),
        (typeof(Fitness), 4),
        (typeof(Body), 5),
    ];

    /// The body's own code: its tiers, and the screen's read-out of them.
    internal static readonly Type[] TheBodysTypes = [.. Tiers.Select(t => t.Tier), typeof(BodyReadOut)];

    /// The type itself or one the compiler made inside it (a lambda's closure). A by-ref type is its element.
    internal static bool IsOrIsIn(IType t, Type of) =>
        t.FullName.TrimEnd('&') == of.FullName || t.FullName.StartsWith(of.FullName + "+", StringComparison.Ordinal);

    static string Short(Type t) => t.Name;

    static Type? TierOf(IType t, IReadOnlyList<(Type Tier, int Rank)> tiers) => tiers.Select(x => x.Tier).FirstOrDefault(x => IsOrIsIn(t, x));

    /// Every dependency of one tier on another, as (from, the member it is in or "(type)", to).
    static IEnumerable<(Type From, string Member, Type To)> TierDependencies(IEnumerable<IType> types, IReadOnlyList<(Type Tier, int Rank)> tiers)
    {
        foreach (var type in types)
        {
            if (TierOf(type, tiers) is not Type from) continue;
            foreach (var d in type.Dependencies)
                if (TierOf(d.Target, tiers) is Type to && to != from)
                    yield return (from, (d as IMemberTypeDependency)?.OriginMember.Name.Split('(')[0] ?? "(type)", to);
            foreach (var member in type.Members)
                foreach (var d in member.MemberDependencies)
                    if (TierOf(d.Target, tiers) is Type to && to != from) yield return (from, member.Name.Split('(')[0], to);
        }
    }

    /// Every dependency of a tier type on a tier of its rank or above, as "Tier.Member -> Tier".
    internal static IEnumerable<string> Breaches(IEnumerable<IType> types, IReadOnlyList<(Type Tier, int Rank)> tiers)
    {
        int RankOf(Type tier) => tiers.First(x => x.Tier == tier).Rank;
        return TierDependencies(types, tiers).Where(d => RankOf(d.To) >= RankOf(d.From))
            .Select(d => $"{Short(d.From)}.{d.Member} -> {Short(d.To)}");
    }

    /// The tier-to-tier edges, every dependency counted, listed or not.
    static IEnumerable<(string From, string To)> Edges(IEnumerable<IType> types, IReadOnlyList<(Type Tier, int Rank)> tiers) =>
        TierDependencies(types, tiers).Select(d => (Short(d.From), Short(d.To)));

    /// Each cycle as "A -> B -> A", from a depth-first walk over the edges.
    internal static List<string> Cycles(IEnumerable<(string From, string To)> edges)
    {
        var next = edges.Distinct().GroupBy(e => e.From).ToDictionary(g => g.Key, g => g.Select(e => e.To).Order(StringComparer.Ordinal).ToList());
        var cycles = new List<string>();
        var done = new HashSet<string>();
        var path = new List<string>();
        void Walk(string node)
        {
            int at = path.IndexOf(node);
            if (at >= 0) { cycles.Add(string.Join(" -> ", path.Skip(at).Append(node))); return; }
            if (!done.Add(node)) return;
            path.Add(node);
            foreach (var to in next.GetValueOrDefault(node) ?? []) Walk(to);
            path.RemoveAt(path.Count - 1);
        }
        foreach (var node in next.Keys.Order(StringComparer.Ordinal)) Walk(node);
        return cycles;
    }

    static IEnumerable<IType> AllTypes => CapacityReadTests.Compiled.Value.Types;

    const string TierFix = "A tier reads only the tiers below it (Sim/Body/BodyTiers/): move the read down, or the formula up";

    static List<string> TierProblems(IEnumerable<string> breaches, IEnumerable<string> listed) =>
        WhereThingsGoTests.SetRatchet(breaches.Distinct().Select(b => (b, $"{b} reads a tier of its rank or above")),
            listed.ToDictionary(k => k, _ => ""), nameof(TierBreachesToday), TierFix);

    [Fact]
    public void EachTier_ReadsOnlyTheTiersBelowIt_ButTheListedBreaches()
    {
        var problems = TierProblems(Breaches(AllTypes, Tiers), TierBreachesToday);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void TheTiers_HaveNoCycles()
    {
        var cycles = Cycles(Edges(AllTypes, Tiers));
        Assert.True(cycles.Count == 0, string.Join("\n", cycles));
    }

    /// What reads a tier of its rank or above today. Only shrinks.
    static readonly string[] TierBreachesToday = [];

    /// Deliberately breaching tiers: the low one reads the high one through a lambda and an in parameter.
    static class SampleLow
    {
        public static int ThroughALambda(IEnumerable<int> xs) => xs.Sum(x => SampleHigh.Read(x));
        public static int ThroughAnInParameter(in SampleHighValue v) => v.X;
    }
    static class SampleHigh
    {
        public static int Read(int x) => SampleLowValue.Same(x);
    }
    readonly record struct SampleHighValue(int X);
    static class SampleLowValue
    {
        public static int Same(int x) => x;
        public static int Back() => SampleHigh.Read(0);
    }

    static readonly (Type, int)[] SampleTiers =
        [(typeof(SampleLow), 0), (typeof(SampleLowValue), 0), (typeof(SampleHigh), 1), (typeof(SampleHighValue), 1)];

    static IEnumerable<IType> SampleTypes => AllTypes.Where(t => SampleTiers.Any(s => IsOrIsIn(t, s.Item1)));

    [Fact]
    public void AReadOfAHigherTier_IsFound_ThroughALambdaAndAnInParameter()
    {
        var breaches = Breaches(SampleTypes, SampleTiers).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["SampleLow.ThroughALambda -> SampleHigh", "SampleLow.ThroughAnInParameter -> SampleHighValue",
            "SampleLowValue.Back -> SampleHigh"], breaches);
        Assert.Single(TierProblems(breaches, breaches.Skip(1)), p => p.StartsWith(breaches[0], StringComparison.Ordinal));
        Assert.Single(TierProblems(breaches, [.. breaches, "Gone.Member -> SampleHigh"]), p => p.StartsWith("Gone.Member -> SampleHigh is fixed", StringComparison.Ordinal));
    }

    [Fact]
    public void ACycle_IsFound()
    {
        Assert.Contains("SampleHigh -> SampleLowValue -> SampleHigh", Cycles(Edges(SampleTypes, SampleTiers)));
    }

    // The read-out.

    /// The screen's members that show a body's capacities, blood and breath: the health panel, its chips and the effects' tips.
    static readonly string[] ReadOutCallers = ["Web.ViewBuilder.Alerts", "Web.ViewBuilder.BodyOf", "Web.ViewBuilder.EffectLines"];

    internal static IEnumerable<string> ReadOutCalls(IEnumerable<IType> types)
    {
        foreach (var type in types.Where(t => !TheBodysTypes.Any(b => IsOrIsIn(t, b))))
            foreach (var member in type.Members)
                if (member.MemberDependencies.Any(IsTheReadOut))
                {
                    string typeName = type.FullName.StartsWith("Survival.", StringComparison.Ordinal) ? type.FullName["Survival.".Length..] : type.FullName;
                    yield return $"{typeName}.{member.Name.Split('(')[0]}";
                }
    }

    /// BodyReadOut, or the faculties' read-out behind it.
    static bool IsTheReadOut(IMemberTypeDependency d) => IsOrIsIn(d.Target, typeof(BodyReadOut))
        || (d is IMemberMemberDependency call && IsOrIsIn(d.Target, typeof(Faculties)) && call.TargetMember.Name.StartsWith(nameof(Faculties.ReadOut) + "(", StringComparison.Ordinal));

    static List<string> ReadOutProblems(IEnumerable<string> calls) =>
        WhereThingsGoTests.SetRatchet(calls.Distinct().Select(c => (c, $"{c} calls BodyReadOut")),
            ReadOutCallers.ToDictionary(k => k, _ => ""), nameof(ReadOutCallers),
            "BodyReadOut is the screen's alone: read a faculty instead (Body.Speed, Body.Strength, Body.Dexterity, Body.Perception)");

    /// Every call but this rule's own class, which names the type to look for it.
    [Fact]
    public void OnlyTheScreen_CallsTheReadOut()
    {
        var problems = ReadOutProblems(ReadOutCalls(AllTypes.Where(t => t.FullName != typeof(BodyTierTests).FullName && !IsOrIsIn(t, typeof(ReadOutSample)))));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    static class ReadOutSample
    {
        public static double Moving(BodyState b) => BodyReadOut.Of(b)[0].Pct;
        public static double BehindIt(BodyState b) => Faculties.ReadOut(b)[0].Pct;
    }

    [Fact]
    public void AnyOtherCallOfTheReadOut_Fails()
    {
        var calls = ReadOutCalls(AllTypes.Where(t => IsOrIsIn(t, typeof(ReadOutSample)))).ToList();
        Assert.Equal(["Tests.BodyTierTests+ReadOutSample.BehindIt", "Tests.BodyTierTests+ReadOutSample.Moving"], calls.Order(StringComparer.Ordinal));
        Assert.Contains("Tests.BodyTierTests+ReadOutSample.Moving calls BodyReadOut. BodyReadOut is the screen's alone: read a faculty instead (Body.Speed, Body.Strength, Body.Dexterity, Body.Perception)",
            ReadOutProblems(calls));
    }

    // The effects' body-function table.

    /// The tests that read EffectDef.BodyFunctions to check the tiers' arithmetic against it.
    static readonly string[] BodyFunctionsReaders = ["EffectsPropertyTests.Readouts_AreSeverityScaledSumsOfTheTable"];

    /// Each member outside the body's types that reads EffectDef.BodyFunctions, as "Type.Member".
    internal static IEnumerable<string> BodyFunctionsReads(IEnumerable<IType> types)
    {
        foreach (var type in types.Where(t => !TheBodysTypes.Any(b => IsOrIsIn(t, b)) && !IsOrIsIn(t, typeof(EffectDef))))
            foreach (var member in type.Members)
                if (member.MemberDependencies.OfType<IMemberMemberDependency>().Any(d =>
                        IsOrIsIn(d.Target, typeof(EffectDef)) && d.TargetMember.Name == "get_" + nameof(EffectDef.BodyFunctions) + "()"))
                {
                    string typeName = type.FullName.StartsWith("Survival.", StringComparison.Ordinal) ? type.FullName["Survival.".Length..] : type.FullName;
                    typeName = typeName.Split('+')[0];
                    yield return $"{typeName}.{member.Name.Split('(')[0]}";
                }
    }

    static List<string> BodyFunctionsProblems(IEnumerable<string> reads) =>
        WhereThingsGoTests.SetRatchet(reads.Distinct().Select(c => (c, $"{c} reads EffectDef.BodyFunctions")),
            BodyFunctionsReaders.ToDictionary(k => k, _ => ""), nameof(BodyFunctionsReaders),
            "An effect's body functions are read by the body's tiers alone: read a faculty instead (Body.Speed, Body.Strength, Body.Dexterity, Body.Perception)");

    [Fact]
    public void OnlyTheBodysTypes_ReadAnEffectsBodyFunctions()
    {
        var problems = BodyFunctionsProblems(BodyFunctionsReads(AllTypes.Where(t => !IsOrIsIn(t, typeof(BodyFunctionsSample)))));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    static class BodyFunctionsSample
    {
        public static int Reading(EffectDef def) => def.BodyFunctions.Count;
    }

    [Fact]
    public void AnyOtherReadOfBodyFunctions_Fails()
    {
        var reads = BodyFunctionsReads(AllTypes.Where(t => IsOrIsIn(t, typeof(BodyFunctionsSample)))).ToList();
        Assert.Equal(["Tests.BodyTierTests.Reading"], reads);
        Assert.Single(BodyFunctionsProblems(reads), p => p.StartsWith("Tests.BodyTierTests.Reading reads EffectDef.BodyFunctions", StringComparison.Ordinal));
    }
}
