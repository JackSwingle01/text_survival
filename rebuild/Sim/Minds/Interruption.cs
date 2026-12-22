namespace Survival;

/// A reason a plan ends before its goal is met. The runner's own (Fires null) are a worse priority, a job over an own Want, the time limit and the
/// goal met; a mind adds its own news (IStepper.Interrupts), each read off the walk, and on it too when OnTheWay.
public sealed record Interruption(string Why, Func<IStepper, bool>? Fires = null, bool OnTheWay = false)
{
    public override string ToString() => Why;
}
