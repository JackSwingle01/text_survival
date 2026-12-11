namespace Survival;

public sealed record Fighter(AgentId Agent, int Member = 0)
{
    /// Taken out of the agent's pack when the fight starts, given back after.
    public Gear? Weapon { get; init; }
    public double DetectionFactor { get; init; } = 1.0;
    public double BoldnessDelta { get; init; }
}
