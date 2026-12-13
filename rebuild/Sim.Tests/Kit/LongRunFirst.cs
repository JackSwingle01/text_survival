using System.Reflection;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestCollectionOrderer("LongRunFirst", "Sim.Tests")]

/// Starts the test classes with the most LongRun tests first, the rest in xUnit's own order after them.
/// A class's tests run one after another, so a class of days-long runs that starts late is the suite's
/// tail, with every other core idle behind it.
public sealed class LongRunFirst : ITestCollectionOrderer
{
    readonly DefaultTestCollectionOrderer fallback = new();

    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections) =>
        fallback.OrderTestCollections(testCollections).OrderByDescending(c => LongRunTests(ClassOf(c)));

    /// xUnit makes one collection per class and names it for the class.
    static Type? ClassOf(ITestCollection collection) =>
        collection.DisplayName.StartsWith("Test collection for ", StringComparison.Ordinal)
            ? typeof(LongRunFirst).Assembly.GetType(collection.DisplayName["Test collection for ".Length..])
            : null;

    public static int LongRunTests(Type? testClass) => testClass?.GetMethods().Count(IsLongRun) ?? 0;

    /// A trait keeps its name and value only as its constructor's arguments.
    static bool IsLongRun(MethodInfo test) => test.GetCustomAttributesData().Any(a =>
        a.AttributeType == typeof(TraitAttribute)
        && a.ConstructorArguments is [{ Value: "Category" }, { Value: TestCategories.LongRun }]);
}
