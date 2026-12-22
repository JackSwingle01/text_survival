namespace Survival;

/// GLOSSARY: Refusal. Missing is what getting would help, as data a planner reads; null where nothing fetched would.
/// Never: the asking body can do it at no time, so a page leaves it off.
public sealed record Refusal(string Reason, Missing? Missing = null, bool Never = false)
{
    public override string ToString() => Reason;
}

public abstract record Missing;

public sealed record MissingTool(ToolType Tool) : Missing;

public sealed record MissingCapability(Capability AnyOf) : Missing;

/// Need is the line and Have where it stands, in the unit the Lack names; both null for a state that is there or not.
public sealed record MissingState(Lack Lack, double? Need = null, double? Have = null) : Missing;

public enum Lack { Light, BurningFire, FireHeatF, FireRoomKg, PackRoomKg, FrostF, Shelter, Dry, StationRoom, MoundPit, Trees, DryMaterial, SnowM, WaterRoomKg }

/// A faculty at zero, as GLOSSARY's Crippled. Because holds what would have to mend or be put down.
public sealed record MissingFaculty(Faculty Faculty, IReadOnlyList<CrippledBy> Because) : Missing;
