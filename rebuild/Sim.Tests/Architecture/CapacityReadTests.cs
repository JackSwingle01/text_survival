using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using CompiledCode = ArchUnitNET.Domain.Architecture;

namespace Survival.Tests;

/// Everything outside a body reads its faculties (Body.Speed, Strength, Dexterity, Perception, Vision), never its
/// capacities: "Where things go" in documentation/clean-room-architecture.md, and the decision record
/// "A body is read in tiers, and the world reads only its faculties". The compiler holds the capacities
/// themselves: they are private to Faculties. What it cannot hold is the internal tiers below them (TissueReads,
/// BloodAndBreath), which the sim's friends (Sim.Tests, Tune, Host.Tests) could call; this reads the compiled
/// sim, screen and tests (ArchUnitNET), not their source, for any read of those from outside the body.
public class CapacityReadTests
{
    /// The projects that use the sim but that Sim.Tests builds without referencing (Sim.Tests.csproj).
    /// Each is named for its folder under rebuild/, and its assembly for the folder's last part.
    static readonly string[] NotReferenced = ["Cli", "Tools/Tune", "Tools/TuneViewer", "Tools/Tune.Tests", "Web/Host.Tests"];

    static string AssemblyOf(string project) => Path.GetFileName(project);

    /// Its own load context, so a tool's copy of an assembly never stands in for the one the tests run.
    static readonly System.Runtime.Loader.AssemblyLoadContext Scanned = new(nameof(CapacityReadTests), isCollectible: true);

    /// A project's own build, in this build's configuration: a missing one fails rather than leaving its reads unread.
    static string BuiltAssembly(string project)
    {
        string config = typeof(CapacityReadTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        var dir = output;
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Sim", "Sim.csproj"))) dir = dir.Parent;
        if (dir == null) throw new DirectoryNotFoundException($"no rebuild/ folder above {output.FullName}");
        string path = Path.Combine(dir.FullName, project, "bin", config, output.Name, AssemblyOf(project) + ".dll");
        return File.Exists(path) ? path : throw new FileNotFoundException($"no build of {project} at {path}");
    }

    internal static readonly Lazy<CompiledCode> Compiled = new(() => NotReferenced.Aggregate(new ArchUnitNET.Loader.ArchLoader()
            .LoadAssemblies(typeof(World).Assembly, typeof(Survival.Web.ViewDto).Assembly, typeof(CapacityReadTests).Assembly),
            (loader, project) => loader.LoadAssemblies(Scanned.LoadFromAssemblyPath(BuiltAssembly(project))))
        .Build());

    /// The body's own code: its tiers (BodyTierTests), which derive the capacities, and the screen's read-out of them.
    static bool IsTheBodys(IType t) => BodyTierTests.TheBodysTypes.Any(b => BodyTierTests.IsOrIsIn(t, b));

    /// The tiers below the capacities: reading them from outside is reading a capacity by another door.
    static readonly Type[] BelowTheCapacities = [typeof(TissueReads), typeof(BloodAndBreath)];

    /// Each member of these types that reads a tier below the capacities, as "Type.Member: the tiers it reads".
    /// Lambdas, local functions and iterators count as the member they are written in.
    internal static IEnumerable<string> CapacityReads(IEnumerable<IType> types)
    {
        foreach (var type in types.Where(t => !IsTheBodys(t)))
            foreach (var member in type.Members)
            {
                var reads = member.MemberDependencies
                    .Select(d => BelowTheCapacities.FirstOrDefault(t => BodyTierTests.IsOrIsIn(d.Target, t))?.Name)
                    .OfType<string>().ToHashSet();
                if (reads.Count == 0) continue;
                string typeName = type.FullName.StartsWith("Survival.") ? type.FullName["Survival.".Length..] : type.FullName;
                yield return $"{typeName}.{member.Name.Split('(')[0]}: {string.Join(", ", reads.Order(StringComparer.Ordinal))}";
            }
    }

    const string Fix = "Read a faculty instead (Body.Speed, Body.Strength, Body.Dexterity, Body.Perception, Body.Vision)";

    /// Every read outside the body but the tier rules' own classes, which name the types to look for.
    [Fact]
    public void OnlyTheBodyReadsBelowTheCapacities()
    {
        var reads = CapacityReads(Compiled.Value.Types.Where(t => t.FullName != typeof(BodyTierTests).FullName
            && !BodyTierTests.IsOrIsIn(t, typeof(CapacityReadTests))));
        Assert.True(!reads.Any(), string.Join("\n", reads.Select(r => $"{r} reads below the capacities. {Fix}")));
    }

    /// Deliberately breaching: each method reads a tier below the capacities from outside the body.
    static class BreachingSample
    {
        public static double Tissue(BodyState b) => TissueReads.Digestion(b);
        public static double InALambda(IEnumerable<BodyState> bodies) => bodies.Min(b => TissueReads.Digestion(b));
        public static double Feed(BodyState b) => new BloodAndBreath(1, 1, 1, 1).Conscious(TissueReads.Clamp01(b.BloodPct));
    }

    static string Sample(string member) => $"Tests.CapacityReadTests+BreachingSample.{member}";

    [Fact]
    public void TheToolsAndTheOtherTests_AreRead()
    {
        var assemblies = Compiled.Value.Types.Select(t => t.Assembly.Name.Split(',')[0]).ToHashSet();
        Assert.All(NotReferenced, p => Assert.Contains(AssemblyOf(p), assemblies));
    }

    [Fact]
    public void EveryReadBelowTheCapacities_IsFound_UnderTheMemberItIsWrittenIn()
    {
        Assert.Equal(
            [Sample("Feed: BloodAndBreath, TissueReads"), Sample("InALambda: TissueReads"), Sample("Tissue: TissueReads")],
            CapacityReads(Compiled.Value.Types.Where(t => BodyTierTests.IsOrIsIn(t, typeof(BreachingSample)))).Order(StringComparer.Ordinal));
    }
}
