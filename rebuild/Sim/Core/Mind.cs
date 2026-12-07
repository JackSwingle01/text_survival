using System.Text.Json.Serialization;

namespace Survival;

/// Kind-specific state lives here, never as optional fields on Agent.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(PlayerMind), "player")]
[JsonDerivedType(typeof(NpcMind), "npc")]
[JsonDerivedType(typeof(AnimalMind), "animal")]
public abstract record Mind
{
    /// What it has learned of each other agent: Opinion.Of adds the start. Null while it has learned of nobody.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<AgentId, double>? LearnedOpinions { get; set; }
}
