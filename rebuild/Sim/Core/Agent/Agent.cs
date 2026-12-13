using System.Text.Json.Serialization;

namespace Survival;

public sealed class Agent
{
    public required AgentId Id { get; init; }
    public required TileId Tile
    {
        get;
        set
        {
            if (field == value) return;
            var from = field;
            field = value;
            Index?.Moved(this, from, value);
        }
    }
    [JsonIgnore] internal NearbyIndex? Index { get; set; }
    public Species Species { get; init; } = Species.Human;
    /// A list because a fight names a unit's body by index (Fighter.Member, always 0).
    public List<BodyState> Members { get; init; } = [BodyState.BaselineHuman()];
    public Mind Mind { get; init; } = new() { FromInput = true, Pack = Items.StartingPack(), Memory = new Memory() };
    [JsonIgnore] public BodyState Body => Members.Single();
    /// The agent stays on Tile until the crossing completes (Travel).
    public Crossing? Crossing { get; set; }
    /// So kin can follow a crossing too short to see under way (Fauna.Following).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Departure? LastLeft { get; set; }
    /// Null for the player, whose activities live inside one Sim.Step, and for an agent about to decide.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Doing? Doing { get; set; }
    [JsonIgnore] internal Activity? Stepping { get; set; }
}
