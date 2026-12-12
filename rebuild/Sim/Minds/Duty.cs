using System.Text.Json.Serialization;

namespace Survival;

public enum DutyKind { Forage, Trap, Hunt, Build, Process, Research, Water }

/// The work the band's leader sets one person for the day, done at At: for a gathering duty left null, the person picks the
/// ground, and for the rest the camp. Focus: what a forage gathers;
/// Recipe: what a build makes; Technology: what research studies. Closed: why it is over for the day, null while it holds.
public sealed record Duty(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DutyKind>))] DutyKind Kind,
    TileId? At,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ForageFocus>))] ForageFocus Focus = ForageFocus.General,
    string? Recipe = null,
    string? Technology = null,
    string? Closed = null);
