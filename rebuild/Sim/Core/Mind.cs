using System.Text.Json.Serialization;

namespace Survival;

/// Every agent's mind, the player's, a person's and an animal's alike. What differs between agents lives in their body, their
/// memory (Memory or NativeMemory, chosen when the agent is made) and their company, never in a kind of mind.
public sealed record Mind
{
    public const long Never = -1_000_000;

    /// Its choices come from input (the player's): the Sim never decides for it.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FromInput { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<AgentId, double>? LearnedOpinions { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<AgentId, List<OpinionCauseSeen>>? OpinionCauses { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Plan? Plan { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Duty? Duty { get; set; }
    /// Its last decision worked at its duty, or the duty is newly set: a duty held for a stat is told once, as it turns away.
    [JsonIgnore] internal bool Serving { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedSet<string>? Knows { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<string, int>? Studied { get; set; }

    public List<PlanStep> Steps { get; set; } = [];

    public List<TileId> Route { get; set; } = [];

    public List<FailedSource> FailedSources { get; set; } = [];

    public required IMemory Memory { get; init; }

    public Inventory Pack { get; init; } = new();
    public SortedDictionary<Skill, SkillProgress> Skills { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TileId? Camp { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedSet<AgentId>? TravellingWith { get; set; }

    /// The fat this body is used to (Npc.AdaptTargetFat); 0: its kind's build, never adapted.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double TargetFatKg { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Activity? Choice { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double Fear { get; set; }
    public long FledMinute { get; set; } = Never;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AgentId? FledFrom { get; set; }
    public long LastEncounterMinute { get; set; } = Never;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long LastFedMinute { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SortedDictionary<AgentId, Ask>? Asked { get; set; }

    /// When it last chose and how its stats stood then: a stat worse since stops what it chose, and a look since is news to read.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DecidedMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StatPriorities? DecidedPriorities { get; set; }

    [JsonIgnore] public Decision? LastDecision { get; internal set; }
    [JsonIgnore] public Minds.Stage? DecidedBy { get; internal set; }
    [JsonIgnore] internal Here? Offered { get; set; }

    public double FatUsedToKg(BodyState body, Species species) => TargetFatKg > 0 ? TargetFatKg : SpeciesTable.Of(species).FatPct * body.WeightKg;
}
