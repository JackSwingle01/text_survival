using System.Text.Json.Serialization;

namespace Survival;

/// Worst is of the body's stats alone.
public readonly record struct GoalPriorities(StatPriorities Stats, Priority Job = Priority.None, Priority Kit = Priority.None)
{
    public Priority this[Goal goal] => goal switch
    {
        Goal.Job => Job,
        Goal.Kit => Kit,
        Goal.Warmth or Goal.Water or Goal.Food or Goal.Rest or Goal.Dirty or Goal.Health or Goal.Company => Stats[(Stat)goal],
    };

    [JsonIgnore] public Priority Worst => Stats.Worst;
}
