using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Survival.Tests;

/// Sim.csproj makes a switch expression that misses a case an error (CS8509), so a new enum value fails
/// to build everywhere it is not handled. A catch-all arm (`_ =>` or `var x =>`, with no `when`) on an
/// enum switch hides that: the new value takes the catch-all's result, or its throw at run time. Only the
/// compiler's semantic model knows a switch's governing type, so this reads the Sim through Roslyn.
public class EnumCatchAllTests
{
    /// Enum switch expressions with a catch-all arm, by file and member: how many the member has, and the
    /// enums they switch on.
    static readonly Dictionary<string, (int Count, string Why)> EnumCatchAll = new()
    {
        ["Body.cs:ClothingReduction"] = (1, "DamageType"),
        ["Body.cs:Covers"] = (1, "EquipSlot"),
        ["Body.cs:CrippledBy"] = (1, "Faculty"),
        ["Body.cs:NaturalAbsorption"] = (1, "DamageType"),
        ["Body.cs:TargetOrgan"] = (1, "BodyTarget"),
        ["Body.cs:TargetRegion"] = (2, "BodyTarget"),
        ["Body.cs:WoundBleeding"] = (1, "TissueKind"),
        ["BodyTiers.cs:LayerPct"] = (3, "TissueKind, BodyFunction"),
        ["BodyTiers.cs:Of"] = (1, "Faculty"),
        ["Carcass.cs:BareHandsPct"] = (1, "Resource"),
        ["Carcass.cs:MinimumKg"] = (1, "Resource"),
        ["Clues.cs:Holds"] = (1, "ClueWhen"),
        ["Clues.cs:WeightedPool"] = (1, "ClueKind"),
        ["Combat.cs:Awareness"] = (1, "FighterState"),
        ["Combat.cs:DefenceChance"] = (1, "FighterState"),
        ["Combat.cs:DetectionChance"] = (1, "Awareness"),
        ["Combat.cs:OpeningAlertnessLevel"] = (1, "Awareness"),
        ["Combat.cs:OpeningState"] = (1, "Awareness"),
        ["Combat.cs:Place"] = (1, "Formation"),
        ["Combat.cs:Refusal"] = (1, "CombatAction"),
        ["Combat.cs:TypeOf"] = (1, "WeaponClass"),
        ["CombatAI.cs:Morale"] = (1, "MoraleEvent"),
        ["CombatAI.cs:NextState"] = (1, "FighterState"),
        ["CombatAI.cs:PlayerState"] = (1, "CombatAction"),
        ["CombatAI.cs:RoundMorale"] = (1, "FighterState"),
        ["CombatAI.cs:StateAllows"] = (1, "FighterState"),
        ["CombatAftermath.cs:FearAfter"] = (1, "CombatResult"),
        ["CombatAftermath.cs:Mirror"] = (1, "CombatResult"),
        ["Content.Tables.cs:HerdBehaviorProblem"] = (1, "Role"),
        ["Crippled.cs:Phrase"] = (1, "CrippledBy"),
        ["Crippled.cs:Prefix"] = (1, "Faculty"),
        ["Deprivations.cs:Severity"] = (1, "Deprivation"),
        ["Fauna.cs:ActivityPct"] = (1, "ActivityPattern"),
        ["Fire.cs:StartOdds"] = (1, "ToolType"),
        ["Ground.cs:PoreCapacityPct"] = (1, "SurfaceMaterial"),
        ["Injuries.cs:InjuryFor"] = (1, "DamageType"),
        ["Injuries.cs:SetCondition"] = (1, "TissueKind"),
        ["Map.cs:Blocked"] = (1, "EdgeType"),
        ["Map.cs:Describe"] = (1, "Cave"),
        ["Map.cs:LandformOf"] = (2, "Cave, Terrain"),
        ["Map.cs:Step"] = (1, "Direction"),
        ["Names.cs:Wound"] = (1, "InjuryKind"),
        ["Narration.cs:Change"] = (1, "ChangeKind"),
        ["Narration.cs:EncounterResult"] = (1, "CombatResult"),
        ["Narration.cs:Of"] = (1, "WashedIn"),
        ["Narration.cs:Reading"] = (1, "TrafficPattern"),
        ["Needs.cs:Needs"] = (1, "Stat"),
        ["Needs.cs:PlanFor"] = (3, "Stat"),
        ["Npc.cs:CookMinutes"] = (1, "Via"),
        ["Npc.cs:HoldFor"] = (1, "Via"),
        ["Npc.cs:InHand"] = (1, "Stat"),
        ["Npc.cs:Of"] = (1, "ResourceCategory"),
        ["Npc.cs:OfferFor"] = (1, "Via"),
        ["Npc.cs:Pursue"] = (1, "Stat"),
        ["Pools.cs:PlacementHeightM"] = (1, "StockKind"),
        ["Population.cs:RenewalOf"] = (1, "Species"),
        ["Priorities.cs:this[]"] = (1, "Stat"),
        ["Scent.cs:Offset"] = (1, "WindDirection"),
        ["Shelter.cs:Cap"] = (1, "ShelterStat"),
        ["Shelter.cs:Effectiveness"] = (1, "ShelterStat"),
        ["Shelter.cs:Level"] = (1, "ShelterStat"),
        ["Sim.cs:FallingName"] = (1, "Precipitation"),
        ["Stations.cs:SlowedBy"] = (1, "Precipitation"),
        ["Verbs.cs:At"] = (1, "ConditionKind"),
        ["Weather.cs:PhaseOf"] = (1, "WeatherCondition"),
        ["Weather.cs:Precipitation"] = (1, "WeatherCondition"),
        ["Weather.cs:SeasonalRanges"] = (1, "Season"),
        ["Weather.cs:Sunlight"] = (1, "WeatherCondition"),
        ["Weather.cs:SunriseHour"] = (1, "Season"),
        ["Weather.cs:SunsetHour"] = (1, "Season"),
        ["Weather.cs:VisibilityFactor"] = (1, "WeatherCondition"),
        ["Wetness.cs:FallingPerMinute"] = (1, "Precipitation"),
        ["Work.cs:FocusCategory"] = (1, "ForageFocus"),
    };

    /// Sim.csproj's ImplicitUsings, which the SDK writes into obj/ at build time.
    static readonly string ImplicitUsings = string.Concat(
        new[] { "System", "System.Collections.Generic", "System.IO", "System.Linq", "System.Net.Http", "System.Threading", "System.Threading.Tasks" }
            .Select(n => $"global using global::{n};\n"));

    [Fact]
    public void EnumSwitches_HaveNoCatchAllArm()
    {
        var parse = new CSharpParseOptions(LanguageVersion.Latest);
        var trees = ArchitectureTests.SimFiles().AsParallel().AsOrdered()
            .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), parse, path: f))
            .Append(CSharpSyntaxTree.ParseText(ImplicitUsings, parse))
            .ToList();
        string runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = Directory.EnumerateFiles(runtimeDir, "*.dll")
            .Where(IsManagedAssembly)
            .Select(f => MetadataReference.CreateFromFile(f));
        var compilation = CSharpCompilation.Create("Sim", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var found = trees.Where(t => t.FilePath != "").AsParallel().SelectMany(tree =>
        {
            var model = compilation.GetSemanticModel(tree);
            return tree.GetRoot().DescendantNodes().OfType<SwitchExpressionSyntax>()
                .Select(sw => (Switch: sw, CatchAll: sw.Arms.FirstOrDefault(a => a.WhenClause == null && IsCatchAll(a.Pattern))))
                .Where(x => x.CatchAll != null)
                .Select(x => (File: Path.GetFileName(tree.FilePath), Member: MemberName(x.Switch),
                    Line: x.CatchAll!.GetLocation().GetLineSpan().StartLinePosition.Line + 1, Arm: x.CatchAll.ToString().Split('\n')[0].Trim(),
                    Type: model.GetTypeInfo(x.Switch.GoverningExpression).Type, Governing: x.Switch.GoverningExpression.ToString()))
                .ToList();
        }).ToList();

        var unbound = found.Where(f => f.Type is null or { TypeKind: TypeKind.Error })
            .Select(f => $"{f.File}:{f.Line}: the switch's governing type did not resolve ({f.Governing})").ToList();
        Assert.True(unbound.Count == 0, "The check's compilation of the Sim is missing something (a reference or a using):\n" + string.Join("\n", unbound));

        var hits = found.Where(f => f.Type!.TypeKind == TypeKind.Enum)
            .OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Line)
            .Select(f => (File: $"{f.File}:{f.Member}", f.Line, Text: $"{f.Type!.Name}: {f.Arm}"));
        var problems = WhereThingsGoTests.CountRatchet(hits, EnumCatchAll, nameof(EnumCatchAll), "enum switch catch-alls",
            "Name every enum value the catch-all stood for in explicit arms (grouped with `or`), so a new value fails to build (CS8509)");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    static bool IsCatchAll(PatternSyntax pattern) => pattern switch
    {
        DiscardPatternSyntax => true,
        VarPatternSyntax { Designation: SingleVariableDesignationSyntax or DiscardDesignationSyntax } => true,
        _ => false,
    };

    /// The member a switch sits in: a local function or lambda counts as the member around it.
    static string MemberName(SyntaxNode node) => node.Ancestors().OfType<MemberDeclarationSyntax>().First() switch
    {
        MethodDeclarationSyntax m => m.Identifier.Text,
        PropertyDeclarationSyntax p => p.Identifier.Text,
        ConstructorDeclarationSyntax c => c.Identifier.Text,
        OperatorDeclarationSyntax o => "operator " + o.OperatorToken.Text,
        ConversionOperatorDeclarationSyntax c => "operator " + c.Type,
        IndexerDeclarationSyntax => "this[]",
        FieldDeclarationSyntax f => f.Declaration.Variables.First().Identifier.Text,
        BaseTypeDeclarationSyntax t => t.Identifier.Text,
        var other => throw new InvalidOperationException($"No member name for a switch in {other.Kind()}"),
    };

    static bool IsManagedAssembly(string path)
    {
        using var stream = File.OpenRead(path);
        using var pe = new System.Reflection.PortableExecutable.PEReader(stream);
        return pe.HasMetadata;
    }
}
