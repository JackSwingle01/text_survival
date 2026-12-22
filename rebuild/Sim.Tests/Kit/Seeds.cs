using System.Collections.Concurrent;

public static class Seeds
{
    /// Each seed's result, in the seeds' order. A core takes its next seed as it finishes one: PLINQ splits a list into even
    /// blocks beforehand, so the cores whose seeds die early would stand idle.
    public static List<T> InParallel<T>(IReadOnlyList<int> seeds, Func<int, T> run) =>
        [.. Partitioner.Create(seeds.ToList(), loadBalance: true).AsParallel().AsOrdered().WithMergeOptions(ParallelMergeOptions.FullyBuffered).Select(run)];
}
