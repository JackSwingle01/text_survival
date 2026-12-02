using System.Text.Json.Serialization;

namespace Survival;

/// Why an activity stopped, in the stopping system's words: its minutes ran out (Done), it did what it set out to (Finished), or not.
[JsonConverter(typeof(JsonStringEnumConverter<StopKind>))]
public enum StopKind { Done, Died, Finished, Interrupted }

public sealed record StopReason
{
    public StopKind Kind { get; }
    public string Words { get; }

    [JsonConstructor]
    StopReason(StopKind kind, string words) => (Kind, Words) = (kind, words);

    public static readonly StopReason Done = new(StopKind.Done, "done"), Died = new(StopKind.Died, "died");

    internal static StopReason Finished(string words) => new(StopKind.Finished, words);
    internal static StopReason Interrupted(string words) => new(StopKind.Interrupted, words);

    public override string ToString() => Words;
}
