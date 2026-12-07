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
    /// The last few causes of each learned opinion, the latest last (Opinion.CausesOf). Null while there are none.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<AgentId, List<OpinionCauseSeen>>? OpinionCauses { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Plan? Plan { get; set; }

    /// Head first, a detour (a flee) on the head; the route walked to it, and the sources it failed at (PlanRunner).
    public List<PlanStep> Steps { get; set; } = [];

    public List<TileId> Route { get; set; } = [];

    public List<FailedSource> FailedSources { get; set; } = [];

    public virtual bool KeepsWith(Agent me, Agent other) => false;
}
