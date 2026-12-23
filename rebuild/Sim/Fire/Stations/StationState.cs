namespace Survival;

public sealed class StationState
{
    public List<Transformation> Working { get; init; } = [];
    public List<Ongoing> Ongoing { get; init; } = [];
    public Inventory Ready { get; set; } = new();
    /// The places finished amounts hold: amounts merge in Ready, and each still takes its place. Finished pieces are counted.
    public int ReadyAmounts { get; set; }
}
