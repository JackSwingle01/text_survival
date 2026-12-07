namespace Survival;

/// What the head step's verb comes to on arrival: an act (Doing), the act that finishes it (Finishing: ticked off as it starts),
/// done and ticked off, failed (Mark: the planner passes its source over for a day), or handed back to the mind's pursuit (a
/// fire to make, an edge to explore from).
public readonly record struct StepWork(Move? Doing, WorkOutcome Outcome = WorkOutcome.Doing, bool Mark = false)
{
    public static StepWork Do(Move move) => new(move);
    public static StepWork Finish(Move move) => new(move, WorkOutcome.Finishing);
    public static readonly StepWork Done = new(null, WorkOutcome.Done);
    public static readonly StepWork HandBack = new(null, WorkOutcome.HandBack);
    public static StepWork Failed(bool mark) => new(null, WorkOutcome.Failed, mark);
}

public enum WorkOutcome { Doing, Finishing, Done, Failed, HandBack }

public readonly record struct Move(Activity Activity, int Minutes, double ForecastMinutes);
