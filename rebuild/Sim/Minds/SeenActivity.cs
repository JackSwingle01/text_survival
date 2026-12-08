namespace Survival;

/// What an agent is seen doing, in a word or two: an animal's by its choice (Fauna.ActivityOf), what a player times a hunt or
/// an escape by; a person's by its activity's declaration (ActivityDef.SeenAs), what tells the player what a companion is about.
public enum SeenActivity
{
    Resting, Grazing, Hunting, Traveling,
    Sleeping, Foraging, GatheringFuel, CarryingFuel, TendingFire, Cooking, Butchering, Eating, Drinking, Fighting,
    Making, Building, Digging, Packing, Dressing, Washing, Healing, Searching, Talking,
}
