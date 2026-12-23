using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;

namespace Survival.Tests;

/// The decision record "Conditions are derived, never stored", held on the compiled code (ArchUnitNET, as
/// CapacityReadTests does): Conditions alone decides a blocking condition; effects run below it and never read it;
/// nothing saved is named for a condition or a tag; and the retired words stay out of the code.
public class ConditionsArchitectureTests
{
    static bool IsOrIsIn(IType t, Type of) => BodyTierTests.IsOrIsIn(t, of);

    /// What deciding a blocking condition takes: making a Condition, and reading who occupies a feature, which
    /// abilities a cache lets in, how long a carcass has lain still, or how wet or frozen bars a thing. Each as (declaring type, member name prefix).
    static readonly (Type Type, string Member)[] Decisions =
    [
        (typeof(Condition), ".ctor"),
        (typeof(Fauna), "Occupants("),
        (typeof(CacheRow), "get_LetsIn("),
        (typeof(Carcass), "get_LooseMinute("),
        (typeof(WetDef), "get_TinderLightsBelowLevel("),
        (typeof(WetDef), "get_WorkedBelowLevel("),
        (typeof(WetDef), "get_HeartDryBelowLevel("),
        (typeof(ItemWater), "get_Stiff("),
        (typeof(FreezingDef), "get_StiffFromLevel("),
    ];

    /// Reads that decide nothing: the loader checks the numbers, a record compares itself, and the driest first is only an order.
    static readonly string[] NoDecision = ["Content.", "WetDef.", "FreezingDef.", "ItemWater.", "Wetness.DriestFirst"];

    /// Each member of these types, other than Conditions' own, that makes a decision only Conditions makes,
    /// as "Type.Member: what it calls". Lambdas, local functions and iterators count as the member they are written in.
    static IEnumerable<string> DecisionsOutsideConditions(IEnumerable<IType> types)
    {
        foreach (var type in types.Where(t => !IsOrIsIn(t, typeof(Conditions)) && !IsOrIsIn(t, typeof(Condition)) && !IsOrIsIn(t, typeof(CacheRow))))
            foreach (var member in type.Members)
            {
                // A copy (`with { Clear = ... }`) adds the clearing verb to a condition Conditions made.
                var calls = member.MemberDependencies.OfType<MethodCallDependency>()
                    .Where(d => d.TargetMember.Name != ".ctor(Survival.Condition)")
                    .Where(d => Decisions.Any(x => IsOrIsIn(d.TargetMember.DeclaringType, x.Type) && d.TargetMember.Name.StartsWith(x.Member, StringComparison.Ordinal)))
                    .Select(d => $"{d.TargetMember.DeclaringType.Name}.{d.TargetMember.Name.Split((char)40)[0]}").ToHashSet();
                if (calls.Count == 0) continue;
                string typeName = type.FullName.StartsWith("Survival.") ? type.FullName["Survival.".Length..] : type.FullName;
                string found = $"{typeName}.{member.Name.Split('(')[0]}";
                if (!NoDecision.Any(n => found.StartsWith(n, StringComparison.Ordinal))) yield return $"{found}: {string.Join(", ", calls.Order(StringComparer.Ordinal))}";
            }
    }

    [Fact]
    public void OnlyConditions_DecidesABlockingCondition()
    {
        var found = DecisionsOutsideConditions(CapacityReadTests.Compiled.Value.Types.Where(t => !IsOrIsIn(t, typeof(ConditionsArchitectureTests))));
        Assert.True(!found.Any(), string.Join("\n", found.Select(f => $"{f} decides a condition. Ask Conditions (Of, Refusal, Blocked, Occupied) instead")));
    }

    /// Deliberately breaching: each decides a condition outside Conditions.
    static class BreachingSample
    {
        public static Condition Made() => new(ConditionKind.Shut, "shut", true);
        public static bool LetsIn(CacheRow row) => row.LetsIn.HasFlag(Ability.Hands);
        public static bool TooWet(ItemWater water) => water.WetLevel >= Wetness.Def.WorkedBelowLevel;
        public static int Occupied(World w, LocationFeature t) => new[] { t }.Sum(f => Fauna.Occupants(w, f, AgentId.Player).Count);
    }

    [Fact]
    public void ADecisionOutsideConditions_IsFound_UnderTheMemberItIsWrittenIn()
    {
        static string Sample(string m) => $"Tests.ConditionsArchitectureTests+BreachingSample.{m}";
        Assert.Equal([Sample("LetsIn: CacheRow.get_LetsIn"), Sample("Made: Condition..ctor"), Sample("Occupied: Fauna.Occupants"), Sample("TooWet: WetDef.get_WorkedBelowLevel")],
            DecisionsOutsideConditions(CapacityReadTests.Compiled.Value.Types.Where(t => IsOrIsIn(t, typeof(BreachingSample)))).Order(StringComparer.Ordinal));
    }

    /// The effects layer: stored and stepped on bodies and things (Effects/, ItemEffects.cs).
    static readonly Type[] EffectTypes = [typeof(Effects), typeof(ItemEffects), typeof(EffectKind), typeof(BodyEffect), typeof(EffectHolder),
        typeof(HeldEffect), typeof(EffectDrive), typeof(EffectGrowth), typeof(GrowthDef), typeof(FreezingDef), typeof(GrowthStep), typeof(AirBand),
        typeof(EffectDef), typeof(NauseaDef)];

    static readonly Type[] ConditionTypes = [typeof(Conditions), typeof(Condition), typeof(ConditionKind)];

    static IEnumerable<string> ReadsOfConditions(IEnumerable<IType> types) =>
        types.SelectMany(t => t.Dependencies.Where(d => ConditionTypes.Any(c => IsOrIsIn(d.Target, c))).Select(d => $"{t.Name} -> {d.Target.Name}")).Distinct();

    [Fact]
    public void Effects_NeverDependOnConditions()
    {
        var effects = CapacityReadTests.Compiled.Value.Types.Where(t => EffectTypes.Any(e => IsOrIsIn(t, e))).ToList();
        Assert.True(effects.Count >= EffectTypes.Length, $"found only {effects.Count} effect types");
        var reads = ReadsOfConditions(effects).ToList();
        Assert.True(reads.Count == 0, "Effects are stepped below conditions and never read them:\n" + string.Join("\n", reads));
        Assert.NotEmpty(ReadsOfConditions(CapacityReadTests.Compiled.Value.Types.Where(t => IsOrIsIn(t, typeof(BreachingSample)))));
    }

    /// Every blocking condition is on in play and in tests (#468): no switch turns one off, on the world or anywhere.
    [Fact]
    public void NoGateSwitch_Remains()
    {
        var gates = typeof(World).Assembly.GetTypes().Where(t => t.Name is "Gate" or "Access" or "AccessGate")
            .Select(t => t.FullName!)
            .Concat(typeof(World).GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static)
                .Where(m => m.Name.Contains("Gate", StringComparison.Ordinal)).Select(m => $"World.{m.Name}"))
            .ToList();
        Assert.True(gates.Count == 0, "Conditions are always on:\n" + string.Join("\n", gates));
    }

    // ---- nothing saved is a condition ----

    /// The conditions' names, and the retired tags; whole words of an identifier, so a Stage is not a tag.
    static readonly Regex ConditionField = new(@"(Buried|Shut|Occupied|Occupant|FrozenIn|Tag|Tags)(?=[A-Z_]|$)");

    [Fact]
    public void NoSavedType_HasAFieldNamedForAConditionOrATag()
    {
        var saved = Save.Describe(typeof(World), new System.Text.Json.JsonSerializerOptions { TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() })
            .Split('\n').Where(l => l.Contains(" object ")).ToList();
        Assert.Contains(saved, l => l.StartsWith("Survival.TileState ") && l.Contains("SnowFallenWhenDugM:"));
        var named = saved.SelectMany(l => l[(l.IndexOf(" object ") + " object ".Length)..].Split(',')
                .Select(p => p.Split(':')[0]).Where(p => ConditionField.IsMatch(p)).Select(p => $"{l.Split(' ')[0]}.{p}")).ToList();
        Assert.True(named.Count == 0, "A condition is read off the world, never stored (decision record 'Conditions are derived, never stored'):\n" + string.Join("\n", named));
        Assert.Matches(ConditionField, "IsBuried");
        Assert.DoesNotMatch(ConditionField, "Stage");
    }

    // ---- retired words ----

    /// GLOSSARY.md retired them: a condition, not a tag; occupied, not guarded; and Contest is no verb (an encounter clears Occupied).
    static readonly Regex Retired = new(@"\b(tags?|tagged|tagging|guard|guards|guarded|guarding|contests|contested|contesting)\b", RegexOptions.IgnoreCase);

    static readonly string[] CodeExtensions = [".cs", ".js", ".mjs", ".html", ".json"];

    [Fact]
    public void TagGuardedAndContestAsAVerb_StayOutOfTheCode()
    {
        string rebuild = Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;
        char sep = Path.DirectorySeparatorChar;
        // These two name the words to keep out.
        string[] naming = [Path.Combine("Sim.Tests", "Architecture", nameof(ConditionsArchitectureTests) + ".cs"), Path.Combine("Sim.Tests", "Architecture", "WhereThingsGoTests.cs")];
        var found = Directory.EnumerateFiles(rebuild, "*", SearchOption.AllDirectories)
            .Where(f => CodeExtensions.Contains(Path.GetExtension(f)) && !naming.Contains(Path.GetRelativePath(rebuild, f))
                     && !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}node_modules{sep}")
                     && !f.Contains($"{sep}_framework{sep}"))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (f, i, line)))
            .Where(x => Retired.IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(rebuild, x.f)}:{x.i + 1}: {x.line.Trim()}")
            .ToList();
        Assert.True(found.Count == 0, "Say condition, occupied, and an encounter (GLOSSARY.md):\n" + string.Join("\n", found));
    }
}
