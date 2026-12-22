namespace Survival;

/// One thing a person can do now, ready to run; one that stops itself gets a budget it never reaches, and a
/// refused one is still listed, so the player sees why. Trip is the one number dock and preview show; Risk, the crossing's
/// injury odds; Durations, where how long is the person's choice, include Minutes; Seconds, a fight move's cost, whose
/// Minutes is only the one minute Step lives for the round. Its activity's declaration fills the rest.
public sealed record Verb(string Label, Activity Activity, int Minutes, Refusal? Refused, Odds? Odds = null, TripTime? Trip = null,
    MakeOdds? Outcomes = null, Odds? Risk = null, IReadOnlyList<int>? Durations = null, StationProgress? Progress = null,
    RemedyEffect? Remedy = null, Resource? Resource = null, string? Gear = null, IReadOnlyList<Variant>? Variants = null,
    int? Seconds = null)
{
    public bool Allowed => Refused == null;
}

/// One way to do a verb, chosen at act time: how much to move, which material, which ingredient.
/// The verb's own Activity is what is done when none is chosen. Minutes: what this way runs for, as the verb's Minutes is for its own.
public sealed record Variant(string Label, Activity Activity, Refusal? Refused, int Minutes);
