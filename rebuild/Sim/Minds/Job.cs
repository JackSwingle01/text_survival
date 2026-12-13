using System.Text.Json.Serialization;

namespace Survival;

public enum JobKind { Forage, Trap, Hunt, Build, Process, Research, Water, ComeAlong, Explore }

/// GLOSSARY: Job. The work one person is set, done at At: for a gathering job left null, the person picks the ground, and for the
/// rest the camp. Focus: what a forage gathers; Recipe: what a build makes; Technology: what research studies. AskedBy: who asked
/// it; a Come along job follows them. Closed: why it is over. DropOff: the asker's camp, where its takings go; none, its own.
public sealed record Job(
    [property: JsonConverter(typeof(JsonStringEnumConverter<JobKind>))] JobKind Kind,
    TileId? At,
    [property: JsonConverter(typeof(JsonStringEnumConverter<ForageFocus>))] ForageFocus Focus = ForageFocus.General,
    string? Recipe = null,
    string? Technology = null,
    string? Closed = null,
    AgentId? AskedBy = null,
    TileId? DropOff = null);
