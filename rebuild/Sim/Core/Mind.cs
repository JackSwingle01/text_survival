using System.Text.Json.Serialization;

namespace Survival;

/// One mind for every agent: what differs lives in its body, memory (Memory or NativeMemory, chosen when it is made) and company, never in a kind of mind.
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
    public Goal? AskedGoal { get; set; }
    /// Kills taken and builds put up toward the asked goal: the world keeps no count of them.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int AskedDone { get; set; }

    public List<PlanStep> Steps { get; set; } = [];

    public List<TileId> Route { get; set; } = [];

    public List<FailedSource> FailedSources { get; set; } = [];

    public required IMemory Memory { get; init; }

    public Inventory Pack { get; init; } = new();
    public SortedDictionary<Skill, SkillProgress> Skills { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TileId? Camp { get; set; }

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

    /// When it last chose and how its goals stood then: a goal worse since stops what it chose, and a look since is news to read.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? DecidedMinute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoalPriorities? DecidedPriorities { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PassedOver>? PassedOver { get; set; }

    [JsonIgnore] public Decision? LastDecision { get; internal set; }
    [JsonIgnore] public Minds.Stage? DecidedBy { get; internal set; }
    [JsonIgnore] internal Here? Offered { get; set; }

    public double FatUsedToKg(BodyState body, Species species) => TargetFatKg > 0 ? TargetFatKg : SpeciesTable.Of(species).FatPct * body.WeightKg;
}
