namespace Survival;

public sealed record QualityRow(string Word, double AtLeast);
public sealed record SearchBand(string Word, double BelowPct);

/// foraging.json: the ground's words, an empty search's line, the focus hints and the tutorials' lines.
public sealed record ForagingTables(IReadOnlyList<QualityRow> Quality, string Failure,
    IReadOnlyDictionary<Resource, string> Hints,
    IReadOnlyDictionary<Tutorial, string> Tutorials, IReadOnlyList<SearchBand> SearchBands);
