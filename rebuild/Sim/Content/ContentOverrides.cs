namespace Survival;

/// Lets a tuner try other constants in its own process without editing a file. Kept apart from
/// Content because touching Content loads it: set these first, or not at all.
public static class ContentOverrides
{
    static IReadOnlyDictionary<string, double> pending = new Dictionary<string, double>();
    static bool loaded;

    /// Paths as Content.Override reads them ("species.json:species.Wolf.boldness"). Throws once
    /// Content has loaded: a late override would change nothing and say nothing.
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
