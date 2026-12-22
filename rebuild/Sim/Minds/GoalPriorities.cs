using System.Text.Json.Serialization;

namespace Survival;

/// Each goal a mind holds at its priority: the body's stats, its camp's own stores, its upkeep, the march, and the one goal asked of it.
/// Worst is of the body's stats alone.
public readonly record struct GoalPriorities(StatPriorities Stats, Priority WaterStore = Priority.None, Priority FoodStore = Priority.None,
    Priority FuelStore = Priority.None, Priority Upkeep = Priority.None, Priority March = Priority.None, Goal? Asked = null, Priority AskedPriority = Priority.None)
{
    public Priority this[Goal goal] => goal.Asked ? (goal == Asked ? AskedPriority : Priority.None) : goal.Kind switch
    {
        GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Company => Stats[(Stat)goal.Kind],
        GoalKind.Store => goal.Store switch
        {
            StoreKind.Water => WaterStore,
            StoreKind.Food => FoodStore,
            StoreKind.Fuel => FuelStore,
            StoreKind.Materials or null => Priority.None,
        },
        GoalKind.Upkeep => Upkeep,
        GoalKind.March => March,
        GoalKind.Make or GoalKind.Explore or GoalKind.Kit => Priority.None,
    };

    /// Whether any goal then at less has risen to Need or past it: asked of every agent every minute it lives.
    public bool RoseToNeed(GoalPriorities then) =>
        Rose(Stats.Health, then.Stats.Health) || Rose(Stats.Warmth, then.Stats.Warmth) || Rose(Stats.Water, then.Stats.Water)
        || Rose(Stats.Rest, then.Stats.Rest) || Rose(Stats.Food, then.Stats.Food) || Rose(Stats.Company, then.Stats.Company)
        || Rose(Stats.Dirty, then.Stats.Dirty) || Rose(WaterStore, then.WaterStore) || Rose(FoodStore, then.FoodStore) || Rose(FuelStore, then.FuelStore)
        || Rose(Upkeep, then.Upkeep) || Rose(March, then.March) || Asked is { } asked && Rose(AskedPriority, then[asked]);

    static bool Rose(Priority now, Priority then) => now >= Priority.Need && now > then;

    /// Every goal held, in the ladder's order of kinds; an asked goal after the person's own of its kind.
    [JsonIgnore]
    public IEnumerable<Goal> Goals
    {
        get
        {
            foreach (var kind in Priorities.Ladder)
            {
                switch (kind)
                {
                    case GoalKind.Warmth or GoalKind.Water or GoalKind.Food or GoalKind.Rest or GoalKind.Dirty or GoalKind.Health or GoalKind.Company:
                        yield return Survival.Goals.Of((Stat)kind);
                        break;
                    case GoalKind.Store:
                        yield return Goal.WaterStore;
                        yield return Goal.FoodStore;
                        yield return Goal.FuelStore;
                        break;
                    case GoalKind.Upkeep:
                        yield return Goal.Upkeep;
                        break;
                    case GoalKind.March:
                        yield return Goal.March;
                        break;
                    case GoalKind.Make or GoalKind.Explore or GoalKind.Kit:
                        break;
                }
                if (Asked is { } asked && asked.Kind == kind) yield return asked;
            }
        }
    }

    [JsonIgnore] public Priority Worst => Stats.Worst;

    /// The job asked, up since then: just asked, or the one they come along with setting out.
    public bool JobRisenSince(GoalPriorities? then) => Asked is { } job && AskedPriority > (then?[job] ?? Priority.None);
}
