using System.Text.Json.Serialization;

namespace Survival;

/// Why an activity stopped, in the stopping system's words: its minutes ran out (Done), it did what it set out to (Finished), or
/// something stopped it short: Stopped, which is not a plan interrupted.
[JsonConverter(typeof(JsonStringEnumConverter<StopKind>))]
public enum StopKind { Done, Died, Finished, Stopped }

public sealed record StopReason
{
    public StopKind Kind { get; }
    public string Words { get; }

    [JsonConstructor]
    StopReason(StopKind kind, string words) => (Kind, Words) = (kind, words);

    public static readonly StopReason Done = new(StopKind.Done, "done"), Died = new(StopKind.Died, "died");

    internal static StopReason Finished(string words) => new(StopKind.Finished, words);
    internal static StopReason Stopped(string words) => new(StopKind.Stopped, words);

    public override string ToString() => Words;
}
