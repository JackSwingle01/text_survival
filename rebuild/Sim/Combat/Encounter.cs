using System.Text.Json.Serialization;

namespace Survival;

/// Lives in World.Encounters to its aftermath, so a save taken mid-fight resumes it.
public sealed class Encounter
{
    public required TileId Tile { get; init; }
    public List<CombatUnit> Units { get; init; } = [];
    public int Rounds { get; set; }
    public Formation Formation { get; set; }
    /// Where team A's lead started, since a fire is where the people are.
    public Cell FireCell { get; set; }
    /// The unit that has just run from the player, waiting on whether the player gives chase.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? PendingFlight { get; set; }
    /// Weapons thrown and lying on the grid, to be picked up; the aftermath piles whatever is left.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DroppedWeapon>? Dropped { get; set; }
    [JsonIgnore] public ICombatObserver? Observer { get; set; }
    /// What each agent in it was when the watching began: an animal gone with its last member is still named.
    [JsonIgnore] internal Dictionary<AgentId, Species>? ObservedSpecies { get; set; }
    [JsonIgnore] internal int RoundEventsFrom { get; set; }
}
