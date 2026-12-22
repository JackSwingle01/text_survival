using System.Text.Json.Serialization;

namespace Survival;

/// An activity under way: what an NPC or animal is doing between its mind's decisions. Saved on the
/// agent, so a load resumes it mid-way. The player's lives inside one Sim.Step, or across the steps of one
/// activity when its work is held between them.
public sealed class Doing
{
    /// The activity, when it is not work: a work session carries its own, and one record held in
    /// two places would load as two.
    public Activity? Plain { get; init; }
    public WorkSession? Work { get; init; }
    [JsonIgnore] public Activity Activity => Work?.Activity ?? Plain!;
    public required int MinutesLeft { get; set; }
    /// Minutes of it lived so far, the one being lived not yet counted.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Lived { get; set; }
    /// Why a fire activity's act stops the agent after its first minute, if it does.
    public StopReason? Acted { get; init; }
    /// Work left between two steps of one activity: the next step of the same activity carries it on.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Held { get; set; }
    /// The activity's declaration, looked up once: Live reads it every minute.
    [JsonIgnore] internal ActivityDef Def => _def ??= Activities.Of(Activity);
    ActivityDef? _def;
}
