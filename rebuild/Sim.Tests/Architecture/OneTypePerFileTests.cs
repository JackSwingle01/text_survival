using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Survival.Tests;

/// Each type in the rebuild has a file of its own, named for it, so the folder tree is the map of the code;
/// related types share a folder, not a file. Enums and records with no body may stay beside the type they
/// serve: a closed family of one-line records reads best as one list. A partial type is one type, whichever
/// files hold its parts. Test projects are exempt.
public class OneTypePerFileTests
{
    /// Files that hold more than one counted type, by path from `rebuild/`: how many types over one, and which.
    static readonly Dictionary<string, (int Count, string Why)> MultiTypeFiles = new()
    {
        ["Sim/Animals/Fauna.cs"] = (1, "Fauna"),
        ["Sim/Animals/Species.cs"] = (1, "SpeciesTable"),
        ["Sim/Body/Body.cs"] = (4, "Region, BodyState, DamageResult, Body"),
        ["Sim/Body/BodySurvival.cs"] = (3, "SurvivalDelta, HeatBalance, Body"),
        ["Sim/Body/BodyTiers.cs"] = (5, "BloodAndBreath, Faculties, Fitness, Alive, BodyReadOut"),
        ["Sim/Body/Effects.cs"] = (3, "EffectDrive, EffectDef, Effects"),
        ["Sim/Body/Injuries.cs"] = (2, "InjuryHealing, Body"),
        ["Sim/Body/Remedies.cs"] = (1, "Remedies"),
        ["Sim/Combat/Combat.cs"] = (4, "Fighter, CombatUnit, Encounter, Combat"),
        ["Sim/Combat/CombatObserver.cs"] = (1, "Combat"),
        ["Sim/Content/Content.cs"] = (4, "SiteFeature, SiteWater, ContentOverrides, Content"),
        ["Sim/Core/Activity.cs"] = (3, "ActivityDef, ActivityDef<T>, Activities"),
        ["Sim/Core/Agent.cs"] = (2, "Agent, Agents"),
        ["Sim/Core/Ids.cs"] = (17, "TileId, TileIdConverter, AgentIdConverter, FireId, FireIdConverter, RackId, RackIdConverter, EdgeId, EdgeIdConverter, StreamName, StreamNameConverter, PoolId, PoolIdConverter, CacheId, CacheIdConverter, SnareId, SnareIdConverter"),
        ["Sim/Core/Nearby.cs"] = (1, "Nearby"),
        ["Sim/Core/Odds.cs"] = (1, "Odds"),
        ["Sim/Core/Sim.cs"] = (4, "Doing, Sim, Scheduler, Minds"),
        ["Sim/Core/Verbs.cs"] = (6, "MissingResource, MissingGear, Verb, LocationFeatureVerbs, Here, Verbs"),
        ["Sim/Fire/Fire.cs"] = (2, "BurnForecast, Fire"),
        ["Sim/Fire/Stations.cs"] = (4, "Ongoing, StationState, RackState, Stations"),
        ["Sim/Land/Caches.cs"] = (1, "Caches"),
        ["Sim/Land/Exposure.cs"] = (2, "StandingExposure, Exposure"),
        ["Sim/Land/Ground.cs"] = (3, "GroundState, SubstrateProfile, Ground"),
        ["Sim/Land/GroundMemory.cs"] = (2, "GroundMemory, GroundMemoryConverter"),
        ["Sim/Land/LocationFeatures.cs"] = (2, "Cause, LocationFeatures"),
        ["Sim/Land/Map.cs"] = (5, "Felling, Pieces, TerrainProps, GeneratedMap, Map"),
        ["Sim/Land/MapGen.cs"] = (1, "LegacyRng"),
        ["Sim/Land/Report.cs"] = (5, "DistributionReport, HaulRow, FoodHaul, HaulNeedRow, Report"),
        ["Sim/Land/Shelter.cs"] = (1, "Shelters"),
        ["Sim/Land/Signs.cs"] = (1, "Signs"),
        ["Sim/Land/Tracks.cs"] = (1, "SkyTimeline"),
        ["Sim/Land/Travel.cs"] = (1, "Traversal"),
        ["Sim/Land/Trip.cs"] = (2, "Trip, RouteMap"),
        ["Sim/Land/Weather.cs"] = (2, "Weather, WeatherTimeline"),
        ["Sim/Minds/Memory.cs"] = (7, "TileMemory, SeenSign, Glimpsed, Sighting, Receipt, Memories, Journal"),
        ["Sim/Minds/Npc.cs"] = (1, "Npc"),
        ["Sim/Minds/Planner.cs"] = (1, "Planner"),
        ["Sim/Minds/Priorities.cs"] = (1, "Priorities"),
        ["Sim/Minds/Sight.cs"] = (1, "SightView"),
        ["Sim/Minds/Skills.cs"] = (1, "Skills"),
        ["Sim/Things/Carcass.cs"] = (1, "Carcasses"),
        ["Sim/Things/Items.cs"] = (9, "DraughtDef, GearDef, Gear, MakeProject, Inventory, Piece, ChosenPieces, Capabilities, Items"),
        ["Sim/Things/Make.cs"] = (8, "Outcomes, MaterialInput, RecipeResult, Recipe, TileProject, Recipes, MakeOdds, Making"),
        ["Sim/Things/Pools.cs"] = (6, "PoolState, ForageState, TreeState, LaidState, StockState, Pools"),
        ["Sim/Things/Remains.cs"] = (1, "Remains"),
        ["Sim/Things/Snares.cs"] = (1, "Snares"),
        ["Sim/Things/Work.cs"] = (1, "Work"),
        ["Tools/Tune/Fights.cs"] = (2, "FightOutcome, Fights"),
        ["Tools/Tune/Specs.cs"] = (5, "Band, Order, OutcomeSpread, BandSpec, Specs"),
        ["Tools/Tune/Workers.cs"] = (1, "Workers"),
    };

    static readonly string[] Projects = ["Sim", "Cli", "Web", "Tools"];

    [Fact]
    public void RebuildFiles_HoldOneTypeEach()
    {
        string rebuild = Path.GetDirectoryName(ArchitectureTests.SimSourceDir())!;
        var hits = Projects.SelectMany(p => SourceFiles(Path.Combine(rebuild, p)))
            .AsParallel().AsOrdered()
            .SelectMany(f => ExtraTypes(Path.GetRelativePath(rebuild, f).Replace('\\', '/'), File.ReadAllText(f)))
            .ToList();
        var problems = WhereThingsGoTests.CountRatchet(hits, MultiTypeFiles, nameof(MultiTypeFiles), "types past the file's first",
            "Give each class, struct, interface or record with a body a file of its own, named for it, in a folder for the concept " +
            "(enums and records with no body may stay beside the type they serve)");
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void ExtraTypes_CountsTypesNotPartsOrSatellites()
    {
        const string src = """
            namespace Survival;
            public enum Kind { A, B }
            public record Moved(int To);
            public sealed partial class Body { int x; }
            public sealed partial class Body { int y; }
            public record Fighter(int Hp) { public bool Down => Hp <= 0; }
            public readonly record struct Cell(int X, int Y);
            public interface IObserver { void Saw(); }
            public class Outer { class Nested { } }
            """;
        var names = ExtraTypes("Sim/Sample.cs", src).Select(h => h.Text).ToList();
        Assert.Equal(["record Fighter", "interface IObserver", "class Outer"], names);
    }

    static IEnumerable<string> SourceFiles(string dir) =>
        Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(dir, f).Split(Path.DirectorySeparatorChar)
                .Any(part => part is "obj" or "bin" || part.EndsWith(".Tests", StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal);

    /// Each counted type in a file after its first: classes, structs, interfaces and records with a body,
    /// declared at the top level or in a namespace. The parts of one partial type count once.
    internal static IEnumerable<(string File, int Line, string Text)> ExtraTypes(string file, string src)
    {
        var root = CSharpSyntaxTree.ParseText(src, new CSharpParseOptions(LanguageVersion.Latest)).GetCompilationUnitRoot();
        return TopLevelTypes(root.Members)
            .Where(t => !IsSatellite(t))
            .DistinctBy(t => (t.Identifier.Text, t.TypeParameterList?.Parameters.Count ?? 0))
            .Skip(1)
            .Select(t => (file, t.GetLocation().GetLineSpan().StartLinePosition.Line + 1, $"{Keyword(t)} {t.Identifier.Text}{t.TypeParameterList}"));
    }

    static IEnumerable<TypeDeclarationSyntax> TopLevelTypes(SyntaxList<MemberDeclarationSyntax> members) =>
        members.SelectMany(m => m switch
        {
            BaseNamespaceDeclarationSyntax ns => TopLevelTypes(ns.Members),
            TypeDeclarationSyntax t => [t],
            _ => [],
        });

    /// A record with no members is all signature: it may stay beside the type it serves. Enums are never
    /// a TypeDeclarationSyntax, so they never count.
    static bool IsSatellite(TypeDeclarationSyntax type) => type is RecordDeclarationSyntax { Members.Count: 0 };

    static string Keyword(TypeDeclarationSyntax type) => type switch
    {
        RecordDeclarationSyntax r when r.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) => "record struct",
        RecordDeclarationSyntax => "record",
        _ => type.Keyword.Text,
    };
}
