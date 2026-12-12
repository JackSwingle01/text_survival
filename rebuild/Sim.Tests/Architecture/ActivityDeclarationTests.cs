using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;

namespace Survival.Tests;

/// Each activity is declared once, by its owning system, with every facet (Activities, Sim/Core/Activity/Activities.cs): "Where
/// things go" in documentation/clean-room-architecture.md. Sim dispatches through the declarations, so the step's
/// code, read compiled (ArchUnitNET), tests no activity's type: adding an activity touches its declaration alone.
public class ActivityDeclarationTests
{
    static IReadOnlyList<Type> ActivityTypes() =>
        [.. typeof(Activity).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Activity)) && !t.IsAbstract).OrderBy(t => t.Name, StringComparer.Ordinal)];

    [Fact]
    public void EveryActivity_IsDeclaredExactlyOnce()
    {
        var types = ActivityTypes();
        Assert.True(types.Count >= 25);
        var counts = Activities.All.GroupBy(d => d.Type).ToDictionary(g => g.Key, g => g.Count());
        var problems = types.Where(t => counts.GetValueOrDefault(t) != 1)
            .Select(t => $"{t.Name} is declared {counts.GetValueOrDefault(t)} times: declare it once, in its owning system's Activities")
            .ToList();
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void EveryActivity_HasItsOwnSaveName()
    {
        var clashes = Activities.All.GroupBy(d => d.Save).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(clashes.Count == 0, "save names declared twice: " + string.Join(", ", clashes));
    }

    /// The step: Sim and the scheduler that runs every other agent's minute through it.
    static readonly Type[] TheStep = [typeof(Sim), typeof(Scheduler)];

    /// Each member of the step that tests or casts to one activity's type, as "Type.Member: the activities".
    /// Making one (the Wait an idle player lives, the Sleep a body dropped into) is not dispatch, so not counted.
    static IEnumerable<string> ActivityTypeTests()
    {
        var activities = ActivityTypes();
        foreach (var type in CapacityReadTests.Compiled.Value.Types.Where(t => TheStep.Any(s => BodyTierTests.IsOrIsIn(t, s))))
            foreach (var member in type.Members)
            {
                var tested = member.MemberDependencies
                    .Where(d => d is TypeCheckDependency or CastTypeDependency)
                    .Select(d => activities.FirstOrDefault(a => BodyTierTests.IsOrIsIn(d.Target, a))?.Name)
                    .OfType<string>().ToHashSet();
                if (tested.Count > 0) yield return $"{type.Name}.{member.Name.Split('(')[0]}: {string.Join(", ", tested.Order(StringComparer.Ordinal))}";
            }
    }

    [Fact]
    public void Sim_DispatchesNoActivityByItsType()
    {
        var found = ActivityTypeTests().ToList();
        Assert.True(found.Count == 0, "the step tests an activity's type; read its declaration's facet instead (Activities.Of):\n" + string.Join("\n", found));
    }

    /// The rule above can see a test of type at all: a known one in the sim is found.
    [Fact]
    public void TheTypeTestRule_SeesATypeTest()
    {
        var looks = CapacityReadTests.Compiled.Value.Types.Single(t => t.FullName == typeof(Traversal).FullName);
        Assert.Contains(looks.Members.SelectMany(m => m.MemberDependencies), d => d is TypeCheckDependency && d.Target.FullName == typeof(Memory).FullName);
    }
}
