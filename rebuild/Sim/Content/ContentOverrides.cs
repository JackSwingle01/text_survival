namespace Survival;

/// Kept apart from Content because touching Content loads it: set these first, or not at all.
public static class ContentOverrides
{
    static IReadOnlyDictionary<string, double> pending = new Dictionary<string, double>();
    static bool loaded;

    /// Throws once Content has loaded: a late override would change nothing and say nothing.
    public static void Set(IReadOnlyDictionary<string, double> overrides)
    {
        if (loaded) throw new InvalidOperationException("Content is already loaded; set overrides before anything reads it");
        pending = new Dictionary<string, double>(overrides);
    }

    internal static IReadOnlyDictionary<string, double> Take()
    {
        loaded = true;
        return pending;
    }

    public static IReadOnlyDictionary<string, double> Applied => loaded ? pending : throw new InvalidOperationException("Content has not loaded yet");
}
