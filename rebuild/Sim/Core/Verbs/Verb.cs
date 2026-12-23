namespace Survival;

/// A refused verb is still listed, so the player sees why. Durations include Minutes. An activity that stops itself
/// gets Minutes it never reaches. A fight move's Minutes is only the one minute Step lives for the round; Seconds is its cost.
public sealed record Verb(string Label, Activity Activity, int Minutes, Refusal? Refused, Odds? Odds = null, TripTime? Trip = null,
    MakeOdds? Outcomes = null, Odds? Risk = null, IReadOnlyList<int>? Durations = null, StationProgress? Progress = null,
    RemedyEffect? Remedy = null, Resource? Resource = null, string? Gear = null, IReadOnlyList<Variant>? Variants = null,
    int? Seconds = null)
{
    public bool Allowed => Refused == null;
}

/// The verb's own Activity is what is done when no Variant is chosen.
public sealed record Variant(string Label, Activity Activity, Refusal? Refused, int Minutes);
