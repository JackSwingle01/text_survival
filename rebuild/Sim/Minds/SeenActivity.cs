namespace Survival;

/// What an agent is seen doing, in a word or two, by its activity's declaration (ActivityDef.SeenAs): what a player times a hunt
/// or an escape by, and what tells them what a companion is about.
public enum SeenActivity
{
    Resting, Grazing, Hunting, Traveling,
    Sleeping, Foraging, GatheringFuel, CarryingFuel, TendingFire, Cooking, Butchering, Eating, Drinking, Fighting,
    Making, Building, Digging, Packing, Stowing, Dressing, Washing, Healing, Searching, Talking,
}
