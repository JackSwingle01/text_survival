namespace Survival;

/// GLOSSARY: Transformation. Keeps the very pieces or amount put on, so taking them back returns them as they were.
public sealed class Transformation
{
    public required string Recipe { get; init; }
    public required Resource Input { get; init; }
    /// Only of Input. Its effects step each minute while it is worked, and what it makes keeps them: heat does not undo rot.
    public required Inventory Put { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public double InputKg => Items.Have(Put, Input);
    /// Times the recipe's time, set when it is put on: a frozen piece cooks slower. Null is 1.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public double? WorkFactor { get; init; }
    public required AgentId SetBy { get; init; }
    public double DonePct { get; set; }
}
