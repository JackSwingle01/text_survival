using System.Text.Json.Serialization;

namespace Survival;

/// An activity under way. Saved on the agent, so a load resumes it mid-way.
public sealed class Doing
{
    /// The activity, when it is not work: a work session carries its own, and one record held in
    /// two places would load as two.
    public Activity? Plain { get; init; }
    public WorkSession? Work { get; init; }
    [JsonIgnore] public Activity Activity => Work?.Activity ?? Plain!;
    public required int MinutesLeft { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Lived { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LivedAhead { get; set; }
    public StopReason? Acted { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Held { get; set; }
    /// The activity's declaration, looked up once: Live reads it every minute.
    [JsonIgnore] internal ActivityDef Def => _def ??= Activities.Of(Activity);
    ActivityDef? _def;
}
