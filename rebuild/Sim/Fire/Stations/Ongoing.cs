namespace Survival;

/// GLOSSARY: Transformation, one with no input held: each full share of the work takes the tile's snow and adds its result.
public sealed class Ongoing
{
    public required string Recipe { get; init; }
    public required AgentId SetBy { get; init; }
    public double DonePct { get; set; }
}
