using Xunit.Sdk;

public class LongRunFirstTests
{
    static TestCollection CollectionFor(Type testClass) =>
        new(new TestAssembly(Reflector.Wrap(testClass.Assembly)), null, $"Test collection for {testClass.FullName}");

    [Fact]
    public void AClassWithLongRunTests_StartsBeforeOneWithout()
    {
        var quick = CollectionFor(typeof(LongRunFirstTests));
        var longRun = CollectionFor(typeof(RenewalTests));
        var ordered = new LongRunFirst().OrderTestCollections([quick, longRun]).ToList();
        Assert.Equal([longRun, quick], ordered);
    }
}
