namespace Survival;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<LuckTier>))]
public enum LuckTier { Lean, Normal, Good, Jackpot }

public sealed record QualityRow(string Word, double AtLeast);
public sealed record SearchBand(string Word, double BelowPct);

/// foraging.json: the ground's words, a search's luck and failure lines, the focus hints and the tutorials' lines.
public sealed record ForagingTables(IReadOnlyList<QualityRow> Quality, string Failure,
    IReadOnlyDictionary<LuckTier, string> Luck, IReadOnlyDictionary<Resource, string> Hints,
    IReadOnlyDictionary<Tutorial, string> Tutorials, IReadOnlyList<SearchBand> SearchBands);
