namespace Survival;

public enum CoverKind
{
    Open,
    Sheltered,
    /// The carrier's air and fires: no shelter or ground, and nothing falls on it.
    Packed,
    Worn,
}

/// Holder: whose torch warms it (the body, or a pack's carrier); null for a thing on the ground.
public readonly record struct Cover(CoverKind Kind, ShelterCover Shelter = default, AgentId? Holder = null)
{
    public static Cover Open(AgentId? holder = null) => new(CoverKind.Open, default, holder);
    public static Cover In(ShelterCover shelter, AgentId? holder = null) =>
        shelter == default ? Open(holder) : new(CoverKind.Sheltered, shelter, holder);
    public static Cover Packed(AgentId carrier) => new(CoverKind.Packed, default, carrier);
    public static Cover Worn(AgentId wearer) => new(CoverKind.Worn, default, wearer);
}
